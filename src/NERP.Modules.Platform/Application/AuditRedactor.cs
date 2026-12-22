using System.Text.Json;
using System.Text.Json.Nodes;

namespace NERP.Modules.Platform.Application;

/// <summary>
/// Redacts secrets and sensitive PII keys before writing to append-only audit logs.
/// </summary>
public static class AuditRedactor
{
    public const string RedactedValue = "[REDACTED]";

    private static readonly string[] SensitiveKeywords =
    [
        "password",
        "secret",
        "token",
        "apikey",
        "api_key",
        "authorization",
        "connectionstring",
        "connection_string",
        "privatekey",
        "private_key",
        "npwp",
        "nik",
        "bankaccount",
        "bank_account"
    ];

    public static string? RedactJson(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return rawJson;
        }

        try
        {
            var node = JsonNode.Parse(rawJson);
            if (node is null)
            {
                return rawJson;
            }

            RedactNode(node);
            return node.ToJsonString();
        }
        catch (JsonException)
        {
            return RedactedValue;
        }
    }

    public static string RedactObject<T>(T value)
    {
        var json = JsonSerializer.Serialize(value);
        return RedactJson(json) ?? "{}";
    }

    private static void RedactNode(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            var keys = obj.Select(kv => kv.Key).ToArray();
            foreach (var key in keys)
            {
                if (IsSensitiveKey(key))
                {
                    obj[key] = RedactedValue;
                }
                else if (obj[key] is { } child)
                {
                    RedactNode(child);
                }
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                if (item is not null)
                {
                    RedactNode(item);
                }
            }
        }
    }

    private static bool IsSensitiveKey(string key) =>
        SensitiveKeywords.Any(k => key.Contains(k, StringComparison.OrdinalIgnoreCase));
}
