param([string]$OutputPath)
$ErrorActionPreference = 'Stop'

$nextBuild = Join-Path $PSScriptRoot 'shell\build-next.ps1'
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    & $nextBuild
} else {
    & $nextBuild -OutputPath $OutputPath
}
