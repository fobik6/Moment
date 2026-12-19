param([string]$OutputPath)
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$libDir = Join-Path $PSScriptRoot 'lib'

$output = if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    Join-Path $repoRoot 'MomentNext.exe'
} else {
    [IO.Path]::GetFullPath($OutputPath)
}

$outDir = Split-Path -Parent $output
if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

$source = Join-Path $PSScriptRoot 'MomentNext.cs'
$wvCore = Join-Path $libDir 'Microsoft.Web.WebView2.Core.dll'
$wvWpf = Join-Path $libDir 'Microsoft.Web.WebView2.Wpf.dll'

if (-not (Test-Path $wvCore) -or -not (Test-Path $wvWpf)) {
    throw "WebView2 assemblies not found in $libDir"
}

$iconArgs = @()
$iconPath = Join-Path $repoRoot 'Moment.ico'
if (Test-Path $iconPath) {
    $iconArgs = @("/win32icon:$iconPath")
}

& $compiler @iconArgs /nologo /target:winexe /platform:x64 /optimize+ /utf8output `
    "/out:$output" `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    /reference:System.Xaml.dll `
    "/reference:$framework\PresentationFramework.dll" `
    "/reference:$framework\PresentationCore.dll" `
    "/reference:$framework\WindowsBase.dll" `
    "/reference:$wvCore" `
    "/reference:$wvWpf" `
    $source

if ($LASTEXITCODE -ne 0) {
    throw "MomentNext build failed with exit code $LASTEXITCODE"
}

Write-Host "Built $output successfully."
