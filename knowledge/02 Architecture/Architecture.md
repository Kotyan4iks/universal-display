# Architecture

Universal Display Host is the authority for device profiles, content, and permissions. Android connects, reports capabilities, presents frames, and plays authorized audio. Android has no content picker or source execution.

## Platform boundaries

| Boundary | Implementation and rollout |
|---|---|
| Host | C# and WPF on .NET 10, with async transport and media work off the UI thread |
| Android | Java, Android SDK, minimum API 24, no native Android dependencies in the initial client |
| Protocol | Versioned framed messages over TLS 1.2 or newer. See [[Transport v1]]. |
| USB | Android Debug Bridge reverse tunnel to the host loopback listener. AOA and tethering require device-specific measurements. |
| Wi-Fi | Direct IPv4 to an explicitly enabled interface. The Host creates an offline QR invitation. Discovery and possible WebRTC media remain transport extensions. |
| Device identity | Host certificate pin transmitted out of band. First connection requires a short-lived invite and host approval. A random independent credential identifies subsequent connections. |
| Content | Host-side sources render to an output size. Static frames are sent on changes and reconnect. Motion producers share a latest-image interface with bounded buffering per connection. |
| Audio | FFmpeg video audio and opt-in WASAPI endpoint or process audio share a bounded stereo PCM transport. A timestamped and encoded stream requires a negotiated protocol extension and latency measurements. |
| Windows expansion | WGC targets existing displays and windows. IddCx provides a separately signed PnP device for true extended mode. |

## Choices

- WPF provides local Windows file dialogs, rendering, and packaged Windows binaries without a browser in the control plane. A web shell would simplify cross-platform UI reuse and increase the integration cost of Windows capture and device management.
- Java keeps the API 24 client build independent of Gradle and the NDK. Kotlin remains compatible with the module boundary. Using a browser client would preclude native device capability reports and the intended USB path on older devices.
- ADB reverse and direct-IP TLS reach the same application-level handshake through separate listeners. WebRTC or QUIC can add media congestion control after measuring latency, bandwidth, and CPU on API 24 and representative devices. AOA would remove the debug setting where supported and adds a Windows USB and Android accessory interoperability dependency.
- Ruffle WebAssembly in an isolated Chromium renderer can support live playback without a visible player. The native headless exporter is useful for compatibility fixtures and offline frames. Live interaction, sound and sandbox behavior require dedicated tests. See [Ruffle exporter](https://github.com/ruffle-rs/ruffle#exporter) and [ActionScript compatibility](https://ruffle.rs/compatibility).
- The [Microsoft IddCx sample](https://github.com/microsoft/Windows-driver-samples/tree/main/video/IndirectDisplay) establishes the swap-chain and adapter callbacks. A production driver needs its own INF identity, monitor lifecycle, modes, frame delivery and a signed build.

## First acceptance scenarios

After confirming the phone in `adb devices -l`, install the signed development APK, start the Windows Host, pair over ADB reverse, inspect the reported device, display two different images and clear the client from the Host. Repeat with Wi-Fi and multiple devices when available. Run executable loopback tests while a physical device is unavailable and record device checks as pending.
