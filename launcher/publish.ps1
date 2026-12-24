# Builds every ready mod plus the launcher into .\out, and with -Publish puts them online as a new release.
# The mod projects are only read: they are copied to a temporary folder and built there.
# -Pack makes out\SotfMods_goi.zip: launcher plus mods, to hand to a friend while nothing is online.
param([switch]$Publish, [switch]$All, [switch]$Pack, [string]$Repo = 'nhantochi95/sotf-mods', [string]$Out = "$PSScriptRoot\out", [string]$BaseUrl)
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
if ($All -and $Publish) { throw '-All (kem mod chua san sang) chi dung de thu, khong duoc dang.' }
if ($Pack -and $Publish) { throw '-Pack chi dung de gui rieng, khong dung cung -Publish.' }
$config = Get-Content "$PSScriptRoot\mods.json" -Raw | ConvertFrom-Json
$tag = 'r' + (Get-Date -Format 'yyyyMMdd-HHmmss')
if (-not $BaseUrl) { $BaseUrl = "https://github.com/$Repo/releases/download/$tag/" }

# Validate that every included mod has all its required dependencies included too
$selectedMods = @($config.mods | Where-Object { $_.ready -or $All })
$selectedIds = @($selectedMods | ForEach-Object { $_.id })
foreach ($m in $selectedMods) {
    foreach ($req in @($m.requires)) {
        if ($req -and ($selectedIds -notcontains $req)) {
            throw "$($m.id) can $req nhung $req chua co trong goi dang (ready=false)."
        }
    }
}

# What is online now: unchanged mods are passed on byte for byte
$live = $null
try { $live = Invoke-RestMethod "https://github.com/$Repo/releases/latest/download/catalog.json" } catch { if ($_.Exception.Response.StatusCode -ne 'NotFound') { throw } }

if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
$stage = Join-Path ([IO.Path]::GetTempPath()) 'SotfModsBuild'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory $Out, $stage, "$stage\deps" | Out-Null

$script:CoreDllPath = $null

function Build-One([string]$Id, [string]$Source, [string]$File, $Before, [scriptblock]$Pack, [scriptblock]$GetVersion, [string[]]$ExtraBuildArgs = @()) {
    $src = "$stage\$Id"
    robocopy $Source $src /E /XD bin obj /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Khong chep duoc $Source" }
    $version = & $GetVersion $src
    # Hash of the sources, so changed code can not go out under an old version number
    $list = Get-ChildItem $src -Recurse -File | Sort-Object FullName | ForEach-Object { $_.FullName.Substring($src.Length) + (Get-FileHash $_.FullName).Hash }
    $sourceHash = (Get-FileHash -InputStream ([IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes($list -join "`n")))).Hash
    $name = $File.Replace('{v}', $version); $target = "$Out\$name"
    if ($Before -and [version]$version -lt [version]$Before.version) { throw "${Id}: v$version cu hon ban dang tren mang v$($Before.version)" }
    if ($Before -and $Before.version -eq $version) {
        if ($Before.source -ne $sourceHash) { throw "${Id}: code da doi nhung van la v$version. Hay tang so ban." }
        Invoke-WebRequest ($live.baseUrl + $Before.file) -OutFile $target
        if ((Get-FileHash $target).Hash -ne $Before.sha256) { throw "${Id}: file dang tren mang khong khop ma kiem tra" }
        Write-Host "= $Id v$version (giu nguyen)"
    } else {
        $buildArgs = @('build', $src, '-c', 'Release', '-v', 'q', '-nologo', '-p:DisableCopyToGame=True', '-p:DebugType=none') + $ExtraBuildArgs
        & dotnet @buildArgs | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Build $Id that bai" }
        & $Pack $src $target
        Write-Host "+ $Id v$version" -ForegroundColor Green
    }
    if ($Id -eq 'SotfCore') {
        $builtDll = "$src\bin\Release\net6.0\SotfCore.dll"
        if (Test-Path $builtDll) {
            Copy-Item $builtDll "$stage\deps\SotfCore.dll" -Force
        } else {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $zip = [IO.Compression.ZipFile]::OpenRead($target)
            try {
                $entry = $zip.Entries | Where-Object { $_.FullName -replace '/', '\' -eq 'Mods\SotfCore.dll' } | Select-Object -First 1
                if (-not $entry) { throw 'SotfCore zip thieu Mods/SotfCore.dll' }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, "$stage\deps\SotfCore.dll", $true)
            } finally { $zip.Dispose() }
        }
        $script:CoreDllPath = "$stage\deps\SotfCore.dll"
    }
    [ordered]@{ version = $version; file = $name; sha256 = (Get-FileHash $target).Hash; source = $sourceHash }
}

# Build SotfCore first (if selected) so dependent mods always compile against the exact staged SotfCore.dll
$orderedMods = @($config.mods | Sort-Object { if ($_.id -eq 'SotfCore') { 0 } else { 1 } })
$mods = foreach ($m in $orderedMods) {
    if (-not $m.ready -and -not $All) { Write-Host "- $($m.id): chua san sang, bo qua"; continue }
    $id = $m.id
    $extra = if ($script:CoreDllPath -and $id -ne 'SotfCore') { @("-p:SotfCoreDll=$script:CoreDllPath") } else { @() }
    $built = Build-One $id (Join-Path $PSScriptRoot $m.source) "$id-{v}.zip" ($live.mods | Where-Object id -eq $id) {
        param($src, $target)
        $dir = "$stage\pack_$id"; New-Item -ItemType Directory "$dir\Mods\$id" | Out-Null
        Copy-Item "$src\bin\Release\net6.0\$id.dll" "$dir\Mods"
        Copy-Item "$src\manifest.json" "$dir\Mods\$id"
        Compress-Archive "$dir\*" $target
    } {
        param($src)
        $v = (Get-Content "$src\manifest.json" -Raw | ConvertFrom-Json).version
        $code = Select-String -Path "$src\*.cs" -Pattern 'const string Version = "([^"]+)"' | Select-Object -First 1
        if ($code -and $code.Matches[0].Groups[1].Value -ne $v) { throw "${id}: manifest.json va Version trong code khac nhau" }
        $v
    } $extra
    $entry = [ordered]@{
        id = $id; name = $m.name; description = $m.description; notes = $m.notes; removeNote = $m.removeNote
        requires = @($m.requires); data = @($m.data); keep = @($m.keep); tools = @($m.tools)
    }
    foreach ($k in $built.Keys) { $entry[$k] = $built[$k] }
    [pscustomobject]$entry
}
$launcher = Build-One 'Launcher' "$PSScriptRoot\Launcher" 'SotfMods-{v}.exe' $live.launcher {
    param($src, $target) Copy-Item "$src\bin\Release\net48\SotfMods.exe" $target
} { param($src) ([xml](Get-Content "$src\Launcher.csproj" -Raw)).Project.PropertyGroup.Version }
Copy-Item "$Out\$($launcher.file)" "$Out\SotfMods.exe" # fixed name for the link friends get

# The watch party code is a secret between the players and must never go online
$roomPath = Join-Path $PSScriptRoot '..\mods\sotf-wood-tv\packaging\room.txt'
$room = if (Test-Path $roomPath) { (Get-Content $roomPath -Raw).Trim() } else { '' }
foreach ($f in Get-ChildItem $stage, $Out -Recurse -File | Where-Object FullName -notmatch '\\obj\\') {
    $bytes = [IO.File]::ReadAllBytes($f.FullName)
    if ($f.Name -eq 'room.txt' -or ($room -ne '' -and ([Text.Encoding]::Latin1.GetString($bytes).Contains($room) -or [Text.Encoding]::Unicode.GetString($bytes).Contains($room)))) {
        throw "Ma phong xem chung bi lot vao $($f.Name)!"
    }
}

[ordered]@{ baseUrl = $BaseUrl; launcher = $launcher; loader = $config.loader; mods = @($mods) } | ConvertTo-Json -Depth 8 | Set-Content "$Out\catalog.json"
if ($Pack) {
    $packDir = "$stage\pack"; New-Item -ItemType Directory "$packDir\goi" | Out-Null
    Copy-Item "$Out\SotfMods.exe" $packDir
    Copy-Item "$Out\catalog.json", "$Out\*.zip" "$packDir\goi"
    Compress-Archive "$packDir\*" "$Out\SotfMods_goi.zip"
}
Remove-Item $stage -Recurse -Force
Get-ChildItem $Out | ForEach-Object { Write-Host ("  {0}  {1:n0} KB" -f $_.Name, ($_.Length / 1KB)) }

if (-not $Publish) { Write-Host 'Chua dang gi. Them -Publish de dang len mang.'; return }
$notes = ($mods | ForEach-Object { "- $($_.name) v$($_.version)" }) -join "`n"
# A draft becomes visible only when every file is there
& gh release create $tag (Get-ChildItem $Out).FullName --repo $Repo --title "SOTF Mods $(Get-Date -Format 'dd\/MM\/yyyy')" --notes $notes --draft
if ($LASTEXITCODE -ne 0) { throw 'Dang that bai' }
& gh release edit $tag --repo $Repo --draft=false --latest
if ($LASTEXITCODE -ne 0) { throw 'Chua cong bo duoc ban nhap' }
Write-Host "OK https://github.com/$Repo/releases/latest/download/SotfMods.exe" -ForegroundColor Green
