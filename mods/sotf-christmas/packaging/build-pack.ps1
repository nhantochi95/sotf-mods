# Builds the mod and dist\SotfChristmas_v<version>.zip (needs RedLoader already installed on the target PC).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'SotfChristmas'
& dotnet build $project -c Release -p:DisableCopyToGame=True -v q
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$version = (Get-Content "$project\manifest.json" -Raw | ConvertFrom-Json).version
if (-not (Select-String -Path "$project\ChristmasMod.cs" -SimpleMatch "Version = `"$version`"" -Quiet)) { throw 'manifest.json and ChristmasMod.Version differ' }
$stage = Join-Path ([IO.Path]::GetTempPath()) ('SotfPack_' + [guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Force "$stage\game_files\Mods\SotfChristmas", "$root\dist" | Out-Null
    Copy-Item "$project\bin\Release\net6.0\SotfChristmas.dll" "$stage\game_files\Mods"
    Copy-Item "$project\manifest.json" "$stage\game_files\Mods\SotfChristmas"
    Copy-Item "$PSScriptRoot\INSTALL.bat", "$PSScriptRoot\setup.ps1", "$PSScriptRoot\find-game.ps1" $stage
    Compress-Archive "$stage\*" "$root\dist\SotfChristmas_v$version.zip" -Force
    Write-Host "OK dist\SotfChristmas_v$version.zip"
} finally { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
