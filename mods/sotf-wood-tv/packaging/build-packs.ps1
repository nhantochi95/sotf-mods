# Builds the mod and both zips from the current source, so a pack can never be older than the code.
# Usage: powershell -File packaging\build-packs.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dist = Join-Path $root 'dist'
$project = Join-Path $root 'SotfWoodTv'

& dotnet build $project -c Release -p:DisableCopyToGame=True -v q
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$version = (Get-Content "$project\manifest.json" -Raw | ConvertFrom-Json).version
if (-not (Select-String -Path "$project\SotfWoodTv.cs" -SimpleMatch "Version = `"$version`"" -Quiet)) { throw 'manifest.json and SotfWoodTvMod.Version differ' }
if (-not (Test-Path "$PSScriptRoot\room.txt")) { throw 'packaging\room.txt is missing' }

function New-Pack([string]$ZipName, [string]$Bat, [bool]$WithLoader) {
    $stage = Join-Path ([IO.Path]::GetTempPath()) ('SotfPack_' + [guid]::NewGuid().ToString('N'))
    try {
        New-Item -ItemType Directory -Force "$stage\game_files\Mods\SotfWoodTv" | Out-Null
        if ($WithLoader) { Copy-Item "$root\deps\redloader\*" "$stage\game_files" -Recurse -Force }
        Copy-Item "$project\bin\Release\net6.0\SotfWoodTv.dll" "$stage\game_files\Mods"
        Copy-Item "$project\manifest.json", "$PSScriptRoot\room.txt" "$stage\game_files\Mods\SotfWoodTv"
        Copy-Item "$PSScriptRoot\$Bat", "$PSScriptRoot\UNINSTALL.bat", "$PSScriptRoot\setup.ps1", "$PSScriptRoot\uninstall.ps1", "$PSScriptRoot\find-game.ps1" $stage
        (Get-Content "$PSScriptRoot\HUONG_DAN.txt" -Raw).Replace('{VERSION}', $version).Replace('{BAT}', $Bat) | Set-Content "$stage\HUONG_DAN.txt" -Encoding ascii
        Compress-Archive "$stage\*" (Join-Path $dist $ZipName) -Force
        Write-Host "OK $ZipName"
    } finally { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
}

New-Pack 'SotfWoodTv_Friend_Pack.zip' 'INSTALL.bat' $true
New-Pack "SotfWoodTv_Update_v$version.zip" 'FIX_TOOLS.bat' $false
