using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace StockTicker.Shared.Protocol;

public static class FrameWriter
{
    public const int HeaderSize = 4;
    public const int MaxFrameSize = 64 * 1024; // 64 KB

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Ghi một chuỗi JSON UTF-8 thành frame (4 byte độ dài big-endian + nội dung).
    /// </summary>
    public static async Task WriteFrameAsync(
        Stream stream,
        string jsonPayload,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(jsonPayload))
            throw new ArgumentException("Nội dung frame không được rỗng.", nameof(jsonPayload));

        byte[] payloadBytes = Encoding.UTF8.GetBytes(jsonPayload);

        if (payloadBytes.Length > MaxFrameSize)
            throw new InvalidOperationException($"Frame vượt quá kích thước tối đa: {payloadBytes.Length}/{MaxFrameSize} bytes.");

        byte[] frame = new byte[HeaderSize + payloadBytes.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, HeaderSize), payloadBytes.Length);
        Buffer.BlockCopy(payloadBytes, 0, frame, HeaderSize, payloadBytes.Length);

        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    /// <summary>
    /// Serialize đối tượng message (HELLO, SNAPSHOT, UPDATE...) sang JSON rồi gửi.
    /// </summary>
    public static Task WriteMessageAsync<T>(
        Stream stream,
        T message,
        CancellationToken cancellationToken = default) where T : BaseMessage
    {
        if (message is null)
            throw new ArgumentNullException(nameof(message));

        string json = JsonSerializer.Serialize(message, JsonOptions);
        return WriteFrameAsync(stream, json, cancellationToken);
    }
}
