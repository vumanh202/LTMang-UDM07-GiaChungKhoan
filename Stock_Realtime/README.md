# UDM_07 — Ứng dụng Theo dõi giá chứng khoán thời gian thực

## 1. Thông tin chung
* **Môn học:** Lập trình Ứng dụng Mạng
* **Mã nhóm:** NET_262702304_03
* **Mã đề tài:** UDM_07
* **Tên đề tài:** Theo dõi giá chứng khoán thời gian thực (Real-time Stock Price Tracker)
* **Link Video Demo:** `[Sẽ cập nhật link YouTube Unlisted trước khi nộp bài]`

## 2. Danh sách thành viên nhóm
| STT | Họ và Tên | GitHub Username | Vai trò chính |
| :--- | :--- | :--- | :--- |
| 1 | Vũ Minh Anh | `vumanh202` | Trưởng nhóm – Shared, protocol, tích hợp |
| 2 | Nguyễn Phạm Thành Ân | `thanhannguyen332006-stack` | Server – mạng |
| 3 | Nguyễn Đào Quốc Khánh | `KhanhCODER7925` | Server – dữ liệu & đo hiệu năng |
| 4 | Võ Minh Anh Khôi | `vominhanhkhoi` | Server – giao diện |
| 5 | Phạm Ngọc Trung | `Phạm Trung 9017` | Client – mạng |
| 6 | Nguyễn Thị Ánh Tuyết | `username` | Client – giao diện |

## 3. Kiến trúc hệ thống & Giao thức
* **Mô hình kiến trúc:** Client – Server đa luồng (TCP Socket, async/await).
* **Giao thức & Port:** TCP, port mặc định `5000` (cấu hình được trong `appsettings.json` và trên GUI, không hard-code IP).
* **Đóng khung message (Framing):** `4 byte độ dài (Int32, big-endian)` + nội dung `JSON UTF-8` (tối đa `64 KB/message`).
* **Các loại message:** `HELLO`, `SNAPSHOT`, `UPDATE`, `PING`, `PONG`, `ERROR`, `BYE`.
* **Quy trình:** Client kết nối TCP → gửi `HELLO` → Server trả `SNAPSHOT` → Server đẩy `UPDATE` theo tần suất (mặc định 500 ms, 20 mã giả lập) → Heartbeat `PING/PONG` mỗi 5 giây (15 giây không phản hồi thì đóng) → gửi `BYE` khi thoát.

## 4. Yêu cầu môi trường
* **Hệ điều hành:** Windows 10 / Windows 11
* **Ngôn ngữ & Framework:** C# (.NET 8.0), WinForms (Server & Client), Console (LoadTest)
* **IDE:** Visual Studio 2022

## 5. Cấu hình & Hướng dẫn chạy
### Clone repository
```bash
git clone [https://github.com/vumanh202/LTMang-UDM07-GiaChungKhoan.git](https://github.com/vumanh202/LTMang-UDM07-GiaChungKhoan.git)
