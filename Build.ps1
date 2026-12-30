param([string]$Sdk=$env:ANDROID_HOME,[switch]$SkipGuest,[switch]$Test,[switch]$InteractiveTest)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force dist,build | Out-Null
if(!$SkipGuest){ & .\Build-Guest.ps1 -Sdk $Sdk }
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Add-Type -AssemblyName System.Drawing
if(!('LiteIcon' -as [type])){
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class LiteIcon { [DllImport("user32")]public static extern bool DestroyIcon(IntPtr icon); }
'@
}
$bitmap=New-Object Drawing.Bitmap 64,64
$g=[Drawing.Graphics]::FromImage($bitmap)
$g.SmoothingMode='AntiAlias'
$mint=New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#70E5C5'))
$dark=New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#101319'))
$g.FillPolygon($mint,[Drawing.Point[]]@([Drawing.Point]::new(6,2),[Drawing.Point]::new(62,32),[Drawing.Point]::new(6,62)))
$g.FillRectangle($dark,18,20,6,23)
$g.FillRectangle($dark,18,37,18,6)
$handle=$bitmap.GetHicon()
$icon=[Drawing.Icon]::FromHandle($handle)
$stream=[IO.File]::Create("$PSScriptRoot\build\LiteDroid.ico")
try { $icon.Save($stream) } finally {
    $stream.Dispose();$icon.Dispose();[void][LiteIcon]::DestroyIcon($handle)
    $mint.Dispose();$dark.Dispose();$g.Dispose();$bitmap.Dispose()
}
$refs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { "/r:$net\WPF\$_.dll" }
$opts=@('/target:winexe','/out:dist\LiteDroid.exe')
if($Test){$opts=@('/target:exe','/define:WINDOW_TEST','/main:TestWindow','/out:build\TestWindow.exe','tests\Window.cs');Copy-Item dist\LiteHome.apk build\}
if($InteractiveTest){$opts=@('/target:winexe','/define:WINDOW_TEST','/out:build\LiteDroidPreview.exe');Copy-Item dist\LiteHome.apk build\}
& "$net\csc.exe" /nologo /platform:x64 /optimize+ /codepage:65001 /win32icon:build\LiteDroid.ico /win32manifest:src\app.manifest /resource:src\Dashboard.xaml,Dashboard.xaml /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xaml.dll @refs @opts src\*.cs
if($LASTEXITCODE){throw 'Failed to build LiteDroid'}
