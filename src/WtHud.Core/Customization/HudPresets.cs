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
    public const string StockName = "默认";

    public static string StockPath(string baseDirectory) =>
        Path.Combine(DirectoryFor(baseDirectory), StockName + Extension);

    public static bool IsStock(string path) =>
        string.Equals(Path.GetFileName(path), StockName + Extension, StringComparison.Ordinal);

    /// <summary>确保 presets/ 里有「默认」预设：改坏后可以载入它手动恢复。</summary>
    public static void EnsureStock(string baseDirectory)
    {
        var path = StockPath(baseDirectory);
        if (File.Exists(path)) return;
        Directory.CreateDirectory(DirectoryFor(baseDirectory));
        var layout = HudDefaults.CreateLayout();
        layout.Profiles.Clear();
        var file = new HudPresetFile
        {
            SchemaVersion = 1,
            Name = StockName,
            Layout = layout,
            Text = HudDefaults.CreateText(),
            Theme = HudDefaults.CreateTheme(),
            CreatedUtc = DateTime.UtcNow,
        };
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(file, HudCustomizationLoader.JsonOptions));
        File.Move(tmp, path, overwrite: true);
    }

    public static string DirectoryFor(string baseDirectory) =>
        Path.Combine(string.IsNullOrWhiteSpace(baseDirectory) ? WtHud.AppPaths.DataDirectory : baseDirectory, FolderName);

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
        if (string.Equals(name.Trim(), StockName, StringComparison.Ordinal))
            throw new InvalidOperationException("「默认」预设用于恢复默认，不能覆盖；请换一个名称。");
        var dir = DirectoryFor(baseDirectory);
        Directory.CreateDirectory(dir);
        var safe = SafeFileName(name);
        var path = Path.Combine(dir, safe + Extension);
        // ★ 预设不携带「按机型分配」：profiles 和 text.Overrides 都剥掉，
        //   只带走布局/表达式/全局文本/主题。加载时再保留当前机型分配。
        var layout = JsonSerializer.Deserialize<HudLayoutFile>(
            JsonSerializer.Serialize(set.Layout, HudCustomizationLoader.JsonOptions),
            HudCustomizationLoader.JsonOptions) ?? new HudLayoutFile();
        layout.Profiles.Clear();
        var text = new HudTextFile
        {
            SchemaVersion = set.Text.SchemaVersion,
            Texts = new Dictionary<string, string>(set.Text.Texts, StringComparer.Ordinal),
            Overrides = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal),
        };
        var file = new HudPresetFile
        {
            SchemaVersion = 1,
            Name = string.IsNullOrWhiteSpace(name) ? safe : name.Trim(),
            Layout = layout,
            Text = text,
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
        // 保留当前按机型分配：预设只换布局/表达式/全局文本/主题。
        // 不改 preset 本身：调用方可能还要继续展示/比较这份预设。
        var layout = JsonSerializer.Deserialize<HudLayoutFile>(
            JsonSerializer.Serialize(preset.Layout, HudCustomizationLoader.JsonOptions),
            HudCustomizationLoader.JsonOptions) ?? new HudLayoutFile();
        HudCustomizationLoader.NormalizeLayout(layout, null);
        layout.Profiles = set.Layout.Profiles;
        var text = new HudTextFile
        {
            SchemaVersion = preset.Text.SchemaVersion,
            Texts = new Dictionary<string, string>(preset.Text.Texts, StringComparer.Ordinal),
            Overrides = set.Text.Overrides,
        };
        set.Layout = layout;
        set.Text = text;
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
