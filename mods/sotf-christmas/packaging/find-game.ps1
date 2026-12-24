# Shared by setup.ps1 and uninstall.ps1. ASCII only: Windows PowerShell 5 misreads UTF-8 without BOM.
function Find-Game {
    $dirs = New-Object System.Collections.Generic.List[string]
    $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if ($steam) {
        $steam = $steam -replace '/', '\'
        $dirs.Add($steam)
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            Select-String -Path $vdf -Pattern '"path"\s+"([^"]+)"' | ForEach-Object {
                $dirs.Add(($_.Matches[0].Groups[1].Value -replace '\\\\', '\'))
            }
        }
    }
    foreach ($root in (Get-PSDrive -PSProvider FileSystem).Root) {
        foreach ($sub in 'SteamLibrary', 'Steam', 'Games\Steam', 'Game\Steam', 'Program Files (x86)\Steam') {
            $dirs.Add([IO.Path]::Combine($root, $sub))
        }
    }
    foreach ($d in ($dirs | Select-Object -Unique)) {
        $g = [IO.Path]::Combine($d, 'steamapps\common\Sons Of The Forest')
        if ([IO.File]::Exists("$g\SonsOfTheForest.exe")) { return $g }
    }
    Write-Host '[!] Khong tu tim thay game. Steam -> chuot phai game -> Manage -> Browse local files' -ForegroundColor Yellow
    $g = (Read-Host '    Dan duong dan thu muc game vao day').Trim().Trim('"')
    if ($g -and [IO.File]::Exists("$g\SonsOfTheForest.exe")) { return $g }
    throw 'Khong tim thay SonsOfTheForest.exe!'
}

function Assert-GameClosed {
    if (Get-Process -Name 'SonsOfTheForest' -ErrorAction SilentlyContinue) { throw 'Game dang mo! Hay TAT GAME roi chay lai.' }
}
