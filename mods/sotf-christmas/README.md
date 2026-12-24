# SotfChristmas (v0.3.1)

Mod RedLoader cho *Sons Of The Forest*: không khí Giáng Sinh gồm **tuyết phủ, tuyết rơi và nhạc Giáng Sinh**, điều khiển trong bảng chung **F6 → Giáng Sinh** (phụ thuộc `SotfCore`).

> Từ bản `0.2.0`, các nút đặt cây thông & dây đèn cũ (chỉ hiện trên máy mình) đã được gỡ bỏ gọn gàng để chuyển sang mod xây blueprint chính thức **[SotfDecor](../sotf-decor/README.md)** (14 món trong sách blueprint `B`, lưu cùng save và chơi co-op chung). Đồ đã đặt theo kiểu cũ trước `0.2.0` không tự chuyển.

**Chỉ là hình ảnh & âm thanh trên máy của bạn.** Mod không đổi mùa, nhiệt độ, đồ ăn, nước hay save.

## Dùng

Bấm **F6** mở bảng chung rồi chọn mục **Giáng Sinh**.

| Nút | Tác dụng |
|---|---|
| Không khí Giáng Sinh | Bật/tắt tất cả |
| Tuyết phủ / Tuyết rơi | Tuyết trên đất và cây / tuyết rơi quanh người chơi (dừng trong hang và dưới mái) |
| Nhạc Giáng Sinh | Mặc định tắt; kéo thanh âm lượng ngay bên dưới |

**Nhạc:** chép file mp3/ogg/wav/flac của bạn vào `UserData\SotfChristmas\music`. Nếu thư mục trống, mod tự tạo bản hộp nhạc của *Silent Night*, *Jingle Bells*, *Deck the Halls*.

**Cấu hình:** `UserData\SotfChristmas.cfg`.

## Cài và gỡ

- Cài: tắt game, giải nén `dist\SotfChristmas_v0.2.0.zip`, chạy `INSTALL.bat`. Máy phải có RedLoader 0.8.6 sẵn.
- Gỡ: xóa `Mods\SotfChristmas.dll` và thư mục `Mods\SotfChristmas`. Xóa thêm `UserData\SotfChristmas*` nếu không cần giữ cấu hình.

## Build và đóng gói

```powershell
dotnet build SotfChristmas -c Release -p:DisableCopyToGame=True
pwsh packaging\build-pack.ps1
```

## Kết quả kiểm chứng (24/12/2026)

- **Đã thử trong game (`0.2.0`):** nạp cùng `SotfDecor` v0.2.0 và `SotfWoodTv` v1.4.0 trên bản sao save `0999000003` (1920×1080, RedLoader 0.8.6), vào thế giới và quay về tiêu đề/vào lại sạch sẽ, 0 lỗi log.
- **Thử bằng script / build:** `dotnet build` và `packaging\build-pack.ps1` đạt 0 cảnh báo, 0 lỗi (`dist\SotfChristmas_v0.2.0.zip`).
- **Chưa kiểm chứng ở `0.2.0`:** mở bảng `F4` bấm tay kiểm tra lại tuyết rơi & nhạc (lõi `SnowLook.cs`, `Snowfall.cs`, `MusicPlayer.cs` không đổi so với `0.1.0` đã thử trong game).
