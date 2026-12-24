# SotfVietHoa

Mod Việt hóa giao diện, vật phẩm, sách bản vẽ, phụ đề, gợi ý và bảng lệnh Kelvin cho *Sons Of The Forest* (RedLoader 0.8.6). **Chạy độc lập, không cần `SotfCore`**, không sửa bất kỳ file gốc nào của game.

## Tính năng
- Ghi đè toàn bộ **1.658 chuỗi** trên **12 bảng** đang hoạt động của game lúc chạy thông qua `LocalizationTools` (`Bindings`, `BlueprintBook`, `Cooking`, `Hints`, `Items`, `Menus`, `MenuTooltips`, `Robby`, `ScreenPrompts`, `SettingsTooltips`, `Subtitles`, `Tutorials`). Chuỗi nào thiếu tự giữ nguyên tiếng Anh.
- Tự động tạo phông dự phòng tiếng Việt động (TMP `SDFAA` từ `Segoe UI` Regular/Bold của Windows, fallback `Arial`, hoặc file `.ttf` tự chọn trong `UserData\SotfVietHoa.cfg`) gắn vào `TMP_Settings` và toàn bộ `TMP_FontAsset` đã nạp để mọi dấu tiếng Việt (`Ặ, Ễ, Ữ, Ợ, Đ...`) hiển thị sắc nét không bị ô vuông.
- Cho phép bật/tắt tiếng Việt trong mục **MODS → SotfVietHoa** (`UserData\SotfVietHoa.cfg`) và hỗ trợ ghi đè bản dịch tùy chỉnh tại `UserData\SotfVietHoa\vi_override.json`.
- Không đưa bản trích văn bản tiếng Anh gốc của game lên repo; bảng thuật ngữ nằm ở [docs/glossary.md](docs/glossary.md).

## Tình trạng kiểm thử (v0.1.0)
- **Đã kiểm chứng bằng script:** `node tools/validate-vi.js` đạt `1658/1658` khóa (`missing=0`, `empty=0`, `tokenErrors=0`), build Release 0 cảnh báo, 0 lỗi, 0 rò rỉ đường dẫn/tên máy.
- **Đã thử trong game (`phase35_run3`, 1920×1080, 0 lỗi):** nạp thành công `segoeui.ttf` + `segoeuib.ttf`, gắn vào `23 TMP_FontAsset`, ghi đè `1.598` chuỗi khác tiếng Anh (`SINGLE_PLAYER='Chơi đơn'`, `STICK='Cành cây'`, `FOLLOW_ME='ĐI THEO TÔI'`); ảnh chụp [docs/viethoa_pause_menu.png](docs/viethoa_pause_menu.png) xác nhận Pause Menu (`QUAY LẠI`, `TÙY CHỌN`, `MODS`, `THOÁT`), HUD, sách blueprint và dải dấu `Ặ Ễ Ữ Ợ Đ` không có ô vuông; FPS 1080p khi tải đủ 6 mod đạt `avg=11,60 ms / p99=19,71 ms`.
- **Chưa thử:** chơi liên tục 30 phút qua toàn bộ màn hội thoại, túi đồ, cài đặt và bật/tắt nóng tiếng Việt trong RedLoader Mod Settings (giữ `ready: false` trong `launcher/mods.json` cho đến khi kiểm tra xong).

## Cài và gỡ
- Cài qua launcher `SotfMods.exe` hoặc chép `Mods\SotfVietHoa.dll` + `Mods\SotfVietHoa\manifest.json`.
- Gỡ mod: xóa 2 file trên là game quay lại nguyên bản 100%, không đụng file save.
