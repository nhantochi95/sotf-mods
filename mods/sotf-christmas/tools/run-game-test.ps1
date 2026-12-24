# Thin wrapper delegating to the unified repo runner (..\..\..\tools\run-game-test.ps1)
param([Parameter(Mandatory)][string]$Out, [Parameter(Mandatory)][string]$SourceSave, [int]$TimeoutSec = 300)
& (Join-Path $PSScriptRoot '..\..\..\tools\run-game-test.ps1') -Target christmas -Out $Out -SourceSave $SourceSave -TimeoutSec $TimeoutSec
