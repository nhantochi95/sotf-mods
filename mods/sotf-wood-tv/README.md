# SotfWoodTv (Sons Of The Forest, RedLoader mod)

Mod C# cho **Sons Of The Forest** (RedLoader 0.8.6), bản **v2.1.0** (phụ thuộc `SotfCore`; đã thử chơi đơn, chưa thử trên 2 máy; bản 2.0.0 làm game văng khi khởi động, đừng dùng, luật chơi chung ở [docs/multiplayer.md](../../docs/multiplayer.md)): 4 món TV & loa ngoài dựng bằng Blender ngay trong sách blueprint (**B → TV & RẠP**), phát YouTube / file video âm thanh 3D, nhiều TV trong thế giới (1 decoder chạy cùng lúc), danh sách phát chung, bỏ phiếu qua bài và đồng bộ co-op bằng gói tin game (có giữ kênh `ntfy` dự phòng).

- Kiến trúc và vận hành: [PROJECT_NOTES.md](PROJECT_NOTES.md)
- Nhật ký phát triển: [DEVLOG.md](DEVLOG.md)

## 4 món trong sách Blueprint (`B` → `TV & RẠP`)

| Mã | Tên | Vị trí đặt | Nguyên liệu (hoàn khi phá) |
|---|---|---|---|
| `772010` | **TV ĐỂ BÀN** | Mặt bàn, kệ, sàn | `1` Bảng mạch (`416`), `2` Dây điện (`418`), `4` Cành cây (`392`) — hoàn `1/1/2` |
| `772020` | **TV TREO TƯỜNG** | Tường nhà, cột (chặn mặt đất phẳng) | `1` Bảng mạch (`416`), `3` Dây điện (`418`), `2` Ván gỗ (`395`) — hoàn `1/2/1` |
| `772030` | **MÀN CHIẾU LỚN** | Sân, sàn rộng | `2` Bảng mạch (`416`), `4` Dây điện (`418`), `6` Ván gỗ (`395`) — hoàn `1/2/3` |
| `772040` | **LOA NGOÀI TV** | Mặt bàn, sàn (`+18 m` tầm nghe/loa trong `18 m`) | `1` Bảng mạch (`416`), `2` Dây điện (`418`), `2` Cành cây (`392`) — hoàn `1/1/1` |

## Dùng trong game

- **B → TV & RẠP**: đặt và xây các mẫu TV/Loa ngoài bằng nguyên liệu trong game; nhìn vào TV đã xây bấm **E** để mở bảng điều khiển của đúng TV đó.
- **F6**: bảng chung `SotfCore` → mục **TV xem chung**: đổi TV đang chọn, phát/tạm dừng, tua, danh sách phát chung (`+ Hàng chờ`, `Bài kế`), `Bỏ phiếu` qua bài, bật/tắt kênh đồng bộ (`Gói tin game` / `ntfy`), bật/tắt tùy chọn `Điện mặt trời` (16 m).
- **F7**: copy link YouTube rồi bấm F7 để phát ngay trên TV đang chọn (hoặc tự đặt TV nổi nhanh nếu chưa xây TV blueprint).
- **F10**: xóa TV đặt nhanh (TV blueprint tháo bằng cách phá trực tiếp để nhận lại nguyên liệu).
- **F1** (console): `tv <link/file> [rộng_m]`, `tv_seek`, `tv_next`, `tv_pause`, `tv_stop`, `tv_vol`, `tv_dist`, `tv_sync`.

## Đồng bộ co-op & tình trạng kiểm thử

- **Đã thử trong game (chơi đơn, `phase35_run3`, 1920×1080, 0 lỗi):** nạp 4 model 3D + 5 texture PBR, 2 trang sách `TV & RẠP` có đủ tên tiếng Việt & icon thật từ game, chặn TV treo tường trên đất phẳng, đặt TV trên bàn & sàn, `LOA NGOÀI TV` tăng tầm nghe từ `35 m -> 53 m`, phá loa hoàn nguyên liệu phía host (`+4` pickup), giao diện `F6 → TV xem chung`, FPS 1080p khi chạy cùng cả 6 mod `avg=11,60 ms / p99=19,71 ms`.
- **Chưa thử:** đồng bộ gói tin game (`SotfWoodTv_Net_v1`) trên **2 máy thật** (vẫn giữ kênh `ntfy` dự phòng và để `ready: false` trong `launcher/mods.json`), tùy chọn yêu cầu điện mặt trời (`RequireSolarPower`), phát luồng YouTube trực tiếp trên TV blueprint mới.
- **Cảnh báo gỡ mod:** nếu gỡ `SotfWoodTv` rồi mở và lưu save, các TV/Loa đã xây từ sách blueprint sẽ mất hẳn (công trình gốc của game không bị ảnh hưởng).

## Build

```powershell
dotnet build SotfWoodTv -c Release -p:DisableCopyToGame=True
```
