using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace WtHud.Engine;

/// <summary>
/// Optional build micro-profiler (WT_BUILD_PROFILE=1 with WT_PREVIEW_BENCH or --perf):
/// stage timings + per-top-level-unit primitive timings. Disabled by default with zero work
/// beyond a static bool check.
/// </summary>
public static class HudBuildProfile
{
    public static readonly bool Enabled =
        string.Equals(Environment.GetEnvironmentVariable("WT_BUILD_PROFILE"), "1", StringComparison.Ordinal);

    private static readonly object Gate = new();
    private static readonly Dictionary<string, (double Ms, long Count)> Stages = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (double Ms, long Count)> Prims = new(StringComparer.Ordinal);

    public static long Now() => Stopwatch.GetTimestamp();
    public static double MsSince(long start) => (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;

    public static void Reset()
    {
        lock (Gate) { Stages.Clear(); Prims.Clear(); }
    }

    public static void AddStage(string name, double ms)
    {
        lock (Gate)
        {
            Stages.TryGetValue(name, out var v);
            Stages[name] = (v.Ms + ms, v.Count + 1);
        }
    }

    public static void AddPrim(string name, double ms)
    {
        lock (Gate)
        {
            Prims.TryGetValue(name, out var v);
            Prims[name] = (v.Ms + ms, v.Count + 1);
        }
    }

    public static string Format()
    {
        lock (Gate)
        {
            var sb = new StringBuilder("buildprofile:");
            if (Stages.Count > 0)
            {
                sb.Append(" stages[");
                foreach (var kv in Stages.OrderByDescending(k => k.Value.Ms))
                    sb.Append(CultureInfo.InvariantCulture, $"{kv.Key}={kv.Value.Ms / Math.Max(1, kv.Value.Count):F2}ms ");
                sb.Append(']');
            }
            if (Prims.Count > 0)
            {
                sb.Append(" primsByType[");
                foreach (var kv in Prims.OrderByDescending(k => k.Value.Ms).Take(10))
                    sb.Append(CultureInfo.InvariantCulture, $"{kv.Key}={kv.Value.Ms / Math.Max(1, kv.Value.Count):F2}ms(n={kv.Value.Count}) ");
                sb.Append(']');
            }
            return sb.ToString();
        }
    }
}
