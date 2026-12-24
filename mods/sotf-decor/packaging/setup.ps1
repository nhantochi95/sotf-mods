# Installs SotfDecor into the game (ASCII only: Windows PowerShell 5 misreads UTF-8 without BOM).
param([string]$GameDir)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'find-game.ps1')
try {
    $files = Join-Path $PSScriptRoot 'game_files'
    if (-not (Test-Path "$files\Mods\SotfDecor.dll")) { throw 'Hay GIAI NEN toan bo file zip truoc khi chay!' }
    $game = if ($GameDir) { $GameDir } else { Find-Game }
    Assert-GameClosed
    if (-not (Test-Path "$game\_Redloader\net6\RedLoader.dll")) { throw 'May nay chua co RedLoader. Hay cai RedLoader 0.8.6 truoc.' }
    Copy-Item "$files\*" -Destination $game -Recurse -Force
    Write-Host '[OK] Da cai SotfDecor. Mo sach blueprint (B) trong game de chon Cay thong nho va Hop qua.' -ForegroundColor Green
    exit 0
} catch { Write-Host "[LOI] $($_.Exception.Message)" -ForegroundColor Red; exit 1 }
