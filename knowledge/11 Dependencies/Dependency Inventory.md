# Dependency inventory

This inventory is dated 2026-12-09. Keep build-tool archives and runtime packages in ignored local paths. For a redistributed component, record the exact artifact, source and digest, verify the supplied notices and any bundled third-party obligations, and preserve the matching version's provenance.

| Dependency | Version or status | Source and licensing evidence |
| --- | --- | --- |
| .NET SDK, runtime and WPF | Local Windows x64 SDK 10.0.405 observed. System Windows Desktop runtime 10.0.11. See [SDK selection](../../global.json). | [Microsoft .NET downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), [WPF MIT license](https://github.com/dotnet/wpf/blob/main/LICENSE.TXT) and component notices supplied with any redistributed runtime |
| Windows SDK and Visual Studio Community MSBuild | SDK 10.0.26100.0. Local developer tool. | [Windows SDK](https://developer.microsoft.com/en-us/windows/downloads/windows-sdk/), [Visual Studio licenses](https://visualstudio.microsoft.com/license-terms/) |
| Android SDK | Platform 35 extension 15 revision 1 and Build Tools 35.0.0 observed in package properties. | Google's SDK repositories and [Android SDK terms](https://developer.android.com/studio/terms). Preserve applicable tool notices. |
| ADB | 1.0.41, preinstalled Platform-Tools 37.0.1 and local 37.0.4-17106620 | [Platform Tools](https://developer.android.com/tools/releases/platform-tools), [AOSP adb Apache-2.0 notice](https://android.googlesource.com/platform/packages/modules/adb/+/refs/heads/main/NOTICE) and package notices |
| Oracle JDK | Installed directories for JDK 22, 23 and 25.0.5.1. Record selected build version in [[Build Attempts]]. | [Oracle JDK licensing](https://www.oracle.com/downloads/licenses/) for the selected distribution. Local development tool. |
| Python | Python 3.12.10 observed, standard library for roadmap generation | [Python Software Foundation license](https://docs.python.org/3/license.html) |
| Microsoft Edge | 158.0.4370.61 observed. System Chromium browser under evaluation for Host SWF rendering. | [Edge terms](https://www.microsoft.com/en-us/edge/business/download) and installed package notices. WebView2 has [separate runtime distribution requirements](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution). |
| Ruffle | Local tarball `@ruffle-rs/ruffle@0.8.0`. Package SHA-256 `33e36db218a69723bf9263ccaddcabf2a8cf59d4634e28fa89a60d6969357363`. | [Ruffle project and MIT OR Apache-2.0 license](https://github.com/ruffle-rs/ruffle), [web third-party notices](https://github.com/ruffle-rs/ruffle/blob/master/web/LICENSE.md) |
| FFmpeg | LGPL Windows x64 build `n9.1-16-gc287508b84-20261209` verified with Animated WebP. LGPL `n8.1.4-6-gb017be31ff-20261209` verified for the fallback subset. Shipped separately from the Host ZIP. | [FFmpeg Builds](https://github.com/FFmpeg-Builds/FFmpeg-Builds), [upstream licensing and build configuration guidance](https://ffmpeg.org/legal.html). |
| QR generator and reader | Codecrete 3.2.1 in Windows Host. ZXing Core 3.5.4 in Android APK. | [Codecrete MIT source](https://github.com/manuelbl/QrCodeGenerator), [ZXing Apache-2.0 source](https://github.com/zxing/zxing/tree/zxing-3.5.4). The Windows notices and APK assets carry the applicable license text. |
| IddCx sample | Research reference | [Microsoft sample source](https://github.com/microsoft/Windows-driver-samples/tree/main/video/IndirectDisplay) and [repository MS-PL license](https://github.com/microsoft/Windows-driver-samples/blob/main/LICENSE) |
| Opus | Candidate | [Three-clause BSD implementation and patent terms](https://opus-codec.org/license/) |
| QUIC and WebRTC | Research only | [RFC 9000](https://www.rfc-editor.org/rfc/rfc9000), [RFC 8825](https://www.rfc-editor.org/rfc/rfc8825). Implementation and library versions remain to be selected. |

## Observed local archives

The following are digests of the local download files. Upstream signature or checksum comparison should be recorded as its own check when available.

| Archive | SHA-256 |
| --- | --- |
| dotnet-sdk-10.0.405-win-x64.zip | `d88229e853e254122027af63a802d62bbc70e3e83779b1a7adfebb00def9c794` |
| build-tools_r35_windows.zip | `5753c679a1b90bcf6fbc9945a2ce39dfb9e74f1df0831a1e1866ae5b594326f0` |
| platform-35-ext15_r01.zip | `a93712aedd4f851d9cf1f7281f7c4fe5581ce03a9df37ffc8c53a487eadf311f` |
| ffmpeg-n8.1-latest-win64-lgpl-8.1.zip | `c8d78cdb5878c08f2db0bc1dafb8d6254872ce1979e445ae0e613e4aabc00ede` |
| ffmpeg-n9.1-latest-win64-lgpl-9.1.zip | `66f82dee6e2c33899b096535dbb2f1e942c50b0825325eed183af75cf5ac8338` |

Pinned download URLs and hashes are listed in [toolchain.json](../../scripts/toolchain.json). The optional media prerequisites and their notices are listed in [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

Use the actual package configuration in attribution records. The observed 8.1 FFmpeg configured `--enable-version3`, `--disable-libx264`, and `--disable-libx265`. Capture `ffmpeg -version` and `ffmpeg -buildconf` for the executable selected by the Host. Review Ruffle web dependency notices against the pinned tarball before distribution.
