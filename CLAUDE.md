# PrivacyScreen
Che đen màn hình thật khi có Chrome Remote Desktop (CRD) kết nối. C# 5 / .NET Framework 4.x: `src/Program.cs` (tín hiệu, khay, 15s), `src/Overlay.cs` (lớp che).

## Commands
- Build (cũng là lệnh kiểm tra): `.\build.ps1` (dừng app trước, nếu không file exe bị khoá)
- Cài / gỡ tự chạy: `.\install.ps1` / `.\install.ps1 -Uninstall`
- Log: `bin\app.log`. Xoá `bin\confirmed` để bật lại bước xác nhận 15 giây.

## Gotchas
- csc có sẵn chỉ hỗ trợ C# 5 (không dùng `$"..."`, `?.`).
- Che bằng cửa sổ đen `WDA_EXCLUDEFROMCAPTURE`. KHÔNG dùng Magnification color effect: khi CRD chạy, nó làm đen cả phía remote. Start menu / thông báo / màn khoá / UAC vẫn hiện đè lên lớp che.
- Tín hiệu: Application log, provider `chromoting`, ID 1 = vào, 2 = ra.
- Máy này: màn hình không hỗ trợ DDC/CI nên không tắt nguồn màn hình được; đèn nền vẫn sáng.

## Routing
- Thêm/sửa tính năng → `lam`; lỗi → `sua-loi`; cài lên máy khác → `van-hanh`. Không đọc `bin/`.
