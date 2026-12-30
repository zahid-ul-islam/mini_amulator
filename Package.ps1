param([string]$Sdk=$env:ANDROID_HOME,[switch]$SkipBuild)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!$SkipBuild){& .\Build.ps1 -Sdk $Sdk}
$directory=Join-Path $PSScriptRoot 'release\LiteDroid'
New-Item -ItemType Directory -Force $directory | Out-Null
# An explicit allowlist keeps user state, APK imports, SDK files and signing keys out of archives.
$files=@('dist\LiteDroid.exe','dist\LiteHome.apk','Setup.ps1','README.md','docs\Architecture.md','docs\Troubleshooting.md','docs\Results.md')
$entries=foreach($path in $files){
    Copy-Item -LiteralPath $path -Destination $directory -Force
    Join-Path $directory (Split-Path $path -Leaf)
}
Compress-Archive -LiteralPath $entries -DestinationPath 'release\LiteDroid-Windows-x64.zip' -Force
$source=@('src','guest','tests','docs','README.md','Setup.ps1','Build.ps1','Build-Guest.ps1','Package.ps1','.gitignore')
Compress-Archive -LiteralPath $source -DestinationPath 'release\LiteDroid-Source.zip' -Force
Get-FileHash 'release\LiteDroid-Windows-x64.zip','release\LiteDroid-Source.zip' -Algorithm SHA256
