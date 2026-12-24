# Unified dev-only SOTF test runner for sotf-mod-suite.
# Runs target mod(s) + SotfCore + harness on a throwaway save (0999000001-04), verifies real saves SHA256 before/after,
# safely parks & restores pre-existing Mods/*.dll (never touching SotfWoodTv/room.txt or bin/), and enforces repo GAME_LOCK.md.
param(
    [Parameter(Mandatory)][ValidateSet('suite', 'core', 'christmas', 'house', 'decor', 'phase35')][string]$Target,
    [Parameter(Mandatory)][string]$Out,
    [string]$Mode = 'default',
    [string]$SourceSave,
    [int]$TimeoutSec = 360,
    [int]$Width = 1280,
    [int]$Height = 720,
    [switch]$KeepSave,
    [switch]$NoMod,
    [switch]$WaitForLock
)

$ErrorActionPreference = 'Stop'
$suiteRoot = Split-Path $PSScriptRoot -Parent
$game = 'D:\SteamLibrary\steamapps\common\Sons Of The Forest'
$data = "$env:USERPROFILE\AppData\LocalLow\Endnight\SonsOfTheForest"
$savesRoot = "$data\Saves"
$lock = Join-Path $suiteRoot 'GAME_LOCK.md'

# Saves live in one folder per Steam account; the most used one is taken
$steamDir = Get-ChildItem -Path $savesRoot -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^\d+$' } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $steamDir) { throw "Khong thay thu muc save trong $savesRoot" }
$user = $steamDir.FullName

$testIdMap = @{
    house     = '0999000001'
    christmas = '0999000002'
    decor     = '0999000003'
    core      = '0999000004'
    suite     = '0999000004'
    phase35   = '0999000005'
}
$testId = $testIdMap[$Target]
$testSave = "$user\SinglePlayer\$testId"

function Get-SaveHash {
    Get-ChildItem $user -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '\\0999\d+' } |
        Sort-Object FullName |
        ForEach-Object { "$($_.FullName) $((Get-FileHash $_.FullName).Hash)" }
}

if (-not (Test-Path $lock)) {
    @('# Dùng game chung (mỗi lúc một phiên)', 'FREE') | Set-Content -LiteralPath $lock -Encoding UTF8
}

if ($WaitForLock) {
    $until = (Get-Date).AddMinutes(40)
    while (((Get-Content $lock)[-1].Trim() -ne 'FREE') -or (Get-Process SonsOfTheForest -ErrorAction SilentlyContinue)) {
        if ((Get-Date) -gt $until) { throw "Game still in use: $((Get-Content $lock)[-1])" }
        Start-Sleep -Seconds 4
    }
} else {
    if (Get-Process SonsOfTheForest -ErrorAction SilentlyContinue) { throw 'SonsOfTheForest.exe is already running.' }
    if ((Get-Content $lock)[-1].Trim() -ne 'FREE') { throw "Locked: $((Get-Content $lock)[-1])" }
}

# Acquire repo GAME_LOCK.md
$lockLines = @(Get-Content $lock)
$lockLines[-1] = "$Target $(Get-Date -Format HH:mm)"
$lockLines | Set-Content -LiteralPath $lock -Encoding UTF8

New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$madeSp = -not (Test-Path "$user\SinglePlayer")
$before = Get-SaveHash
$parkDir = Join-Path ([IO.Path]::GetTempPath()) ("SotfModsPark_" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$parkedDlls = @()
$parkedManifests = @{}
$installedHarnesses = @()

function Deploy-Mod([string]$Id, [string]$DllPath, [string]$ManifestPath, [switch]$IsHarness) {
    if (-not (Test-Path $DllPath)) { throw "Missing built DLL for ${Id}: $DllPath" }
    $dstDll = Join-Path "$game\Mods" "$Id.dll"
    $dstDir = Join-Path "$game\Mods" $Id
    $dstManifest = Join-Path $dstDir 'manifest.json'
    if ((-not $IsHarness) -and (Test-Path $dstManifest) -and (-not $parkedManifests.ContainsKey($Id))) {
        $bak = Join-Path $parkDir "manifest_$Id.json"
        Copy-Item -LiteralPath $dstManifest -Destination $bak -Force
        $parkedManifests[$Id] = @{ Dest = $dstManifest; Bak = $bak }
    }
    New-Item -ItemType Directory -Force $dstDir | Out-Null
    Copy-Item -LiteralPath $DllPath -Destination $dstDll -Force
    if (Test-Path $ManifestPath) {
        Copy-Item -LiteralPath $ManifestPath -Destination $dstManifest -Force
    }
    if ($IsHarness) { $script:installedHarnesses += $Id }
}

try {
    Copy-Item "$data\SonsGameSettings.cfg" "$Out\settings.bak" -Force -ErrorAction SilentlyContinue
    cmd /c "reg export `"HKCU\Software\Endnight\SonsOfTheForest`" `"$Out\reg.bak`" /y >nul 2>nul"

    if ($SourceSave) {
        if (Test-Path $testSave) { Remove-Item $testSave -Recurse -Force }
        New-Item -ItemType Directory -Force "$user\SinglePlayer" | Out-Null
        Copy-Item $SourceSave $testSave -Recurse -Force
    } elseif (-not (Test-Path $testSave)) {
        throw "Throwaway save $testSave does not exist; pass -SourceSave."
    }

    # Safely park pre-existing Mods/*.dll and *.pdb so user mods & UserData stay intact
    New-Item -ItemType Directory -Force $parkDir | Out-Null
    foreach ($f in Get-ChildItem "$game\Mods" -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in '.dll', '.pdb' }) {
        Move-Item -LiteralPath $f.FullName -Destination (Join-Path $parkDir $f.Name) -Force
        $parkedDlls += $f.Name
    }

    $modsRoot = Join-Path $suiteRoot 'mods'
    $coreProj = Join-Path $modsRoot 'sotf-core\SotfCore'

    if (-not $NoMod) {
        Deploy-Mod 'SotfCore' "$coreProj\bin\Release\net6.0\SotfCore.dll" "$coreProj\manifest.json"
    }

    switch ($Target) {
        { $_ -in 'suite', 'core' } {
            if (-not $NoMod) {
                Deploy-Mod 'SotfWoodTv' "$modsRoot\sotf-wood-tv\SotfWoodTv\bin\Release\net6.0\SotfWoodTv.dll" "$modsRoot\sotf-wood-tv\SotfWoodTv\manifest.json"
                Deploy-Mod 'SotfChristmas' "$modsRoot\sotf-christmas\SotfChristmas\bin\Release\net6.0\SotfChristmas.dll" "$modsRoot\sotf-christmas\SotfChristmas\manifest.json"
                Deploy-Mod 'SotfHouseBlueprints' "$modsRoot\sotf-house-blueprints\SotfHouseBlueprints\bin\Release\net6.0\SotfHouseBlueprints.dll" "$modsRoot\sotf-house-blueprints\SotfHouseBlueprints\manifest.json"
                Deploy-Mod 'SotfDecor' "$modsRoot\sotf-decor\SotfDecor\bin\Release\net6.0\SotfDecor.dll" "$modsRoot\sotf-decor\SotfDecor\manifest.json"
                Deploy-Mod 'SotfVietHoa' "$modsRoot\sotf-viet-hoa\SotfVietHoa\bin\Release\net6.0\SotfVietHoa.dll" "$modsRoot\sotf-viet-hoa\SotfVietHoa\manifest.json"
            }
            $h = "$modsRoot\sotf-core\tools\CoreTestHarness"
            Deploy-Mod 'CoreTestHarness' "$h\bin\Release\net6.0\CoreTestHarness.dll" "$h\manifest.json" -IsHarness
            $env:CORE_OUT = $Out
            $env:CORE_MODE = if ($Mode -eq 'default') { 'hub_audit' } else { $Mode }
        }
        'christmas' {
            if (-not $NoMod) {
                Deploy-Mod 'SotfChristmas' "$modsRoot\sotf-christmas\SotfChristmas\bin\Release\net6.0\SotfChristmas.dll" "$modsRoot\sotf-christmas\SotfChristmas\manifest.json"
            }
            $h = "$modsRoot\sotf-christmas\tools\ChristmasTestHarness"
            Deploy-Mod 'ChristmasTestHarness' "$h\bin\Release\net6.0\ChristmasTestHarness.dll" "$h\manifest.json" -IsHarness
            $env:XMAS_OUT = $Out
            if ($Width -eq 1280 -and $Height -eq 720) { $Width = 1920; $Height = 1080 }
        }
        'house' {
            $bin = if ($NoMod) { 'NoMod' } else { 'Release\net6.0' }
            if (-not $NoMod) {
                Deploy-Mod 'SotfHouseBlueprints' "$modsRoot\sotf-house-blueprints\SotfHouseBlueprints\bin\Release\net6.0\SotfHouseBlueprints.dll" "$modsRoot\sotf-house-blueprints\SotfHouseBlueprints\manifest.json"
            }
            $h = "$modsRoot\sotf-house-blueprints\tools\HouseTestHarness"
            Deploy-Mod 'HouseTestHarness' "$h\bin\$bin\HouseTestHarness.dll" "$h\manifest.json" -IsHarness
            $env:HOUSE_OUT = $Out
            $env:HOUSE_MODE = if ($Mode -eq 'default') { 'probe' } else { $Mode }
        }
        'decor' {
            if (-not $NoMod) {
                Deploy-Mod 'SotfDecor' "$modsRoot\sotf-decor\SotfDecor\bin\Release\net6.0\SotfDecor.dll" "$modsRoot\sotf-decor\SotfDecor\manifest.json"
            }
            $h = "$modsRoot\sotf-decor\tools\DecorTestHarness"
            Deploy-Mod 'DecorTestHarness' "$h\bin\Release\net6.0\DecorTestHarness.dll" "$h\manifest.json" -IsHarness
            $env:DECOR_OUT = $Out
            $env:DECOR_MODE = if ($Mode -eq 'default') { 'cycle1' } else { $Mode }
        }
        'phase35' {
            if (-not $NoMod) {
                Deploy-Mod 'SotfWoodTv' "$modsRoot\sotf-wood-tv\SotfWoodTv\bin\Release\net6.0\SotfWoodTv.dll" "$modsRoot\sotf-wood-tv\SotfWoodTv\manifest.json"
                Deploy-Mod 'SotfChristmas' "$modsRoot\sotf-christmas\SotfChristmas\bin\Release\net6.0\SotfChristmas.dll" "$modsRoot\sotf-christmas\SotfChristmas\manifest.json"
                Deploy-Mod 'SotfDecor' "$modsRoot\sotf-decor\SotfDecor\bin\Release\net6.0\SotfDecor.dll" "$modsRoot\sotf-decor\SotfDecor\manifest.json"
                Deploy-Mod 'SotfVietHoa' "$modsRoot\sotf-viet-hoa\SotfVietHoa\bin\Release\net6.0\SotfVietHoa.dll" "$modsRoot\sotf-viet-hoa\SotfVietHoa\manifest.json"
            }
            $h = "$modsRoot\sotf-wood-tv\tools\Phase35TestHarness"
            Deploy-Mod 'Phase35TestHarness' "$h\bin\Release\net6.0\Phase35TestHarness.dll" "$h\manifest.json" -IsHarness
            $env:P35_OUT = $Out
            $env:P35_MODE = if ($Mode -eq 'default') { 'full' } else { $Mode }
        }
    }

    $env:SteamAppId = '1326470'
    $p = Start-Process "$game\SonsOfTheForest.exe" -WorkingDirectory $game -PassThru -ArgumentList '--savegame', ([int]$testId), '-screen-fullscreen', '0', '-screen-width', "$Width", '-screen-height', "$Height"
    if (-not $p.WaitForExit($TimeoutSec * 1000)) {
        "TIMEOUT, killing pid $($p.Id)"
        $p.Kill()
        $p.WaitForExit(10000) | Out-Null
    }
    Start-Sleep -Seconds 3
    Copy-Item "$game\_Redloader\Latest.log" "$Out\redloader.log" -Force -ErrorAction SilentlyContinue
    Copy-Item "$data\Player.log" "$Out\player.log" -Force -ErrorAction SilentlyContinue
} finally {
    if (Test-Path "$Out\settings.bak") { Copy-Item "$Out\settings.bak" "$data\SonsGameSettings.cfg" -Force -ErrorAction SilentlyContinue }
    if (Test-Path "$Out\reg.bak") { cmd /c "reg import `"$Out\reg.bak`" >nul 2>nul" }

    # Remove deployed test DLLs & harnesses
    foreach ($f in Get-ChildItem "$game\Mods" -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in '.dll', '.pdb' }) {
        Remove-Item -LiteralPath $f.FullName -Force -ErrorAction SilentlyContinue
    }
    foreach ($hId in $installedHarnesses) {
        $hDir = Join-Path "$game\Mods" $hId
        if (Test-Path $hDir) { Remove-Item -LiteralPath $hDir -Recurse -Force -ErrorAction SilentlyContinue }
    }
    foreach ($kv in $parkedManifests.GetEnumerator()) {
        if (Test-Path $kv.Value.Bak) { Copy-Item -LiteralPath $kv.Value.Bak -Destination $kv.Value.Dest -Force -ErrorAction SilentlyContinue }
    }
    foreach ($name in $parkedDlls) {
        $src = Join-Path $parkDir $name
        if (Test-Path $src) { Move-Item -LiteralPath $src -Destination (Join-Path "$game\Mods" $name) -Force -ErrorAction SilentlyContinue }
    }
    if (Test-Path $parkDir) { Remove-Item -LiteralPath $parkDir -Recurse -Force -ErrorAction SilentlyContinue }

    if (-not $KeepSave) {
        Get-ChildItem "$user\SinglePlayer" -Filter "$testId*" -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
        if ($madeSp -and -not (Get-ChildItem "$user\SinglePlayer" -ErrorAction SilentlyContinue)) {
            Remove-Item "$user\SinglePlayer" -Force -ErrorAction SilentlyContinue
        }
    }

    $lockLines = @(Get-Content $lock)
    $lockLines[-1] = 'FREE'
    $lockLines | Set-Content -LiteralPath $lock -Encoding UTF8
}

if (Compare-Object $before (Get-SaveHash)) { 'WARNING: real saves changed' } else { 'Real saves unchanged.' }
"Done ($Target / $Mode). Output: $Out"
Get-ChildItem $Out | Select-Object Name, Length
