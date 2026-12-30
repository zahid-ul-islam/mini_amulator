# LiteDroid for Windows x64

LiteDroid runs a dedicated Android 13 AOSP virtual device with a small WPF control window, an Android home screen and an HTTPS WebView browser. It uses a separate SDK installation for Android development and compatibility testing. No Sportzfy APK, Android system image, emulator binary, Google Play service, or signing key is included in the portable archive.

**Important limits.** Only x86_64 was reported by the tested guest. Sportzfy was not supplied or tested. WebView 101 is dated. Use only trusted test content, avoid sensitive sign-ins and treat imported APKs as untrusted code. The measured RAM exceeds the requested budget. See **Results.md** for the exact hardware, performance and coverage. In the source tree the supplementary guides are under `docs`.

## Run on the prepared PC

1. Open `release\LiteDroid\LiteDroid.exe` or extract the entire ZIP into any writable folder. Leave `LiteHome.apk` beside the executable. Android data stays under `Data` there.
2. Select **Start Android**. A separate display window handles mouse, keyboard and audio. The first boot may take about a minute. The dashboard shows the effective memory once Android is ready.
3. **Browser** opens the guest WebView. Enter an HTTPS URL and press Go. The browser opens no default website.
4. **Sportzfy** asks for the APK on first use. Review its package, permissions and libraries, then install it. The shortcut is saved after Android confirms installation. Use **Install APK** for other standalone APKs. Open installed apps from Android Home. Launchers are resolved by package, without relying on a guessed Sportzfy ID.
5. Click **Full screen** beside **Settings** to start Android directly in fullscreen. With Android running, use the button above the active player window or press **F11**. The device stays horizontal when entering and leaving fullscreen. Press **F11** or **Esc** to exit, or move the mouse to the top edge and click **Exit full screen**. **Stop Android** shuts down the VM. Closing the dashboard does the same.

For a 1366 × 768 monitor, select **Settings → Resolution → 768p** and restart Android once. The executable accepts `--fullscreen` to open directly in landscape fullscreen.

## Set up another Windows 11 PC

Use the Windows x64 build and a writable NTFS directory. Allow about 10 GB free for downloads and setup. The final size depends on compression, apps and snapshots. The interface uses Windows .NET Framework 4.8. For firmware and graphics checks run Windows PowerShell from the extracted folder.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Setup.ps1 -Compact
```

The script uses `ANDROID_HOME` or `ANDROID_SDK_ROOT` when set. Otherwise it prepares `Sdk` beside itself. Add `-Sdk "D:\LiteDroidSdk"` for a separate directory. It records the selected path in `sdk.path`. Close emulators using that SDK before compression. `-Compact` applies reversible Windows LZX compression to the emulator directory and the API 33 system image. Omit it to leave SDK files uncompressed. `-CheckOnly` performs checks without installation. The application never updates the SDK automatically.

The script requests missing platform-tools, emulator, the default API 33 x86_64 image and build-tools 35.0.0 for the APK inspector. A fresh installation requires internet access and user acceptance of the applicable [Android SDK terms](https://developer.android.com/studio). The existing-SDK path was exercised on the target machine. A completely clean SDK bootstrap was not tested. Older command-line tools may require JDK 17. Use Windows Features to enable **Windows Hypervisor Platform** if acceleration is unavailable, then restart Windows. Intel VT-x or AMD SVM must be available.

## Resource settings

Device settings apply at the next boot. Defaults are two cores, 1,024 MB requested, 720p at 30 Hz, host GPU, hardware virtualization on, Windows default audio and cold boot. The tested emulator enforces 2,048 MB for this image. A display refresh request cannot raise a video's source frame rate. **Quick Boot** trades disk space for faster startup. A cold session discards the automatic checkpoint on exit. The persistent app partition is separate.

Auto-pause only runs when both windows have been minimized for five minutes and the guest is at LiteDroid Home with no detected media or foreground service. Restore either window to resume. Manual pause can interrupt playback. **Trim caches** asks Android to free cache space across apps. **Reset Android** is available when stopped and erases the virtual device after confirmation.

## Build from source

Use Windows PowerShell 5.1, a JDK 17 installation with `java`, `javac`, `keytool` and `jar` on PATH, and the Windows .NET Framework x64 compiler. Run from the project root.

```powershell
$env:ANDROID_HOME = 'D:\Android\Sdk'  # use your actual SDK path
.\Setup.ps1 -BuildTools
.\Build.ps1
.\tests\Unit.ps1
.\Package.ps1 -SkipBuild
```

The build also requires `platforms;android-35` for compilation. `Build-Guest.ps1` compiles Android Java, builds DEX with D8, packages and aligns LiteHome and signs it with a locally generated development key. Retain `build\local.jks` privately for updating your own install. This is a local development key with a public development password. Never use it for publishing. The portable artifact contains an unsigned Windows EXE. Rebuilding with a different guest signing key requires a fresh test AVD or uninstalling the prior LiteHome package. The distribution script has an explicit file allowlist.

## Uninstall

Stop and close LiteDroid, back up any data you want, and remove its portable directory, including `Data`. There is no Windows service, installer registry entry or startup task. A dedicated local `Sdk` can be removed with that folder. If you selected an external SDK, remove only packages you no longer need through Android SDK Manager. Preserve shared SDKs, ADB keys and other development devices. SDK tools can leave shared user-level caches.

For component details, license boundaries and alternatives see **Architecture.md**. For specific errors see **Troubleshooting.md**.
