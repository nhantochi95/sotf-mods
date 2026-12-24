# Nhật ký phát triển — SOTF Mod Suite

Ghi lại tiến trình xây dựng, kiểm thử và sửa lỗi theo từng mốc cho toàn bộ bộ mod tại `sotf-mod-suite` (SOTF build 53951, Unity 2022.2.16f1 IL2CPP, RedLoader 0.8.6, .NET 6).

---

## 23/12/2026 — Nền tảng ban đầu (`SotfWoodTv` v1.0.0–v1.3.2)
- Cài RedLoader 0.8.6, dựng bản MVP `SotfWoodTv` phát YouTube / file `.mp4` với âm thanh 3D FMOD, bảng SUI, đồng bộ co-op 2 máy qua `ntfy`, kiểm thử và đóng gói bộ cài. Chi tiết nằm tại [mods/sotf-wood-tv/DEVLOG.md](../mods/sotf-wood-tv/DEVLOG.md).

---

## 24/12/2026 — Sáng & Chiều: `SotfWoodTv` v1.4.0, `SotfDecor` (Pha 2a & 2b), `SotfChristmas` v0.2.0, `SotfHouseBlueprints` v0.2.0
- **TV v1.4.0:** vá bảo mật truyền tham số `yt-dlp`/`ffmpeg`, mã hóa đầu cuối AES-256-GCM cho phòng xem chung, tua/hàng chờ/lặp/dời TV, giới hạn cache.
- **Pha 2a (`SotfDecor` v0.1.0):** kiểm chứng thành công đường ống blueprint Method B (`CustomBlueprintManager`), tìm và vá bẫy `PrefabComponentEnabler` của RedLoader 0.8.6, căn chuẩn khung chọn nâu `PageSelectionOutline` trên sách `1024×1024`, ghép icon thật từ `ItemTools.GetIcon`, hoàn nguyên liệu phía host qua `DestroyStructure` / `RegisterDestroyed`.
- **Pha 2b (`SotfDecor` v0.2.0 + `SotfChristmas` v0.2.0):**
  - Dựng đủ **14 món trang trí Noel 3D** bằng Blender 5.3 + 13 texture PBR trên 7 trang sách `ĐỒ NOEL` (`771010–771140`), gồm đèn bật/tắt (`E`), dây đèn 2 đầu tự võng (`E`/`R`), hộp quà gói/mở đồ, biển chữ tiếng Việt GDI32 sơn vàng, xe trượt tuyết ngồi được (`SeatTrigger`), lưu `SonsSaveTools` & đồng bộ `SotfDecor_State_v2`.
  - Vá đặt đa bề mặt (`DecorPlacementPatch.cs`): kiểm chứng thực tế trên đất phẳng, bàn gỗ (`dy = 0,96 m`), thảm (`dy = 0,02 m`), tường/lò sưởi, thân cây sống (tự gắn giá treo tường) và trần nhà (tự gắn móc trần); chặn đồ treo tường trên mặt đất phẳng.
  - Đạt kiểm chứng lạnh/nóng `14/14` (`maxDist = 0,00 m`), gỡ mod không hỏng save gốc, FPS 1080p chênh `+0,23–0,43 ms`.
  - Đóng gói skill nội bộ cho repo: `sotf-custom-blueprint`, `sotf-blender-asset`, `sotf-game-test-harness`.

---

## 24/12/2026 — Chiều tối: Cài skill cộng đồng `sotf-mods` & Hoàn thành Pha 1 (Hợp nhất bộ mod + `SotfCore`)
- Cài bộ cẩm nang cộng đồng `ChoqueCastroLD/sotf-mods-skill` (MIT, 63 file) vào `.agents/skills/sotf-mods` và dẫn chiếu trong `AGENTS.md`.
- **Pha 1 (hợp nhất & `SotfCore` v0.1.0):**
  - Hợp nhất 5 dự án rời vào `sotf-mod-suite` (`launcher/`, `mods/sotf-core/`, `mods/sotf-wood-tv/`, `mods/sotf-house-blueprints/`, `mods/sotf-christmas/`, `mods/sotf-decor/`), gom `GAME_LOCK.md` về gốc repo, tạo script thử dùng chung `tools/run-game-test.ps1`.
  - Tạo **`SotfCore` v0.1.0**: bảng chung `F6` (có `CoreUi.CreateSafePanel` vá lỗi kẹt phím SUI của RedLoader 0.8.6), phím tắt đổi nóng + báo trùng, kiểm tra bản co-op `SotfCore_Ver_v1`, vá `BoltConnection.PacketLost` NRE.
  - Chuyển cả 4 mod sang bảng chung `F6`: `SotfWoodTv` v1.5.0, `SotfChristmas` v0.3.0 (bỏ `F4`), `SotfHouseBlueprints` v0.3.0, `SotfDecor` v0.2.1.
  - Nâng cấp **`SotfMods.exe` v1.1.0**: trường `requires` tự cài/cập nhật `SotfCore`, chặn gỡ `SotfCore` khi còn mod phụ thuộc, nút **Cài tất cả**, đạt **29/29 unit test**.
  - Kiểm chứng trong game (`suite_run2`, 1920×1080, save `0999000004`): 0 lỗi log, 5/5 ảnh chụp tab đẹp khít (`mods/sotf-core/docs/tab_*.png`), đóng bảng `LockedAfter=False`, FPS 1080p `avg=12,23 ms / p99=16,88 ms`.

---

## 24/12/2026 — Tối (18:55–19:45): Hoàn thành Pha 3 (`SotfWoodTv` v2.0.0), Pha 5 (`SotfVietHoa` v0.1.0) & Rà soát toàn diện theo `sotf-mods`
- **Pha 3 (`SotfWoodTv` v2.0.0):**
  - Dựng **4 mẫu 3D Blender 5.3** (`.sotfmesh.gz` + 5 texture PBR 512×512) và 2 trang sách nét mực nâu Codex `TV & RẠP` (qua cổng duyệt ảnh `phase3_tv_visual_review.md`): `772010 TV ĐỂ BÀN`, `772020 TV TREO TƯỜNG`, `772030 MÀN CHIẾU LỚN`, `772040 LOA NGOÀI TV`.
  - Hỗ trợ nhiều TV trong thế giới dùng chung 1 decoder, nhìn vào TV bấm `E` mở điều khiển riêng máy đó, `LOA NGOÀI TV` cộng `+18 m` tầm nghe 3D trong `18 m`, danh sách phát chung + bỏ phiếu qua bài, tùy chọn điện mặt trời (`RequireSolarPower`), hoàn nguyên liệu phía host, `ICustomSaveable` (`SotfWoodTvState`), và đồng bộ gói tin game `SotfWoodTv_Net_v1` chạy song song `ntfy`.
- **Pha 5 (`SotfVietHoa` v0.1.0 — độc lập, không cần `SotfCore`):**
  - Trích offline **1.658/1.658** khóa chuỗi gốc từ bundle Unity của game (giữ bản tiếng Anh ngoài git), lập bảng thuật ngữ [mods/sotf-viet-hoa/docs/glossary.md](../mods/sotf-viet-hoa/docs/glossary.md) và dịch đủ 1.658 chuỗi trên 12 bảng vào `Assets/vi.json` (`validate-vi.js`: `missing=0 | empty=0 | tokenErrors=0`).
  - Tạo phông dự phòng tiếng Việt động (`Segoe UI` Regular/Bold SDFAA, dự phòng `Arial`) tự gắn vào `TMP_Settings` và toàn bộ `TMP_FontAsset` của game.
- **Kiểm chứng gộp Pha 3 + Pha 5 trong game (`phase35_run1` → `phase35_run3`, 1920×1080, save `0999000005`):**
  - Lượt 1 phát hiện harness dùng `WaitForSeconds` bị treo khi `PauseMenu.Open()` đặt `Time.timeScale = 0` → đổi sang `WaitForSecondsRealtime`.
  - Lượt 2 soi ảnh phát hiện tên món trên 2 trang sách `TV & RẠP` bị trống do `CreateBookPage` ghi đè `_localizationId`, và camera chụp 4 mẫu 3D bị đen do thiếu `HDAdditionalCameraData` → vá cả hai.
  - **Lượt 3 (`phase35_run3`) PASS toàn bộ (0 lỗi log, `Real saves unchanged`):** đủ 4 tên tiếng Việt + icon thật từ game trên 2 trang sách (`mods/sotf-wood-tv/docs/tv_book_page_1..2.png`), 4 mẫu 3D sáng nét (`tv_all_models_day.png`), tab `F6` gọn đẹp (`tv_hub_ui.png`), chặn `TV TREO TƯỜNG` trên đất phẳng, loa ngoài tăng tầm nghe `35 m → 53 m`, phá loa hoàn `+4` pickup; `SotfVietHoa` gắn `segoeui.ttf` vào 23 font, Pause Menu (`QUAY LẠI`, `TÙY CHỌN`, `MODS`, `THOÁT`) & dải dấu `Ặ Ễ Ữ Ợ Đ` không ô vuông (`mods/sotf-viet-hoa/docs/viethoa_pause_menu.png`); FPS 1080p khi tải cả 6 mod đạt **`avg=11,60 ms / p99=19,71 ms`**.
- **Quyết định lộ trình:** Người dùng chốt **tạm hoãn Pha 4** (tường/mái & trạm nạp vật liệu tự động).
- **Test tay thực tế của người dùng (19:18–19:27) & Rà soát toàn diện 6 mod theo `sotf-mods`:**
  - Người dùng phát hiện thanh gợi ý `[E]` khi nhìn vào TV và đồ Noel bị trượt chữ xuống mép dưới màn hình; đọc `Latest.log` (0 lỗi) còn thấy nghi vấn màn hình `MÀN CHIẾU LỚN` tối khi đang phát YouTube.
  - Quét toàn bộ 6 mod theo cẩm nang `sotf-mods` (`05-il2cpp-gotchas`, `07-multiplayer`, `08-performance`, `04/crafting-structures`), tìm và vá **7 lỗi thật**:
    1. Sửa thanh `[E]` & toast (`TvWorldManager.cs`, `DecorInteractions.cs`): thêm `.Vertical(0).LayoutChildAlignment(TextAnchor.MiddleCenter).ChildControl(true,true).ChildExpand(true,true)`.
    2. Cứng hóa màn hình chiếu TV blueprint (`TvWorldManager.cs`, `TvScreenObject.cs`, `SotfWoodTv.cs`): thay `PrimitiveType.Quad` sang mesh `+Z` chuẩn như biển chữ Noel (`ShadowCastingMode.Off`), re-bind `sharedMaterial` + `DontUnloadUnusedAsset` trong `PrepareTexture`, luôn upload khung hình đầu bất kể `IsVisible` và so `.Pointer`.
    3. Bỏ `FindObjectsOfType<PowerGenerator>()` mỗi 2 giây (`TvWorldManager.cs`), thay bằng cache qua hook `PowerGenerator.SetActivePowerGrid`/`Refresh`/`OnDisable`.
    4. Chặn client co-op ghi/nạp dữ liệu thế giới vào save cá nhân (`DecorStateStore.cs`, `TvStateStore.cs`).
    5. Thêm retry có giới hạn (5 lần/2 giây + `OpSyncDone`) và chia nhịp gói 4 gói/frame cho `DecorNetSync.cs`.
    6. Vá 3 bẫy IL2CPP/input-lock của `SotfHouseBlueprints` (`Designer.cs`, `Finisher.cs`): so `GetInstanceID()` thay `_floor != floor`, lưu/khôi phục `TheForest.Utils.InputState.StructureCrafting` quanh `PlaceStructureNode`, dùng `Dictionary<int, Structure>` thay `HashSet<Structure>`.
    7. Thêm Harmony Postfix `LocalizationSettings.InvokeSelectedLocaleChanged` trong `DecorBlueprints.cs` & `TvBlueprints.cs` để không mất tên sách khi đổi ngôn ngữ.
  - Build Release cả 6 mod + launcher **0 cảnh báo, 0 lỗi**, chép bản vá vào `Game\Mods` (khớp SHA256, `leaks=[]`, `GAME_LOCK.md = FREE`), đóng gói cục bộ `launcher\out\` sạch (**29/29** unit test pass, chưa đăng online).

---

## Các mục còn mở (chưa thử thực tế)
- ~~Phát link YouTube thật trên TV blueprint~~ (xong, xem cuối trang).
- Thử **co-op 2 máy thật** (Giai đoạn 0): `SotfCore_Ver_v1`, `SotfWoodTv_Net_v1`, `SotfDecor_State_v2`, `SotfHouseBlueprints`.
- Chơi thử **30 phút** với `SotfVietHoa` v0.1.0 qua túi đồ, hội thoại, cài đặt & bật/tắt nóng.
- Tùy chọn điện mặt trời (`RequireSolarPower`) đặt cạnh tấm pin mặt trời trong game.

---

## 24/12/2026 — Đêm: rà soát chơi chung, giao diện, hiệu năng
Bản: `SotfCore` 0.2.0, `SotfDecor` 0.3.0, `SotfWoodTv` 2.1.0, `SotfHouseBlueprints` 0.4.0, `SotfChristmas` 0.3.1. **Đã thử chơi đơn trên bản sao save, đã cài vào `Mods` lúc 20:55, chưa thử co-op 2 máy.**
- **Vào phòng người khác:** khách khóa mod mà chủ phòng thiếu hoặc khác bản (`SotfCore_Ver_v2`); đăng ký prefab ngay khi Bolt hỏi tới để tránh bị ngắt kết nối lúc đang tải.
- **Hộp quà:** trước đây rớt một gói tin là mất món. Giờ yêu cầu có mã, gửi lại, trả lại món khi bị từ chối (`SotfDecor_State_v3`). `tools/GiftSyncTest`: rớt 10% gói, hơn 84.000 yêu cầu, không mất và không nhân đôi món nào. Rớt 30%: 10/70.257 yêu cầu bị bỏ sau khoảng 10 giây không trả lời; ở đó lệch 8 món (mất 7, dư 1).
- **TV:** khách bấm "Từ đầu" thì cả phòng cùng tua; chế độ lặp của chủ phòng không ghi đè cài đặt của khách; hàng chờ tối đa 50; TV chưa tải kịp ở máy khách sẽ phát khi hiện ra.
- **Giao diện:** một khung gợi ý phím và một khung thông báo chung (`CoreHud`); bảng biển chữ dùng màu và nút của F6.
- **Hiệu năng:** đồ Noel không dò tia khi thế giới chưa có món nào, chữ gợi ý chỉ dựng theo nhịp dò; TV bỏ một lượt dọn danh sách mỗi nhịp nhìn. 
- `ChristmasTestHarness` đang không build được: nó gọi nút đặt cây, đặt đèn đã bỏ từ `SotfChristmas` 0.2.0. Chưa sửa.
- **Lỗi văng game của `SotfWoodTv` 2.0.0 (đã thay bằng 2.1.0):** ba Harmony patch vào `PowerGenerator` (thêm trong đợt vá 19:40, chưa mở game lại) làm game văng khoảng 6 giây sau khi nạp mod. Bản 2.1.0 bỏ cả ba patch, bỏ luôn lượt quét điện mỗi 2 giây không ai dùng tới; chỉ quét máy phát một lần khi bấm phát mà đang bật "Điện mặt trời".
- **Kết quả trong game (1920×1080, bản sao save, không lỗi trong log, save thật không đổi):**
  - `suite_run7`: 5 mod, 5/5 tab, đóng bảng `LockedAfter=False`, trung bình 12,87 ms, p99 24,33 ms.
  - `phase35_run8`: video thử (file trong máy) đúng chiều trên cả 3 loại TV, chữ `[E]` lệch 0,0 px, thông báo đủ dấu, phá loa trả 3 món; khi đang phát trung bình 11,35 ms, p99 13,30 ms.
  - `sotf-decor/_test_out/v030`: đặt 14/14, lưu rồi mở lại (cùng phiên và khởi động lại) lệch 0,00 m, trạng thái giữ nguyên, phá hộp quà trả lại món bên trong; mở save khi không có mod vẫn vào được.
  - `sotf-house-blueprints/_test_out/v040`: kéo sàn 5×4, lên 2 tầng, lưu, mở lại đủ, đi lên xuống cả hai cầu thang.
  - `suite_run8_6mods` (sau khi cài, đủ 6 mod): không văng, 5/5 tab, trung bình 12,91 ms, p99 14,99 ms. Target `suite` giờ nạp cả `SotfVietHoa`.

---

## 24/12/2026 — Khuya: launcher 1.2.0 và repo công khai
- **Lỗi đã sửa:** chưa có bản nào trên mạng thì cửa sổ trống trơn; lỗi mạng/ổ đầy/file bị giữ hiện tiếng Anh khó hiểu và bị cắt chữ; mở launcher lần hai không hiện gì; bản đã cài mới hơn danh sách thì nút "cài lại" âm thầm hạ bản; cài RedLoader khi đang tạm tắt mod làm mod tự bật lại.
- **Thêm:** tự cập nhật các mod đã cài khi mở launcher (ô đánh dấu để tắt, game đang mở thì chỉ báo), nút Hủy tải, thư mục `goi` cạnh launcher (`publish.ps1 -All -Pack`), báo thiếu Visual C++, nâng RedLoader khi bản đang có cũ hơn, nhật ký `launcher.log`, mô tả mod viết lại cho người chơi. TV cài cuối vì phải tải nhiều.
- Học ý tưởng (không chép mã) từ `ChoqueCastroLD/sotf-mods-launcher`: đổi thư mục game, kiểm tra Visual C++, báo lần đầu mở game lâu, tự cập nhật.
- Dọn Steam ID và đường dẫn máy khỏi repo; `run-game-test.ps1` tự chọn thư mục save của tài khoản dùng gần nhất.
- **Phát hành công khai đầu tiên (`r20261224-211649`, 21:16):** launcher 1.2.0 và cả 6 mod, ghi rõ chưa thử co-op. Đã thử từ GitHub thật trên thư mục game giả: launcher 1.1.9 tự lên 1.2.0, hai mod cũ tự cập nhật, SHA-256 mọi file khớp. Vài phút đầu sau khi đăng, GitHub có lúc trả 404 cho `releases/latest`; đợi rồi thử lại, không phải lỗi launcher.
- **Launcher 1.2.0 trên game thật (21:40):** cài lại 6 mod từ GitHub, mọi file khớp bản phát hành; `room.txt`, `UserData`, RedLoader không đổi; thêm `SotfWoodTv\bin` (yt-dlp, FFmpeg, Deno, tải khoảng 4 phút).
- **Thử game sau đó, trên bản sao save:** `launcher_real_suite` PASS; `launcher_real_youtube2` có hình trên 3 cỡ TV, hình đầu tiên sau 11,6 giây, khung hình 11,08 ms khi phát. Lượt `launcher_real_youtube` PASS nhầm vì `IsTvCurrentlyPlaying` đúng cả khi đang tải; bài thử nay chờ khung hình thật.
- **`SotfWoodTv` 2.1.1:** thanh `[E]` ghi "Đang tải" khi TV chưa có hình, trước đây ghi nhầm "Đang phát". Đã thử trong game (`v211`): đúng chữ ở cả hai lúc, 3 cỡ TV có hình.
- **Phát hành `r20261224-215930`:** launcher trên game thật tự lên TV 2.1.1 trong 4 giây, file khớp. Link `releases/latest` của GitHub trả danh mục cũ khoảng 2 phút sau khi đăng: chờ rồi mới thử tự cập nhật.
- **`SotfHouseBlueprints` 0.4.1 (phát hành `r20261224-231433`):** từ lần chơi chung thật đầu tiên. Sàn đủ vật liệu nhưng vẫn là bản vẽ, nên không lên tầng được và mod báo sai lý do. Nay có hai chế độ (chuột giữa), nhận sàn theo vị trí thay vì tia chạm, báo còn thiếu gì, máy chủ phòng tự hoàn tất bản vẽ kẹt. Đã thử chơi đơn (`design`, `design2`); kẹt được giả lập bằng `SetAddedIngredients`. **Chưa rõ vì sao kẹt trong co-op, chưa thử hai máy.**
- **Còn mở:** khách bị đưa ra menu ("Máy chủ đã đóng") lúc dùng xe trượt, sàn mất khi vào lại phòng. Máy khách không văng và không có lỗi mod; cần log của máy chủ phòng. Lưu và mở lại sàn dở khi chơi đơn không mất.
- Sau khi đăng, launcher đang mở vẫn báo "mới nhất" khoảng 2–3 phút vì GitHub trả danh mục cũ; bấm "Kiểm tra lại" là được.

---

## 25/12/2026 — Sau lần chơi chung đầu tiên
- **Hai máy cùng lên nhà gỗ 0.4.1 qua launcher.** Ảnh người chơi gửi: tầng mới đã đặt được lên sàn khi có hai người trong phòng. Chưa quan sát trực tiếp lúc sàn kẹt tự hoàn tất.
- **"Không đặt được đồ trong nhà":** thảm Noel bị đỏ vì tầng trên còn là bản vẽ dở (thiếu 44 ván, 25 khúc gỗ), khung của nó chiếm cả phòng. Người chơi xác nhận hết vướng bản vẽ thì đặt được. Không sửa mã; thứ tự nên làm: sàn, đủ tầng, tường, rồi mới bày đồ.
- **Bài học:** mod đoán ý qua tia ngắm và báo sai lý do làm người chơi bí; bài thử cũ chỉ ngắm chuẩn vào sàn hoàn hảo nên không lộ ra. Chỉ một máy lên bản mới thì máy khách bị khóa mod, nên phải phát hành rồi cả phòng cùng cập nhật.
- **Skill:** thêm `sotf-house-designer`, `sotf-release`; bổ sung `sotf-custom-blueprint` (khung đỏ trong nhà, ghế xe trượt chưa thử) và `sotf-game-test-harness` (xử lý báo lỗi khi chơi thật).
- **Còn mở:** xe trượt và sàn mất khi vào lại phòng, xem mục 3 của `HANDOFF.md`.
