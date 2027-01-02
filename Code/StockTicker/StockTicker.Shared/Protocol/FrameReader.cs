using System.Buffers.Binary;
using System.Text;

namespace StockTicker.Shared.Protocol;

public static class FrameReader
{
    public const int HeaderSize = 4;
    public const int MaxFrameSize = 64 * 1024; // 64 KB

    /// <summary>
    /// Đọc 1 frame hoàn chỉnh từ NetworkStream/Stream (4 byte độ dài big-endian + JSON UTF-8).
    /// Trả về null nếu kết nối đã đóng sạch ở đầu frame.
    /// </summary>
    public static async Task<string?> ReadFrameAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        byte[] headerBuffer = new byte[HeaderSize];
        int bytesRead = await ReadExactAsync(stream, headerBuffer, 0, HeaderSize, cancellationToken);

        // Kết nối đóng ngay đầu frame (chưa đọc byte nào)
        if (bytesRead == 0)
            return null;

        int payloadLength = BinaryPrimitives.ReadInt32BigEndian(headerBuffer);

        if (payloadLength <= 0 || payloadLength > MaxFrameSize)
            throw new InvalidDataException($"Độ dài frame không hợp lệ: {payloadLength} bytes (tối đa {MaxFrameSize} bytes).");

        byte[] payloadBuffer = new byte[payloadLength];
        await ReadExactAsync(stream, payloadBuffer, 0, payloadLength, cancellationToken);

        return Encoding.UTF8.GetString(payloadBuffer);
    }

    private static async Task<int> ReadExactAsync(
        Stream stream,
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken)
    {
        int totalRead = 0;

        while (totalRead < count)
        {
            int read = await stream.ReadAsync(
                buffer.AsMemory(offset + totalRead, count - totalRead),
                cancellationToken);

            if (read == 0)
            {
                // Nếu đang đọc dở giữa chừng mà bị ngắt → frame thiếu byte
                if (totalRead > 0)
                    throw new EndOfStreamException($"Kết nối bị ngắt khi mới đọc được {totalRead}/{count} bytes.");

                return 0;
            }

            totalRead += read;
        }

        return totalRead;
    }
}
