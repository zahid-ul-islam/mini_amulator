$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
Copy-Item dist\LiteHome.apk build\
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /out:build\Unit.exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll src\Profile.cs src\Tools.cs tests\Unit.cs
if($LASTEXITCODE){throw 'Unit test compilation failed'}
& .\build\Unit.exe
if($LASTEXITCODE){throw 'Unit tests failed'}
