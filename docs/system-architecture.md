# Kiến trúc

```
SotfMods.exe (launcher)          cài / cập nhật / gỡ, đọc catalog
        │ chép DLL
        ▼
RedLoader ─ SotfCore.dll         bảng chung, phím, mã, đồ blueprint, gói tin
              ├─ SotfDecor.dll    đồ trang trí (Noel là bộ đầu tiên)
              ├─ SotfWoodTv.dll   TV
              ├─ SotfHouseBlueprints.dll
              ├─ SotfChristmas.dll  không khí: tuyết, nhạc
              └─ SotfVietHoa.dll  chạy độc lập, không cần Core
```

Chỉ `SotfCore` được dùng chung. Hai mod con không gọi thẳng nhau.

## SotfCore: chỉ có bốn phần
Chỉ đưa vào Core thứ đã có ít nhất hai mod dùng.
1. **Bảng chung:** `Core.AddPage(tên, hàm dựng trang)`. Một phím mở, có danh sách mục bên trái.
2. **Phím:** `Core.Hotkey(tên, phím mặc định)`. Báo trùng, cho đổi phím, bỏ qua khi đang gõ chữ.
3. **Đồ xây được:** `Core.AddBuildable(...)`, mô tả bên dưới.
4. **Gói tin:** bọc `SonsSdk.Networking.Packets`, kèm kiểm tra bản mod của hai bên lúc vào phòng.

Mod con khai `"dependencies": ["SotfCore"]` trong `manifest.json`. Launcher cần thêm trường `requires` để tự cài Core. Gỡ Core chỉ khi không mod nào cần.

## Hai cách làm đồ xây được

| | A. Khối thường của game | B. Prefab riêng |
|---|---|---|
| Dùng cho | Nhà, tường, mái, cầu thang | Cây thông, hộp quà, TV |
| Hàm chính | `RuntimeStructureDatabase.TryImportGhostPrefabFromSaveData` | `CustomBlueprintManager.TryRegister`, `CreateBookPage` |
| Nguyên liệu | Theo từng khối | Mỗi mesh là một món nguyên liệu |
| Xây xong rồi gỡ mod | Nhà còn nguyên (đã thử) | Mất cả đồ xong lẫn bản vẽ dở nếu mở & lưu save khi thiếu mod (đã thử 24/12/2026) |
| Ví dụ có sẵn | `sotf-house-blueprints/SotfHouseBlueprints/House.cs` | `sotf-decor/SotfDecor/DecorBlueprints.cs` |

### Cách B, từng bước
1. Dựng model trong Blender, xuất `.glb`, để trong `Mods\<TênMod>\` và nạp bằng `GLTFSceneImporter` như `LoadGltfObjectsFromDirectory` của SDK làm. Asset bundle phải đóng đúng bản Unity 2022.2.16; máy này chỉ có 2022.3.62 và 6000.3.4, nên ưu tiên `.glb`. Mỗi phần xây riêng là một mesh. Gốc tọa độ ở đáy, 1 đơn vị = 1 mét.
2. Gắn `StructureCraftingNodeIngredient` lên từng mesh, đặt `_itemId` theo công thức.
3. `CustomBlueprintManager.TryRegister(new(prefab, recipeId, tên))` trong lúc SDK khởi tạo.
4. SDK tự tạo bản vẽ và công trình xong lúc vào thế giới. Mỗi mã công thức dùng **hai** mã mạng: `id` cho đồ xong, `id - 1` cho bản vẽ.
5. `CreateBookPage(món trên, món dưới, ảnh nền)`: một trang sách chứa hai món.
6. Gắn phần tương tác (đèn, nút E, âm thanh) sau khi có `OnCraftingNodeCreated` hoặc bằng component trên prefab xong.

Rủi ro và bẫy đã kiểm chứng (24/12/2026 ở `SotfDecor` 0.1.0):
- *Signs* từng làm văng game khi đặt bản vẽ; *Fancy* có người báo thấy trong sách nhưng không đặt được.
- Đừng thả `.glb` vào `Mods\Blueprints`: SDK sẽ tự nạp và tự đặt mã theo tên file, ta mất quyền kiểm soát mã.
- **Lỗi RedLoader 0.8.6 (`AsPrefab` / `PrefabComponentEnabler`):** `CreateCraftingNode` và `PrepareBuiltStructure` tắt `StructureCraftingNode` / `ScrewStructure` rồi gắn `PrefabComponentEnabler` dùng `Il2CppReferenceField` (không được Unity serialize khi clone), khiến mọi bản vẽ và đồ xong sinh ra đều bị tắt component → không hiện ghost và không lưu vào save. **Cách sửa đã kiểm chứng:** trong `OnCraftingNodeCreated`, hủy `PrefabComponentEnabler`, đặt cả `craftingNode` lẫn `_builtPrefab` làm con của một `GameObject` kệ ẩn (`SetActive(false)` + `DontDestroyOnLoad`), rồi bật lại `SetActive(true)` và `.enabled = true`.
- **Bảng chữ trang sách:** `CustomBlueprintManager.InitRecipeLocalization` ghi vào `BlueprintBookTable`, nhưng `BlueprintBookController.GetTranslation` thực tế đọc `LocalizationTools.ItemsTable` (`"Items"`). Phải ghi tên tiếng Việt và tiêu đề trang vào `ItemsTable` (và giữ `BlueprintBookTable` cho chắc). Phông Roboto của sách hiện đủ dấu tiếng Việt.
- **Ảnh trang sách `_pageImage`:** kích thước chuẩn `1024×1024`; mặt trang nhìn thấy chỉ lấy phần bên trái `~692×1024` (`u ∈ [0..0.676]`). Thanh tiêu đề trên cùng, icon nguyên liệu và 2 nút chuyển trang ở đáy nằm trong ảnh `_pageImage` (chữ trắng của game đè lên trên).
- **Collider & mặt đặt:** SDK kế thừa prefab từ công thức `25` (Lean-To) có `GroundOffsetProvider` rộng và `BoxCollider` mặc định. Phải thay neo đất theo kích thước thật, nâng đáy `BoxCollider` của bản vẽ lên trên `y = 0` (+0,25–0,35 m) để không bị đất chặn, sao cài đặt đặt trong nhà (ví dụ `PlanterFloorRecipe`) và xóa `StructureGhostSwapper` thừa khỏi `_builtPrefab`.
- **Phá công trình:** `ScrewStructureDestruction` mặc định phá được nhưng không tự rơi lại nguyên liệu; cần hook `DestroyStructure` và `ScrewStructureManager.RegisterDestroyed` (chỉ chạy ở `BoltNetwork.isServerOrNotRunning`) gọi `ScrewStructureDestruction.SpawnItemsWorker` để trả nguyên liệu hợp lý.
- **Chống trùng trang khi vào thế giới lần hai:** kiểm tra `BlueprintBookController._pages._pages` theo `_id` trước khi gọi `CreateBookPage`.

### Item cầm trong túi
`ItemTools.CreateAndRegisterItem` cộng `ItemBuilder` (`AddInventoryItem`, `AddIngredientItem`, `SetupHeld`, `SetupPickup`, `Recipe`). Tốn công hơn cách B vì phải chọn chỗ trong ba lô và trên thảm chế tạo. Chỉ làm item khi món đó cần cầm trên tay.

## Mạng
- Máy chủ phòng quyết định trạng thái. Máy khách gửi yêu cầu, chủ phòng phát lại cho mọi người.
- Vị trí đồ do game đồng bộ, không tự gửi.
- Gói tin chỉ mang lệnh nhỏ: TV số mấy, link, phát/dừng, mốc thời gian. Không gửi hình hay file.
- Người vào sau hỏi trạng thái; chủ phòng trả lời.
- Khách hỏi danh sách mod của chủ phòng. Mod nào chủ phòng thiếu hoặc khác bản thì khóa đặt bản vẽ và tương tác ở máy khách (`Core.AllowOrTell`). Mod chỉ hình ảnh, âm thanh đăng ký `needsHost: false`.
- Mod có mã prefab riêng phải gọi `CoreBlueprintHelper.RegisterNetworkRange`, vì khách có thể nhận công trình khi còn đang tải và Bolt sẽ ngắt kết nối nếu gặp mã lạ.
- Yêu cầu có món đồ của người chơi: có mã, gửi lại tới khi được trả lời, chủ phòng chỉ chạy một lần, từ chối thì trả lại món (`GiftTransactions.cs`).
- Chủ phòng chỉ nhận yêu cầu về đồ có thật ở vị trí đó.
- Dữ liệu nhận về là không đáng tin: kiểm tra độ dài, giới hạn tần suất, link TV vẫn đi qua bộ kiểm tra hiện có trong `MediaSource.cs`.

## Gợi ý trên màn hình
Mọi mod dùng `CoreHud.SetPrompt` và `CoreHud.Toast`. Không tự tạo khung riêng.

## Lưu
- Đồ đã xây: game lưu.
- Trạng thái thêm (link TV cuối, màu đèn): `SonsSaveTools.Register` với `ICustomSaveable<T>`.
- Cài đặt cá nhân (âm lượng, phím): `UserData\<Mod>.cfg`.

## Hiệu năng
- Mục tiêu: tổng cả bộ thêm không quá 1 ms mỗi khung hình ở 1080p trên máy anh.
- Đèn trang trí không đổ bóng, tắt khi xa, giới hạn số đèn thật cùng lúc. Phần còn lại dùng vật liệu tự sáng.
- Không quét toàn cảnh mỗi khung hình. Quét thưa hoặc dùng sự kiện.

## Thêm một mod mới
1. Xin mã và phím trong `registry.md`.
2. Tạo dự án theo mẫu của `sotf-christmas` (nhỏ, sạch nhất).
3. Đăng ký trang trong bảng chung.
4. Thêm mục vào `sotf-mod-launcher/mods.json`, để `"ready": false`.
5. Thêm bài thử vào `run-game-test.ps1`.
6. Đủ điều kiện "xong" trong `AGENTS.md` thì hỏi người dùng để chuyển `ready: true`.
