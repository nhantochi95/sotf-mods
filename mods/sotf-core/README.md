# SotfCore

Nền tảng dùng chung cho toàn bộ bộ mod `sotf-mod-suite` (*Sons Of The Forest*, RedLoader 0.8.6).

## Tính năng
1. **Bảng điều khiển chung (`F6`, đổi phím được):** gom mọi mod đã cài vào một cửa sổ duy nhất có thanh chọn mục bên trái (TV xem chung, Giáng Sinh, Nhà gỗ, Trang trí Noel, Phím tắt & Bản mod).
2. **Quản lý phím tắt (`Core.Hotkey`):** lưu trong `UserData\SotfCore.cfg`, tự báo khi trùng phím, tự bỏ qua khi đang mở console hoặc đang gõ chữ, hỗ trợ đổi phím trực tiếp trong game.
3. **Mạng & kiểm tra bản co-op (`CoreNet`):** gói `Packets.NetEvent` kèm kiểm tra phiên bản mod giữa chủ phòng và khách khi vào phòng (từ 0.2.0: khách bị khóa mod mà chủ phòng thiếu hoặc khác bản, `Core.BlockReason`), đăng ký prefab sớm cho khách đang tải (`CoreBlueprintHelper.RegisterNetworkRange`), khung gợi ý và thông báo chung (`CoreHud`) + bản vá `BoltConnection.PacketLost` tránh lỗi log `NullReferenceException`.
4. **Trợ giúp dùng chung:** khối dựng giao diện SUI an toàn (vá lỗi khóa kẹt phím `RegisterNewPanel` trên RedLoader 0.8.6) và kệ prefab cho đồ blueprint cách B (`CoreBlueprintHelper`).

## Trạng thái kiểm chứng (24/12/2026)
- **Đã thử trong game (`suite_run2`, chơi đơn 1920×1080 trên bản sao save `0999000004`, 0 lỗi log, `Real saves unchanged.`):** nạp đủ 5 mod (`SotfCore` 0.1.0, `SotfWoodTv` 1.5.0, `SotfChristmas` 0.3.0, `SotfHouseBlueprints` 0.3.0, `SotfDecor` 0.2.1), chụp kiểm tra đủ 5 tab (`docs/tab_1_tv.png` … `docs/tab_5_core_settings.png`), đóng bảng xác nhận `LockedAfter=False` & `MenuAfter=False` (không kẹt phím SUI), công cụ nhà gỗ bật/tắt OK, phát hiện & xóa trùng phím tắt OK, FPS idle 5 mod `avg = 12,23 ms, p99 = 16,88 ms`.
- **Đã thử bằng script / build:** Build Release `0 cảnh báo, 0 lỗi`, `DebugType=none` (0 lộ đường dẫn/username trong DLL), đóng gói sạch cùng `SotfMods.exe` v1.1.0 (`publish.ps1 -All`, 29/29 unit test launcher).
- **Chưa thử:** Co-op 2 máy thật (kiểm tra phiên bản `SotfCore_Ver_v2`, khóa mod, đăng ký prefab sớm & `BoltConnection.PacketLost` khi mất gói thực tế) và bấm tay từng nút trên giao diện mới.
