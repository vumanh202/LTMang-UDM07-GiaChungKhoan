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

public class BaseMessage
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
}

public class HelloMessage : BaseMessage
{
    public HelloMessage() => Type = MessageTypes.Hello;
    public string ClientName { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0";
}

public class SnapshotMessage : BaseMessage
{
    public SnapshotMessage() => Type = MessageTypes.Snapshot;
    public long Seq { get; set; }
    public long ServerTime { get; set; }
    public List<StockItem> Items { get; set; } = new();
}

public class UpdateMessage : BaseMessage
{
    public UpdateMessage() => Type = MessageTypes.Update;
    public long Seq { get; set; }
    public long ServerTime { get; set; }
    public List<StockItem> Items { get; set; } = new();
}

public class PingMessage : BaseMessage
{
    public PingMessage() => Type = MessageTypes.Ping;
}

public class PongMessage : BaseMessage
{
    public PongMessage() => Type = MessageTypes.Pong;
}

public class ErrorMessage : BaseMessage
{
    public ErrorMessage() => Type = MessageTypes.Error;
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public class ByeMessage : BaseMessage
{
    public ByeMessage() => Type = MessageTypes.Bye;
    public string Reason { get; set; } = string.Empty;
}
