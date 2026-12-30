param([ValidateSet('auto','host','software')][string]$Graphics='host')
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /platform:x64 /optimize+ /out:build\Bench.exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll src\Profile.cs src\Tools.cs src\Engine.cs src\Job.cs tests\Bench.cs
if($LASTEXITCODE){throw 'Compilation failed'}
Copy-Item dist\LiteHome.apk build\
$web=Start-Process -FilePath (Get-Command python.exe).Source -ArgumentList '-m http.server 18762 --bind 127.0.0.1 --directory build/streams' -WindowStyle Hidden -PassThru -RedirectStandardError build\requests.log
try {
    Start-Sleep 1
    if($web.HasExited){throw 'Local HTTP server failed'}
    & .\build\Bench.exe $Graphics
    if($LASTEXITCODE){throw 'Test failed'}
} finally {if(!$web.HasExited){$web.Kill()}}
