# Foundation evidence

Date 2026-12-09. Development host inventory is recorded in [[Development Environment]]. Initial failed and recovered build commands go in [[Build Attempts]]. Hardware acceptance remains tracked in [[Roadmap#Acceptance results]].

## Roadmap verification

Ran `python scripts/generate-roadmap.py` and `python scripts/generate-roadmap.py --check` from the repository root with Python 3.12.10. Both exited 0 and reported 11 stages, 34 modules, 41 work items and 24 acceptance cases. The check compares both generated files with fresh output and validates the stage, module, acceptance IDs and evidence paths.

Headless Edge 158.0.4370.61 loaded the local Russian HTML with `--headless=new --disable-gpu --window-size=1280,900 --screenshot` and an isolated profile. Exit code 0, PNG 89,314 bytes. Visual review confirmed the status legend, stage rows, acceptance total and stable-build label. A Python standard-library check found no missing targets among 66 vault notes and 287 Russian panel links, and confirmed the module graph is acyclic.

## 2026-12-10 development build

On Windows x64 build 26300, `& './scripts/test.ps1' -IncludeCapture` passed after the fixes in [[Build Attempts]].

| Check | Observed result |
| --- | --- |
| Core | 6/6. Real TLS protected two independent localhost sessions, rejected wrong pins and unknown credentials, canceled a closed peer's pending request, and restored frames and registry state. Audio permission, reset, clear and revocation passed. |
| Windows Host | Nine checks for output sizing, rotation, fill, opacity, ADB parsing, QR PNG and single-writer profile lease. The portable executable launched twice with the same test profile, switched RU/EN and themes, and preserved its protected identity. |
| Android transport | Seven JVM tests, including a TLS 1.2 exchange and wrong and expired certificate failures. Seven QR checks and a cross-language decode of the exact Host-generated invite PNG. |
| Android-to-Host transport | Production Java framing and pinning connected to the actual C# DisplayServer. Approval, capabilities update, PNG, Ping/Pong, PCM, reset, clear, trusted resume and replay, and revocation all passed. |
| Media | Eleven fixture checks on FFmpeg 9.1, Ruffle 0.8.0 and Edge 158. Static SVG ignored external file references and scripts. GIF, APNG, Animated WebP, MP4/AAC and FWS/CWS produced expected test frames. Measured pause and two loop boundaries for GIF and SWF, forwarded video PCM, and activated a Flash button with PC pointer input. |
| Window capture | A generated WGC fixture passed selected HWND, expected JPEG, fit, crop, new pixels behind full occlusion, static window resize, minimize and restore, close, and cancellation. The final run had the cover foreground flag false. A separate monitor-only run stopped at its fixture-coverage guard before capturing any pixels. |
| Audio capture | Two generated process-scoped tones stayed isolated. Child-process playback arrived in its selected scope. Cancellation stopped delivery while the tone still played, and source exit stopped capture. The independent default-endpoint check also detected its generated stereo tone and stopped on cancellation. |
| Package contents | Android Build Tools verified zip alignment, API 24/35, v2/v3 signatures, launcher, RU resources, and the absence of ABI-specific libraries. The clean Windows ZIP contained Host, .NET, WPF, QR, and both native capture DLLs. A dummy extra file in the old output directory was excluded. |
| Physical Android | ADB 37.0.1 and project-local 37.0.4 listed no authorized device. Installation, screen output, camera scanning, and speaker playback on a physical phone remain pending. |

The Java checks run on a JVM. They do not exercise Android Activity rendering, BitmapFactory, Camera, or AudioTrack on-device. See [[Release History]], [[Xiaomi Redmi 5]], and [[Acceptance Procedure]].
