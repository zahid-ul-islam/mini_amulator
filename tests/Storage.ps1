param([string]$Sdk=$env:ANDROID_HOME)
Set-Location "$PSScriptRoot\.."
if(!('LocalDiskSize' -as [type])) {
Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
public static class LocalDiskSize{
[DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]static extern uint GetCompressedFileSize(string name,out uint high);
public static long Bytes(string path){uint high;uint low=GetCompressedFileSize(path,out high);return ((long)high<<32)+low;}
}
'@
}
foreach($dir in "$Sdk\emulator","$Sdk\system-images\android-33\default\x86_64","$Sdk\platform-tools","$Sdk\build-tools\35.0.0","build\Data\avd","dist\Data\avd","release\LiteDroid"){
    if(!(Test-Path $dir)){continue}
    $files=Get-ChildItem -LiteralPath $dir -Recurse -File
    $size=($files|Measure-Object -Property Length -Sum).Sum
    $space=($files | ForEach-Object {[LocalDiskSize]::Bytes($_.FullName)} | Measure-Object -Sum).Sum
    '{0} logical {1:N2} MiB, filesystem size {2:N2} MiB' -f $dir,($size/1MB),($space/1MB)
}
