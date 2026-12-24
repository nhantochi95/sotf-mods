param([string]$GameDir)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'find-game.ps1')
try {
    $game = if ($GameDir) { $GameDir } else { Find-Game }
    Assert-GameClosed
    foreach ($f in 'Mods\SotfWoodTv.dll', 'Mods\SotfWoodTv.pdb', 'Mods\SotfWoodTv') {
        if (Test-Path "$game\$f") { Remove-Item "$game\$f" -Recurse -Force }
    }
    if (Get-ChildItem "$game\Mods" -Filter *.dll -ErrorAction SilentlyContinue) {
        Write-Host '[OK] Da go SotfWoodTv. Giu lai RedLoader vi con mod khac.' -ForegroundColor Green
    } else {
        foreach ($f in 'version.dll', 'doorstop_config.ini', '_Redloader') {
            if (Test-Path "$game\$f") { Remove-Item "$game\$f" -Recurse -Force }
        }
        Write-Host '[OK] Da go SotfWoodTv va RedLoader, game ve nguyen ban.' -ForegroundColor Green
    }
    exit 0
} catch {
    Write-Host "[LOI] $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
