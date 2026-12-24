# Thin wrapper delegating to the unified repo runner (..\..\..\tools\run-game-test.ps1)
param([Parameter(Mandatory)][string]$Out, [string]$Mode = 'cycle1', [string]$SourceSave, [int]$TimeoutSec = 360, [switch]$KeepSave, [switch]$NoDecorMod)
& (Join-Path $PSScriptRoot '..\..\..\tools\run-game-test.ps1') -Target decor -Out $Out -Mode $Mode -SourceSave $SourceSave -TimeoutSec $TimeoutSec -KeepSave:$KeepSave -NoMod:$NoDecorMod
