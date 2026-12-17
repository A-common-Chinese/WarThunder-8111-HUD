using System.Text.Json;
using System.Text.Json.Nodes;

namespace WtHud.Mcp;

/// <summary>Minimal RFC 6902 subset (add/replace/remove/test) for HUD project JSON. Operates on unwrapped layout/modules/color data.</summary>
internal static class JsonPatch
{
    public static int Apply(JsonNode root, JsonElement ops)
    {
        if (ops.ValueKind != JsonValueKind.Array) throw new McpToolException("ops 必须是数组");
        var count = 0;
        foreach (var opEl in ops.EnumerateArray())
        {
            if (opEl.ValueKind != JsonValueKind.Object) throw new McpToolException("ops 每一项必须是对象");
            var op = opEl.TryGetProperty("op", out var opv) ? (opv.GetString() ?? "").ToLowerInvariant() : "";
            var path = opEl.TryGetProperty("path", out var pv) ? (pv.GetString() ?? "") : "";
            if (op is not ("add" or "replace" or "remove" or "test"))
                throw new McpToolException("不支持的 op: " + op + "（支持 add/replace/remove/test）");
            var value = opEl.TryGetProperty("value", out var vv) ? vv : default;
            if ((op is "add" or "replace" or "test") && value.ValueKind == JsonValueKind.Undefined)
                throw new McpToolException($"op={op} 缺少 value");
            if (!TryParsePointer(path, out var tokens) || tokens.Count == 0)
                throw new McpToolException("path 必须是非根 JSON Pointer，例如 /placements/0/offset/x 或 /modules/foo");
            var parent = ResolveParent(root, tokens, op);
            var token = tokens[^1];
            if (parent is JsonObject po)
            {
                if (op == "add")
                {
                    po[token] = JsonNode.Parse(value.GetRawText());
                }
                else if (op == "replace")
                {
                    if (!po.ContainsKey(token)) throw new McpToolException("replace 目标不存在: " + path);
                    po[token] = JsonNode.Parse(value.GetRawText());
                }
                else if (op == "remove")
                {
                    if (!po.Remove(token)) throw new McpToolException("remove 目标不存在: " + path);
                }
                else
                {
                    if (!po.TryGetPropertyValue(token, out var cur) || !JsonNode.DeepEquals(cur, JsonNode.Parse(value.GetRawText())))
                        throw new McpToolException("test 失败: " + path);
                }
            }
            else if (parent is JsonArray pa)
            {
                if (op == "add")
                {
                    var idx = token == "-" ? pa.Count : ParseIndex(token, path, allowEnd: true, pa.Count);
                    pa.Insert(idx, JsonNode.Parse(value.GetRawText()));
                }
                else
                {
                    var idx = ParseIndex(token, path, allowEnd: false, pa.Count);
                    if (op == "replace") pa[idx] = JsonNode.Parse(value.GetRawText());
                    else if (op == "remove") pa.RemoveAt(idx);
                    else if (!JsonNode.DeepEquals(pa[idx], JsonNode.Parse(value.GetRawText()))) throw new McpToolException("test 失败: " + path);
                }
            }
            else throw new McpToolException("path 父级不存在或类型不可编辑: " + path);
            count++;
        }
        return count;
    }

    private static bool TryParsePointer(string path, out List<string> tokens)
    {
        tokens = new List<string>();
        if (path.Length == 0 || path[0] != '/') return false;
        foreach (var part in path[1..].Split('/'))
            tokens.Add(part.Replace("~1", "/").Replace("~0", "~"));
        return true;
    }

    private static int ParseIndex(string token, string path, bool allowEnd, int count)
    {
        if (!int.TryParse(token, out var idx) || idx < 0) throw new McpToolException("数组下标无效: " + path);
        if (allowEnd ? idx > count : idx >= count) throw new McpToolException("数组下标越界: " + path);
        return idx;
    }

    private static JsonNode? ResolveParent(JsonNode root, List<string> tokens, string op)
    {
        JsonNode? cur = root;
        for (var i = 0; i < tokens.Count - 1; i++)
        {
            var token = tokens[i];
            if (cur is JsonObject o)
            {
                if (!o.TryGetPropertyValue(token, out cur)) throw new McpToolException("路径中段不存在: /" + string.Join("/", tokens.Take(i + 1)));
            }
            else if (cur is JsonArray a)
            {
                var idx = ParseIndex(token, "/" + string.Join("/", tokens.Take(i + 1)), allowEnd: false, a.Count);
                cur = a[idx];
            }
            else throw new McpToolException("路径中段不是对象/数组: /" + string.Join("/", tokens.Take(i + 1)));
            if (cur is null) throw new McpToolException("路径中段为 null: /" + string.Join("/", tokens.Take(i + 1)));
        }
        if (cur is JsonObject || cur is JsonArray) return cur;
        throw new McpToolException("path 父级不存在或类型不可编辑: /" + string.Join("/", tokens.Take(tokens.Count - 1)));
    }
}
