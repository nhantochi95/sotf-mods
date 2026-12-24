# Lộ trình

Làm từ trên xuống. Mỗi giai đoạn giao được một thứ chơi được. Đánh dấu `[x]` khi đạt đủ điều kiện "xong", kèm ngày.

**Đang ở:** Giai đoạn 1, 2, 3, 5 xong phần chơi đơn. Các bản sửa phần chơi chung (24/12/2026 đêm: `SotfCore` 0.2.0, `SotfDecor` 0.3.0, `SotfWoodTv` 2.1.1, `SotfHouseBlueprints` 0.4.1) **đã thử chơi đơn**, đã phát hành và cài vào `Mods`. Đã chơi chung lần đầu: đặt sàn và tầng được, còn hai lỗi mở (xe trượt, mất sàn). Tiếp theo: làm nốt Giai đoạn 0 với hai máy theo [multiplayer.md](multiplayer.md). Giai đoạn 4 tạm hoãn.

## Giai đoạn 0: thử hai máy với những gì đã có
Rủi ro lớn nhất của cả bộ là co-op chưa từng thử thật. Làm trước vì kết quả quyết định các giai đoạn sau.
- [ ] Cài cả bộ mod bản mới nhất vào hai máy. *(24/12/2026: hai máy đều có mod nhà 0.4.1; các mod khác chưa đối chiếu.)*
- [ ] Nhà: một người đặt, cả hai bỏ gỗ, xây xong, lưu, mở lại. Người khách tự đặt được không?
- [ ] Kelvin có tự bỏ gỗ vào bản vẽ nhà không? (*Drag Blueprints* nói là được.)
- [ ] TV: phát, tua, tạm dừng, người vào sau.
- [ ] Nhìn bằng mắt bảng F6, đo FPS khi TV phát.

**Xong khi:** mỗi dòng có kết quả "được" hoặc mô tả lỗi, ghi vào README của mod.

## Giai đoạn 1: một công cụ, một bảng
- [x] Gộp cả 5 dự án vào `sotf-mod-suite` (`launcher/`, `mods/<tên>/`), thêm `.gitignore` (`room.txt`, `bin`, `obj`, `dist`, `out`, `_test_out`, `_backup`, `deps`), cập nhật `source` trong `mods.json`, đường dẫn trong `publish.ps1` và `WORKSPACE_INDEX.md` (24/12/2026).
- [x] Đưa khóa dùng chung `GAME_LOCK.md` về gốc repo, gộp `run-game-test.ps1` thành một script chung `tools/run-game-test.ps1` (3 script con làm wrapper gọi về script chung, 24/12/2026).
- [x] `SotfCore` v0.1.0: bảng chung `F6` (đã vá SUI input-lock), phím tắt `Core.Hotkey` đổi trực tiếp & báo trùng, gói tin + kiểm tra bản co-op (`SotfCore_Ver_v1`) + bản vá `BoltConnection.PacketLost` — đã kiểm chứng chơi đơn `suite_run2` (24/12/2026, `LockedAfter=False`, 0 lỗi, 0 trùng phím; co-op 2 máy thử cùng GĐ 0).
- [x] TV (v1.5.0), Giáng Sinh (v0.3.0, bỏ `F4`), Nhà gỗ (v0.3.0), Trang trí Noel (v0.2.1) đã chuyển trang & phím vào bảng chung `F6` — đã kiểm chứng đủ 5 ảnh chụp tab trong `suite_run2` (`mods/sotf-core/docs/tab_*.png`, 24/12/2026).
- [x] Launcher `SotfMods.exe` v1.1.0 (nay 1.2.0, tự cập nhật mod): trường `requires` tự cài/cập nhật `SotfCore`, chặn gỡ `SotfCore` khi còn mod phụ thuộc, nút **Cài tất cả**, sửa mô tả mod nhà trong `mods.json`, đạt 29/29 unit test trên game giả và chạy thử `publish.ps1 -All` sạch (24/12/2026).

**Xong khi:** máy sạch chạy `SotfMods.exe`, bấm cài hết, vào game bấm một phím (`F6`) thấy đủ các mod (còn bước thử trong game thật trên bản sao save và co-op 2 máy).

## Giai đoạn 2: đồ trang trí Noel cùng làm
**2a. Thử đường ống bằng hai món** (chặn mọi việc sau, kể cả TV):
- [x] Cây thông và hộp quà trong sách blueprint, theo cách B của `system-architecture.md` (`SotfDecor` v0.1.0, 24/12/2026).
- [x] Chơi đơn: đặt (đất & mặt bàn gỗ), bỏ nguyên liệu, xong, lưu, mở lại, phá trả nguyên liệu, vào lại thế giới lần hai không trùng trang (24/12/2026). *(Co-op 2 máy thật: chưa thử — thử cùng giai đoạn 0.)*
- [x] Gỡ mod rồi mở và lưu save: mất cả đồ xây xong lẫn bản vẽ dở, cài lại không tự hồi; đã cập nhật cảnh báo gỡ trong `sotf-mod-launcher/mods.json` (24/12/2026).

**2b. Bộ Noel đầu tiên** (nguyên liệu là đề xuất, cân lại sau khi chơi thử):

| Món | Nguyên liệu | Điểm thú vị |
|---|---|---|
| Cây thông nhỏ / lớn | 6 / 14 cành cây, 10 / 25 lá | Bấm E để bật đèn |
| Dây đèn | 2 dây điện, 1 bóng đèn | Chọn hai đầu, tự võng |
| Vòng nguyệt quế | 2 cành cây, 8 lá | Treo cửa, tường |
| Hộp quà | 2 vải, 1 băng keo | **Bỏ một món vào, bạn mở ra lấy** |
| Tất treo | 2 vải | Treo lò sưởi |
| Người tuyết | 6 đá nhỏ, 2 cành cây, 1 vải | Chỉ hình ảnh, không tan |
| Nến, đèn lồng | 1 cành cây, 1 vải | Ánh sáng ấm |
| Ông già Noel gỗ | 1 khúc gỗ, 3 vải | |
| Biển chữ | 1 tấm ván, 2 cành cây | Tự gõ lời chúc, có dấu |
| Thảm, khăn bàn | 4 vải | |
| Tuần lộc gỗ | 1 khúc gỗ, 6 cành cây | |
| Xe trượt tuyết | 3 tấm ván, 1 dây thừng | Trang trí, ngồi được nếu làm nổi |

- [x] Làm hết bảng (`SotfDecor` v0.2.0, 24/12/2026 — 14 món dựng Blender 5.3 + 13 texture PBR trên 7 trang sách `ĐỒ NOEL`, gồm cả Hộp quà đựng/mở đồ, Biển chữ tiếng Việt GDI32, Dây đèn 2 đầu tự võng, Xe trượt tuyết gắn `SeatTrigger`, lưu qua `SonsSaveTools` & đồng bộ qua `Packets.NetEvent`). *(Co-op 2 máy thật: chưa thử — thử cùng giai đoạn 0.)*
- [x] Mod Giáng Sinh cũ (`SotfChristmas` v0.2.0, 24/12/2026) giữ tuyết và nhạc; đã bỏ nút đặt cây, đặt đèn cũ. Đồ đã đặt theo kiểu cũ không tự chuyển.

**Xong khi:** hai người cùng trang trí một căn nhà, thoát, vào lại, đồ còn nguyên.

Bộ sau dùng lại đúng cách này: Tết (mai, đào, đèn lồng đỏ, câu đối), Halloween, đồ nội thất.

## Giai đoạn 3: TV thành blueprint
- [x] 4 mẫu Blender 5.3 + 5 texture PBR 512×512 trên 2 trang sách blueprint `TV & RẠP` (`772010–772040`: `TV ĐỂ BÀN`, `TV TREO TƯỜNG`, `MÀN CHIẾU LỚN`, `LOA NGOÀI TV`) dùng nguyên liệu nhặt được trong game (`CircuitBoard`, `Wire`, `Stick`, `LogPlank`) + icon thật từ `ItemTools.GetIcon`, đặt đa bề mặt (chặn TV treo tường trên đất phẳng) và hoàn nguyên liệu phía host (`SotfWoodTv` v2.0.0, `phase35_run3`, 24/12/2026).
- [x] Nhiều TV trong thế giới dùng chung 1 decoder video, nhìn vào TV bấm `E` mở điều khiển đúng TV đó, đổi TV đang chọn trong bảng `F6`, lưu trạng thái theo thế giới qua `ICustomSaveable` (`SotfWoodTvState`, 24/12/2026).
- [x] Đồng bộ bằng gói tin game (`SotfWoodTv_Net_v1`, host-authoritative) chạy song song với `ntfy` dự phòng — đã kiểm chứng đăng ký & luồng máy chủ/chơi đơn (`phase35_run3`, 24/12/2026). *(Co-op 2 máy thật: chưa thử — thử cùng Giai đoạn 0 trước khi gỡ `ntfy`.)*
- [x] `LOA NGOÀI TV` tự cộng `+18 m` tầm nghe 3D cho TV trong `18 m` (đã kiểm chứng tăng `35 m -> 53 m` trong `phase35_run3`), danh sách phát chung & bỏ phiếu qua bài (24/12/2026).
- [ ] Tùy chọn: TV cần điện từ pin mặt trời của game (`RequireSolarPower` đã viết code + nút bật/tắt trong `F6`, **[CHƯA THỬ]** đặt cùng pin mặt trời trong game).

**Xong khi:** hai người vào cùng phòng, xây TV, một người dán link, cả hai xem khớp mà không nhập mã nào *(phần chơi đơn & ảnh chụp đạt 100%, chờ thử co-op 2 máy thật)*.

## Giai đoạn 4: xây tự động hơn
Theo thứ tự lợi ích trên công sức:
- [ ] **Tường, cửa, cửa sổ, mái** theo cỡ sàn đã kéo. Có xong mới thành căn nhà trọn vẹn.
- [ ] **Trạm nạp vật liệu:** món xây được; lấy gỗ, ván từ kho trong 15 m và bỏ dần vào bản vẽ gần đó. Vẫn phải đi chặt gỗ, chỉ đỡ công vác. Chạy ở máy chủ phòng, chỉnh được tốc độ.
- [ ] **Sao chép nhà:** khoanh nhà đã xây, lưu thành bản vẽ, đặt lại nơi khác hoặc gửi file cho bạn (`RuntimeStructureDatabase.ExportToSaveData`).
- [ ] Nhà mẫu đẹp: 3 đến 5 căn tự thiết kế bằng tính năng sao chép.
- [ ] Hàng rào, lối đi kéo theo đường cong.
- [ ] Đếm nguyên liệu: tổng còn thiếu của mọi bản vẽ quanh đây.

**Xong khi:** từ bãi trống tới nhà hai tầng có mái mà không đặt tay khối nào.

## Giai đoạn 5: Việt hóa
Độc lập, làm lúc nào cũng được, kể cả song song.
- [x] Trích bảng chữ offline từ Unity bundle của game (giữ bản trích tiếng Anh ngoài git): **1.658 chuỗi** trên **12 bảng** đang dùng (24/12/2026).
- [x] Phông tiếng Việt động (`VietnameseFontPatcher`: `Segoe UI` Regular/Bold SDFAA tự động gắn vào `TMP_Settings` và 23 `TMP_FontAsset` của game) — đã kiểm chứng trong game (`phase35_run3`, 24/12/2026): Pause Menu (`QUAY LẠI`, `TÙY CHỌN`, `MODS`, `THOÁT`), HUD, sách blueprint và dải dấu `Ặ Ễ Ữ Ợ Đ` hiển thị rõ nét, **0 ô vuông**.
- [x] Bảng thuật ngữ tại `mods/sotf-viet-hoa/docs/glossary.md` (24/12/2026).
- [x] Dịch đủ **1.658/1.658** chuỗi vào `mods/sotf-viet-hoa/SotfVietHoa/Assets/vi.json`, kiểm định qua `validate-vi.js` (`missing=0 | empty=0 | tokenErrors=0`, 24/12/2026).
- [x] `SotfVietHoa.dll` v0.1.0 độc lập (không cần `SotfCore`), ghi đè bảng chữ lúc chạy qua `LocalizationTools` + bật/tắt nóng trong `MODS → SotfVietHoa`, không đưa bản trích tiếng Anh lên repo (24/12/2026).
- [ ] Chơi thử thực tế **30 phút** qua toàn bộ màn hội thoại, túi đồ, cài đặt, lệnh Kelvin để rà chữ tràn khung hoặc câu dịch gượng.
- [ ] Đợt sau: giấy tờ trong truyện, hiển thị bản dịch cạnh màn hình.

**Xong khi:** chơi 30 phút không gặp ô vuông, chữ tràn khung hay biến bị lộ. Không đưa bản trích tiếng Anh gốc lên repo công khai.

## Giai đoạn 6: ý tưởng để chọn sau
Chưa cam kết. Người dùng chọn thì mới làm.
- Pháo hoa bắn đêm giao thừa, cả phòng cùng thấy.
- Máy hát, đàn chơi chung; quầy bếp, tủ trưng bày.
- Khung ảnh treo hình tự chọn, hình chụp trong game.
- Thang máy, cổng kéo, đèn đường tự bật khi tối.
- Cần cẩu gỗ, băng chuyền gỗ về kho.
