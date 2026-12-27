// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WtHud.Update;

public sealed class UpdateAsset
{
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("mirrors")] public List<string> Mirrors { get; set; } = new();
    [JsonPropertyName("sha256")] public string Sha256 { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
}

public sealed class UpdateManifest
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("channel")] public string Channel { get; set; } = "stable";
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    [JsonPropertyName("minVersion")] public string? MinVersion { get; set; }
    [JsonPropertyName("publishedUtc")] public DateTimeOffset PublishedUtc { get; set; }
    [JsonPropertyName("notesUrl")] public string? NotesUrl { get; set; }
    [JsonPropertyName("assets")] public Dictionary<string, UpdateAsset> Assets { get; set; } = new();

    [JsonIgnore] public UpdateAsset? Installer =>
        Assets.TryGetValue("installer", out var asset) ? asset : null;
}

public sealed class UpdateCheckResult
{
    public bool UpdateAvailable { get; init; }
    public UpdateManifest? Manifest { get; init; }
    public string? Source { get; init; }
    public string? Error { get; init; }
}

/// <summary>更新版本比较；忽略 +build，拒绝预发布版本。</summary>
public static class UpdateVersion
{
    public static bool TryParse(string? text, out Version version, out bool prerelease)
    {
        version = new Version(0, 0);
        prerelease = false;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        var plus = value.IndexOf('+');
        if (plus >= 0) value = value[..plus];
        var dash = value.IndexOf('-');
        if (dash >= 0)
        {
            prerelease = true;
            value = value[..dash];
        }
        return Version.TryParse(value, out version!);
    }

    public static bool IsNewer(string? remote, string? current)
    {
        if (!TryParse(remote, out var r, out var remotePre) || remotePre) return false;
        if (!TryParse(current, out var c, out var currentPre)) return false;
        // A stable release supersedes a pre-release of the same numeric version, e.g.
        // 1.0.0-rc.1 → 1.0.0 must be offered; a newer stable always wins as usual.
        return r > c || (r == c && currentPre);
    }
}

public static class UpdateKeys
{
    public const string KeyId = "2026-01";
    public const string PublicKeyPem = """
-----BEGIN PUBLIC KEY-----
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAES2CXCs9n373X/U40rkmsxKbtQzpk
CFmwvo0H4HCuClUNcjJadNagJZNDZ/eIlJp+WFp+hflJzixMWaf/M4vJrA==
-----END PUBLIC KEY-----
""";
}

public static class UpdateVerifier
{
    public static bool VerifyManifest(byte[] manifestBytes, byte[] signature)
    {
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(UpdateKeys.PublicKeyPem);
            return ecdsa.VerifyData(manifestBytes, signature, HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch
        {
            return false;
        }
    }
}

public static class UpdateChecker
{
    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("WtHud-UpdateChecker/1.0");
        return client;
    }

    public static async Task<UpdateCheckResult> CheckAsync(string currentVersion,
        IEnumerable<string> manifestUrls, CancellationToken cancellationToken = default)
    {
        var urls = manifestUrls.Where(u => !string.IsNullOrWhiteSpace(u)).Distinct().ToList();
        if (urls.Count == 0) return new UpdateCheckResult { Error = "没有更新源" };

        var probes = urls.Select(async url =>
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var bytes = await Http.GetByteArrayAsync(url, cancellationToken);
                sw.Stop();
                return (Url: url, Bytes: bytes, Elapsed: sw.Elapsed, Error: (string?)null);
            }
            catch (Exception ex)
            {
                return (Url: url, Bytes: Array.Empty<byte>(), Elapsed: TimeSpan.MaxValue, Error: (string?)ex.Message);
            }
        }).ToList();
        var results = await Task.WhenAll(probes);
        var successes = results.Where(r => r.Error is null && r.Bytes.Length > 0).ToList();
        if (successes.Count == 0)
            return new UpdateCheckResult { Error = "所有更新源都不可用" };
        var best = successes.OrderBy(r => r.Elapsed).First();
        try
        {
            var signature = await Http.GetByteArrayAsync(best.Url + ".sig", cancellationToken);
            if (!UpdateVerifier.VerifyManifest(best.Bytes, signature))
                return new UpdateCheckResult { Error = "更新清单签名无效" };
            var manifest = JsonSerializer.Deserialize<UpdateManifest>(best.Bytes);
            if (manifest is null || manifest.SchemaVersion != 1
                || !string.Equals(manifest.Channel, "stable", StringComparison.OrdinalIgnoreCase))
                return new UpdateCheckResult { Error = "更新清单无效或不是稳定版" };
            var available = UpdateVersion.IsNewer(manifest.Version, currentVersion);
            return new UpdateCheckResult
            {
                UpdateAvailable = available,
                Manifest = manifest,
                Source = best.Url,
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult { Error = "检查更新失败：" + ex.Message };
        }
    }

    public static async Task<string> DownloadInstallerAsync(UpdateManifest manifest,
        string destinationDirectory, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var asset = manifest.Installer ?? throw new InvalidOperationException("manifest 没有 installer");
        var urls = new[] { asset.Url }.Concat(asset.Mirrors)
            .Where(u => !string.IsNullOrWhiteSpace(u)).Distinct().ToList();
        Directory.CreateDirectory(destinationDirectory);
        var target = Path.Combine(destinationDirectory, $"WtHud-{manifest.Version}-setup.exe");
        Exception? last = null;
        foreach (var url in urls)
        {
            try
            {
                using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();
                await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
                var total = response.Content.Headers.ContentLength ?? asset.Size;
                var buffer = new byte[81920];
                long done = 0;
                int read;
                await using (var output = File.Create(target))
                {
                    while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                    {
                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                        done += read;
                        if (total > 0) progress?.Report((double)done / total);
                    }
                }
                var hash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(target, cancellationToken)));
                if (!string.Equals(hash, asset.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(target);
                    throw new InvalidDataException("安装包 SHA-256 不匹配");
                }
                return target;
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        throw new InvalidOperationException("下载失败：" + last?.Message, last);
    }
}
