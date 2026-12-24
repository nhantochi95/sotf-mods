# Builds the mod and dist\SotfHouseBlueprints_v<version>.zip (extract into the game folder).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $project = "$root\SotfHouseBlueprints"
& dotnet build $project -c Release -p:DisableCopyToGame=True -v q
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$version = (Get-Content "$project\manifest.json" -Raw | ConvertFrom-Json).version
$stage = Join-Path ([IO.Path]::GetTempPath()) ('SotfHouse_' + [guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Force "$stage\Mods\SotfHouseBlueprints", "$root\dist" | Out-Null
    Copy-Item "$project\bin\Release\net6.0\SotfHouseBlueprints.dll" "$stage\Mods"
    Copy-Item "$project\manifest.json" "$stage\Mods\SotfHouseBlueprints"
    Compress-Archive "$stage\*" "$root\dist\SotfHouseBlueprints_v$version.zip" -Force
    "OK $root\dist\SotfHouseBlueprints_v$version.zip"
} finally { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
