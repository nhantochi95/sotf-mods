# Installs or updates SotfWoodTv. RedLoader is only included in the Friend Pack.
param([string]$GameDir, [switch]$SkipTools)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
. (Join-Path $PSScriptRoot 'find-game.ps1')

function Get-Verified([string]$Url, [string]$SumUrl, [string]$SumName, [string]$OutFile) {
    # -C - resumes a download that was cut off the last time
    & curl.exe -fL -C - --proto '=https' --retry 3 --progress-bar $Url -o $OutFile
    if ($LASTEXITCODE -ne 0) {
        if ($LASTEXITCODE -in 22, 33, 36) { Remove-Item $OutFile -Force -ErrorAction SilentlyContinue }
        throw "Tai that bai, hay chay lai de tai tiep: $Url"
    }
    $sums = (& curl.exe -fsSL --proto '=https' --retry 2 $SumUrl) -join "`n"
    if ($LASTEXITCODE -ne 0) { throw "Khong lay duoc ma kiem tra: $SumUrl" }
    $pattern = if ($SumName) { '(?m)^([0-9a-fA-F]{64})\s+\*?' + [regex]::Escape($SumName) + '\s*$' } else { '([0-9a-fA-F]{64})' }
    $m = [regex]::Match($sums, $pattern)
    if (-not $m.Success -or (Get-FileHash $OutFile -Algorithm SHA256).Hash -ne $m.Groups[1].Value) {
        Remove-Item $OutFile -Force
        throw "File tai ve khong khop ma SHA-256: $Url"
    }
}

function Expand-One([string]$Zip, [string]$Name, [string]$Dest) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($Zip)
    try {
        $entry = $z.Entries | Where-Object { $_.Name -ieq $Name } | Select-Object -First 1
        if (-not $entry) { throw "Khong thay $Name trong file zip!" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $Dest, $true)
    } finally { $z.Dispose() }
}

try {
    $files = Join-Path $PSScriptRoot 'game_files'
    if (-not (Test-Path "$files\Mods\SotfWoodTv.dll")) { throw 'Hay GIAI NEN toan bo file zip truoc khi chay!' }
    $version = (Get-Content "$files\Mods\SotfWoodTv\manifest.json" -Raw | ConvertFrom-Json).version
    Write-Host "=== CAI DAT SotfWoodTv v$version ===" -ForegroundColor Cyan

    $game = if ($GameDir) { $GameDir } else { Find-Game }
    Write-Host "[OK] Game: $game" -ForegroundColor Green
    Assert-GameClosed

    if (-not (Test-Path "$files\version.dll") -and -not (Test-Path "$game\_Redloader\net6\RedLoader.dll")) {
        throw 'May nay chua co RedLoader. Hay dung goi SotfWoodTv_Friend_Pack.zip.'
    }
    Copy-Item "$files\*" -Destination $game -Recurse -Force
    foreach ($f in 'version.dll', '_Redloader\net6\RedLoader.dll', 'Mods\SotfWoodTv.dll', 'Mods\SotfWoodTv\manifest.json') {
        if (-not (Test-Path "$game\$f")) { throw "Thieu file sau khi chep: $f" }
    }
    Write-Host "[OK] Da chep mod v$version" -ForegroundColor Green

    if (-not $SkipTools) {
        $bin = "$game\Mods\SotfWoodTv\bin"
        $tmp = Join-Path $env:TEMP 'SotfWoodTv_Setup'
        New-Item -ItemType Directory -Force -Path $bin, $tmp | Out-Null

        if (Test-Path "$bin\yt-dlp.exe") {
            Write-Host '[*] Cap nhat yt-dlp...'
            & "$bin\yt-dlp.exe" -U
            if ($LASTEXITCODE -ne 0) { Write-Host '[!] Chua cap nhat duoc yt-dlp, dung tam ban dang co.' -ForegroundColor Yellow }
        } else {
            Write-Host '[*] Tai yt-dlp...'
            $base = 'https://github.com/yt-dlp/yt-dlp/releases/latest/download'
            Get-Verified "$base/yt-dlp.exe" "$base/SHA2-256SUMS" 'yt-dlp.exe' "$tmp\yt-dlp.exe"
            Move-Item "$tmp\yt-dlp.exe" "$bin\yt-dlp.exe" -Force
        }
        if (-not (Test-Path "$bin\ffmpeg.exe")) {
            Write-Host '[*] Tai ffmpeg (~120 MB, mang cham co the mat vai phut)...'
            $url = 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip'
            Get-Verified $url "$url.sha256" '' "$tmp\ffmpeg.zip"
            Expand-One "$tmp\ffmpeg.zip" 'ffmpeg.exe' "$bin\ffmpeg.exe"
        }
        if (-not (Test-Path "$bin\deno.exe")) {
            Write-Host '[*] Tai deno (~42 MB)...'
            $url = 'https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip'
            Get-Verified $url "$url.sha256sum" '' "$tmp\deno.zip"
            Expand-One "$tmp\deno.zip" 'deno.exe' "$bin\deno.exe"
        }
        Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue

        foreach ($t in @(@('yt-dlp', '--version'), @('ffmpeg', '-version'), @('deno', '--version'))) {
            $out = & "$bin\$($t[0]).exe" $t[1] | Select-Object -First 1
            if ($LASTEXITCODE -ne 0 -and -not $out) { throw "$($t[0]).exe khong chay duoc!" }
            Write-Host "[OK] $($t[0]): $out" -ForegroundColor Green
        }
    }

    Write-Host '=== XONG! MO GAME TU STEAM. Lan dau co RedLoader se nap 2-5 phut. ===' -ForegroundColor Green
    exit 0
} catch {
    Write-Host "[LOI] $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
