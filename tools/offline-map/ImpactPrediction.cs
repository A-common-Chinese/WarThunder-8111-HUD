// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of WtHud.OfflineMap, licensed under the GNU AGPL v3 or later.

// Straight-line terrain-impact prediction (no avoidance direction).
//
// The companion process already owns the terrain raster, the own-aircraft map position
// (map_obj self x/y) and the 8111 state.  This file projects the CURRENT flight vector forward:
//   horizontal: TAS + Vy -> horizontal ground-equivalent speed, direction = compass heading
//   vertical:   H(t) = H + Vy * t           (pure current-vector extrapolation; no pull-up assumed)
//   terrain:    TerrainStore.Sample(x(t), y(t)) at 0.1 s steps up to 20 s
//   anchor:     radio_altitude (unit-normalised with the raster AGL) when available; removes
//               baro/raster datum bias and models actual clearance at t=0, else H - terrain
// and writes a predicted AGL curve into agl-feed.json.  The HUD applies the user's lead time n
// and safety margin Δ (from hud-variables.json) and decides whether/when to flash the Cross.
//
// Heading convention: 0 = north, 90 = east.  The terrain metadata maps map_obj x/y directly to
// col/row (west->east, north->south), and map_coord0/1 give the world extents in metres.

namespace WtHud.OfflineMap;

internal sealed class ImpactProfile
{
    public bool Valid { get; set; }
    public string Method { get; set; } = "straight-vector";
    public double DtS { get; set; } = 0.25;
    public double HorizonS { get; set; }
    public double? TrackDeg { get; set; }
    public double? GroundSpeedMs { get; set; }
    /// <summary>Current true airspeed (km/h): HUD uses it to scale the alert lead with speed.</summary>
    public double? TasKmh { get; set; }
    /// <summary>"radio-alt" when AGL(0) is anchored to measured radio altitude, else "terrain".</summary>
    public string AglSource { get; set; } = "terrain";
    public bool Truncated { get; set; }
    public List<double> AglM { get; set; } = new();
    public string? Error { get; set; }

    public static ImpactProfile Invalid(string error) => new() { Valid = false, Error = error };
}

internal static class ImpactPredictor
{
    public const double DefaultHorizonS = 20.0;
    /// <summary>0.1 s: at 300 m/s one step is ~30 m, about one native 32 m terrain cell, so narrow
    /// ridges/valleys between the old 0.25 s (75-125 m) samples are no longer skipped.</summary>
    public const double DefaultDtS = 0.1;
    public const double TerrainToleranceM = 250.0;

    public static ImpactProfile Build(double x, double y, double heightM, double? tasKmh,
        double? vyMs, double? headingDeg, TerrainStore terrain, double? radioAltM = null)
    {
        if (!terrain.HasWorldBounds)
            return ImpactProfile.Invalid("map bounds unavailable (catalog.map_coord0/1 missing)");
        return Build(x, y, heightM, tasKmh, vyMs, headingDeg,
            terrain.SpanXM, terrain.SpanYM, terrain.MinM, terrain.MaxM, terrain.Sample, radioAltM: radioAltM);
    }

    /// <summary>
    /// Normalise 8111 <c>radio_altitude</c> to metres. The raw field follows the cockpit unit
    /// (f-4j was observed returning feet: raw 4635 vs raster AGL 1412 m); offlined map data never
    /// tells us which, so pick the candidate (raw as m, or raw as ft) that agrees with the
    /// geometric H-raster AGL at this position. Returns null when neither is plausible.
    /// </summary>
    public static double? NormalizeRadioAltMeters(double? raw, double geometricAgl)
    {
        if (raw is not double r || !double.IsFinite(r) || r < -2 || r > 20000) return null;
        if (r <= 0) return 0.0;
        if (!double.IsFinite(geometricAgl)) return null;
        double meters = r, feet = r * 0.3048;
        double dm = Math.Abs(meters - geometricAgl), df = Math.Abs(feet - geometricAgl);
        double best = df < dm ? feet : meters;
        if (Math.Min(dm, df) > TerrainToleranceM) return null;
        return Math.Round(best, 2);
    }

    /// <summary>Pure core (exposed for synthetic self-tests without a raster file).</summary>
    public static ImpactProfile Build(double x, double y, double heightM, double? tasKmh,
        double? vyMs, double? headingDeg, double spanXM, double spanYM,
        double? minM, double? maxM, Func<double, double, double> sample,
        double horizonS = DefaultHorizonS, double dtS = DefaultDtS, double? radioAltM = null)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y))
            return ImpactProfile.Invalid("non-finite own position");
        if (x < -0.02 || x > 1.02 || y < -0.02 || y > 1.02)
            return ImpactProfile.Invalid($"own position out of map bounds ({x:F3},{y:F3})");
        if (!double.IsFinite(heightM) || heightM < -100 || heightM > 30000)
            return ImpactProfile.Invalid("implausible altitude");
        if (tasKmh is not double tas || !double.IsFinite(tas) || tas < 5)
            return ImpactProfile.Invalid("TAS unavailable");
        if (vyMs is not double vy || !double.IsFinite(vy) || Math.Abs(vy) > 300)
            return ImpactProfile.Invalid("Vy unavailable");
        if (headingDeg is not double hdg || !double.IsFinite(hdg))
            return ImpactProfile.Invalid("heading (compass) unavailable");
        if (!double.IsFinite(spanXM) || spanXM <= 0 || !double.IsFinite(spanYM) || spanYM <= 0)
            return ImpactProfile.Invalid("invalid map world extents");

        double tasMs = tas / 3.6;
        double vh = Math.Sqrt(Math.Max(0.0, tasMs * tasMs - vy * vy));
        if (vh < 2.0) return ImpactProfile.Invalid("no horizontal velocity");

        horizonS = Math.Clamp(horizonS, 1.0, 30.0);
        dtS = Math.Clamp(dtS, 0.1, 1.0);
        int maxSamples = (int)Math.Floor(horizonS / dtS) + 1;
        double rad = hdg * Math.PI / 180.0;
        double sin = Math.Sin(rad), cos = Math.Cos(rad);
        var agl = new List<double>(maxSamples);
        bool truncated = false;
        double elev0 = 0, anchor = 0;
        bool usedRadio = false;
        for (int i = 0; i < maxSamples; i++)
        {
            double t = i * dtS;
            // x east (+), y south (+): heading 0 (north) decreases y; heading 90 (east) increases x.
            double px = x + sin * vh * t / spanXM;
            double py = y - cos * vh * t / spanYM;
            if (px < -0.02 || px > 1.02 || py < -0.02 || py > 1.02)
            {
                truncated = true;
                break;
            }
            double elev;
            try { elev = sample(px, py); }
            catch { return ImpactProfile.Invalid("terrain sample threw"); }
            if (!double.IsFinite(elev)) return ImpactProfile.Invalid("non-finite terrain elevation");
            // Same tolerance as the current-position sample: a high-mountain map over a flat
            // map would produce elevations far outside the raster range -> never alert on it.
            if (minM is double mn && elev < mn - TerrainToleranceM)
                return ImpactProfile.Invalid("predicted terrain below raster range");
            if (maxM is double mx && elev > mx + TerrainToleranceM)
                return ImpactProfile.Invalid("predicted terrain above raster range");
            double a;
            if (i == 0)
            {
                // AGL(0) = measured radio altitude when plausible (removes baro/raster datum
                // offset); later AGL(t) = anchor + Vy*t - (E(t) - E(0)), i.e. relative terrain
                // rise from the same raster. With no radio anchor this equals H(t)-E(t).
                elev0 = elev;
                double geom0 = heightM - elev;
                double? confirmedRadio = null;
                if (radioAltM is double ra && double.IsFinite(ra) && ra >= -2 && ra <= 15000
                    && Math.Abs(ra - geom0) <= TerrainToleranceM)
                    confirmedRadio = Math.Max(0.0, ra);
                usedRadio = confirmedRadio is not null;
                anchor = confirmedRadio ?? geom0;
                a = anchor;
            }
            else
            {
                a = anchor + vy * t - (elev - elev0);
            }
            if (!double.IsFinite(a) || a < -5000 || a > 60000)
                return ImpactProfile.Invalid("implausible predicted AGL");
            if (i == 0 && a < -50)
                return ImpactProfile.Invalid("predicted start AGL far below terrain");
            agl.Add(Math.Round(a, 1));
        }
        if (agl.Count < 4)
            return ImpactProfile.Invalid(truncated ? "trajectory leaves the map immediately" : "not enough samples");
        return new ImpactProfile
        {
            Valid = true,
            Method = "straight-vector",
            DtS = dtS,
            HorizonS = Math.Round((agl.Count - 1) * dtS, 3),
            TrackDeg = Math.Round(NormalizeDeg(hdg), 1),
            GroundSpeedMs = Math.Round(vh, 1),
            TasKmh = Math.Round(tas, 1),
            AglSource = usedRadio ? "radio-alt" : "terrain",
            Truncated = truncated,
            AglM = agl,
        };
    }

    private static double NormalizeDeg(double deg)
    {
        deg %= 360.0;
        if (deg < 0) deg += 360.0;
        return deg;
    }
}

/// <summary>Synthetic self-tests for the impact predictor (`WtHud.OfflineMap.exe --impact-selftest`).</summary>
internal static class ImpactSelfTest
{
    public static int Run()
    {
        int failed = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (!ok) failed++;
            Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {name}{(ok || detail.Length == 0 ? "" : " — " + detail)}");
        }

        const double span = 131072.0; // -65536..65536 like air_afghan

        // 1) Flat ground (0 m), H=100 m, 360 km/h (100 m/s), Vy=-10 m/s, heading north.
        //    AGL(t) = 100 - 10 t. With clearance 50 m the first crossing is t=5 s.
        var flat = ImpactPredictor.Build(0.5, 0.5, 100, 360, -10, 0, span, span, 0, 0, (_, _) => 0);
        double? flatCross50 = FirstCrossing(flat, 50, out double flatTti);
        bool flatOk = flat.Valid && flat.AglM.Count == 201 && Math.Abs(flat.AglM[0] - 100) < 0.01
                      && Math.Abs(flat.AglM[50] - 50) < 0.11 && flatCross50 is not null
                      && Math.Abs(flatTti - 5.0) < 0.11 && flat.TrackDeg is double td && Math.Abs(td) < 0.01;
        Check("flat terrain: AGL curve 100→50 m, clearance-50 crossing ≈ 5 s", flatOk);

        // 2) Climbing away: H=100, Vy=+20 -> AGL grows; never crosses 50 (or 0).
        var climb = ImpactPredictor.Build(0.5, 0.5, 100, 360, 20, 0, span, span, 0, 0, (_, _) => 0);
        Check("climbing away: AGL grows, no crossing", climb.Valid && climb.AglM[^1] > 400
            && FirstCrossing(climb, 50, out _) is null && FirstCrossing(climb, 0, out _) is null);

        // 3) Level flight toward rising terrain: H=250 m, Vy=0, terrain = 2 m per metre north.
        //    heading 0 (north) decreases normalized y by 100*t/131072; elevation rises 2 m/m.
        var ridge = ImpactPredictor.Build(0.5, 0.5, 250, 360, 0, 0, span, span, 0, 5000,
            (_, py) => Math.Max(0, (0.5 - py) * span) * 2.0);
        bool ridgeOk = ridge.Valid && ridge.AglM[0] > 249 && ridge.AglM[^1] < -1000
                       && FirstCrossing(ridge, 50, out double ridgeTti) is not null
                       && ridgeTti > 0.7 && ridgeTti < 1.3;
        Check("level flight into a rising ridge: predicted impact ≈ 1.0 s (no Vy needed)", ridgeOk);

        // 4) Heading east (+x) must move along x, not y: elevation rises only with +x.
        var east = ImpactPredictor.Build(0.5, 0.5, 200, 360, 0, 90, span, span, 0, 5000,
            (px, _) => Math.Max(0, (px - 0.5) * span) * 2.0);
        Check("heading 90 = east: projection follows +x", east.Valid && east.AglM[0] > 199 && east.AglM[^1] < 50);
        var north = ImpactPredictor.Build(0.5, 0.5, 200, 360, 0, 0, span, span, 0, 5000,
            (px, _) => Math.Max(0, (px - 0.5) * span) * 2.0);
        Check("heading 0 = north does not drift east", north.Valid && Math.Abs(north.AglM[^1] - 200) < 0.1);

        // 5) Missing vector inputs -> invalid (never a fabricated trajectory).
        Check("missing TAS / Vy / heading -> invalid",
            !ImpactPredictor.Build(0.5, 0.5, 100, null, -10, 0, span, span, 0, 0, (_, _) => 0).Valid
            && !ImpactPredictor.Build(0.5, 0.5, 100, 360, null, 0, span, span, 0, 0, (_, _) => 0).Valid
            && !ImpactPredictor.Build(0.5, 0.5, 100, 360, -10, null, span, span, 0, 0, (_, _) => 0).Valid);
        Check("hover / zero horizontal speed -> invalid",
            !ImpactPredictor.Build(0.5, 0.5, 100, 36, -10, 0, span, span, 0, 0, (_, _) => 0).Valid);
        Check("out-of-range terrain sample -> invalid",
            !ImpactPredictor.Build(0.5, 0.5, 100, 360, -10, 0, span, span, 0, 0, (_, _) => 99999).Valid);

        // 5b) Radio-altitude anchor: H=100 but measured radio AGL=70 (30 m baro/raster datum bias).
        //     Flat ground, Vy=-10 -> AGL 70,60,50 at t=2 => clearance-50 crossing ≈ 2.0 s.
        var radioFlat = ImpactPredictor.Build(0.5, 0.5, 100, 360, -10, 0, span, span, 0, 0, (_, _) => 0, radioAltM: 70);
        Check("radio-alt anchor: AGL(0)=70, clearance-50 crossing ≈ 2.0 s (bias 30 m removed)",
            radioFlat.Valid && radioFlat.AglSource == "radio-alt" && Math.Abs(radioFlat.AglM[0] - 70) < 0.1
            && Math.Abs(radioFlat.AglM[20] - 50) < 0.11
            && FirstCrossing(radioFlat, 50, out double radioTti) is not null && Math.Abs(radioTti - 2.0) < 0.11);
        Check("radio-alt unit normalisation: ft raw agrees with raster AGL, m raw stays m, bad/null -> null",
            ImpactPredictor.NormalizeRadioAltMeters(4635, 1412) is double nFt && Math.Abs(nFt - 1412.75) < 1.0
            && ImpactPredictor.NormalizeRadioAltMeters(1000, 1005) is double nM && Math.Abs(nM - 1000) < 0.1
            && ImpactPredictor.NormalizeRadioAltMeters(null, 100) is null
            && ImpactPredictor.NormalizeRadioAltMeters(100, 20000) is null);
        var noRadio = ImpactPredictor.Build(0.5, 0.5, 100, 360, -10, 0, span, span, 0, 0, (_, _) => 0);
        Check("no radio altitude -> geometric H-terrain fallback retained",
            noRadio.Valid && noRadio.AglSource == "terrain" && Math.Abs(noRadio.AglM[0] - 100) < 0.1);

        // 6) Near map edge heading out: truncated valid profile with fewer samples.
        var edge = ImpactPredictor.Build(1.015, 0.5, 500, 360, 0, 90, span, span, 0, 0, (_, _) => 0);
        Check("near edge heading out: truncated but valid; only available samples kept",
            edge.Valid && edge.Truncated && edge.AglM.Count < 201 && edge.AglM.Count >= 4
            && Math.Abs(edge.HorizonS - (edge.AglM.Count - 1) * edge.DtS) < 0.01);

        // 7) JSON contract (camelCase) used by WtHud.AglFeedReader.
        string json = System.Text.Json.JsonSerializer.Serialize(flat, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
        });
        Check("JSON contract: valid/method/dtS/horizonS/trackDeg/groundSpeedMs/tasKmh/aglM/aglSource present",
            json.Contains("\"valid\":true") && json.Contains("\"method\":\"straight-vector\"")
            && json.Contains("\"dtS\":0.1") && json.Contains("\"aglM\":[")
            && json.Contains("\"aglSource\":\"terrain\"")
            && json.Contains("\"tasKmh\":360") && flat.TasKmh is double fTas && Math.Abs(fTas - 360) < 0.01);

        Console.WriteLine(failed == 0 ? "impact-selftest passed" : $"impact-selftest FAILED ({failed})");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>Same crossing rule as the HUD: if AGL0 &gt; clearance use clearance; else use 0 (already low).</summary>
    private static double? FirstCrossing(ImpactProfile p, double clearance, out double tti)
    {
        tti = double.NaN;
        if (!p.Valid || p.AglM.Count == 0 || p.DtS <= 0) return null;
        double threshold = p.AglM[0] > clearance ? clearance : 0.0;
        if (p.AglM[0] <= threshold) { tti = 0; return 0; }
        for (int i = 1; i < p.AglM.Count; i++)
        {
            if (p.AglM[i] > threshold) continue;
            double prev = p.AglM[i - 1], cur = p.AglM[i];
            double frac = prev - cur > 1e-9 ? Math.Clamp((prev - threshold) / (prev - cur), 0, 1) : 0;
            tti = (i - 1 + frac) * p.DtS;
            return tti;
        }
        return null;
    }
}
