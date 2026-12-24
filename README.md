<p align="center"><img src="docs/images/banner.jpg" alt="Free mods for Sons Of The Forest" width="100%"></p>

<p align="center"><b>English</b> · <a href="README.vi.md">Tiếng Việt</a></p>

<p align="center">Watch videos on a TV you built, drag out a log house, decorate for Christmas.<br>One small launcher installs everything and keeps it up to date.</p>

<p align="center">
<a href="https://github.com/nhantochi95/sotf-mods/releases/latest/download/SotfMods.exe"><img src="https://img.shields.io/badge/Download-SotfMods.exe-238636?style=for-the-badge&logo=github" alt="Download SotfMods.exe" height="42"></a>
</p>

## Install in 3 steps

1. **Back up your saves and close the game**, then [download `SotfMods.exe`](https://github.com/nhantochi95/sotf-mods/releases/latest/download/SotfMods.exe). Windows 10/11.
2. **Open it and press `Cài tất cả`** (install all), or `Cài` on the mods you want. It finds the game and installs RedLoader for you.
3. **Press `Vào game`** (play). The first start after installing can take a few minutes. Let it finish.

> [!NOTE]
> The launcher and the mods are in Vietnamese for now. Windows may warn you about the file because it is not code-signed.

<p align="center"><img src="docs/images/launcher.png" alt="The launcher with mods installed" width="640"></p>

## What you get

<table>
<tr>
<td width="50%" valign="top">
<img src="docs/images/tv.jpg" alt="Three TV sizes and a speaker in the snow">
<h3><a href="mods/sotf-wood-tv/">Wooden TVs</a></h3>
<p>Build a table TV, a wall TV, a big screen and speakers, then play YouTube or video files. Made for watching together.</p>
</td>
<td width="50%" valign="top">
<img src="docs/images/house.jpg" alt="A two-storey log frame with stairs">
<h3><a href="mods/sotf-house-blueprints/">Log house designer</a></h3>
<p>Press <code>F11</code>, drag out a floor up to 8×8, then add storeys that come with stairs. You still bring the logs.</p>
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="docs/images/decor.jpg" alt="Santa, reindeer and sled in the forest">
<h3><a href="mods/sotf-decor/">Christmas decorations</a></h3>
<p>14 things to build: trees, string lights, a snowman, a sled, gift boxes you can fill, a sign you can write on.</p>
</td>
<td width="50%" valign="top">
<img src="docs/images/christmas.jpg" alt="The same forest without and with snow">
<h3><a href="mods/sotf-christmas/">Snow and music</a></h3>
<p>Snow cover, falling snow and Christmas music. Only on your screen; your save is not changed.</p>
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="docs/images/viethoa.jpg" alt="Blueprint book in Vietnamese">
<h3><a href="mods/sotf-viet-hoa/">Vietnamese translation</a></h3>
<p>Menus, items, the blueprint book and subtitles in Vietnamese. Works on its own.</p>
</td>
<td width="50%" valign="top">
<img src="docs/images/panel.jpg" alt="The shared F6 panel">
<h3><a href="mods/sotf-core/">One panel for all</a></h3>
<p>Press <code>F6</code> to control the mods and change hotkeys. Installed automatically with the mods that need it.</p>
</td>
</tr>
</table>

## Keys in the game

| Key | What it does |
|---|---|
| `B` | Blueprint book: TVs and Christmas decorations are on their own pages |
| `E` | Look at a TV or decoration you built and use it |
| `F6` | Shared panel for the mods, and where you change hotkeys |
| `F7` | Play the YouTube link you copied |
| `F10` | Remove a TV placed with `F7` (built TVs are taken down like any structure) |
| `F11` | Log house designer |

## Playing with friends

- Everyone in the room needs **the same mods and the same versions**. The launcher helps by updating them for you.
- **Co-op is not tested yet on two real PCs.** Try it on a world you can afford to lose, and [tell us](https://github.com/nhantochi95/sotf-mods/issues) what happens.

## Questions

<details><summary><b>Can I lose my save?</b></summary><br>

The launcher does not touch saves. But if you remove a building mod and then save the game, everything built with that mod is gone for good. The launcher warns you first. Keep a backup.
</details>

<details><summary><b>How do updates work?</b></summary><br>

Open the launcher: it updates itself and the mods you have installed. Untick `Tự cập nhật mod khi mở launcher` to turn that off for mods. If the game is running, it only tells you there is an update.
</details>

<details><summary><b>How do I play without mods, or remove them?</b></summary><br>

`Tạm tắt mọi mod` turns every mod off until you press it again. `Gỡ` removes one mod, `Gỡ tất cả` removes them all. For building mods, read the save warning above first.
</details>

<details><summary><b>It does not work</b></summary><br>

Press `Kiểm tra lại` (check again), then `Sửa / cài lại` (repair) on the mod. If it still fails, press `Xem nhật ký lỗi` to open the log and [open an issue](https://github.com/nhantochi95/sotf-mods/issues). Remove personal details, such as your Windows user name, from the log before posting it.
</details>

<details><summary><b>What has been tested?</b></summary><br>

All six mods were tested together in single player, on copies of saves, including a YouTube link on all three buildable TVs. Not tested yet: co-op on two PCs and long sessions with the translation.
</details>

## For developers

You need Windows, the .NET SDK, PowerShell 7 and the game with RedLoader 0.8.6 started once. If the game is not in `D:\SteamLibrary`, set its folder first: `$env:GameDir = "C:\...\Sons Of The Forest"`.

```powershell
pwsh launcher/publish.ps1 -All -Pack
```

This builds the launcher and all mods into `launcher/out/` without publishing. Start with [the architecture](docs/system-architecture.md), [the id and hotkey registry](docs/registry.md) and [the roadmap](docs/project-roadmap.md) (in Vietnamese).

## License and credits

[MIT](LICENSE). Built on [RedLoader](https://github.com/ToniMacaroni/RedLoader) by Toni Macaroni. The TV uses yt-dlp, FFmpeg and Deno, downloaded from their own sites. `.agents/skills/sotf-mods` is a community guide with [its own MIT license](.agents/skills/sotf-mods/LICENSE).

A fan project, not connected with Endnight Games. The game, its text and its images belong to Endnight Games.
