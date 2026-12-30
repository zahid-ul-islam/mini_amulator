param([string]$Sdk=$env:ANDROID_HOME, [string]$Source='guest', [string]$Output='dist\LiteHome.apk')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$tools = Join-Path $Sdk 'build-tools\35.0.0'
$android = Join-Path $Sdk 'platforms\android-35\android.jar'
$work = Join-Path $PSScriptRoot "build\$Source"
New-Item -ItemType Directory -Force $work, (Split-Path $Output) | Out-Null
$classes = Join-Path $work ([guid]::NewGuid().ToString())
New-Item -ItemType Directory -Force $classes | Out-Null
function Invoke-BuildTool([string]$Tool) {
    & $Tool @args
    if ($LASTEXITCODE) { throw "$Tool exited with $LASTEXITCODE" }
}
$sources = @((Get-ChildItem "$Source\*.java").FullName)
Invoke-BuildTool javac -encoding UTF-8 --release 8 -classpath $android -d $classes @sources
Invoke-BuildTool jar cf "$work\classes.jar" -C $classes .
Invoke-BuildTool "$tools\d8.bat" --min-api 26 --lib $android --output $work "$work\classes.jar"
Invoke-BuildTool "$tools\aapt.exe" package -f -M "$Source\AndroidManifest.xml" -I $android -F "$work\raw.apk"
Push-Location $work
try { Invoke-BuildTool "$tools\aapt.exe" add raw.apk classes.dex } finally { Pop-Location }
Invoke-BuildTool "$tools\zipalign.exe" -f 4 "$work\raw.apk" "$work\aligned.apk"
$key = "$PSScriptRoot\build\local.jks"
if (!(Test-Path $key)) {
    Invoke-BuildTool keytool -genkeypair -keystore $key -storepass android -keypass android -alias lite -keyalg RSA -keysize 2048 -validity 10000 -dname 'CN=LiteDroid Local Development'
}
Invoke-BuildTool "$tools\apksigner.bat" sign --ks $key --ks-pass pass:android --v4-signing-enabled false --out $Output "$work\aligned.apk"
Invoke-BuildTool "$tools\apksigner.bat" verify $Output
