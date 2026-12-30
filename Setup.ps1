[CmdletBinding()]
param(
    [string]$Sdk=$env:ANDROID_HOME,
    [switch]$BuildTools,
    [switch]$Compact,
    [switch]$CheckOnly
)
$ErrorActionPreference='Stop'
if(!$Sdk){$Sdk=$env:ANDROID_SDK_ROOT}
if(!$Sdk){$Sdk=Join-Path $PSScriptRoot 'Sdk'}
$Sdk=[IO.Path]::GetFullPath($Sdk)
if (![Environment]::Is64BitOperatingSystem -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64'){ throw 'Use x64 Windows PowerShell on an AMD or Intel computer.' }
if (!('LiteHost' -as [type])) {
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class LiteHost {
    [DllImport("kernel32")] public static extern bool IsProcessorFeaturePresent(uint id);
    [DllImport("winhvplatform")] public static extern int WHvGetCapability(int code,out int value,int size,out int written);
    [DllImport("d3d11")] static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr module,uint flags,IntPtr levels,uint count,uint sdk,out IntPtr device,out int level,out IntPtr context);
    public static int D3D(){
        IntPtr d,c;int level;
        if(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,0,IntPtr.Zero,0,7,out d,out level,out c)!=0)return 0;
        Marshal.Release(c);Marshal.Release(d);return level;
    }
}
'@
}
$cpu=(Get-ItemProperty 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0').ProcessorNameString
$virt=[LiteHost]::IsProcessorFeaturePresent(21)
$present=0;$written=0
try { $null=[LiteHost]::WHvGetCapability(0,[ref]$present,4,[ref]$written) } catch { $present=0 }
Write-Host "CPU $cpu"
Write-Host "Virtualization firmware flag $virt | Windows hypervisor API $present"
if(!$virt -and !$present){Write-Warning 'Enable SVM (AMD) or VT-x (Intel) in UEFI, save changes and reboot.'}
Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "Graphics $($_.Name) | driver $($_.DriverVersion)" }
$level=[LiteHost]::D3D()
Write-Host ('Hardware Direct3D feature level 0x{0:X}. Android OpenGL is checked during boot.' -f $level)
if($level -lt 0xb000){Write-Warning 'Hardware D3D11 unavailable. Select software graphics in Settings.'}
Write-Host "SDK $Sdk"
$env:ANDROID_SDK_ROOT=$Sdk
$env:ANDROID_HOME=$Sdk
$cli=Join-Path $Sdk 'cmdline-tools\latest\bin\android.exe'
$manager=Join-Path $Sdk 'cmdline-tools\latest\bin\sdkmanager.bat'
$required=[ordered]@{
    'platform-tools'='platform-tools\adb.exe'
    'emulator'='emulator\emulator.exe'
    'system-images;android-33;default;x86_64'='system-images\android-33\default\x86_64\system.img'
    'build-tools;35.0.0'='build-tools\35.0.0\aapt.exe'
}
if($BuildTools){$required['platforms;android-35']='platforms\android-35\android.jar'}
$missing=@($required.Keys | Where-Object { !(Test-Path -LiteralPath (Join-Path $Sdk $required[$_])) })
if($missing.Count -and $CheckOnly){throw "Missing SDK packages: $($missing -join ', ')"}
if($missing.Count -and !(Test-Path $cli) -and !(Test-Path $manager)) {
    Write-Host 'Review the Android SDK terms at https://developer.android.com/studio before downloading. The SDK is for Android development.'
    if((Read-Host 'Type ACCEPT if you agree and want to download the official command-line tools') -cne 'ACCEPT'){throw 'SDK terms were not accepted.'}
    $temp=Join-Path $env:TEMP ("LiteDroid-"+[guid]::NewGuid().ToString())
    New-Item -ItemType Directory -Path $temp | Out-Null
    $zip=Join-Path $temp 'tools.zip'
    & curl.exe -fL --retry 2 -o $zip 'https://dl.google.com/android/repository/commandlinetools-win-16111833_latest.zip'
    if($LASTEXITCODE -or (Get-FileHash -LiteralPath $zip -Algorithm SHA1).Hash -ne '57D04F2D75EB8E8FFFC5000A987E5DE4B5A63E9D'){throw 'Official archive missing or repository checksum mismatch.'}
    $destination=Join-Path $Sdk 'cmdline-tools\latest'
    if(Test-Path $destination){throw "Existing incomplete installation at $destination. Choose a clean SDK directory."}
    Expand-Archive -LiteralPath $zip -DestinationPath $temp
    New-Item -ItemType Directory -Force (Split-Path $destination) | Out-Null
    Move-Item -LiteralPath (Join-Path $temp 'cmdline-tools') -Destination $destination
    Remove-Item -LiteralPath $zip
    Remove-Item -LiteralPath $temp
}
foreach($name in $missing) {
    Write-Host "Installing $name"
    if(Test-Path $cli){ & $cli "--sdk=$Sdk" sdk install $name }
    else {
        if(!(Get-Command java.exe -ErrorAction SilentlyContinue)){throw 'This SDK manager needs JDK 17 on PATH.'}
        $list=Join-Path $env:TEMP ("LiteDroid-"+[guid]::NewGuid().ToString()+".txt")
        [IO.File]::WriteAllText($list,$name,[Text.Encoding]::ASCII)
        try { & $manager "--sdk_root=$Sdk" "--package_file=$list" } finally { Remove-Item -LiteralPath $list }
    }
    if($LASTEXITCODE -or !(Test-Path -LiteralPath (Join-Path $Sdk $required[$name]))){throw "Package $name missing after setup. Check SDK licenses, available disk space and network access."}
}
if(!$CheckOnly){
    if($Compact){
        Write-Host 'Applying reversible Windows LZX compression. Close any emulators before setup.'
        & compact.exe /C /EXE:LZX (Join-Path $Sdk $required['system-images;android-33;default;x86_64'])
        if($LASTEXITCODE){Write-Warning 'Image compression unavailable. Continuing without it.'}
        Push-Location -LiteralPath (Join-Path $Sdk 'emulator')
        try{ & compact.exe /C /S /Q /I /EXE:LZX * } finally {Pop-Location}
    }
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'sdk.path'),$Sdk)
}
& "$Sdk\emulator\emulator.exe" -accel-check
if($LASTEXITCODE){throw 'Enable Windows Hypervisor Platform in Windows Features, reboot, then retry Setup.ps1. Also check VT-x/SVM.'}
Write-Host 'LiteDroid runtime checks passed.'
