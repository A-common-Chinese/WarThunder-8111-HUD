// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace WtHud.Customization;

/// <summary>一个用户预设：布局 + 文本 + 主题，放在 exe 同目录的 <c>presets/</c> 下。</summary>
public sealed class HudPresetFile
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("author")] public string Author { get; set; } = "";
    [JsonPropertyName("createdUtc")] public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    [JsonPropertyName("layout")] public HudLayoutFile Layout { get; set; } = new();
    [JsonPropertyName("text")] public HudTextFile Text { get; set; } = new();
    [JsonPropertyName("theme")] public HudThemeFile Theme { get; set; } = new();
}

public sealed class HudPresetInfo
{
    public required string FilePath { get; init; }
    public required string Name { get; init; }
    public string Author { get; init; } = "";
    public DateTime CreatedUtc { get; init; }
    public override string ToString() => Name;
}

/// <summary>预设库：读写 <c>presets/*.wthud-preset.json</c>，支持快捷拉取。</summary>
public static class HudPresetStore
{
    public const string FolderName = "presets";
    public const string Extension = ".wthud-preset.json";

    public static string DirectoryFor(string baseDirectory) =>
        Path.Combine(string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory, FolderName);

    public static IReadOnlyList<HudPresetInfo> List(string baseDirectory)
    {
        var dir = DirectoryFor(baseDirectory);
        if (!Directory.Exists(dir)) return Array.Empty<HudPresetInfo>();
        var result = new List<HudPresetInfo>();
        foreach (var path in Directory.EnumerateFiles(dir, "*" + Extension))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var root = doc.RootElement;
                result.Add(new HudPresetInfo
                {
                    FilePath = path,
                    Name = root.TryGetProperty("name", out var name) ? name.GetString() ?? Path.GetFileName(path) : Path.GetFileName(path),
                    Author = root.TryGetProperty("author", out var author) ? author.GetString() ?? "" : "",
                    CreatedUtc = root.TryGetProperty("createdUtc", out var created) && created.TryGetDateTime(out var dt)
                        ? dt : File.GetLastWriteTimeUtc(path),
                });
            }
            catch
            {
                // 坏预设不阻塞列表；加载时再报错。
                result.Add(new HudPresetInfo { FilePath = path, Name = Path.GetFileName(path) });
            }
        }
        return result.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static HudPresetInfo Save(string baseDirectory, string name, HudCustomizationSet set)
    {
        var dir = DirectoryFor(baseDirectory);
        Directory.CreateDirectory(dir);
        var safe = SafeFileName(name);
        var path = Path.Combine(dir, safe + Extension);
        var file = new HudPresetFile
        {
            SchemaVersion = 1,
            Name = string.IsNullOrWhiteSpace(name) ? safe : name.Trim(),
            Layout = set.Layout,
            Text = set.Text,
            Theme = set.Theme,
            CreatedUtc = DateTime.UtcNow,
        };
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(file, HudCustomizationLoader.JsonOptions));
        File.Move(tmp, path, overwrite: true);
        return new HudPresetInfo
        {
            FilePath = path, Name = file.Name, Author = file.Author, CreatedUtc = file.CreatedUtc,
        };
    }

    public static HudPresetFile Load(string path)
    {
        var file = JsonSerializer.Deserialize<HudPresetFile>(File.ReadAllText(path),
            HudCustomizationLoader.JsonOptions);
        if (file is null) throw new InvalidDataException("预设为空");
        if (file.SchemaVersion > 1) throw new InvalidDataException("预设版本过新: " + file.SchemaVersion);
        file.Layout ??= new HudLayoutFile();
        file.Text ??= new HudTextFile();
        file.Theme ??= new HudThemeFile();
        return file;
    }

    public static void Apply(HudPresetFile preset, HudCustomizationSet set, string? vehicleType = null)
    {
        set.Layout = preset.Layout;
        set.Text = preset.Text;
        set.Theme = preset.Theme;
        set.EffectiveLayout = set.BuildEffectiveLayout(vehicleType);
        HudExpression.ClearCache();
    }

    public static void Delete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private static string SafeFileName(string name)
    {
        var trimmed = string.IsNullOrWhiteSpace(name) ? "preset" : name.Trim();
        foreach (var c in Path.GetInvalidFileNameChars()) trimmed = trimmed.Replace(c, '_');
        return trimmed.Length > 64 ? trimmed[..64] : trimmed;
    }
}
