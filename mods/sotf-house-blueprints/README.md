# SotfHouseBlueprints (v0.4.1)

> Bản 0.4.1 (đã thử chơi đơn; chơi chung 2 máy mới đặt được tầng, chưa thử đủ): chuột giữa đổi chế độ Kéo sàn / Lên tầng, báo rõ sàn còn thiếu gì, máy chủ phòng tự hoàn tất bản vẽ đủ vật liệu mà bị kẹt.
>
> Bản 0.4.0: tự khóa khi chủ phòng thiếu mod hoặc khác bản, dùng khung gợi ý chung. Đã thử chơi đơn, chưa thử trên 2 máy. Luật chơi chung: [docs/multiplayer.md](../../docs/multiplayer.md).

Mod RedLoader cho *Sons Of The Forest*: trợ lý thiết kế nhà gỗ. Kéo sàn cỡ tùy ý, rồi lên thêm tầng có sẵn cột, dầm, sàn và cầu thang. Mod chỉ đặt bản vẽ (ghost trắng), **gỗ do người chơi tự chặt và bỏ vào**. Từ v0.3.0 tích hợp mục **Nhà gỗ** vào bảng chung `F6` và quản lý phím `F11` (đổi được) qua `SotfCore`.

![Bản vẽ tầng trên sàn đã xây](docs/ban-ve-tang.jpg)

## Cách dùng
1. Đốn cây, đứng gần bãi đất tương đối phẳng, bấm `F11`.
2. **Sàn:** nhìn xuống đất, `Q`/`R` để xoay, bấm chuột trái chọn một góc. Nhìn sang góc đối diện để kéo rộng ra (tối đa 8×8 ô, mỗi ô 2,26 m), bấm chuột trái lần nữa để đặt.
3. **Lên tầng:** khi sàn đã xây xong, bấm `F11`, bấm **chuột giữa** để sang chế độ Lên tầng (tự chọn sẵn nếu đang nhìn vào sàn), rồi nhìn vào sàn hoặc đứng lên nó. Bản vẽ tầng tự lấy cỡ của sàn đó, bấm chuột trái để đặt. Xây xong lại nhìn vào sàn mới để lên tầng nữa.
4. Chuột phải: bỏ góc vừa chọn, bấm nữa thì thoát. `F11` cũng thoát.
5. Ghost trắng là đặt được. Đỏ là không được, góc màn hình ghi lý do và số gỗ cần.
6. Bỏ vật liệu như cabin gốc, theo thứ tự. Sàn: dầm → ván. Tầng: cột → dầm và hai cây đỡ cầu thang → ván. Xây dở cứ lưu game, lần sau xây tiếp.
7. Xây xong một tầng, trên cột tự hiện bản vẽ **đuốc treo tường** của game: 3 cái (tầng tới 12 ô) hoặc 5 cái, mỗi cái 1 cành cây + 1 vải. Không thích thì hủy như bản vẽ thường.

| Ví dụ | Khúc gỗ | Tấm ván |
|---|---|---|
| Sàn 4×3 | 23 | 60 |
| Tầng 4×3 | 44 | 59 |
| Sàn 5×4 | 34 | 100 |
| Tầng 5×4 | 65 | 99 |

Cầu thang nằm giữa nhà. Các tầng quay đầu so le trong hai ô cạnh nhau, nên cầu thang tầng trên không rơi vào lỗ của tầng dưới. Lỗ trên trần dài hai ô và không có dầm chắn ngang để đi khỏi cụng đầu (bản một ô đã thử: vướng dầm). Vì vậy sàn phải từ 3×2 ô, hình chữ nhật và lát đủ ô thì mới lên tầng được. Đặt tầng trước, dựng tường và để đồ sau: sàn đã có tường hoặc đồ vật thì bị coi là vướng. Ngược lại, tầng còn dở chiếm cả khoảng trống tới trần, nên đồ đặt trong đó bị đỏ cho tới khi xây xong.

Chưa có: tường, cửa, mái theo cỡ tùy ý. Hiện dựng tay như bình thường.

## Cài và gỡ
- Cần RedLoader 0.8.6. Tắt game, giải nén `dist\SotfHouseBlueprints_v*.zip` vào thư mục game.
- Gỡ: xóa `Mods\SotfHouseBlueprints.dll` và thư mục `Mods\SotfHouseBlueprints`.
- **Phần đã xây xong không bị ảnh hưởng khi gỡ mod**: nó chỉ gồm khúc gỗ, sàn, cầu thang, đuốc thường của game.
- **Hãy xây xong hoặc hủy bản vẽ dở trước khi gỡ**: thiếu mod thì game bỏ qua bản vẽ đó, và chỉ cần lưu lại một lần là nó mất hẳn cùng vật liệu đã bỏ vào.

## Chơi co-op (mới thử một phần, 24/12/2026)
- Đã thấy trên hai máy: đặt sàn, bỏ gỗ, đặt tầng lên sàn. Chưa thử: xây xong hết tầng rồi lưu và mở lại, máy chủ riêng.
- Chủ phòng nên lưu game ngay sau khi đặt hoặc bỏ gỗ.
- Coi như **cả hai máy đều phải cài cùng bản mod**. Bản vẽ được đồng bộ bằng mã công thức, máy không có mod sẽ không biết mã đó.
- Nối liên kết giữa các tầng và đặt bản vẽ đuốc do máy chủ phòng làm.

## Cách hoạt động
- Dùng đúng cơ chế "free form" của cabin gốc. `House.cs` sao công thức Medium Cabin (id 30) và thay ghost bằng thiết kế của mod.
- `Part.cs`: 90 bản vẽ (sàn, tầng, tầng quay đầu; mọi cỡ tới 8×8) được đăng ký mỗi lần vào thế giới, mất khoảng 2 giây lúc nạp. Mã công thức `770200`–`770711` tính từ cỡ. **Không đổi cách tính mã và không đổi thiết kế** sau khi phát hành: save chỉ ghi mã và tổng số món đã bỏ vào.
- `Designer.cs`: ngắm, kéo cỡ, ghost, kiểm tra chỗ đặt. `Finisher.cs`: khi một tầng xong thì nối cột và cầu thang vào dầm bên dưới (game coi như vật được đỡ), rồi đặt bản vẽ đuốc.
- `tools/design/house.js` + `parts.js`: sinh thiết kế (`node parts.js`). `rules.js` và `check.js` so liên kết giữa các khối với công trình gốc của game.
- Hai nhà mẫu đời đầu (`GrandLodge`, `LogHut`, mã `770100` và `770110`) **đang ẩn**: còn file thiết kế để tham khảo, không đăng ký vào game.
- `tools/run-game-test.ps1` + `tools/HouseTestHarness`: thử tự động trong game, chỉ trên **bản sao** save (`pwsh`, không dùng `powershell` 5.1). Bài thử hiện hành: `design`, `design2`; lượt không mod cần build harness với `-p:NoMod=true -o bin/NoMod`. Các mode `aim`, `poc*`, `again` thử hai nhà mẫu, phải đăng ký lại `House.Samples` mới chạy được.

## Đóng gói
`pwsh packaging\build-pack.ps1`. Build thường (`dotnet build SotfHouseBlueprints -c Release`) sẽ chép thẳng vào `Mods`; thêm `-p:DisableCopyToGame=True` để không chép.

## Đã kiểm tra trong game
Trên bản sao save, chơi đơn, RedLoader 0.8.6 (24/12/2026), nhà 5×4 ô:
- Ngắm, chọn góc, kéo cỡ, đặt sàn; lên tầng 2 và tầng 3 theo sàn bên dưới; đặt chồng lên bản vẽ dở thì bị chặn.
- Bản 0.4.1: báo sàn dở còn thiếu gì; bản vẽ đủ vật liệu mà vẫn mở (giả lập bằng script) tự xong sau khoảng 3 giây; nhận sàn khi cầm vũ khí, khi đứng trên sàn nhìn ngang; sàn dở lưu rồi mở lại vẫn còn đúng số gỗ và xây tiếp được.
- Nhân vật thật đi lên và đi xuống cả hai cầu thang không vướng.
- Lưu, mở lại có mod và **không có mod**: đủ 104 khúc dầm, 56 ô sàn, 60 cột, 2 cầu thang, 10 đuốc.
- Khung hình 85–90 fps lúc rảnh, lúc đang kéo và khi đứng cạnh nhà.

## Chưa kiểm tra
- Co-op hai máy, máy chủ riêng.
- Bấm phím, bấm chuột và tự tay vác gỗ: bài thử gọi thẳng các hàm mà những thao tác này gọi.
- Tầng trên cỡ khác 5×4 của thiết kế cuối, sàn do người chơi tự xếp tay, đất dốc.
