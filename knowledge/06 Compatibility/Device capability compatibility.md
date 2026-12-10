# Device capability compatibility

The initial client floor is API 24 (Android 7.0). The Java-only APK can target ARMv7 and ARM64 without ABI-specific payloads. Runtime behavior and compatibility depend on each OS version and device and require physical checks.

| Capability | Android API | Fallback and evidence |
| --- | --- | --- |
| Model, OS, ABIs | Build and Build.VERSION | Omit unavailable identifying values. Use a random install UUID. |
| Screen modes, orientation and density | Display, display mode and display metrics | Record logical vs physical modes separately. Recheck after rotation. |
| System memory and features | ActivityManager and PackageManager | Report supported, unsupported or unknown based on actual API result. |
| Decoder profile, levels, dimensions | MediaCodecList and MediaCodecInfo | Probe the exact stream before advertising a playable profile. Older APIs may leave hardware/software classification unknown. |
| Audio outputs and inputs | AudioManager | Respect route and permission state. Query capability without capturing a microphone. |
| Battery, sensors and connectivity | BatteryManager, SensorManager and documented connectivity APIs | Retain unknown, permission required, and temporarily unavailable as distinct states. |

API details come from [Android Build](https://developer.android.com/reference/android/os/Build), [Display.Mode](https://developer.android.com/reference/android/view/Display.Mode), and [MediaCodecInfo](https://developer.android.com/reference/android/media/MediaCodecInfo). Current device evidence is in [[Xiaomi Redmi 5]].
