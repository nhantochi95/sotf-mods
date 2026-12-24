# SotfDecor (v0.2.0)

Mod RedLoader cho *Sons Of The Forest*: trọn bộ **14 món đồ trang trí Noel** dựng mới bằng **Blender 5.3** (kèm 13 texture PBR), xây trực tiếp qua **7 trang sách blueprint** (`ĐỒ NOEL`) bằng nguyên liệu trong game, lưu cùng thế giới và hỗ trợ tương tác + đồng bộ co-op.

![Làng Noel 14 món ban ngày](docs/lang-noel-ngay.jpg)

![Làng Noel ban đêm](docs/lang-noel-dem.jpg)

![Cận cảnh nhân vật và xe trượt tuyết](docs/can-canh-nhan-vat-xe-truot.jpg)

![Biển chữ Noel tiếng Việt](docs/bien-chu-tieng-viet.jpg)

![Trang sách ĐỒ NOEL 2](docs/trang-sach-noel-2.png)

## 14 món hiện có (7 trang sách Blueprint)

| Trang | Món | Mã (`bolt`) | Nguyên liệu | Tính năng & hoàn trả khi phá |
|---|---|---|---|---|
| 1 | Cây thông nhỏ | `771010` (`771009`) | 6 cành cây (`392`), 10 lá (`484`) | Cao ~1,89 m (vừa trần nhà 2,7 m), đèn nhấp nháy, bấm **`E`** bật/tắt đèn. Phá trả 3 cành + 5 lá |
| 1 | Hộp quà | `771020` (`771019`) | 2 vải (`415`), 1 băng keo (`419`) | Cầm món bất kỳ bấm **`E`** để gói vào; tay không bấm **`E`** để mở nhận quà (hiện sao vàng khi có quà bên trong). Phá trả 1 vải + 1 băng keo + rơi luôn món quà bên trong |
| 2 | Cây thông lớn | `771030` (`771029`) | 14 cành cây (`392`), 25 lá (`484`) | Cao ~3,53 m, dây kim tuyến vàng + đèn nhấp nháy, bấm **`E`** bật/tắt đèn. Phá trả 7 cành + 12 lá |
| 2 | Dây đèn Noel | `771040` (`771039`) | 2 dây điện (`418`), 1 bóng đèn (`635`) | Bấm **`E`** ngắm điểm thứ 2 (0,5–25 m) để giăng dây tự võng (`Esc` hủy, `Backspace` thu về); bấm **`R`** bật/tắt đèn. Phá trả 1 dây điện + 1 bóng đèn |
| 3 | Vòng nguyệt quế | `771050` (`771049`) | 2 cành cây (`392`), 8 lá (`484`) | Treo phẳng tường/cửa/lò sưởi/thân cây sống (`DecorPlacementPatch`), nơ nhung đỏ + 2 chuông vàng. Phá trả 1 cành + 4 lá |
| 3 | Tất treo Noel | `771060` (`771059`) | 2 vải (`415`) | Treo lò sưởi/tường/thân cây sống (`DecorPlacementPatch`), viền lông trắng + lá nhựa ruồi. Phá trả 1 vải |
| 4 | Người tuyết | `771070` (`771069`) | 6 đá nhỏ (`476`), 2 cành (`392`), 1 vải (`415`) | Chỉ hình ảnh, không tan. Phá trả 3 đá nhỏ + 1 cành + 1 vải |
| 4 | Ông già Noel gỗ | `771090` (`771089`) | 1 khúc gỗ (`78`), 3 vải (`415`) | Tượng gỗ chạm khắc kèm bao quà sau lưng. Phá trả 1 gỗ + 2 vải |
| 5 | Tuần lộc gỗ | `771120` (`771119`) | 1 khúc gỗ (`78`), 6 cành (`392`) | Tuần lộc gỗ mũi đỏ Rudolph, sừng nhánh + chuông cổ. Phá trả 1 gỗ + 3 cành |
| 5 | Xe trượt tuyết | `771130` (`771129`) | 3 tấm ván (`395`), 1 dây thừng (`403`) | Nệm nhung đỏ + gắn `SeatTrigger` ngồi được. Phá trả 2 ván + 1 dây thừng |
| 6 | Đèn lồng Noel | `771080` (`771079`) | 1 cành (`392`), 1 vải (`415`) | Đặt đa bề mặt: đặt phẳng lên **bàn/kệ/thảm/sàn/đất**, treo lên **thân cây sống/tường/cột** (tự gắn giá treo sắt rèn có đinh đồng), hoặc treo ngược dưới **trần/xà gỗ** (tự gắn móc sắt trần); bấm **`E`** bật/tắt đèn. Phá trả 1 cành + 1 vải |
| 6 | Cụm nến Noel | `771140` (`771139`) | 1 cành (`392`), 1 vải (`415`) | Khay gỗ 3 cây nến chảy sáp đặt phẳng lên **bàn/kệ/thảm/sàn/đất**, ánh sáng ấm, bấm **`E`** bật/tắt. Phá trả 1 cành + 1 vải |
| 7 | Biển chữ Noel | `771100` (`771099`) | 1 tấm ván (`395`), 2 cành (`392`) | Mái tuyết + 2 bóng đèn góc; bấm **`E`** gõ lời chúc tiếng Việt đủ dấu (có 4 mẫu nhanh), vẽ trực tiếp lên mặt gỗ `HDRP/Lit`. Phá trả 1 ván + 1 cành |
| 7 | Thảm Noel | `771110` (`771109`) | 4 vải (`415`) | Thảm dệt họa tiết Bắc Âu kèm 44 tua rua hai đầu. Phá trả 2 vải |

## Cách dùng
1. Mở sách blueprint (`B`), lật tới 7 trang **ĐỒ NOEL** (cuối sách, sau *Rafts*). Toàn bộ icon nguyên liệu trên trang sách được ghép trực tiếp từ icon thật của game (`ItemTools.GetIcon`).
2. Chọn món, đặt xuống đất, sàn/bàn gỗ hoặc treo lên tường/lò sưởi (vòng nguyệt quế, tất treo), rồi bỏ nguyên liệu như bản vẽ thường của game.
3. Sau khi xây xong, nhìn vào đồ ở tầm gần (`< 3,6 m`) sẽ hiện thanh gợi ý tương tác tiếng Việt (`[E]` / `[R]`).
4. Mọi trạng thái riêng (đèn bật/tắt, đầu dây thứ 2, quà trong hộp, lời chúc trên biển gỗ) đều lưu vào save thế giới qua `SonsSaveTools` (`SotfDecorState`) và đồng bộ co-op qua `Packets.NetEvent` (`SotfDecor_State_v3`; yêu cầu gói/mở quà có mã, gửi lại tới khi chủ phòng trả lời, bị từ chối thì trả lại món).

## Cài và gỡ
- Cần RedLoader 0.8.6. Tắt game, giải nén `dist\SotfDecor_v0.2.0.zip`, chạy `INSTALL.bat` (chỉ có 1 file `SotfDecor.dll` tự chứa đủ 14 mesh + 13 texture + 7 trang sách).
- Gỡ: xóa `Mods\SotfDecor.dll` và thư mục `Mods\SotfDecor`.
- **Cảnh báo khi gỡ:** nếu gỡ mod rồi mở và lưu save, **cả đồ trang trí đã xây xong lẫn bản vẽ dở sẽ mất hẳn** (cài lại mod sau đó không tự hồi lại). Save gốc và các công trình khác không bị hỏng.

## Chơi co-op (chưa thử với hai máy thật)
- Cả hai máy cần cài cùng bản `SotfDecor` v0.3.0 (có kiểm tra phiên bản khi khách vào phòng). Mọi vị trí & tiến độ xây dùng `ScrewStructure` của game; trạng thái tương tác đồng bộ qua `DecorNetSync` (host quyết định và giữ khóa chống 2 người lấy trùng quà).
- Vì chưa thử trên hai máy thật, mục trong `sotf-mod-launcher/mods.json` vẫn để `"ready": false`.

## Kết quả kiểm chứng (24/12/2026)

### Đã thử trong game (chơi đơn, bản sao save `0999000003`, 1920×1080, RedLoader 0.8.6)
- **Sách blueprint:** đủ 7 trang **ĐỒ NOEL** (`indices 43..49`, nút đáy `ĐỒ NOEL 1`–`ĐỒ NOEL 7` không lặp số), đủ 14 tên món tiếng Việt có dấu, 10/10 icon nguyên liệu lấy từ game hiển thị rõ, khung ảnh `252×278` khớp tọa độ `PageSelectionOutline`. Vào lại thế giới lần 2 trong cùng phiên giữ nguyên `50` trang (`7` trang Noel), 0 trùng lặp.
- **Đặt tương tác đa bề mặt cho đủ 14 món (`v020_placement_audit3` + `audit4`, 0 lỗi log):**
  - Toàn bộ `12/12` món đặt đất (`771010`, `771020`, `771030`, `771040`, `771070`, `771080`, `771090`, `771100`, `771110`, `771120`, `771130`, `771140`) vượt qua đặt tương tác (`valid=True`, `spawned=True`, `inModeAfter=False`).
  - `2/2` món treo tường (`Vòng nguyệt quế`, `Tất treo Noel`) chặn đúng khi ngắm xuống đất phẳng (`rejected=True`).
  - **Đặt lên bàn gỗ (`TableRecipe`):** `3/3` (`Đèn lồng Noel`, `Cụm nến Noel`, `Hộp quà`) nằm khít mặt bàn (`dy = 0,96 m`, đã kiểm tra ảnh `docs/dat-tren-ban-go.jpg`).
  - **Đặt lên Thảm Noel:** `3/3` (`Hộp quà`, `Đèn lồng Noel`, `Cụm nến Noel`) nằm khít mặt thảm (`dy = 0,02 m`, đã kiểm tra ảnh `docs/dat-tren-tham.jpg`).
  - **Treo thân cây sống & lò sưởi đá:** `Đèn lồng Noel` (tự gắn giá treo sắt rèn `SotfDecor_WallBracket` bắt thẳng vào vỏ cây) + `Vòng nguyệt quế` treo đẹp lên thân cây thông sống (`2/2`, ảnh `docs/treo-than-cay-song.jpg`); `Tất treo Noel` treo áp sát mặt đá `StoneFireplaceRecipe`.
  - **Treo ngược dưới trần/xà gỗ:** `Đèn lồng Noel` treo bằng quai sắt đỉnh kèm móc sắt trần `SotfDecor_CeilingHook` (`ceilHook=True`, ảnh `docs/treo-tran-nha.jpg`).
- **Đặt, xây & hiển thị 14 món:** dựng hoàn chỉnh `14/14` món + `1` cây thông nhỏ xây dở (`10/16`). `Xe trượt tuyết` gắn thành công `SeatTrigger` từ `BenchRecipe`; `Biển chữ Noel` hiển thị sắc nét `"Chúc Mừng Giáng Sinh 2026!"` (và đã được người dùng kiểm tra tay gõ `"Hô Hô Hô..."`) bằng chữ sơn vàng đủ dấu tiếng Việt cả ban ngày lẫn ban đêm; `Dây đèn Noel` giăng cong tự võng nối tới `Cây thông lớn`.
- **Lưu & mở lại:** cả cùng phiên (`v020_run4`) lẫn tắt game mở lại (`v020_run1/reload_and_break`) giữ đủ `14/14` món ở đúng vị trí (`maxDist = 0,00 m`), bản vẽ dở còn nguyên `10/16`, và toàn bộ trạng thái tương tác (`SmallTreeLightOn=False`, `StringStretched=True`, `GiftHasSparkle=True`, `SignText='Chúc Mừng Giáng Sinh 2026!'`, `SledSeatTrigger=True`) còn nguyên vẹn.
- **Phá đồ & hoàn trả:** phá Hộp quà đang chứa băng keo (`419`) rơi đủ `1 vải (415) + 2 băng keo (419)` (hoàn nguyên liệu + trả luôn món quà bên trong); phá Cây thông nhỏ rơi `3 cành (392) + 5 lá (484)`.
- **Gỡ mod → mở save → lưu → cài lại:** khi thiếu mod, cả 14 món xây xong và bản vẽ dở biến mất sạch (0 crash, 0 lỗi log); lưu rồi cài lại thì không tự hồi.
- **Thời gian khung hình (1920×1080, tắt VSync):** trước khi đặt `10,38–10,96 ms` (`p99 = 12,13–12,78 ms`), có đủ **14 món Blender + đèn + dây đèn + biển chữ** trong khung nhìn `10,81–11,19 ms` (`p99 = 12,50–13,79 ms`, chênh `+0,23 đến +0,43 ms` — đạt mục tiêu `< 1 ms`, không có gai khựng).

### Thử bằng script / build
- `dotnet build SotfDecor -c Release -p:DisableCopyToGame=True`: 0 cảnh báo, 0 lỗi; đủ 34 tài nguyên nhúng (`8,57 MB`).
- `packaging\build-pack.ps1`: đóng gói sạch `dist\SotfDecor_v0.2.0.zip`.
- Save thật trước và sau toàn bộ lượt thử khớp 100% SHA256 (`Real saves unchanged.`).

### Chưa kiểm chứng
- Co-op trên **hai máy thật** (cùng xây, bật/tắt đèn, giăng dây đèn, bỏ/mở hộp quà, sửa biển chữ, đồng bộ người vào sau).
- Tự bấm tay `E` ngồi lên `Xe trượt tuyết`, bấm `E` mở bảng gõ chữ tiếng Việt trên `Biển chữ Noel` và treo `Vòng nguyệt quế`/`Tất treo` lên tường nhà gỗ tự xây trong phiên chơi tay.
