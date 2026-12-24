# SOTF Mods: launcher cho các mod Sons Of The Forest

Một file `SotfMods.exe` (~56 KB, Windows 10/11, không cần cài gì thêm). Mở lên là thấy các mod, bấm **Cài**, **Cập nhật** hoặc **Gỡ**.

## Người chơi dùng

- **Cài / Cài tất cả / Cập nhật / Cập nhật tất cả:** tự tìm thư mục game, tự cài RedLoader nếu thiếu (tải từ trang gốc) và tự cài kèm `SotfCore` khi mod phụ thuộc khai báo `requires`.
- **Sửa / cài lại:** dùng khi mod hỏng hoặc YouTube lỗi (cập nhật cả yt-dlp).
- **Gỡ:** giữ lại cài đặt, trừ khi đánh dấu ô xóa; tự chặn gỡ `SotfCore` nếu vẫn còn mod phụ thuộc. **Gỡ tất cả:** tự gỡ mod con trước rồi mới gỡ `SotfCore` và RedLoader nếu không còn mod khác.
- **Tạm tắt mọi mod:** game chạy như nguyên bản, bấm lại là bật.
- Khi mở, launcher tự cập nhật chính nó, rồi tự cập nhật các mod **đã cài** (không tự cài mod mới). Bỏ dấu ở ô *Tự cập nhật mod khi mở launcher* để tắt. Game đang mở thì chỉ báo có bản mới.
- **Hủy tải** được giữa chừng; lần sau tải tiếp phần còn lại.
- Không có mạng hoặc chưa đăng bản nào: launcher dùng thư mục `goi` nằm cạnh nó, nếu có.
- Lỗi được ghi ở `%LOCALAPPDATA%\SotfMods\launcher.log`.
- Mỗi lần thay đổi thì xong hết hoặc trở về như cũ. Không đụng vào file save. Không làm gì khi game đang mở.

Phím trong game: **F6** bảng chung (`SotfCore`: TV, Giáng Sinh, Nhà gỗ, Trang trí Noel, Phím & Bản mod) · TV `F7` `F10` · Nhà `F11` (tất cả đều đổi phím được trong bảng F6).

**Mã phòng xem chung của TV không nằm trong launcher** vì gói tải là công khai. Người mới: vào game, F6, *Dán mã phòng* do bạn gửi riêng. Máy đã dùng thì giữ nguyên mã cũ.

## Ra bản mới (người làm mod)

1. Sửa code, tăng số bản trong `manifest.json` (và `Version` trong code nếu có).
2. Sửa `notes` của mod đó trong `mods.json`.
3. Chạy:

```powershell
pwsh publish.ps1 -Publish
```

Không có `-Publish` thì chỉ build ra `out\` để xem. `-All -Pack` tạo `out\SotfMods_goi.zip` (launcher kèm mọi mod) để gửi riêng cho bạn bè. Script chỉ đọc các dự án mod (chép ra thư mục tạm rồi build), và dừng lại nếu: code đổi mà chưa tăng số bản, số bản lùi, hoặc mã phòng bị lọt vào file.

Thêm mod: thêm một mục trong `mods.json`. `"ready": false` là chưa đăng. Đổi launcher: tăng `<Version>` trong `Launcher/Launcher.csproj`.

## Cách hoạt động

Mỗi lần đăng là một GitHub Release trong repo `nhantochi95/sotf-mods`, có `catalog.json` (số bản, SHA-256) và các file. Launcher luôn đọc `releases/latest/download/catalog.json`, chỉ tải qua https và kiểm tra SHA-256 trước khi chép.

| File | Vai trò |
|---|---|
| `Launcher/Installer.cs` | Cài, gỡ, tự quay lui (nhật ký ở `<game>\_SotfMods_tmp`) |
| `Launcher/Net.cs` | Tải, tải tiếp khi đứt mạng, kiểm tra mã |
| `Launcher/Game.cs` | Tìm game, số bản đã cài, tạm tắt |
| `Launcher/MainForm.cs`, `Program.cs` | Giao diện, tự cập nhật |
| `Tests/` | `dotnet run --project Tests -c Release` (game giả, không cần mạng) |

Thử với danh sách khác: đặt biến `SOTF_MODS_FEED` (địa chỉ catalog) và `SOTF_MODS_DATA` (thư mục dữ liệu).
