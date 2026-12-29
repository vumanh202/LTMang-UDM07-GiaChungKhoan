using System;
using System.Buffers.Binary;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace StockTicker.Shared
{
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

    public class StockItem
    {
        public string symbol { get; set; } = "";
        public decimal price { get; set; }
        public decimal change { get; set; }
        public decimal changePercent { get; set; }
        public long updatedAt { get; set; }
    }

    public class MessageEnvelope
    {
        public string type { get; set; } = "";
        public string? clientName { get; set; }
        public string? version { get; set; }
        public long seq { get; set; }
        public long serverTime { get; set; }
        public StockItem[]? items { get; set; }
        public string? code { get; set; }
        public string? message { get; set; }
    }

    public static class MessageFramer
    {
        public const int MaxMessageSize = 64 * 1024; // 64 KB

        public static byte[] EncodeFrame(MessageEnvelope envelope)
        {
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(envelope);
            if (payload.Length > MaxMessageSize)
                throw new InvalidOperationException($"Kich thuoc message vuot qua {MaxMessageSize} byte.");

            byte[] frame = new byte[4 + payload.Length];
            BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, 4), payload.Length);
            Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);
            return frame;
        }

        public static async Task<MessageEnvelope?> ReadMessageAsync(
            NetworkStream stream,
            CancellationToken ct)
        {
            byte[] lengthBuffer = new byte[4];
            bool gotHeader = await ReadExactAsync(stream, lengthBuffer, ct);
            if (!gotHeader) return null;

            int length = BinaryPrimitives.ReadInt32BigEndian(lengthBuffer);
            if (length <= 0 || length > MaxMessageSize)
                throw new InvalidDataException($"Do dai message khong hop le: {length}");

            byte[] payloadBuffer = new byte[length];
            bool gotPayload = await ReadExactAsync(stream, payloadBuffer, ct);
            if (!gotPayload) return null;

            return JsonSerializer.Deserialize<MessageEnvelope>(payloadBuffer);
        }

        private static async Task<bool> ReadExactAsync(
            NetworkStream stream,
            byte[] buffer,
            CancellationToken ct)
        {
            int totalRead = 0;
            while (totalRead < buffer.Length)
            {
                int read = await stream.ReadAsync(
                    buffer.AsMemory(totalRead, buffer.Length - totalRead), ct);
                if (read == 0) return false;
                totalRead += read;
            }
            return true;
        }
    }
}
