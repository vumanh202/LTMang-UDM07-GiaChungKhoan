// Bản tạm của Shared (theo Quy ước chung của nhóm) để test riêng phần mạng Client.
// Khi project StockTicker.Shared của nhóm đã có trên repo thì xóa thư mục TempShared
// và thêm ProjectReference tới StockTicker.Shared trong file .csproj.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StockTicker.Shared.Protocol;

public static class MessageTypes
{
    public const string Hello = "HELLO";
    public const string Snapshot = "SNAPSHOT";
    public const string Update = "UPDATE";
    public const string Ping = "PING";
    public const string Pong = "PONG";
    public const string Error = "ERROR";
    public const string Bye = "BYE";
}

public sealed class StockQuote
{
    public string Symbol { get; set; } = "";
    public decimal Price { get; set; }
    public decimal Change { get; set; }
    public decimal ChangePercent { get; set; }
    public long UpdatedAt { get; set; }   // Unix ms
}

public sealed class Message
{
    public string Type { get; set; } = "";
    public long? Seq { get; set; }
    public long? ServerTime { get; set; }  // Unix ms lúc server gửi
    public List<StockQuote>? Items { get; set; }
    public string? ClientName { get; set; }
    public string? Version { get; set; }
    public string? Code { get; set; }
    public string? Text { get; set; }

    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public byte[] ToBytes() => JsonSerializer.SerializeToUtf8Bytes(this, Json);

    public static bool TryParse(byte[] payload, out Message? msg, out string error)
    {
        msg = null;
        error = "";
        try
        {
            msg = JsonSerializer.Deserialize<Message>(payload, Json);
        }
        catch (JsonException ex)
        {
            error = "JSON không hợp lệ: " + ex.Message;
            return false;
        }
        if (msg == null || string.IsNullOrWhiteSpace(msg.Type))
        {
            error = "Thiếu trường type";
            return false;
        }
        return true;
    }

    public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public static Message Hello(string clientName) => new() { Type = MessageTypes.Hello, ClientName = clientName, Version = "1.0" };
    public static Message Pong(long? serverTime) => new() { Type = MessageTypes.Pong, ServerTime = serverTime };
    public static Message Bye() => new() { Type = MessageTypes.Bye };
}
