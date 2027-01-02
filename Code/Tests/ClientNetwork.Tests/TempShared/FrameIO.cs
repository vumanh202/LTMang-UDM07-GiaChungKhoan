// Bản tạm của Shared để test (xem ghi chú trong Message.cs).
// Mỗi message = 4 byte độ dài (Int32 big-endian) + nội dung JSON UTF-8, tối đa 64 KB.
using System.Buffers.Binary;

namespace StockTicker.Shared.Protocol;

public static class FrameIO
{
    public const int MaxFrameSize = 64 * 1024;

    public static async Task WriteAsync(Stream stream, Message msg, CancellationToken ct = default)
    {
        byte[] body = msg.ToBytes();
        byte[] frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame, 4);
        await stream.WriteAsync(frame, ct);
        await stream.FlushAsync(ct);
    }

    /// <summary>
    /// Đọc 1 frame. Trả về null nếu bên kia đóng kết nối đúng lúc giữa 2 frame.
    /// Ném InvalidDataException nếu độ dài sai hoặc kết nối đóng khi frame chưa nhận đủ
    /// (dữ liệu chưa truyền xong không được coi là hoàn chỉnh).
    /// </summary>
    public static async Task<byte[]?> ReadFrameAsync(Stream stream, CancellationToken ct = default)
    {
        byte[] header = new byte[4];
        int got = await ReadFullAsync(stream, header, ct);
        if (got == 0) return null;
        if (got < 4) throw new InvalidDataException("Kết nối đóng khi chưa nhận đủ header");

        int length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length <= 0 || length > MaxFrameSize)
            throw new InvalidDataException($"Độ dài frame không hợp lệ: {length}");

        byte[] body = new byte[length];
        got = await ReadFullAsync(stream, body, ct);
        if (got < length)
            throw new InvalidDataException($"Kết nối đóng khi frame mới nhận {got}/{length} byte");
        return body;
    }

    // đọc cho đến khi đủ buffer hoặc bên kia đóng kết nối
    static async Task<int> ReadFullAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(total), ct);
            if (n == 0) break;
            total += n;
        }
        return total;
    }
}
