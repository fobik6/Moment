param([string]$OutputZip)
$ErrorActionPreference="Stop"
$work=Join-Path $env:TEMP ("moment-pack-"+[guid]::NewGuid())
$dist=Join-Path $work "Moment"
New-Item -ItemType Directory -Path $dist | Out-Null
if(!$env:VIRTUAL_ENV){throw "Activate a Python venv with backend/requirements.txt installed first."}
$basePrefix = (& "$env:VIRTUAL_ENV\Scripts\python.exe" -c "import sys; print(sys.base_prefix)").Trim()
$condaBin = Join-Path $basePrefix "Library\bin"
$buildOrigPath = $env:Path
try {
    if (Test-Path $condaBin) { $env:Path = "$condaBin;$env:Path" }
    & "$env:VIRTUAL_ENV\Scripts\python.exe" -I -m PyInstaller --log-level ERROR --paths "$PSScriptRoot" --hidden-import ai_worker --hidden-import media_ops --hidden-import media_studio --hidden-import win_audio --hidden-import perf_guard --hidden-import feature_store --hidden-import doc_index --hidden-import library_health --hidden-import task_queue --hidden-import local_server --hidden-import doc_classifier --hidden-import catalog_store --hidden-import trash_manager --collect-data cv2 --add-data "$PSScriptRoot\FSRCNN_x2.pb;." --onedir --console --name PhotoWorker --specpath $work --workpath "$work\build" --distpath $dist --exclude-module matplotlib --exclude-module tkinter --exclude-module scipy --exclude-module pandas --exclude-module torch --exclude-module IPython --exclude-module unittest --exclude-module pydoc --exclude-module doctest "$PSScriptRoot\photo.py"
    if($LASTEXITCODE){throw "PhotoWorker build failed"}
} finally { $env:Path = $buildOrigPath }

# Prune unused OpenCV cascade XMLs (keep only haarcascade_frontalface_default.xml) and any stale duplicate ffmpeg DLLs
$cv2Dir=Join-Path $dist "PhotoWorker\_internal\cv2"
$cv2Data=Join-Path $cv2Dir "data"
if(Test-Path $cv2Data){
    Get-ChildItem $cv2Data -Filter "*.xml" | Where-Object { $_.Name -ne "haarcascade_frontalface_default.xml" } | Remove-Item -Force
}
$ffDlls=@(Get-ChildItem $cv2Dir -Filter "opencv_videoio_ffmpeg*.dll" -ErrorAction SilentlyContinue | Sort-Object Name)
if($ffDlls.Count -gt 1){
    $keep = $ffDlls | Where-Object { $_.Name -match "ffmpeg4\d+_64\.dll" } | Select-Object -Last 1
    if(-not $keep){ $keep = $ffDlls | Select-Object -Last 1 }
    foreach($dll in $ffDlls){ if($dll.FullName -ne $keep.FullName){ Remove-Item -Force $dll.FullName } }
}

$root=Split-Path $PSScriptRoot
& "$root\build.ps1" -OutputPath "$dist\Moment.exe"
Copy-Item "$root\Moment.ico","$root\Moment-logo.png" $dist
Copy-Item "$PSScriptRoot\FSRCNN-*.txt" $dist
Write-Output $dist
$oldPath=$env:Path
try {
    $env:Path="$env:SystemRoot\System32"
    $worker="$dist\PhotoWorker\PhotoWorker.exe"
    $colors=& $worker palette "$dist\Moment-logo.png"
    if($LASTEXITCODE -or !$colors){throw "Portable palette test failed"}
    $test=Start-Process -FilePath $worker -ArgumentList enhance -RedirectStandardInput "$dist\Moment-logo.png" -RedirectStandardOutput "$work\enhanced.png" -WindowStyle Hidden -Wait -PassThru
    if($test.ExitCode -or (Get-Item "$work\enhanced.png").Length -lt 100){throw "Portable enhancement test failed"}
} finally { $env:Path=$oldPath }
$zipTarget = if([string]::IsNullOrWhiteSpace($OutputZip)){ Join-Path $work "Moment-Windows.zip" } else { [IO.Path]::GetFullPath($OutputZip) }
if(Test-Path $zipTarget){ Remove-Item -Force $zipTarget }
Compress-Archive -LiteralPath $dist -DestinationPath $zipTarget -CompressionLevel Optimal
Write-Output $zipTarget
