# Nhật ký Phát triển (DEVLOG) — SotfWoodTv

Tài liệu ghi lại toàn bộ quá trình khảo sát, xây dựng, kiểm thử và sửa lỗi dự án **SotfWoodTv** (mod TV YouTube & đồng bộ Co-op cho *Sons Of The Forest*).

---

## Ngày 2026-12-23 — Khởi tạo & các bản từ `v1.0.0` đến `v1.3.2`

### Giai đoạn 0: Khảo sát môi trường & kiến trúc
- Kiểm tra máy: game cài tại `D:\SteamLibrary\steamapps\common\Sons Of The Forest` (Unity `2022.2.16f1` IL2CPP), chưa cài mod loader; máy có sẵn `.NET SDK 8.0.428`, `.NET Desktop Runtime 6.0.36`, `ffmpeg 9.1`, `yt-dlp 2026.10.26`, `deno`.
- Xác nhận hệ sinh thái mod ổn định nhất cho SOTF là **RedLoader 0.8.6** (`ToniMacaroni/RedLoader`), đồng thời đọc trực tiếp source `SonsSdk` để tránh sai lệch API:
  - Phát hiện `[DebugCommand]` yêu cầu **instance method** (khác thông tin sai trên web ghi `static`).
  - Phát hiện `SonsSdk.SoundTools` phơi trực tiếp `FMODCustom.System` hỗ trợ **âm thanh 3D spatial**, và tránh lỗi Doppler trong `SoundPlayer.cs` bằng `Audio3dAttributes.FromPosition(pos)` (vận tốc bằng `0`).
- Khai báo dự án mới tại `sotf-wood-tv` và thêm mục lục vào `WORKSPACE_INDEX.md`.

### `v1.0.0` — Bản MVP đầu tiên (chạy Console `F1` phía Client)
- Cài **RedLoader 0.8.6** sạch vào thư mục game (chỉ thêm 4 mục mới `_Redloader`, `Mods`, `doorstop_config.ini`, `version.dll`).
- Xây dựng kiến trúc tách rời:
  - `MediaEngine.cs`: tải video bằng `yt-dlp`, tách âm `.wav` stereo 44.1kHz và giải mã pipe RGB24 `vflip` bằng `ffmpeg`.
  - `TvScreenObject.cs`: tạo viền TV (`BezelCube`) + mặt chiếu (`ScreenQuad`, shader `HDRP/Unlit`) + kênh âm thanh 3D FMOD đồng bộ khung hình theo `channel.getPosition`.
  - `SotfWoodTv.cs`: đặt TV theo raycast (hoặc lơ lửng trước mặt 2.8m nếu nhìn xuyên qua khung gỗ rỗng).
- **Lỗi gặp & đã sửa:**
  - *YouTube format `18` trả lỗi không khả dụng:* chạy test thật `MediaSmokeTest` phát hiện format 18 lỗi → đổi sang `bv*[height<=480][ext=mp4]+ba[ext=m4a]/bv*[height<=480]+ba/b[height<=480]/b` + `--merge-output-format mkv`.
  - *Lỗi compile khi đối chiếu `_Redloader\Game\*.dll`:* đổi reference `FMODUnity` → `FMOD.Unity.dll`, dùng `FMODCustom.RESULT.OK`, sửa chữ ký `protected override void OnApplicationQuit()`.
- **Kết quả:** Game nạp `Loaded 1 Mods`, đăng ký đủ 9 lệnh `tv*`, nhưng khi nhấn Enter trong `F1` ở chế độ Multiplayer Client thì `DebugConsole` gốc không gọi callback mod.

### `v1.1.0` — Bảng điều khiển `SUI` (`F8`), Dán nhanh (`F9`) & Harmony Hook `F1`
- Soi `TheForest.DebugConsole` bằng `Mono.Cecil` (`tools/InspectApi`), phát hiện cơ chế xử lý input có thể chặn trên client hoặc đổi chữ thường làm hỏng ID YouTube phân biệt hoa/thường (`jNQXAC9IVRw`).
- Thêm Harmony Prefix vào `DebugConsole.HandleConsoleInput` riêng cho lệnh `tv`/`tv_*`.
- Thêm phím tắt **`F9`** (đọc `GUIUtility.systemCopyBuffer` → gắn TV & phát ngay) và bảng **`F8`** (`SotfWoodTvUi.cs` dùng RedLoader `SUI`).
- **Kết quả test thật trong game:** TV xuất hiện đúng vị trí trong nhà gỗ, hiển thị nét căng video YouTube **Vintage Christmas Jazz** đúng chiều, đúng tỷ lệ 16:9, shader `HDRP/Unlit` không lỗi.

### `v1.2.0` — Đồng bộ Co-op 2 máy (`felinaa` / `Phour`) & Gói cài 1-click
- Viết `TvSyncClient.cs` đồng bộ tọa độ, hướng mặt, kích thước, URL YouTube, trạng thái `play`/`started`/`transform`/`pause`/`resume`/`stop`/`remove`/`sync_req` qua `https://ntfy.sh` với phòng mặc định `sotf-tv-felinaa-4f92a7`.
- Bổ sung `-ss` trong `MediaEngine` và `SeekAudioMs` trong `TvScreenObject` để người tải chậm hơn tự tua khớp mốc thời gian; thêm màn hình chờ đen `SetIdleScreenBlack()` và phím **`F10`** xóa nhanh.
- Đóng gói `dist\SotfWoodTv_Friend_Pack.zip` (~36.1 MB) gồm RedLoader + Mod + `INSTALL.bat` + `UNINSTALL.bat`.
- **Lỗi gặp trên máy bạn (qua video Google Drive `Recording 2026-12-23 231641.mp4`) & đã sửa:**
  - `INSTALL.bat` bị đóng phụt sau 1 giây do lỗi thoát ký tự chuỗi nhiều dòng `powershell -Command ^` → tách hẳn sang `install.ps1` / `uninstall.ps1` có `try/catch`, kiểm cú pháp 0 lỗi, test dry-run thành công và nén lại zip.

### `v1.2.1` — Sửa lỗi thiếu `yt-dlp` trên máy bạn (`Mods\SotfWoodTv\bin\`)
- **Kiểm chứng thực tế:** Đồng bộ 2 máy **ăn ngay phát đầu** (máy bạn lập tức hiện `ĐANG TẢI VIDEO CHO TV...`), nhưng báo lỗi `trying to start process 'yt-dlp'` do máy bạn chưa có `yt-dlp` trong `PATH` / `WinGet\Links`.
- Nâng cấp `MediaEngine.ResolveExecutable` ưu tiên thư mục nội bộ `Mods\SotfWoodTv\bin\` + quét cả `WinGet\Packages` + tự nạp `PATH` cho tiến trình con (để `yt-dlp` tự thấy `deno.exe` và `ffmpeg.exe`).
- Tạo gói vá nhẹ `SotfWoodTv_Fix_Tools_v1.2.1.zip` (~35 KB) dùng `curl.exe` tải thẳng bản portable `yt-dlp.exe`, `ffmpeg.exe`, `deno.exe` vào `Mods\SotfWoodTv\bin\` không phụ thuộc `winget`.

### `v1.2.2` — Thiết kế lại giao diện bảng điều khiển
- Qua ảnh chụp trong game phát hiện 4 lỗi UI: `SButton` không có khung nền, nút `Tắt` tràn lề phải, ký tự `↺`/`↻` bị lỗi font ô vuông `□`, dòng trạng thái bị dính sát tiêu đề.
- Viết lại `SotfWoodTvUi.cs` dùng `SBgButton` bo góc có màu ngữ nghĩa (xanh lá/xanh dương/cam/đỏ/xám), lưới `ChildControl` + `FlexWidth` vừa khít `640×560`, hiển thị số mét và % âm lượng trực tiếp, đổi sang `Xoay -10°` / `Xoay +10°`, thêm nút `X` góc phải.

### `v1.3.0` & `v1.3.1` — Khắc phục `HTTP 429`, chặn link rác, đổi phím không đụng game
- Soi `Latest.log` và ảnh màn hình mới của bạn phát hiện 4 vấn đề lớn:
  1. **Mất đồng bộ 2 chiều do `HTTP 429 Too Many Requests`:** polling `ntfy.sh` mỗi `1.2s` vượt hạn mức IP → viết lại `TvSyncClient.cs` dùng **1 kết nối stream push NDJSON liên tục** (`GET /<room>/json`, 0 polling, trễ ~53–67 ms).
  2. **Lỗi `Unsupported URL: https://discord.com/channels/...`:** do clipboard đang là link Discord → thêm `ValidateAndNormalizeSource` chặn link không phải video **trước khi** tạo TV hoặc broadcast, chuẩn hóa bỏ `&list=RD...`, thêm `--match-filter "!is_live"`.
  3. **Đụng phím debug gốc của game (`CannibalVillage` / `Cannibal 979` góc trái):** `F8`/`F9` trùng hotkey Vail overlay của game khi bật RedLoader → đổi sang **`F6` (menu)**, **`F7` (dán & phát)**, **`F10` (xóa)**, thêm nút **Lặp lại video** (`LoopEnabled`).
  4. **`PrepareTexture` trả sớm không gắn lại texture:** sửa luôn gọi `BindTextureToMaterial`.

### `v1.3.2` — Audit sâu toàn bộ mã nguồn (7 lỗi ẩn về hình, FPS, bộ nhớ & đồng bộ)
Rà soát từng dòng cả 5 file C# và xử lý triệt để:
1. **Nguyên nhân thật gây màn hình đen ngay phát đầu:** `StartAudio3D()` gọi `StopAudio()` → `SetIdleScreenBlack()` ngay sau `PrepareTexture()` làm xóa texture thành đen → thêm tham số `StopAudio(darkenScreen: false)` và đảo thứ tự bật âm trước, gắn texture sau.
2. **Triệt tiêu rác bộ nhớ IL2CPP (~16 MB/s → 0 B/s):** chuyển `UploadFrame` sang `Texture2D.LoadRawTextureData(IntPtr, int)` dùng `GCHandle.Alloc(..., Pinned)`, tránh tụt FPS/giật khi xem lâu.
3. **Chống rò rỉ VRAM & tiếng "bụp" FMOD:** lưu và hủy `_bezelMaterial` trong `DestroyAll()`; mở kênh FMOD ở trạng thái `paused = true` rồi mới chỉnh 3D/volume/seek trước khi unpause.
4. **Chống treo `ffmpeg` ở video dài:** gọi `proc.BeginErrorReadLine()` để xả buffer stderr bất đồng bộ.
5. **Chống lệch giờ Windows giữa 2 máy:** chuyển đồng bộ thời gian sang `Stopwatch` đơn điệu cục bộ (`seekMs + thời gian trôi từ lúc nhận tin`), không phụ thuộc đồng hồ hệ thống 2 máy.
6. **Chống race condition:** thêm `_sessionCounter` chặn callback tải cũ ghi đè video mới; gửi `sync_req` trong callback `onConnected` sau khi SSE thực sự mở; khóa `F7`/`F10` khi đang mở console `F1` hoặc menu `F6`; dọn TV khi unload `SonsMain` hoặc về `Title`.
7. **Bảo vệ cache:** chạy `CleanupOldCache` sau khi chọn video và chừa file đang dùng.

- **Kiểm chứng v1.3.2:**
  - `dotnet build SotfWoodTv.csproj -c Release`: **0 Warning, 0 Error**.
  - `SyncSmokeTest`: chặn link Discord OK, chuẩn hóa YouTube Mix OK, SSE push 2 peer `67 ms`, `echoA=False` → **PASS**.
  - `MediaSmokeTest`: tải YouTube thật + tách `.wav` + giải mã `ffmpeg` 10 frame RGB24 (`691200` byte/frame), `0` tiến trình sót → **PASS**.
  - Đóng gói `dist\SotfWoodTv_Update_v1.3.2.zip` (**40.5 KB**), kiểm cú pháp `fix_tools.ps1` **0 lỗi**.

---

## Việc đang chờ / Ghi chú cho phiên tới
- **Máy anh:** đã chép sẵn **`SotfWoodTv v1.3.2`** vào `D:\SteamLibrary\steamapps\common\Sons Of The Forest\Mods\` (00:05 ngày 2026-12-24).
- **Máy bạn (`felinaa`):** gửi `dist\SotfWoodTv_Update_v1.3.2.zip`, tắt game, chạy `FIX_TOOLS.bat` để cả 2 máy cùng chạy `v1.3.2` (test thực tế 2 máy chưa chạy).
- **Ý tưởng nâng cấp sau (nếu cần):**
  - Thêm nút **Tua tới/lui ±10s** hoặc thanh tiến trình thời gian trong menu `F6`.
  - Thêm danh sách **Hàng đợi phát nhạc (Playlist/Queue)** trong `F6`.
  - Hỗ trợ lưu vị trí TV theo save để lần sau vào nhà gỗ TV tự hiện lại đúng khung gỗ cũ.

---

## Ngày 2026-12-24: `v1.4.0`

**Lỗi đã sửa (đều tái hiện được trên v1.3.2 bằng test hoặc đọc code):**
- Link chứa dấu nháy chèn được tham số vào yt-dlp; máy khác gửi được đường dẫn file cục bộ.
- Phòng xem chung không mã hóa, mã phòng mặc định nằm trong tài liệu.
- Hủy giữa lúc tách âm thanh để lại WAV cụt và dùng lại mãi (84,7 s của 1800 s); file tải dở bị coi là cache.
- Mất kết nối relay nhưng vẫn báo "đã kết nối", nối lại không lấy trạng thái mới.
- `Friend_Pack.zip` thực ra còn chứa v1.2.0.
- Tiêu đề tiếng Việt bị lỗi chữ; cache không giới hạn dung lượng (đang 2,4 GB).

**Thêm:** tua, phát từ đầu, hàng chờ, dời TV, thanh kéo âm lượng / bề rộng, tạo / chép / dán mã phòng, 2 relay, không đẩy hình lên GPU khi TV ngoài tầm nhìn.

**Kiểm tra:** hai bộ smoke test đạt; chạy thử trong engine thật của game (màn hình chính, không cửa sổ) phát, dừng, tua, lặp, xóa và nhận lệnh từ một máy giả lập qua ntfy.envs.net. Lúc kiểm tra ntfy.sh không vào được từ máy này. Chưa thử trong world thật, chưa thử hai người chơi thật.

---

## Ngày 2026-12-24: `v1.5.0` & `v2.0.0` (Pha 1 + Pha 3 + Audit `sotf-mods`)

### `v1.5.0` — Chuyển vào bộ `sotf-mod-suite` & `SotfCore`
- Chuyển giao diện sang tab **TV xem chung** trong bảng chung `F6` của `SotfCore`, đăng ký phím `F7`/`F10` đổi được qua `Core.Hotkey`, bật `DebugType=none`, kiểm chứng trong `suite_run2` (0 lỗi, 5/5 tab đẹp khít).

### `v2.0.0` — TV thành Blueprint (`B → TV & RẠP`), Nhiều TV, Loa Ngoài & Gói tin game
- **4 mẫu 3D Blender 5.3 + 5 texture PBR** nhúng trong `SotfWoodTv.dll` trên 2 trang sách `TV & RẠP` (`772010–772040`: `TV ĐỂ BÀN`, `TV TREO TƯỜNG`, `MÀN CHIẾU LỚN`, `LOA NGOÀI TV`), ghép icon thật từ `ItemTools.GetIcon`, đặt đa bề mặt (`TvPlacementPatch`, chặn TV treo tường trên đất phẳng), hoàn nguyên liệu phía host (`TvDestructionRefundPatch`).
- **Nhiều TV & tương tác:** `TvWorldManager` quản lý nhiều TV (dùng chung 1 decoder `ffmpeg`), nhìn vào TV bấm `E` mở bảng điều khiển riêng máy đó, `LOA NGOÀI TV` tự tăng `+18 m` tầm nghe 3D trong `18 m`, danh sách phát chung + bỏ phiếu qua bài, lưu trạng thái thế giới (`TvStateStore` `ICustomSaveable`), đồng bộ gói tin game `SotfWoodTv_Net_v1` chạy song song `ntfy`, tùy chọn điện mặt trời (`RequireSolarPower`).
- **Kiểm chứng `phase35_run3` (1920×1080, save `0999000005`, 0 lỗi):** 2 trang sách đủ tên tiếng Việt & icon thật, 4 mẫu 3D rõ nét, chặn TV treo tường trên đất phẳng, loa tăng tầm nghe `35 m → 53 m`, phá loa hoàn `+4` pickup, FPS 1080p khi tải đủ 6 mod `avg=11,60 ms / p99=19,71 ms`.
- **Vá sau test tay & audit `sotf-mods` (19:40, build 0 lỗi, chờ test lại trong game):**
  - Vá thanh gợi ý `[E]` trượt chữ xuống mép dưới màn hình (`.Vertical(0).LayoutChildAlignment(TextAnchor.MiddleCenter)`).
  - Đổi `SotfWoodTv_BuiltScreen` sang mesh `+Z` chuẩn (`ShadowCastingMode.Off`), re-bind `sharedMaterial` + `DontUnloadUnusedAsset` và luôn upload khung hình đầu tiên (`_uploadedFirstFrame`).
  - Thay `FindObjectsOfType<PowerGenerator>()` theo timer bằng cache qua hook `PowerGenerator.SetActivePowerGrid`/`Refresh`/`OnDisable`.
  - Chặn client co-op ghi `TvStateStore.Save()`, thêm hook `LocalizationSettings.InvokeSelectedLocaleChanged` giữ tên sách khi đổi ngôn ngữ.
- **Chưa thử:** kiểm chứng lại màn hình phát YouTube & thanh `[E]` sau bản vá 19:40, đồng bộ gói tin game trên 2 máy thật, và tùy chọn điện mặt trời.
