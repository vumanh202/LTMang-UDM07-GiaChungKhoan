using System.Text.Json;

namespace StockTicker.Shared.Protocol;

public readonly record struct ValidationResult(bool IsValid, string? MessageType, string? ErrorMessage)
{
    public static ValidationResult Success(string messageType) => new(true, messageType, null);
    public static ValidationResult Fail(string error, string? messageType = null) => new(false, messageType, error);
}

public static class MessageValidator
{
    private static readonly HashSet<string> ValidTypes = new(StringComparer.Ordinal)
    {
        MessageTypes.Hello,
        MessageTypes.Snapshot,
        MessageTypes.Update,
        MessageTypes.Ping,
        MessageTypes.Pong,
        MessageTypes.Error,
        MessageTypes.Bye
    };

    /// <summary>
    /// Kiểm tra chuỗi JSON thô có hợp lệ theo giao thức hay không.
    /// </summary>
    public static ValidationResult ValidateJson(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return ValidationResult.Fail("JSON rỗng hoặc chỉ chứa khoảng trắng.");

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(rawJson);
        }
        catch (JsonException ex)
        {
            return ValidationResult.Fail($"JSON không hợp lệ: {ex.Message}");
        }

        using (doc)
        {
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return ValidationResult.Fail("Message gốc phải là một JSON object.");

            if (!root.TryGetProperty("type", out JsonElement typeElement) ||
                typeElement.ValueKind != JsonValueKind.String)
            {
                return ValidationResult.Fail("Thiếu hoặc sai kiểu trường bắt buộc 'type'.");
            }

            string? type = typeElement.GetString();
            if (string.IsNullOrWhiteSpace(type) || !ValidTypes.Contains(type))
                return ValidationResult.Fail($"Loại message không hợp lệ: '{type}'.", type);

            return type switch
            {
                MessageTypes.Hello => ValidateHello(root),
                MessageTypes.Snapshot => ValidateMarketData(root, MessageTypes.Snapshot),
                MessageTypes.Update => ValidateMarketData(root, MessageTypes.Update),
                MessageTypes.Error => ValidateError(root),
                MessageTypes.Ping or MessageTypes.Pong or MessageTypes.Bye => ValidationResult.Success(type),
                _ => ValidationResult.Fail($"Loại message không được hỗ trợ: '{type}'.", type)
            };
        }
    }

    private static ValidationResult ValidateHello(JsonElement root)
    {
        if (!TryGetNonEmptyString(root, "clientName", out _))
            return ValidationResult.Fail("HELLO thiếu trường 'clientName'.", MessageTypes.Hello);

        if (!TryGetNonEmptyString(root, "version", out _))
            return ValidationResult.Fail("HELLO thiếu trường 'version'.", MessageTypes.Hello);

        return ValidationResult.Success(MessageTypes.Hello);
    }

    private static ValidationResult ValidateMarketData(JsonElement root, string type)
    {
        if (!root.TryGetProperty("seq", out JsonElement seqEl) || seqEl.ValueKind != JsonValueKind.Number)
            return ValidationResult.Fail($"{type} thiếu hoặc sai kiểu trường 'seq'.", type);

        if (!root.TryGetProperty("serverTime", out JsonElement timeEl) || timeEl.ValueKind != JsonValueKind.Number)
            return ValidationResult.Fail($"{type} thiếu hoặc sai kiểu trường 'serverTime'.", type);

        if (!root.TryGetProperty("items", out JsonElement itemsEl) || itemsEl.ValueKind != JsonValueKind.Array)
            return ValidationResult.Fail($"{type} thiếu hoặc sai kiểu mảng 'items'.", type);

        return ValidationResult.Success(type);
    }

    private static ValidationResult ValidateError(JsonElement root)
    {
        if (!TryGetNonEmptyString(root, "code", out _))
            return ValidationResult.Fail("ERROR thiếu trường 'code'.", MessageTypes.Error);

        if (!TryGetNonEmptyString(root, "message", out _))
            return ValidationResult.Fail("ERROR thiếu trường 'message'.", MessageTypes.Error);

        return ValidationResult.Success(MessageTypes.Error);
    }

    private static bool TryGetNonEmptyString(JsonElement root, string propertyName, out string? value)
    {
        value = null;
        // Hỗ trợ cả camelCase (clientName) lẫn PascalCase (ClientName) để tránh lệch chuẩn serialize
        if (!root.TryGetProperty(propertyName, out JsonElement el))
        {
            string pascal = char.ToUpperInvariant(propertyName[0]) + propertyName[1..];
            if (!root.TryGetProperty(pascal, out el))
                return false;
        }

        if (el.ValueKind != JsonValueKind.String)
            return false;

        value = el.GetString();
        return !string.IsNullOrWhiteSpace(value);
    }
}
 