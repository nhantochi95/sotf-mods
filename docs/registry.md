# Sổ đăng ký mã, phím, file

Ghi vào đây trước khi dùng trong code. Mã đã phát hành không đổi, không dùng lại.

## Mã công thức
Mỗi công thức chiếm `id` và `id - 1`. Đặt cách nhau 10 cho dễ nhìn.

| Dải | Mod | Ghi chú |
|---|---|---|
| 770100, 770110 | Nhà | Hai nhà mẫu, đang ẩn |
| 770200–770711 | Nhà | Sàn và tầng. Công thức tính trong `Part.cs` |
| 770712–770999 | Nhà | Để dành: tường, cửa, mái |
| 771000–771999 | Trang trí | |
| 771010 | Trang trí: cây thông nhỏ | `SotfDecor` (`bolt 771009`) |
| 771020 | Trang trí: hộp quà | `SotfDecor` (`bolt 771019`) |
| 771030 | Trang trí: cây thông lớn | `SotfDecor` (`bolt 771029`) |
| 771040 | Trang trí: dây đèn Noel | `SotfDecor` (`bolt 771039`) |
| 771050 | Trang trí: vòng nguyệt quế | `SotfDecor` (`bolt 771049`) |
| 771060 | Trang trí: tất treo Noel | `SotfDecor` (`bolt 771059`) |
| 771070 | Trang trí: người tuyết | `SotfDecor` (`bolt 771069`) |
| 771080 | Trang trí: đèn lồng Noel | `SotfDecor` (`bolt 771079`) |
| 771090 | Trang trí: ông già Noel gỗ | `SotfDecor` (`bolt 771089`) |
| 771100 | Trang trí: biển chữ Noel | `SotfDecor` (`bolt 771099`) |
| 771110 | Trang trí: thảm Noel | `SotfDecor` (`bolt 771109`) |
| 771120 | Trang trí: tuần lộc gỗ | `SotfDecor` (`bolt 771119`) |
| 771130 | Trang trí: xe trượt tuyết | `SotfDecor` (`bolt 771129`) |
| 771140 | Trang trí: cụm nến Noel | `SotfDecor` (`bolt 771139`) |
| 772000–772099 | TV (`SotfWoodTv`) | 4 món trên 2 trang sách `TV & RẠP` |
| 772010 | TV: TV để bàn (nhỏ, 1,25 m) | `SotfWoodTv` (`bolt 772009`), đặt đất/bàn/thảm |
| 772020 | TV: TV treo tường (2,20 m) | `SotfWoodTv` (`bolt 772019`), treo tường/thân cây |
| 772030 | TV: Màn chiếu lớn (4,20 m) | `SotfWoodTv` (`bolt 772029`), đặt đất |
| 772040 | TV: Loa ngoài TV | `SotfWoodTv` (`bolt 772039`), tăng tầm nghe 3D quanh TV |
| 773000–773999 | Công cụ xây | |
| 774000–779999 | Chưa dùng | |

## Mã item cầm tay
Dải 771000–773999 chia theo mod như trên. Trước khi dùng phải gọi `ItemTools.IsItemRegistered(id)` để tránh trùng mod người khác.

## Phím

| Phím | Trước giai đoạn 1 | Hiện tại (lưu tại `UserData\SotfCore.cfg`, đổi được trong bảng F6) |
|---|---|---|
| F4 | Bảng Giáng Sinh | Đã bỏ — điều khiển ở bảng chung `F6 → Giáng Sinh` |
| F6 | Bảng TV | **Bảng chung (`SotfCore`)** — chứa mọi mod + tab `Phím & Bản mod` |
| F7 | TV: dán link và phát | Giữ (đăng ký qua `Core.Hotkey`, đổi được) |
| F10 | Xóa TV | Giữ (đăng ký qua `Core.Hotkey`, bỏ khi TV thành blueprint ở GĐ 3) |
| F11 | Nhà: thiết kế | Giữ (đăng ký qua `Core.Hotkey`, đổi được; hoặc bật từ `F6 → Nhà gỗ`) |
| Chuột giữa | — | Nhà: đổi Kéo sàn / Lên tầng, chỉ khi công cụ `F11` đang bật (game không nhận nút này lúc đó) |

Tránh F1 (danh sách mod của RedLoader). F8, F9, F10 đang được nhiều mod khác dùng.

## Kênh gói tin (`Packets.NetEvent`)
| NetEvent Id | Mod | Vai trò |
|---|---|---|
| `SotfCore_Ver_v2` | `SotfCore` | Khách hỏi, chủ phòng trả danh sách mod và bản. Khách tự khóa mod mà chủ phòng thiếu hoặc khác bản |
| `SotfDecor_State_v3` | `SotfDecor` | Đồng bộ đèn, dây đèn 2 đầu, hộp quà (yêu cầu có mã, gửi lại, trả lời), biển chữ |
| `SotfWoodTv_Net_v1` | `SotfWoodTv` | Đồng bộ điều khiển nhiều TV, hàng chờ chung, bỏ phiếu qua bài |

Mã đã bỏ, không dùng lại: `SotfCore_Ver_v1`, `SotfDecor_State_v2`. Đổi cấu trúc gói tin thì đặt mã mới.

## File
| Đường dẫn | Mod |
|---|---|
| `UserData\SotfCore.cfg` | `SotfCore` (phím tắt dùng chung) |
| `UserData\SotfWoodTv.cfg`, `Mods\SotfWoodTv\room.txt` (bí mật) | TV |
| `UserData\SotfChristmas.cfg`, `UserData\SotfChristmas\` | Giáng Sinh |
| `UserData\SotfVietHoa.cfg` | `SotfVietHoa` (bật/tắt Việt hóa & cỡ chữ fallback) |
| `GAME_LOCK.md` (gốc repo `sotf-mod-suite`) | Khóa dùng game chung cho `tools\run-game-test.ps1` |
