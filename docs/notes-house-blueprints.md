> Bản chép ngày 24/12/2026 từ ghi chú của phiên làm mod nhà. Nói về cách game xử lý công trình, dùng được cho mod khác.

# sotf-house-blueprints: ghi chú bàn giao
- Dự án: sotf-house-blueprints (README.md đủ chi tiết). Phím F11 / Shift+F11. Mã công thức 770100, 770110 (bolt 770099, 770109).
- Free-form (cabin gốc) tốt hơn glTF/ScrewStructure của RedLoader: khối thường của game, có va chạm, lưu gốc, còn nguyên khi gỡ mod.
- Hàm game hữu ích: RuntimeStructureDatabase.ExportToSaveData / TryImportGhostPrefabFromSaveData; StructureCraftingNode._craftingIngredientLinks là các GIAI ĐOẠN, nhận vật liệu đúng thứ tự; save chỉ ghi recipe id + tổng số món.
- Bản vẽ dở mất nếu lưu khi không có mod. Nhà xong thì không.
- Thử tự động dùng lại được cho mod khác: tools\run-game-test.ps1 (chờ GAME_LOCK, bản sao save 0999000001, `pwsh`), tools\HouseTestHarness (chụp ảnh bằng camera riêng: phải copy HDAdditionalCameraData, nếu không ảnh đen).
- Đặt bằng tay: game từ chối chỗ đặt nếu BoxCollider của node chạm TerrainCollider; GroundOffsetProvider hạ node xuống 0,22 m trên đất phẳng, nên đáy box phải >= mặt sàn (0,45). Harness mode `aim` (Aim.cs) ngắm bằng CamRotator thật và liệt kê vật chặn (`Why`).
- Bản thử "xây theo phần" (24/12/2026, harness mode stack/stack2, tools/design/modules.js): sàn NxM và tầng NxM (cột, dầm, sàn, cầu thang) chồng 3 tầng, lưu/mở lại đủ khối; 8x8 ô cũng xây được. Sau khi tầng trên xong phải nối lại liên kết giữa hai phần bằng SetStructureAtDir (danh sách Joint*.txt), nếu không cột tầng trên bị coi là không có gì đỡ. Đổi cỡ ghost 5-41 ms. Ngắm bằng cơ chế game lên sàn có sẵn bị từ chối (không có neo đất) nên mod phải tự tính vị trí. Hàng rào gốc = nhiều node cỡ cố định dọc theo đường.
- v0.2.0 (24/12/2026): trợ lý thiết kế đã xong bản chơi thử: F11 kéo sàn tới 8x8 ô, nhìn vào sàn để lên tầng, cầu thang giữa nhà quay đầu so le, đuốc gốc của game. Hai nhà mẫu ẩn. Gói dist/SotfHouseBlueprints_v0.2.0.zip. Chưa cài vào game, chưa đưa lên launcher, chưa thử co-op.
