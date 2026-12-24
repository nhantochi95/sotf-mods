# SOTF Mods

**English** · [Tiếng Việt](#tiếng-việt)

Free mods for *Sons Of The Forest* (RedLoader 0.8.6), with a small launcher that installs and updates them. The launcher and the mods are in Vietnamese for now.

![Christmas village](mods/sotf-decor/docs/lang-noel-ngay.jpg)

| Mod | Version | What it does |
|---|---|---|
| [SotfWoodTv](mods/sotf-wood-tv/) | 2.1.0 | Build TVs, a big screen and speakers from the blueprint book, then play YouTube or video files on them |
| [SotfHouseBlueprints](mods/sotf-house-blueprints/) | 0.4.0 | Drag out a log floor of any size (up to 8×8), then add storeys that come with stairs (`F11`) |
| [SotfDecor](mods/sotf-decor/) | 0.3.0 | 14 buildable Christmas decorations: trees, lights, snowman, sled, gifts, a sign you can write on |
| [SotfChristmas](mods/sotf-christmas/) | 0.3.1 | Snow cover, falling snow and Christmas music, on your screen only |
| [SotfVietHoa](mods/sotf-viet-hoa/) | 0.1.0 | Vietnamese translation of the game |
| [SotfCore](mods/sotf-core/) | 0.2.0 | Shared `F6` panel and hotkeys, needed by the others except SotfVietHoa |

### Status

- Tested in the game in single player, on copies of saves.
- **Not tested yet: co-op on two real PCs.** Everyone in a room should have the same mods and versions.
- Not tested yet: a long session with the Vietnamese translation, and a real YouTube link on the buildable TVs.

### Download

**[Download SotfMods.exe](https://github.com/nhantochi95/sotf-mods/releases/latest/download/SotfMods.exe)**, open it and press **Cài tất cả** (install all). Close the game first. The file is not code-signed, so Windows may show a warning.

### The launcher

`SotfMods.exe` is one small file for Windows 10/11. It finds the game, installs RedLoader and the mods you pick, updates itself and your mods when you open it (this can be turned off), and removes everything cleanly. Every download is checked with SHA-256, and a failed install goes back to how it was. It does not touch your saves, but removing a building mod and then saving the game loses what you built with it; the launcher warns you first.

### Build from source

You need Windows, the .NET SDK, PowerShell 7 and the game with RedLoader 0.8.6 started once. If the game is not in `D:\SteamLibrary`, set its folder first: `$env:GameDir = "C:\...\Sons Of The Forest"`.

```powershell
pwsh launcher/publish.ps1 -All -Pack
```

The result is in `launcher/out/`. `SotfMods_goi.zip` holds the launcher together with all mods for sharing directly.

### Credits

Built on [RedLoader](https://github.com/ToniMacaroni/RedLoader) by Toni Macaroni. The TV uses yt-dlp, FFmpeg and Deno, downloaded from their own sites when you install it. This is a fan project, not connected with Endnight Games.

### License

[MIT](LICENSE). `.agents/skills/sotf-mods` is a community guide with [its own MIT license](.agents/skills/sotf-mods/LICENSE). The game, its text and its images belong to Endnight Games.

---

## Tiếng Việt

[English](#sotf-mods) · **Tiếng Việt**

Bộ mod miễn phí cho *Sons Of The Forest* (RedLoader 0.8.6), kèm launcher nhỏ để cài và cập nhật.

| Mod | Bản | Làm gì |
|---|---|---|
| [SotfWoodTv](mods/sotf-wood-tv/) | 2.1.0 | Xây TV, màn chiếu lớn và loa từ sách bản vẽ, rồi phát YouTube hoặc video |
| [SotfHouseBlueprints](mods/sotf-house-blueprints/) | 0.4.0 | Kéo sàn gỗ cỡ tùy ý (tới 8×8), lên tầng có sẵn cầu thang (`F11`) |
| [SotfDecor](mods/sotf-decor/) | 0.3.0 | 14 món trang trí Noel tự xây: cây thông, dây đèn, người tuyết, xe trượt, hộp quà, biển chữ |
| [SotfChristmas](mods/sotf-christmas/) | 0.3.1 | Tuyết phủ, tuyết rơi và nhạc Giáng Sinh, chỉ hiện trên máy bạn |
| [SotfVietHoa](mods/sotf-viet-hoa/) | 0.1.0 | Dịch game sang tiếng Việt |
| [SotfCore](mods/sotf-core/) | 0.2.0 | Bảng chung `F6` và phím tắt, các mod khác cần nó (trừ SotfVietHoa) |

### Tình trạng

- Đã thử trong game khi chơi một mình, trên bản sao của save.
- **Chưa thử chơi chung bằng hai máy thật.** Cả phòng nên cài cùng mod, cùng bản.
- Chưa thử: chơi lâu với bản Việt hóa, và phát link YouTube thật trên TV tự xây.

### Tải về

**[Tải SotfMods.exe](https://github.com/nhantochi95/sotf-mods/releases/latest/download/SotfMods.exe)**, mở lên rồi bấm **Cài tất cả**. Nhớ tắt game trước. File chưa có chữ ký số nên Windows có thể hiện cảnh báo.

### Launcher

`SotfMods.exe` là một file nhỏ cho Windows 10/11. Nó tự tìm game, cài RedLoader và mod bạn chọn, tự cập nhật chính nó và các mod đã cài mỗi khi mở (tắt được), và gỡ sạch khi cần. File tải về đều được kiểm tra SHA-256; cài hỏng giữa chừng thì trở về như cũ. Launcher không đụng vào save, nhưng nếu gỡ mod xây dựng rồi lưu game thì mất đồ đã xây bằng mod đó; launcher sẽ báo trước.

### Tự build

Cần Windows, .NET SDK, PowerShell 7 và game đã chạy RedLoader 0.8.6 một lần. Nếu game không nằm ở `D:\SteamLibrary`, đặt đường dẫn trước: `$env:GameDir = "C:\...\Sons Of The Forest"`.

```powershell
pwsh launcher/publish.ps1 -All -Pack
```

Kết quả nằm trong `launcher/out/`. `SotfMods_goi.zip` gồm launcher và tất cả mod, dùng để gửi trực tiếp.

### Cho người làm mod

Đọc [AGENTS.md](AGENTS.md), [docs/HANDOFF.md](docs/HANDOFF.md) và [docs/system-architecture.md](docs/system-architecture.md) trước khi sửa. Mã công thức và phím tắt ghi ở [docs/registry.md](docs/registry.md), việc tiếp theo ở [docs/project-roadmap.md](docs/project-roadmap.md).

### Giấy phép

[MIT](LICENSE): được dùng, sửa và chia sẻ lại, chỉ cần giữ dòng bản quyền. `.agents/skills/sotf-mods` là cẩm nang của cộng đồng, có [giấy phép MIT riêng](.agents/skills/sotf-mods/LICENSE). Game, chữ và hình ảnh trong game thuộc về Endnight Games.

Đây là dự án của người hâm mộ, không liên quan tới Endnight Games.
