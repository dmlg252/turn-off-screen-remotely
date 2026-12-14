# PrivacyScreen
Tắt màn hình thật khi có Chrome Remote Desktop (CRD) kết nối. C# 5 / .NET Framework 4.x: `src/Program.cs` (tín hiệu, khay, 15s), `src/VirtualDisplay.cs` (chuyển sang màn ảo Parsec), `src/Overlay.cs` (lớp đen dự phòng).

## Commands
- Build (cũng là lệnh kiểm tra): `.\build.ps1` (dừng app trước, nếu không file exe bị khoá)
- Cài / gỡ tự chạy: `.\install.ps1` / `.\install.ps1 -Uninstall`
- Log: `bin\app.log`. Xoá `bin\confirmed` để bật lại bước xác nhận 15 giây.

## Gotchas
- csc có sẵn chỉ hỗ trợ C# 5 (không dùng `$"..."`, `?.`).
- Cách chính: chuyển desktop sang màn ảo Parsec VDD (cài 1 lần, cần admin: https://builds.parsec.app/vdd/parsec-vdd-0.45.0.0.exe `/S`). App ping 60 ms; app chết là màn ảo tự mất. KHÔNG dùng usbmmidd: không có con trỏ phần cứng nên remote thấy 2 con trỏ.
- Kẹt màn đen: `bin\PrivacyScreen.exe --restore` hoặc khởi động lại máy.
- Dự phòng: overlay `WDA_EXCLUDEFROMCAPTURE`. KHÔNG dùng Magnification color effect: khi CRD chạy nó làm đen cả remote.
- Tín hiệu: Application log, provider `chromoting`, ID 1 = vào, 2 = ra.
- Máy này: màn hình không hỗ trợ DDC/CI; tắt màn thật thì loa theo màn hình (nếu có) cũng mất.

## Routing
- Thêm/sửa tính năng → `lam`; lỗi → `sua-loi`; cài lên máy khác → `van-hanh`. Không đọc `bin/`.
