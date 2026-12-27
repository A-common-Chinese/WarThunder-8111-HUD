using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.Mcp;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.InputEncoding = new UTF8Encoding(false);
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Contains("--version"))
        {
            Console.WriteLine(McpOptions.ServerVersion);
            return 0;
        }
        try
        {
            var options = McpOptions.Parse(args);
            var server = new McpServer(options);
            await server.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("wthud-mcp fatal: " + ex);
            return 1;
        }
    }
}

internal sealed class ToolOutcome
{
    public bool IsError { get; init; }
    public string Text { get; init; } = "";
    public List<(byte[] Bytes, string Mime)> Images { get; init; } = new();

    public static ToolOutcome Ok(string text, params (byte[] Bytes, string Mime)[] images) =>
        new() { Text = text, Images = images.ToList() };

    public static ToolOutcome Error(string text) => new() { Text = text, IsError = true };

    public JsonObject ToResult()
    {
        var content = new JsonArray();
        if (!string.IsNullOrEmpty(Text)) content.Add(new JsonObject { ["type"] = "text", ["text"] = Text });
        foreach (var (bytes, mime) in Images)
        {
            content.Add(new JsonObject
            {
                ["type"] = "image",
                ["data"] = Convert.ToBase64String(bytes),
                ["mimeType"] = mime,
            });
        }
        var result = new JsonObject { ["content"] = content };
        if (IsError) result["isError"] = true;
        return result;
    }
}

internal sealed record ToolDef(
    string Name,
    string Title,
    string Description,
    string SchemaJson,
    bool ReadOnly = false,
    bool Destructive = false,
    bool Idempotent = false);

internal sealed class McpServer
{
    private readonly WtHudTools _tools;
    private readonly Stream _stdout;
    private readonly StreamReader _stdin;
    private static readonly string[] LegacyProtocols = { "2024-11-05", "2025-03-26", "2025-06-18" };

    public McpServer(McpOptions options)
    {
        _tools = new WtHudTools(options);
        _stdout = Console.OpenStandardOutput();
        _stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
    }

    public async Task RunAsync()
    {
        string? line;
        while ((line = await _stdin.ReadLineAsync()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            JsonNode? root;
            try { root = JsonNode.Parse(line); }
            catch (Exception ex)
            {
                await WriteAsync(new JsonObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = null,
                    ["error"] = new JsonObject { ["code"] = -32700, ["message"] = "Parse error: " + ex.Message },
                });
                continue;
            }
            if (root is not JsonObject req) continue;
            var response = await HandleAsync(req);
            if (response is not null) await WriteAsync(response);
        }
    }

    private async Task<JsonObject?> HandleAsync(JsonObject req)
    {
        var method = req["method"]?.GetValue<string>() ?? "";
        var hasId = req.ContainsKey("id");
        var id = req["id"]?.DeepClone();
        var p = req["params"] as JsonObject;
        if (method.StartsWith("notifications/", StringComparison.Ordinal)) return null;
        try
        {
            JsonNode? result;
            switch (method)
            {
                case "initialize":
                {
                    var requested = p?["protocolVersion"]?.GetValue<string>();
                    var version = !string.IsNullOrWhiteSpace(requested) && LegacyProtocols.Contains(requested)
                        ? requested
                        : "2025-06-18";
                    result = new JsonObject
                    {
                        ["protocolVersion"] = version,
                        ["capabilities"] = new JsonObject
                        {
                            ["tools"] = new JsonObject { ["listChanged"] = false },
                        },
                        ["serverInfo"] = new JsonObject
                        {
                            ["name"] = McpOptions.ServerName,
                            ["version"] = McpOptions.ServerVersion,
                            ["title"] = "WtHud HUD authoring tools",
                        },
                        ["instructions"] = WtHudTools.Instructions,
                    };
                    break;
                }
                case "ping":
                    result = new JsonObject();
                    break;
                case "tools/list":
                    result = BuildToolsList();
                    break;
                case "tools/call":
                {
                    var name = p?["name"]?.GetValue<string>() ?? "";
                    var arguments = p?["arguments"] as JsonObject ?? new JsonObject();
                    var outcome = await _tools.CallAsync(name, arguments);
                    result = outcome.ToResult();
                    break;
                }
                case "resources/list":
                    result = new JsonObject { ["resources"] = new JsonArray() };
                    break;
                case "prompts/list":
                    result = new JsonObject { ["prompts"] = new JsonArray() };
                    break;
                default:
                    if (!hasId) return null;
                    return Error(id, -32601, "Method not found: " + method);
            }
            return new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"wthud-mcp request error ({method}): {ex}");
            if (!hasId) return null;
            return Error(id, -32603, ex.Message);
        }
    }

    private JsonObject BuildToolsList()
    {
        var arr = new JsonArray();
        foreach (var d in _tools.Definitions)
        {
            var ann = new JsonObject
            {
                ["readOnlyHint"] = d.ReadOnly,
                ["destructiveHint"] = d.Destructive,
                ["idempotentHint"] = d.Idempotent,
                ["openWorldHint"] = false,
            };
            var tool = new JsonObject
            {
                ["name"] = d.Name,
                ["title"] = d.Title,
                ["description"] = d.Description,
                ["inputSchema"] = JsonNode.Parse(d.SchemaJson),
                ["annotations"] = ann,
            };
            arr.Add(tool);
        }
        return new JsonObject { ["tools"] = arr };
    }

    private static JsonObject Error(JsonNode? id, int code, string message) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
    };

    private async Task WriteAsync(JsonObject node)
    {
        var bytes = Encoding.UTF8.GetBytes(node.ToJsonString() + "\n");
        await _stdout.WriteAsync(bytes);
        await _stdout.FlushAsync();
    }
}
