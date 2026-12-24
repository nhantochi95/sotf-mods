---
name: sotf-release
description: >-
  Release SOTF mods and the SotfMods launcher to GitHub, and update an installed game
  through the launcher. Use when asked to publish, release, bump a version, update the
  player's PC, or when the launcher does not show a new version.
---

# SOTF Release Runbook

Publish only when the user has said so for this release. Pushing and publishing are public and hard to undo.

## 1. Before
1. The mod passed its in-game test on a save copy (`sotf-game-test-harness`).
2. Bump the version in **both** `manifest.json` and `const string Version`. `publish.ps1` refuses changed code under an old number.
3. README, `docs/registry.md` and `docs/DEVLOG.md` say what is tested and what is not.
4. The tree is clean, and the diff against `origin/main` has no Steam ID, email, machine path, IP or room code. Commit without attribution lines.

## 2. Publish
```powershell
git push origin main
pwsh launcher/publish.ps1 -Publish
```
- Unchanged mods are passed on byte for byte. Without `-Publish` it only builds to `launcher/out`.
- Then rewrite the notes, Vietnamese and English: what is new, "everyone in the room must update", unchanged mods, known issues, "not tested on two PCs" while that is true. `gh release edit <tag> --notes-file <file>`.
- Check that the release is not a draft, has all its files, and that `releases/latest/download/catalog.json` names the new version.

## 3. Update an installed game
1. The game must be closed. Do not copy DLLs by hand: let the launcher do it.
2. **GitHub serves the old catalog for 2-3 minutes** (sometimes 404). The launcher then says everything is up to date. Wait and press "Kiểm tra lại"; it is not a launcher bug.
3. The launcher may be the user's own open window: do not kill it. Its buttons have no UI Automation Invoke pattern; find "Kiểm tra lại" by name and post `BM_CLICK` (0xF5) to its `NativeWindowHandle`.
4. Verify: installed version, SHA256 of each file against the zip in `launcher/out`, and `room.txt` plus `UserData` unchanged.
5. Never run the launcher in a test without `SOTF_MODS_DATA`, unless the real game is meant.

## 4. After
- Tell the user that every player has to update before the next session: with different versions the client's mods are locked.
- Add the release tag and results to `docs/DEVLOG.md`, and the installed versions to `docs/HANDOFF.md`.
