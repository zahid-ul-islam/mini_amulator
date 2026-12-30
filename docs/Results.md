# Local validation

## Landscape update, 31 December 2026

The Windows integration test opened fullscreen directly from a stopped device, started the guest browser, returned to Home and deliberately changed the guest orientation before the final entry. All four fullscreen entries and exits passed at 1280 × 720 and again at 1366 × 768. With the 768p setting, Android reported 1366 × 768, the player occupied the entire 1366 × 768 monitor at (0, 0), and each exit restored the same landscape window. The tests used button events and checked real window bounds and Android display state. Keyboard shortcuts were not part of these checks. Thirteen unit checks passed. Reproduce the native display test after building with `Build.ps1 -SkipGuest -Test` by running `build\TestWindow.exe fullscreen native`.

The resource numbers below are from 30 December, before the landscape update.

## Host and runtime

- Windows x64 build 26300, AMD Ryzen 5 5600, 16 GB installed, Radeon RX 580 2048SP driver 31.0.21925.1001, 1366 × 768 desktop.
- Emulator 37.3.10, WHPX operational, AOSP API 33 default x86_64 revision 2, platform-tools 37.0.1. Android reported only `x86_64` and WebView 101.0.4951.61.
- Two vCPUs, 720 × 1280 rotatable display, measured refresh approximately 30 Hz, host GPU. The SDK raised the 1,024 MB request to 2,048 MB. Guest `MemTotal` was 2,013,968 KiB. The renderer reported Android Emulator OpenGL ES Translator on the RX 580. No Windows feature changes were needed.

## Resource measurements

The following test uses the compressed installation and a dedicated, previously initialized AVD, no Qt display window and no desktop controller. The HLS probe used Android VideoView/MediaPlayer with H.264 at 30 fps and silent stereo AAC. Local testsrc2 clips ran from a loopback HTTP server through 10.0.2.2. Both sources played on the 720p display. The 1080p test concerns source decoding, not a 1080p physical output. No protected content was involved.

| Scenario | Sample | Mean CPU | Mean working set | Peak sample | Dropped / reported frames |
|---|---:|---:|---:|---:|---:|
| LiteDroid Home | 15.29 s | 0.68% | 2,658.2 MiB | 2,660.4 MiB | — |
| Paused | 6.12 s | 0.15% | 2,654.9 MiB | 2,655.2 MiB | — |
| 720p HLS | 13.21 s | 9.51% | 2,983.1 MiB | 2,986.5 MiB | 6 / 446 |
| 1080p HLS | 13.25 s | 9.85% | 2,993.8 MiB | 2,998.0 MiB | 0 / 444 |

The frame counts are Android MediaPlayer counters about 14.5 seconds into playback. The player position reached 14.37 seconds for 720p and 14.30 seconds for 1080p. A second 720p trial missed its metrics callback before shutdown. The final test above waits for the callback and fails if the data is missing. The final test device used 576.90 MiB after shutdown.

CPU is the Windows job's accumulated processor seconds divided by wall time and twelve logical processors. Memory is the mean and largest sampled sum of process working sets, including QEMU, the SDK launcher, its helpers and dedicated ADB. Shared pages can be counted twice. Samples are about one second apart. These figures exclude the test runner, HTTP fixture, dedicated GPU memory and the dashboard. They do not measure the complete foreground UI during streaming. A separate visible dashboard test showed 80.0 MiB working set after 1.6 seconds. No long-duration or thermal test was performed.

- First headless boot to Android completion took 54.07 s with the host renderer. The compressed cold boot of an initialized guest took 23.46 s to the boot property. From a dashboard button press to ready, a visible cold boot took 27.55 s and shutdown took 2.04 s. Quick Boot restored an automatic snapshot in 703 ms according to the engine. That is only snapshot loading time.
- The initial uncompressed HLS run reported 9 dropped frames out of 440 at 720p and 3 out of 447 at 1080p. The probe saw c2.goldfish.h264.decoder and c2.android.aac.decoder. Host logs included a failed NVIDIA CUVID initialization and some H.264 warnings. Fixed-function decoding on AMD was not verified. Video output started, Android audio entered the started state and playback advanced. Audible output, lip sync, sustained smoothness, DRM and real-world streams were not validated.
- Uncompressed emulator, system image, platform-tools and build-tools 35.0.0 totaled 5,483.73 MiB logical. After LZX compression of the image and emulator these reported 723.99, 423.85, 16.74 and 138.16 MiB respectively, about 1,302.74 MiB total. One stopped, cold-boot test AVD used 548.90 MiB. Together that sample used about 1,852 MiB plus the small portable files. Excludes existing command-line tools, JDK, build inputs and SDK caches. Quick Boot retained about 2 GiB more. User data and temporary boot files increase this figure. Disk measurements used GetCompressedFileSize per file. The values are not total free-space deltas.
- RAM and cold-start goals were missed. The desktop-alone RAM and headless idle CPU samples met their targets. Pausing reduced CPU use with little reduction in resident memory.

## Functional checks

| Check | Observation |
|---|---|
| APK installation and launch | Installed the real LiteHome and HLS probe APKs. Explicit launcher resolution worked. Uninstall returned Success. |
| Browser and network | Guest screenshot showed a rendered external HTTPS page over host networking. No Play Store or Play Services package was found. |
| Input and display | Windows control test sent Home, Back, volume down/up and rotation. Guest rotation changed from 0 to 3. Fullscreen landscape bounds reached 1365 × 768 and restored the previous bounds. Physical keyboard typing and mouse gestures were not separately instrumented. |
| Persistence | LiteHome and its Home assignment survived a subsequent boot. A test marker survived snapshot restore. |
| Resource controls | Dashboard button test reached Running, opened Browser, paused, resumed and stopped. No adb, emulator, netsimd or qemu process remained in the post-test check. The idle predicate allowed Home and rejected Browser and both streams. A full five-minute unattended cycle was not timed. Cache trimming returned without error. Destructive reset was not tested against user data. |
| Automated checks | Twelve assertions passed for settings, launch flags, package names, the real APK manifest, API/ABI filtering and generated screen profiles. The ARM-only rejection check uses a constructed metadata set. |
| Sportzfy | No APK was provided. Package identity, minimum API, permissions, native libraries, login, playback and compatibility remain unknown. |

## Repeat the tests from source

Use the same SDK for all commands. Build first. The optional Python dependency supplies an FFmpeg executable solely for generating local video. The benchmark runs with the dedicated test device in `build\Data`, clears that test device's logcat and requests a cache trim. Keep the real player closed during tests.

```powershell
.\tests\Unit.ps1
python -m pip install --target build\media-tools imageio-ffmpeg==0.6.0
.\Build-Guest.ps1 -Source tests -Output build\Probe.apk
.\tests\Media.ps1
.\tests\Benchmark.ps1 -Graphics host
.\Build.ps1 -SkipGuest -Test
.\build\TestWindow.exe dashboard
.\build\TestWindow.exe player
.\tests\Storage.ps1
```

The player test briefly displays and resizes the owned Android window. Repeat the player test to exercise Quick Boot restoration. The dashboard test uses a cold session. Do not leave the test server running when a test is interrupted.
