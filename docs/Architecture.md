# Architecture and compatibility

## Runtime choice

| Component | Decision and tradeoff |
|---|---|
| Android Emulator 37.3.10 | The SDK's QEMU-based engine already implements the Android boot chain, virtual hardware, host input, sound, networking, snapshots and guest graphics. A stock QEMU port plus Android-x86 would need a separately validated boot, video, audio and device stack. |
| API 33 default AOSP, revision 2 | The verified guest has no Play Store or Play Services, and supports WebView and Android media APIs. It is a stock image with a custom home app. It retains system apps and phone framework components. A fully stripped source build was outside the tested configuration. |
| WHPX | Host API and emulator probes both reported hardware acceleration. The CIM feature listing disagreed, so setup relies on the engine's operational check. No firmware or Windows features were changed. Software CPU mode is explicitly opt-in and may fail or be much slower. |
| VirtIO and graphics | Use the image's matching ranchu kernel and device definitions. The image enables VirtioWifi, VirtioInput and VirtioSndCard. The emulator provides host routing, NAT and DNS. Host GLES translation worked on the RX 580. Automatic headless selection used SwiftShader. Software, SwiftShader and Mesa Lavapipe are fallbacks. Guest ANGLE was not available in this configuration. |
| Android media | Applications use Android MediaCodec and MediaPlayer. The image enables HardwareDecoder. The H.264 test selected c2.goldfish.h264.decoder. The log reported that NVIDIA CUVID initialization failed on AMD. An Android decoder name or working GPU rendering cannot prove hardware video decoding. No DXVA/AMD fixed-function decoding claim is made. |
| Windows interface | .NET Framework WPF uses Windows components, with no Chromium desktop runtime or resident service. Android owns its Qt rendering window. The player adjusts that window and uses a black backdrop for aspect-preserving fullscreen. No frame copying through ADB. |

## Source map

The display uses a native landscape LCD and matching skin. Android's window manager fixes the display to rotation zero at boot and on fullscreen entry. Returning to windowed mode restores the Windows frame without changing Android orientation. The desktop hides the SDK's narrow side toolbar, and the LiteDroid toolbar has no rotation command. The 768p profile uses 1366 × 768 pixels.

- `src/Profile.cs` validates settings and writes the private AVD configuration. The guest uses a growable QCOW2 overlay. Actual userdata capacity is controlled by the SDK, which reported 6 GiB despite a 3 GiB request.
- `src/Engine.cs` handles boot readiness, provisioning, explicitly targeted ADB calls, APK install, pause and stop. `src/Job.cs` starts ADB and the emulator suspended, associates each with an x64 Windows job, then resumes it. Closing the job terminates remaining descendants. Normal stop requests guest sync and emulator shutdown first.
- `src/Tools.cs` reads real manifest metadata using aapt and inventories standard native ZIP entries. It checks minimum API and ABI before installation. This does not audit dynamically loaded code, runtime downloads, ELF transitive dependencies, Play integrity requirements or content-provider restrictions.
- `src/App.cs`, `src/Dashboard.xaml`, `src/Dialogs.cs` and `src/Player.cs` own the desktop experience. Long operations run off the UI thread. The private server uses local port 5047 and device serial emulator-5576. Port collisions stop startup. There is no broad adb kill-server command.
- `guest/Home.java` lists installed user apps. System packages remain available for OS functions. `guest/Browser.java` is one WebView with HTTPS-only navigation, JavaScript, DOM storage, no JavaScript bridge, no local file access, default TLS validation and custom fullscreen media views. It depends on the WebView in the system image.
- `tests` contains the optional Android media probe, a dedicated loopback HLS fixture generator and tests for resource usage, desktop operations, settings, APK checks and disk usage. Test APKs are excluded from distribution.

## Compatibility boundary

Pure Java/Kotlin packages and APKs with x86_64 native libraries are candidates. Android's package manager and actual execution remain authoritative. The tested device reported only x86_64. A purely ARM or ARM64 package requires a publisher-provided x86_64 or compatible universal build, an officially licensed translation environment that actually exposes the required ABI, or real ARM hardware. Some other vendor images have native bridges. Their particular licensing, Google dependencies and supported ABIs need independent review. Full ARM system emulation on this x86 host would sacrifice same-ISA virtualization. No translation blobs, DRM workarounds, integrity changes or APK modifications are supplied.

No host analytics, periodic updates or advertising code is present. The emulator uses `-no-metrics`. SDK discovery, system network checks and third-party apps can make their own connections. The upstream emulator retains its own tools and controls. No claim is made that all upstream background traffic is disabled.

## Distribution scope

The ZIP contains LiteDroid code in compiled form, its own guest app, setup script and documentation. It excludes SDK runtime packages and Sportzfy. The [SDK agreement](https://developer.android.com/studio) limits the general SDK grant to Android development and gives separately open-licensed components their own terms. This build is a development and compatibility-test environment. Do not assume permission for general consumer streaming distribution. A standalone consumer product would need a cleared runtime, for example a source-built AOSP image and QEMU derivative with component-by-component notices, source obligations and codec licensing reviewed.

Further references include [emulator acceleration](https://developer.android.com/studio/run/emulator-acceleration), [AVD images](https://developer.android.com/studio/run/managing-avds), [startup options](https://developer.android.com/studio/run/emulator-commandline), and [console control](https://developer.android.com/studio/run/emulator-console).
