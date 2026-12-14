# PrivacyScreen

Tự tắt màn hình thật khi có người remote vào máy bằng **Chrome Remote Desktop**, để người ngồi tại máy không thấy bạn đang làm gì. Ngắt remote thì màn hình sáng lại.

*Turns off the physical monitor while a Chrome Remote Desktop client is connected.*

## Yêu cầu
- Windows 10 2004 trở lên, 64-bit
- [Chrome Remote Desktop](https://remotedesktop.google.com/access) đã cài và bật truy cập từ xa

## Cài đặt
1. Tải `PrivacyScreen.exe` ở trang [Releases](../../releases/latest).
2. Bấm đúp, bấm **Yes** ở hộp hỏi và hộp quyền quản trị (UAC). File chưa ký số nên Windows có thể cảnh báo: chọn **More info > Run anyway**.
3. Lần đầu remote vào, bấm **GIỮ** trong 15 giây. Không bấm thì màn hình tự khôi phục.

Khi cài, phần mềm tự tải driver màn hình ảo [Parsec VDD](https://builds.parsec.app/vdd/parsec-vdd-0.45.0.0.exe) (của Parsec, có kiểm tra mã SHA-256). Cài máy không có mạng: tải file đó về, đặt cạnh `PrivacyScreen.exe`.

## Sử dụng
Chuột phải biểu tượng khiên ở khay hệ thống: tắt/bật màn hình thật, chạy cùng Windows, khoá máy khi ngắt remote, xem nhật ký, gỡ cài đặt. Phím tắt: `Ctrl+Alt+F12`.

Kẹt màn đen: khởi động lại máy, hoặc chạy `PrivacyScreen.exe --restore`.

## Giới hạn
- Người tại máy vẫn gõ được phím, chuột, và có thể bấm `Win+P` để bật lại màn hình.
- Loa gắn theo màn hình có thể mất tiếng khi màn hình tắt.
- Mới thử trên một máy. Hãy cài thử một máy trước khi cài nhiều máy.

## Build
Không cần cài gì thêm (dùng trình biên dịch C# có sẵn trong Windows):

```powershell
.\build.ps1
```
