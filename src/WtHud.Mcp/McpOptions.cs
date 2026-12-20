using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.Mcp;

/// <summary>Local paths and limits for the WtHud MCP server. All writes stay inside the draft sandbox or an explicit export path.</summary>
internal sealed class McpOptions
{
    public string DataDir { get; init; } = "";
    public string DraftsDir { get; init; } = "";
    public string StylesDir { get; init; } = "";
    public string RuntimePath { get; init; } = "";
    public string WorkspaceDir { get; init; } = "";

    public const int MaxReferenceBytes = 40 * 1024 * 1024;
    public const int MaxReadChars = 120000;
    public const string ServerName = "wthud-mcp";
    public const string ServerVersion = "0.1.0";

    public static McpOptions Parse(string[] args)
    {
        var exeDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var data = Environment.GetEnvironmentVariable("WTHUD_DATA_DIR");
        if (string.IsNullOrWhiteSpace(data))
            data = Directory.Exists(Path.Combine(exeDir, "data")) ? Path.Combine(exeDir, "data") : Path.Combine(exeDir, "data");
        var drafts = Path.Combine(exeDir, "mcp-drafts");
        var styles = Directory.Exists(Path.Combine(exeDir, "configs", "styles"))
            ? Path.Combine(exeDir, "configs", "styles")
            : Path.Combine(Directory.GetParent(exeDir)?.FullName ?? exeDir, "configs", "styles");
        var runtime = Path.Combine(exeDir, "WtHud.exe");
        var workspace = Directory.GetCurrentDirectory();
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (a)
            {
                case "--data": data = Next() ?? data; break;
                case "--drafts": drafts = Next() ?? drafts; break;
                case "--styles": styles = Next() ?? styles; break;
                case "--runtime": runtime = Next() ?? runtime; break;
                case "--workspace": workspace = Next() ?? workspace; break;
                case "--help":
                case "-h":
                    Console.Error.WriteLine("WtHud.Mcp --data <dir> --drafts <dir> --styles <dir> --runtime <WtHud.exe> [--workspace <dir>]");
                    Environment.Exit(0);
                    break;
            }
        }
        return new McpOptions
        {
            DataDir = Path.GetFullPath(data),
            DraftsDir = Path.GetFullPath(drafts),
            StylesDir = Path.GetFullPath(styles),
            RuntimePath = Path.GetFullPath(runtime),
            WorkspaceDir = Path.GetFullPath(workspace),
        };
    }
}

internal sealed class DraftMeta
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Base { get; set; } = "";
    public string CreatedUtc { get; set; } = "";
    public string UpdatedUtc { get; set; } = "";
    public List<ReferenceInfo> References { get; set; } = new();
    public PreviewInfo? LastPreview { get; set; }
}

internal sealed class ReferenceInfo
{
    public int Index { get; set; }
    public string Name { get; set; } = "";
    public string OriginalFile { get; set; } = "";
    public string NormalizedFile { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public int OriginalWidth { get; set; }
    public int OriginalHeight { get; set; }
    public string SourcePath { get; set; } = "";
    public string CreatedUtc { get; set; } = "";
}

internal sealed class PreviewInfo
{
    public string File { get; set; } = "";
    public string Scene { get; set; } = "est";
    public string Fixture { get; set; } = "full";
    public int Width { get; set; }
    public int Height { get; set; }
    public string CreatedUtc { get; set; } = "";
}

internal sealed class McpToolException : Exception
{
    public McpToolException(string message) : base(message) { }
}

internal static class JsonDefaults
{
    public static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Pretty(JsonNode? node) => node?.ToJsonString(Indented) ?? "null";
}
