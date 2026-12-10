# USB Transport

Provides local Host-to-Android communication over a USB connection.

## Interface and lifecycle

[AdbLink](../../src/UniversalDisplay.Host/AdbLink.cs) enumerates with `adb devices -l`, selects an authorized target and creates a per-target reverse port to the Host loopback listener. The client presents the same pinned certificate and invitation flow over the tunnel as on LAN. Record unauthorized and offline states separately.

Direct dependencies are [[Transport Manager]].

## Evidence and status

Compare AOA and tethering for release on representative hardware. See [[Transport and discovery]], [[UD-001 No authorized ADB device]], and [[Xiaomi Redmi 5]].

Current work and results appear in [[Roadmap]].
