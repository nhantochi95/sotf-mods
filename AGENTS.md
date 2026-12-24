# Luật cho AI làm việc trong bộ mod SOTF

Áp dụng cho `sotf-mod-suite`, `sotf-mod-launcher`, `sotf-wood-tv`, `sotf-house-blueprints`, `sotf-christmas`, `sotf-decor` và mod thêm sau. Trả lời người dùng bằng tiếng Việt, ngắn, dễ hiểu.

## Bắt đầu
0. Đọc `docs/HANDOFF.md`: ngữ cảnh, hiện trạng, việc đầu tiên.
1. Đọc `docs/project-roadmap.md`: lấy việc đang ghi ở dòng "Đang ở", trừ khi người dùng giao việc khác.
2. Đọc `docs/system-architecture.md` và README của mod sẽ sửa.
3. Cần mã công thức, mã item, phím hoặc file cấu hình mới: ghi vào `docs/registry.md` **trước** khi dùng.
4. Mục có dấu **[CHƯA THỬ]** là giả thuyết. Thử nhỏ trong game trước khi xây tiếp lên trên.

## Không được
- Đổi mã công thức, mã item hay thiết kế đã phát hành: save và máy bạn chơi dựa vào chúng.
- Thử trên save thật. Dùng bản sao, như `run-game-test.ps1` của hai mod nhà và Giáng Sinh.
- Sửa file gốc của game. Mọi thay đổi làm lúc chạy, trong DLL.
- Để `room.txt` hoặc mã phòng TV vào tài liệu, log, gói công khai.
- Chép mã hay model của mod khác khi chưa có giấy phép cho phép. Được học ý tưởng và cách chơi.
- Đăng lên GitHub hoặc sotf-mods.com khi người dùng chưa nói rõ là đăng gì.
- Mở game hoặc chép DLL vào `Mods` khi phiên khác đang dùng. Khóa dùng chung nằm tại `GAME_LOCK.md` ở gốc repo này (`tools/run-game-test.ps1` tự đọc/ghi và trả về `FREE` trong `finally`).
- Mở game (kể cả chạy bài thử tự động hay mở save demo) khi chưa báo người dùng. Khi mở 2 phiên game liên tiếp (đặc biệt lúc cài `SotfHouseBlueprints`), luôn nghỉ vài giây cho Windows giải phóng commit RAM tránh lỗi `System out of memory`.
- Chép đè DLL vào `Mods` khi `SonsOfTheForest.exe` đang chạy; sau khi chép luôn đối chiếu SHA256.
- Tự vẽ thay thế hoặc đóng gói file ảnh icon item gốc của game vào trang sách blueprint; luôn ghép icon thật lúc chạy bằng `ItemTools.GetIcon(itemId)`.
- Gọi `FindObjectsOfType<ScrewStructure>()` định kỳ trong `OnUpdate()` (gây gai giật `p99 > 70 ms`); luôn bắt sự kiện qua `ScrewStructureManager.Register` hoặc duyệt `ScrewStructureManager._instance._structures`.
- Gắn Harmony patch vào hàm của `PowerGenerator` (`SetActivePowerGrid`, `Refresh`, `OnDisable`): game văng ngay lúc khởi động.

## Môi trường
- Game bản 53951, Unity 2022.2.16f1 IL2CPP, RedLoader 0.8.6, .NET 6.
- Game: `D:\SteamLibrary\steamapps\common\Sons Of The Forest`.
- Tham chiếu SDK: đọc nhánh **`rewrite`** của [ToniMacaroni/RedLoader](https://github.com/ToniMacaroni/RedLoader/tree/rewrite). Nhánh `main` là mã cũ, thiếu `CustomBlueprintManager` và `Packets`.
- Cẩm nang cộng đồng SOTF (MIT): `.agents/skills/sotf-mods/SKILL.md` (tra `INDEX.md`, cookbook API, IL2CPP, Bolt multiplayer, `TypeDump`, `scripts/live`). Khi trùng phạm vi, ưu tiên luật an toàn của `AGENTS.md` và các skill riêng của repo (`sotf-house-designer` cho mod nhà, `sotf-release` khi phát hành, `sotf-custom-blueprint`, `sotf-blender-asset`, `sotf-game-test-harness`).
- Xem hàm có thật trong DLL: nạp `Mono.Cecil.dll` (ở `_Redloader\net6`) bằng `pwsh`, đọc `SonsSdk.dll` và `_Redloader\Game\*.dll`.
- Build không chép vào game: `-p:DisableCopyToGame=True`.

## Một mod xong khi
1. Build 0 cảnh báo, 0 lỗi.
2. Thử trong game trên bản sao save: đặt, xây xong, lưu, mở lại, gỡ.
   - Với mod có trang sách blueprint: kiểm tra qua ảnh chụp trong game rằng khung ảnh khớp viền nâu khi rê chuột (`PageSelectionOutline`), icon nguyên liệu lấy từ game hiển thị rõ, và tên tiếng Việt đủ dấu không bị ô vuông.
   - Với mod có đồ đặt nhiều bề mặt (bàn, thảm, tường, thân cây sống, trần nhà): kiểm tra đặt tương tác thực tế qua ảnh chụp từng loại bề mặt và xác nhận đồ treo tường chặn đúng mặt đất phẳng.
3. Đo thời gian khung hình khi bật và tắt.
4. Mọi thứ cần đồng bộ đã thử với **hai máy thật**. Chưa thử thì để `"ready": false` trong `mods.json` và ghi rõ trong README.
5. Tăng số bản, sửa README, `docs/registry.md` và tình trạng trong roadmap.

Báo cáo phải tách "đã thử trong game", "thử bằng script" và "chưa thử".
