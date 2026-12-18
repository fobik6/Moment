$ErrorActionPreference="Stop"
$work=Join-Path $env:TEMP ("moment-pack-"+[guid]::NewGuid())
$dist=Join-Path $work "Moment"
New-Item -ItemType Directory -Path $dist | Out-Null
if(!$env:VIRTUAL_ENV){throw "Activate a Python venv with backend/requirements.txt installed first."}
& "$env:VIRTUAL_ENV\Scripts\python.exe" -I -m PyInstaller --log-level ERROR --paths "$PSScriptRoot" --hidden-import ai_worker --hidden-import media_ops --collect-data cv2 --add-data "$PSScriptRoot\FSRCNN_x2.pb;." --onedir --console --name PhotoWorker --specpath $work --workpath "$work\build" --distpath $dist --exclude-module matplotlib --exclude-module tkinter --exclude-module scipy --exclude-module pandas --exclude-module torch --exclude-module IPython "$PSScriptRoot\photo.py"
if($LASTEXITCODE){throw "PhotoWorker build failed"}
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
Compress-Archive -LiteralPath $dist -DestinationPath "$work\Moment-Windows.zip"
