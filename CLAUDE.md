# PrivacyScreen
Che đen màn hình thật khi có Chrome Remote Desktop (CRD) kết nối. C# 5 / .NET Framework 4.x, một file `src/Program.cs`.

## Commands
- Build (cũng là lệnh kiểm tra): `.\build.ps1` (dừng app trước, nếu không file exe bị khoá)
- Cài / gỡ tự chạy: `.\install.ps1` / `.\install.ps1 -Uninstall`
- Log: `bin\app.log`. Xoá `bin\confirmed` để bật lại bước xác nhận 15 giây.

## Gotchas
- csc có sẵn chỉ hỗ trợ C# 5 (không dùng `$"..."`, `?.`).
- Che bằng Magnification color effect: chụp màn hình (GDI, DXGI) không thấy, app thoát là tự hết. Phải build x64.
- Tín hiệu: Application log, provider `chromoting`, ID 1 = vào, 2 = ra.
- Máy này: màn hình không hỗ trợ DDC/CI nên không tắt nguồn màn hình được; đèn nền vẫn sáng.

## Routing
- Thêm/sửa tính năng → `lam`; lỗi → `sua-loi`; cài lên máy khác → `van-hanh`. Không đọc `bin/`.
