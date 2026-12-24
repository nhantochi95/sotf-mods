# SotfWoodTv: ghi chú dự án

- **Dự án:** `sotf-wood-tv`
- **Game:** `D:\SteamLibrary\steamapps\common\Sons Of The Forest`
- **Bản hiện tại:** `v1.4.0` (RedLoader 0.8.6, Unity 2022.2.16f1 IL2CPP, .NET 6)
- Mod không đụng tới file save hay mạng của game gốc.

## 1. Kiến trúc (`SotfWoodTv/`)

| File | Vai trò |
|---|---|
| `SotfWoodTv.cs` | Điểm vào: phím tắt, lệnh F1, điều khiển phát, xử lý đồng bộ. Mọi trạng thái chỉ đổi trên main thread |
| `SotfWoodTvUi.cs` | Bảng F6 (SUI). Không giữ trạng thái; mod đẩy `TvUiState` vào, chỉ vẽ lại phần thay đổi |
| `TvScreenObject.cs` | Khung TV, texture RGBA32, âm thanh 3D FMOD. Âm thanh là đồng hồ chính cho hình |
| `MediaSource.cs` | Kiểm tra link / file. Link nhận từ máy khác chỉ được là https công khai |
| `MediaEngine.cs` | Tải bằng yt-dlp, tách WAV, cache trong `%TEMP%\SotfWoodTv` |
| `FrameDecoder.cs` | Một lần chạy ffmpeg đọc khung hình ở thread riêng, dùng lại bộ đệm |
| `ToolProcess.cs` | Tìm và chạy yt-dlp / ffmpeg |
| `RoomCipher.cs` | Mã phòng → khóa AES-256-GCM và tên kênh |
| `TvSyncClient.cs` | Gửi / nhận qua relay ntfy |
| `Config.cs` | `UserData\SotfWoodTv.cfg` |

## 2. Bảo mật

- Tham số cho yt-dlp / ffmpeg truyền theo danh sách (`ArgumentList`), link được chuẩn hóa và có `--` chặn phía trước, nên link lạ không chèn được lệnh.
- Tin nhắn đồng bộ mã hóa đầu cuối. Relay chỉ thấy chuỗi mã hóa; ai không có mã phòng thì không đọc, không giả được. Tin phát lại bị bỏ theo số thứ tự.
- Máy khác không thể bắt máy này mở file cục bộ, ổ mạng hay địa chỉ nội bộ.
- Mã phòng nằm ở `packaging/room.txt` và trong hai file zip. Ai có zip là có mã.
- Bộ cài kiểm tra SHA-256 của yt-dlp, ffmpeg, deno.
- Mã hóa và mạng chạy ở thread nền, chỉ khi có thao tác, không chạy theo khung hình.

## 3. Đồng bộ

- Relay mặc định: `https://ntfy.sh,https://ntfy.envs.net` (tối đa 3). Gửi lên tất cả, nhận từ tất cả, tự bỏ tin trùng. Một relay chết vẫn xem chung được.
- Tin: `play`, `started`, `pause`, `resume`, `seek`, `loop`, `stop`, `transform`, `remove`, `sync_req`. Các tin điều khiển kèm link, không khớp video đang phát thì bỏ qua.
- Mỗi lần kết nối lại sẽ tự gửi `sync_req` để lấy trạng thái hiện tại.
- Lặp chạy riêng trên từng máy; người bật video gửi lại mốc thời gian tối đa 5 phút một lần để không vượt giới hạn relay.

## 4. Cache

Giới hạn `max_cache_gb` (mặc định 3 GB), xóa file cũ nhất trước. File tải dở nằm trong thư mục `work_*` và chỉ được chuyển vào cache khi hoàn tất.

## 5. Build, kiểm thử, đóng gói

```powershell
dotnet build SotfWoodTv -c Release -p:DisableCopyToGame=True
```
```powershell
dotnet run --project tools\SyncSmokeTest -c Release
```
```powershell
dotnet run --project tools\MediaSmokeTest -c Release
```
```powershell
powershell -File packaging\build-packs.ps1
```

- `SyncSmokeTest` không cần mạng (relay giả). `MediaSmokeTest` cần mạng, dùng thư mục cache riêng.
- Đổi số bản: sửa cả `manifest.json` và `SotfWoodTvMod.Version` (script đóng gói sẽ báo nếu lệch).
- `build-packs.ps1` luôn build lại trước khi nén nên zip không bị cũ hơn code.

## 6. Gỡ

`UNINSTALL.bat` trong gói cài: xóa mod, và chỉ xóa RedLoader khi không còn mod nào khác. Tắt tạm: đổi tên `version.dll` trong thư mục game thành `version.dll.off`.

## 7. Thư mục khác

- `_backup/v1.3.2/`: mã nguồn và tài liệu trước khi lên 1.4.0.
- `deps/redloader/`: RedLoader 0.8.6 dùng để đóng gói.
- `dist/` còn các gói cũ (≤ 1.3.2), không dùng nữa. `SotfWoodTv.dll` ở thư mục gốc cũng là bản cũ.
