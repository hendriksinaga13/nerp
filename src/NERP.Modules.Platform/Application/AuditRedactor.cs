using System.Text.Json;
using System.Text.Json.Nodes;

namespace NERP.Modules.Platform.Application;

/// <summary>
/// Redacts secrets and sensitive PII keys before writing to append-only audit logs.
/// Always emits valid JSON (or null for blank input) so PostgreSQL JSONB columns never reject redacted payloads.
/// </summary>
public static class AuditRedactor
{
    public const string RedactedValue = "[REDACTED]";
    private static readonly string RedactedJsonLiteral = JsonSerializer.Serialize(RedactedValue);

    private static readonly string[] SubstringSensitiveKeywords =
    [
        "password",
        "passphrase",
        "secret",
        "token",
        "apikey",
        "api_key",
        "authorization",
        "connectionstring",
        "connection_string",
        "privatekey",
        "private_key",
        "credential",
        "cookie",
        "npwp",
        "taxid",
        "tax_id",
        "bankaccount",
        "bank_account",
        "iban",
        "cvv",
        "ktp",
        "bpjs",
        "salary",
        "basesalary",
        "base_salary",
        "grosspay",
        "gross_pay",
        "netpay",
        "net_pay",
        "takehomepay",
        "take_home_pay",
        "severance",
        "medical",
        "diagnosis",
        "wellnessnote",
        "wellness_note"
    ];

    private static readonly HashSet<string> ExactTokenSensitiveKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "nik",
        "jwt",
        "pin"
    };

    public static string? RedactJson(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return null;
        }

        try
        {
            var node = JsonNode.Parse(rawJson);
            if (node is null)
            {
                return null;
            }

            RedactNode(node);
            return node.ToJsonString();
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return RedactedJsonLiteral;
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

    private static bool IsSensitiveKey(string key)
    {
        if (SubstringSensitiveKeywords.Any(k => key.Contains(k, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        foreach (var token in SplitIdentifierTokens(key))
        {
            if (ExactTokenSensitiveKeywords.Contains(token))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> SplitIdentifierTokens(string key)
    {
        var start = 0;
        for (var i = 0; i < key.Length; i++)
        {
            var c = key[i];
            if (c is '_' or '-' or '.' or ' ')
            {
                if (i > start) yield return key[start..i];
                start = i + 1;
            }
            else if (i > start && char.IsUpper(c) && char.IsLower(key[i - 1]))
            {
                yield return key[start..i];
                start = i;
            }
        }

        if (start < key.Length)
        {
            yield return key[start..];
        }
    }
}
