param([string]$OutputPath)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$output = if ([string]::IsNullOrWhiteSpace($OutputPath)) { Join-Path $PSScriptRoot 'Moment.exe' } else { [IO.Path]::GetFullPath($OutputPath) }
$outDir = Split-Path -Parent $output
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Select-Object -ExpandProperty FullName
$iconArgs = @()
if (Test-Path (Join-Path $PSScriptRoot 'Moment.ico')) { $iconArgs = @("/win32icon:$(Join-Path $PSScriptRoot 'Moment.ico')") }
& $compiler @iconArgs /nologo /target:winexe /optimize+ /utf8output "/out:$output" /reference:System.dll /reference:System.Core.dll /reference:System.Xml.dll /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/reference:$framework\PresentationFramework.dll" "/reference:$framework\PresentationCore.dll" "/reference:$framework\WindowsBase.dll" /reference:System.Xaml.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }




