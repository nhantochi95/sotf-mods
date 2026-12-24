# Builds the mod and dist\SotfDecor_v<version>.zip (needs RedLoader already installed on the target PC).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'SotfDecor'
& dotnet build $project -c Release -p:DisableCopyToGame=True -v q
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$version = (Get-Content "$project\manifest.json" -Raw | ConvertFrom-Json).version
if (-not (Select-String -Path "$project\DecorMod.cs" -SimpleMatch "Version = `"$version`"" -Quiet)) { throw 'manifest.json and DecorMod.Version differ' }
$stage = Join-Path ([IO.Path]::GetTempPath()) ('SotfPack_' + [guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Force "$stage\game_files\Mods\SotfDecor", "$root\dist" | Out-Null
    Copy-Item "$project\bin\Release\net6.0\SotfDecor.dll" "$stage\game_files\Mods"
    Copy-Item "$project\manifest.json" "$stage\game_files\Mods\SotfDecor"
    Copy-Item "$PSScriptRoot\INSTALL.bat", "$PSScriptRoot\setup.ps1", "$PSScriptRoot\find-game.ps1" $stage
    Compress-Archive "$stage\*" "$root\dist\SotfDecor_v$version.zip" -Force
    Write-Host "OK dist\SotfDecor_v$version.zip"
} finally { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
