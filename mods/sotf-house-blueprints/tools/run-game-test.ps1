# Thin wrapper delegating to the unified repo runner (..\..\..\tools\run-game-test.ps1)
param([Parameter(Mandatory)][string]$Out, [string]$Mode = 'probe', [string]$SourceSave, [int]$TimeoutSec = 540, [switch]$KeepSave, [switch]$NoHouseMod)
& (Join-Path $PSScriptRoot '..\..\..\tools\run-game-test.ps1') -Target house -Out $Out -Mode $Mode -SourceSave $SourceSave -TimeoutSec $TimeoutSec -KeepSave:$KeepSave -NoMod:$NoHouseMod
