# PrivacyScreen
Tắt màn hình thật khi có Chrome Remote Desktop (CRD) kết nối. Một exe tự cài. C# 5 / .NET Framework 4.x (có sẵn trong Windows).

## Commands
- Build = kiểm tra: `.\build.ps1` → `dist\PrivacyScreen.exe`
- Cài/cập nhật: chạy exe trong `dist` (hỏi Yes + UAC). Gỡ: Settings > Apps, hoặc menu khay.
- Tham số: `--check` (kiểm tra máy), `--restore` (kẹt màn đen), `--install`, `--uninstall`
- Log và cờ: `%LOCALAPPDATA%\PrivacyScreen\` (xoá `confirmed` để bật lại bước 15 giây)

## Code (`src/`)
Program (tham số) · TrayApp (trạng thái, menu) · RemoteSessions (tín hiệu CRD) · VirtualDisplay (đổi màn hình) ·
ParsecMonitor (driver) · Overlay (lớp đen dự phòng) · SafetyPrompt (15s) · Installer · Settings

## Gotchas
- csc có sẵn chỉ hỗ trợ C# 5 (không dùng `$"..."`, `?.`).
- Màn ảo: Parsec VDD, ping 60 ms, app chết là màn ảo tự mất. KHÔNG dùng usbmmidd (2 con trỏ) hay Magnification color effect (remote cũng đen).
- CRD: Application log, provider `chromoting`, ID 1 = vào, 2 = ra.
- File `parsec-vdd-*.exe` đặt cạnh exe thì cài không cần mạng.

## Routing
- Thêm/sửa → `lam`; lỗi → `sua-loi`; cài máy khác → `van-hanh` (1 máy thử trước). Không đọc `dist/`.
