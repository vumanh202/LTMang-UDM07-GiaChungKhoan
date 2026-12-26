namespace StockTicker.Client.Network;

/// <summary>Trạng thái kết nối để GUI hiển thị trên thanh trạng thái.</summary>
public enum ConnectionState
{
    Disconnected,   // Chưa kết nối / đã ngắt
    Connecting,     // Đang kết nối
    Connected,      // Đã kết nối, đang nhận dữ liệu
    Reconnecting,   // Mất kết nối, đang thử kết nối lại
    Error           // Kết nối thất bại
}
