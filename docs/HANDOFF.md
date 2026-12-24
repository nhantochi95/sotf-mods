# Bàn giao cho AI tiếp theo

Cập nhật ngày **25/12/2026**. Đủ để bắt đầu ngay mà không cần đọc cuộc trò chuyện cũ. Đọc theo thứ tự: file này → [AGENTS.md](../AGENTS.md) → [DEVLOG.md](DEVLOG.md) → [project-roadmap.md](project-roadmap.md) → [system-architecture.md](system-architecture.md) → [registry.md](registry.md).

## 1. Người dùng & quy tắc làm việc
- Tiếng Việt, xưng "em", gọi "anh". Nói ngắn, dễ hiểu, nêu kết quả trước, luôn tách rõ **đã thử trong game** / **thử bằng script & build** / **chưa thử**.
- Chơi *Sons Of The Forest* co-op với bạn bè. Coi trọng: bảo mật mà không giảm FPS, model/giao diện đẹp, cài dễ bằng 1 file.
- **Cổng bắt buộc:**
  - Duyệt ảnh nháp (`<artifactDir>/drafts/`) **trước** khi chốt vào `Assets\`.
  - **Báo người dùng trước** khi mở `SonsOfTheForest.exe`; luôn dùng bản sao save `0999...`, kiểm tra `GAME_LOCK.md` (`FREE`), không chép DLL khi game đang chạy và luôn đối chiếu SHA256 sau khi chép.
  - Chỉ commit, push hoặc đăng công khai khi người dùng yêu cầu rõ ràng. Commit không ghi "Co-authored-by" hay tên AI. Không để `room.txt` hoặc bản trích tiếng Anh gốc của game vào repo/gói công khai.

### Tiến độ theo yêu cầu gốc
1. Kiểm tra & nâng cấp mod TV (`SotfWoodTv`). *(xong v1.4.0 → v1.5.0 → **v2.0.0**)*
2. Gom toàn bộ bộ mod thành **một repo, một launcher (`SotfMods.exe`), một bảng điều khiển (`F6`)**. *(xong Giai đoạn 1 — phần chơi đơn)*
3. Đồ trang trí Noel thật trong sách blueprint để cùng làm với bạn (`SotfDecor`). *(xong Giai đoạn 2a & 2b — 14 món 3D Blender, phần chơi đơn)*
4. TV thành blueprint đặt/xây trong sách + đồng bộ bằng gói tin game (`SotfWoodTv` v2.0.0). *(xong Giai đoạn 3 — phần chơi đơn)*
5. Thêm công cụ xây tự động hơn cho mod nhà (Giai đoạn 4). *(**tạm hoãn** theo ý anh ngày 24/12/2026)*
6. Mod Việt hóa độc lập không sửa file gốc (`SotfVietHoa` v0.1.0). *(xong Giai đoạn 5 — kiểm chứng phông & bảng chữ, chờ chơi thử 30 phút)*

## 2. Hiện trạng thật (25/12/2026)

> **Đang cài trong `Mods` (cập nhật qua launcher 24/12/2026, 23:17), khớp bản phát hành `r20261224-231433`:** `SotfCore` 0.2.0, `SotfWoodTv` 2.1.1, `SotfDecor` 0.3.0, `SotfHouseBlueprints` 0.4.1, `SotfChristmas` 0.3.1, `SotfVietHoa` 0.1.0. Đã thử chơi đơn. **Co-op mới thử một phần:** vào phòng, đặt sàn và tầng được; còn hai lỗi mở ở mục 3. Bản cũ nằm ở `_backup/mods_truoc_24-12-2026/`; đừng dùng lại `SotfWoodTv` 2.0.0 trong đó vì nó làm game văng khi khởi động. Luật chơi chung ở [multiplayer.md](multiplayer.md). Bảng dưới mô tả các bản **trước lần cài này**.

| Thành phần | Bản | Trạng thái & kiểm chứng |
|---|---|---|
| Repo `sotf-mod-suite` | — | Hợp nhất đủ 6 mod + launcher + 6 skill (`.agents/skills/sotf-mods`, `sotf-house-designer`, `sotf-release`, `sotf-custom-blueprint`, `sotf-blender-asset`, `sotf-game-test-harness`), `GAME_LOCK.md` = `FREE`, `tools/run-game-test.ps1` dùng chung. Đã `git init`, `.gitignore` chặn sạch `room.txt` & file rác, đã đăng công khai tại `nhantochi95/sotf-mods`: đừng để Steam ID, email, đường dẫn máy hay mã phòng vào file nào |
| Trong `Game\Mods\` trước lần cài này | — | Đã cài đủ **6 DLL** khớp SHA256 (0 harness, giữ nguyên `SotfWoodTv\room.txt`): `SotfCore` 0.1.0, `SotfWoodTv` 2.0.0, `SotfDecor` 0.2.1, `SotfChristmas` 0.3.0, `SotfHouseBlueprints` 0.3.0, `SotfVietHoa` 0.1.0. Có sẵn save demo tay `0999000010` (`DemoSotfDecor`) |
| `SotfCore` | `0.1.0` | **Đã thử chơi đơn (`suite_run2` + `phase35_run3`):** bảng chung `F6` 5/5 tab thẳng hàng, vá input-lock SUI (`LockedAfter=False`), đổi phím nóng + báo trùng, vá `BoltConnection.PacketLost` NRE. **Chưa thử:** co-op 2 máy (`SotfCore_Ver_v1`) |
| `SotfWoodTv` | `2.0.0` | **Đã thử chơi đơn (`phase35_run3` + test tay 19:18–19:27):** 4 mẫu 3D Blender + 5 texture PBR trên 2 trang sách `B → TV & RẠP` (`772010–772040`: `TV ĐỂ BÀN`, `TV TREO TƯỜNG`, `MÀN CHIẾU LỚN`, `LOA NGOÀI TV`), icon thật từ game, tên món đủ dấu, chặn TV treo tường trên đất phẳng, loa ngoài tăng tầm nghe `35 m → 53 m`, phá loa hoàn `+4` pickup, tab `F6` đẹp. **Mới vá (chưa thử lại trong game):** sửa thanh `[E]` trượt xuống mép dưới, đổi mặt màn hình sang mesh `+Z` chuẩn (chống đen hình khi phát YouTube), bỏ `FindObjectsOfType<PowerGenerator>()` theo timer, chặn client lưu `TvStateStore`, nạp lại tên sách khi đổi ngôn ngữ. **Chưa thử:** co-op 2 máy (`SotfWoodTv_Net_v1`), điện mặt trời (`RequireSolarPower`) |
| `SotfDecor` | `0.2.1` | **Đã thử chơi đơn (`v020_run1/4`, `placement_audit3/4`, `suite_run2`):** 14 món 3D Blender trên 7 trang `ĐỒ NOEL` (`771010–771140`), đa bề mặt (đất, bàn, thảm, tường, thân cây, lò sưởi, trần), tương tác đầy đủ + lưu/mở lại 0,00 m + hoàn nguyên liệu. **Mới vá (chưa thử lại trong game):** sửa thanh `[E]` & toast trượt mép dưới, chặn client lưu/nạp `DecorStateStore`, thêm retry có giới hạn + chia nhịp gói co-op `DecorNetSync`, nạp lại tên sách khi đổi ngôn ngữ. **Chưa thử:** co-op 2 máy |
| `SotfHouseBlueprints` | `0.3.0` | **Đã thử chơi đơn (`suite_run2`):** kéo sàn/tầng có cầu thang tới `8×8` ô, gắn tab `F6` + phím `F11`. **Mới vá (chưa thử lại trong game):** sửa `_floor != floor` (IL2CPP wrapper) sang `GetInstanceID()`, lưu/khôi phục `InputState.StructureCrafting` quanh `PlaceStructureNode`, đổi `HashSet<Structure>` sang `Dictionary<int, Structure>`. **Chưa thử:** co-op 2 máy |
| `SotfChristmas` | `0.3.0` | **Đã thử chơi đơn (`suite_run2` + test tay):** tuyết phủ, tuyết rơi, nhạc hộp nhạc/MP3, điều khiển trong `F6 → Giáng Sinh` (đã bỏ `F4`). Chỉ hình ảnh cục bộ, không đụng save |
| `SotfVietHoa` | `0.1.0` | **Độc lập (không cần `SotfCore`), đã thử trong game (`phase35_run3` + test tay):** dịch đủ **1.658/1.658** chuỗi gốc trên 12 bảng (`validate-vi.js` 0 lỗi biến/thẻ), tự nạp phông `Segoe UI` Regular/Bold SDFAA vào 23 `TMP_FontAsset`, Pause Menu / HUD / sách blueprint / dấu `Ặ Ễ Ữ Ợ Đ` sắc nét 0 ô vuông, FPS 1080p khi tải cả 6 mod `avg=11,60 ms / p99=19,71 ms`. **Chưa thử:** chơi liên tục 30 phút các màn hội thoại/túi đồ/cài đặt & bật/tắt nóng trong RedLoader Mod Settings |
| Launcher `SotfMods.exe` | `1.2.0` | Tự cập nhật chính nó và các mod đã cài khi mở (tắt được), hủy tải, tải tiếp, tự hồi phục khi bị tắt ngang, thư mục `goi` để cài không cần mạng, báo thiếu Visual C++, thông báo lỗi dễ hiểu. 35/35 unit test; đã cài thử vào thư mục game giả. Đã phát hành ở `nhantochi95/sotf-mods` |

### Trạng thái `ready` trong `launcher/mods.json`
- Cả 6 mod `ready: true` từ 24/12/2026: anh đồng ý phát hành trước khi thử co-op 2 máy, với điều kiện ghi rõ "chưa thử". Mod mới vẫn theo luật ở AGENTS.md.

## 3. Việc tiếp theo (ưu tiên)
1. ~~Phát một link YouTube thật trên TV blueprint~~: xong 24/12 (3 cỡ TV đều có hình).
2. **Hai lỗi mở từ lần chơi chung đầu tiên (24/12):**
   - Khách bị đưa ra menu ("Máy chủ đã đóng") lúc dùng xe trượt. Máy khách không văng, log không có lỗi mod. **Đang chờ** `Player.log` và `Player-prev.log` của máy chủ phòng. Việc tự làm được: thử ngồi thật lên xe trượt trên bản sao save (`TryAttachClonedSeatTrigger` trong `DecorBlueprints.cs`; ghế nằm bên trong khối va chạm của xe).
   - Sàn mất khi vào lại phòng: nghi do phòng quay về lần lưu cũ, chưa chứng minh. Chơi đơn lưu và mở lại không mất.
3. **Thử tiếp co-op 2 máy thật (Giai đoạn 0)** cùng bạn chơi, theo danh sách ở [multiplayer.md](multiplayer.md): `SotfCore` kiểm tra bản, `SotfWoodTv` gói tin game (sau đó mới gỡ `ntfy`/`RoomCipher`), `SotfDecor` tương tác chung, `SotfHouseBlueprints` xây chung.
4. **Chơi thử 30 phút với `SotfVietHoa` v0.1.0** qua túi đồ, hội thoại, cài đặt, lệnh Kelvin để rà câu dịch dài/tràn khung → đạt thì bật `ready: true`.
5. **Hướng mở rộng tiếp theo (tùy anh chọn):**
   - Pack trang trí mới (dùng đúng đường ống Blender + `CustomBlueprintManager` của `SotfDecor`): **Tết Việt Nam** (mai, đào, đèn lồng đỏ, câu đối, pháo hoa) hoặc nội thất / máy hát / khung ảnh.
   - *(Giai đoạn 4 — tường/cửa/mái & trạm nạp vật liệu tự động cho mod nhà: đang tạm hoãn theo ý anh.)*

## 4. Lệnh hay dùng
Chạy tại gốc repo `sotf-mod-suite` bằng `pwsh` 7.

Build một mod (không chép vào game):
```powershell
dotnet build mods\sotf-wood-tv\SotfWoodTv\SotfWoodTv.csproj -c Release -p:DisableCopyToGame=True
```
Chạy bài thử tự động trong game (trên bản sao save `0999...`, tự khóa `GAME_LOCK.md` & đối chiếu SHA256 save thật):
```powershell
pwsh tools\run-game-test.ps1 -Target phase35 -Out mods\sotf-wood-tv\_test_out\runN -SourceSave "$env:USERPROFILE\AppData\LocalLow\Endnight\SonsOfTheForest\Saves\<SteamID>\SinglePlayer\0999000010" -Width 1920 -Height 1080
```
*(Các `-Target` hợp lệ: `suite`, `core`, `christmas`, `house`, `decor`, `phase35`.)*

Đóng gói toàn bộ 6 mod + launcher ra `launcher\out\` để kiểm tra (chỉ thêm `-Publish` khi anh yêu cầu **đăng công khai**):
```powershell
Push-Location launcher; .\publish.ps1 -All; Pop-Location
dotnet run --project launcher\Tests\Tests.csproj -c Release
```
Kiểm tra bản dịch Việt hóa `vi.json`:
```powershell
node mods\sotf-viet-hoa\tools\validate-vi.js
```
Python có sẵn (cho Blender/ảnh sách): `%USERPROFILE%\.gemini\antigravity\plugin_data\cad\venv\Scripts\python.exe` (và Blender 5.3 tại `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`).

## 5. Bẫy kỹ thuật đã gặp & đã giải (để không vấp lại)
- **RedLoader 0.8.6 & SDK:** Nhánh `rewrite` mới khớp DLL 0.8.6. Luôn tra signature thật bằng `Mono.Cecil.dll` trong `_Redloader\net6` (vd: `PowerGenerator` không có `Start`/`Awake`, chỉ có `SetActivePowerGrid`/`Refresh`/`OnDisable`; `InputState` thuộc `TheForest.Utils.InputState`).
- **RedLoader 0.8.6 `SUI` input-lock:** `RegisterNewPanel(id, true)` dưới `SUIViewport` đang bật sẽ chạy `InputActionMapState.OnEnable()` khi `_applyState == Locked`, làm kẹt phím sau khi đóng bảng → luôn dùng `CoreUi.CreateSafePanel`.
- **SUI layout & thanh HUD:** `RegisterNewPanel` mặc định không có `LayoutGroup` → bắt buộc gắn `.Vertical(0).LayoutChildAlignment(TextAnchor.MiddleCenter).ChildControl(true, true).ChildExpand(true, true)` nếu không chữ `SLabel` sẽ rơi ra ngoài khung nền đen xuống mép dưới màn hình. Trong hàng ngang `SHorizontal`, khóa cột cố định bằng `.MWidth(w).PWidth(w).FlexWidth(0)` và chữ xuống dòng bằng `.Wrap(true).MWidth(0).PWidth(0)`.
- **RedLoader 0.8.6 `AsPrefab` (`PrefabComponentEnabler`):** `CustomBlueprintManager` tạo `PrefabComponentEnabler` có nguy cơ mất tham chiếu khi IL2CPP GC (crash ~42 GB) hoặc khiến clone bị tắt (`enabled=false`). Luôn dùng `CoreBlueprintHelper.FixPrefabActivation` (xóa `PrefabComponentEnabler`, đặt dưới kệ ẩn `DontDestroyOnLoad` `SetActive(false)`, giữ prefab `SetActive(true)` + `.enabled = true`).
- **Sách Blueprint (`BlueprintBookController`):**
  - Đọc tên món ở `LocalizationTools.ItemsTable`, **và** `CustomBlueprintManager.CreateBookPage` tự gọi `InitRecipeLocalization` ghi đè `_localizationId` → phải gán lại `recipe._localizationId` & tên tiếng Việt **cả trước và sau** `CreateBookPage`, đồng thời hook `LocalizationSettings.InvokeSelectedLocaleChanged` để không mất tên khi đổi ngôn ngữ.
  - Ảnh `_pageImage` chuẩn `1024×1024`, phần hiện trên sách nằm bên trái `~692×1024`; luôn ghép icon thật lúc chạy bằng `ItemTools.GetIcon` với `GL.Clear(true, true, clear)` trên `RenderTexture` tạm để không dính rác alpha.
- **IL2CPP wrappers (`sotf-mods/05-il2cpp-gotchas.md`):** Không so `a != b` hay dùng `HashSet<T>` trên wrapper Unity/game (luôn so `GetInstanceID()` hoặc `.Pointer`). Khi gọi `PlaceStructureNode` từ code ngoài placement mode phải lưu/khôi phục `Sons.Input.InputSystem.GetState(TheForest.Utils.InputState.StructureCrafting)`.
- **Harmony vào hàm rất ngắn của game:** patch `PowerGenerator.SetActivePowerGrid`/`Refresh`/`OnDisable` làm game văng khoảng 6 giây sau khi nạp mod (`GameAssembly.dll+0x504eb6`), log chỉ dừng ở `Loading resources took 0ms`. Build sạch không phát hiện được, nên sau mỗi patch mới phải mở game một lần. Dò lỗi nhanh bằng cách chỉ bật từng mod.
- **Harness:** coroutine của RedLoader ném lỗi thì tắt im lặng, không ghi log. Chạy qua `Pump()` như trong `Phase35TestHarness` để thấy lỗi.
- **Co-op & Save (`sotf-mods/07-multiplayer.md`):**
  - Client co-op cũng serialize mọi `ICustomSaveable` vào save cá nhân → luôn trả rỗng ở `Save()` và `return;` ở `Load()` khi `BoltNetwork.isClient`.
  - Gói tin `SonsSdk.Networking.Packets` là UDP thô (giới hạn 2.400 B, không tự gửi lại, xả nhiều gói 1 frame dễ rớt 30%) → luôn retry hello có giới hạn (5 lần/2 giây), chia nhịp gửi qua coroutine và giữ bản vá `SdkPacketLostFix` trong `SotfCore`.
- **Hiệu năng & Harness:** Không bao giờ gọi `FindObjectsOfType` trong `OnUpdate()` hoặc timer (`~135 ms/lần`). Trong harness test: sau `PauseMenu.Open()` phải dùng `WaitForSecondsRealtime` (vì singleplayer dừng `Time.timeScale = 0`); camera chụp riêng phải `CopyFrom(Camera.main)` + copy `HDAdditionalCameraData` để ảnh không bị đen.
- **Mod nhà, phát hành:** bẫy riêng nằm ở skill `sotf-house-designer` và `sotf-release`.
- **Bí mật & file ngoài git:** `room.txt` (`Mods\SotfWoodTv\room.txt`, `mods\sotf-wood-tv\packaging\room.txt`, `UserData\SotfWoodTv.cfg`) và bản trích tiếng Anh gốc `en_paired.json` (ở thư mục scratch ngoài repo) **tuyệt đối không** đưa vào repo, log hay gói công khai.

## 6. Khi xong một việc
1. Đánh dấu trong [project-roadmap.md](project-roadmap.md) kèm ngày, cập nhật [DEVLOG.md](DEVLOG.md) và mục 2–3 của file này.
2. Báo người dùng ngắn gọn: làm được gì, tách rõ **đã thử trong game** / **thử bằng script & build** / **chưa thử**.

## 7. Câu mở đầu để giao việc
> Đọc `sotf-mod-suite\docs\HANDOFF.md` và các file nó dẫn tới, rồi làm việc ở mục 3. Chỉ thử trên bản sao save, không đăng gì lên mạng, báo anh trước khi mở game.
