# UD-001 No authorized ADB device

| Field | Record |
| --- | --- |
| Bug ID | UD-001 |
| Description | The ADB device inventory contains no rows. The Host cannot select a physical USB peer. |
| Affected modules | [[USB Transport]], [[Device Discovery]], [[Device Capabilities]], [[Android Client]] |
| Root cause | Physical or device-side cause undetermined. ADB daemon startup succeeded, which establishes that the local command could enumerate. |
| Dependencies | ADB platform tools 37.0.1, a data-capable USB link, a powered Android device, and operator authorization |
| Status | Open environment blocker |
| Solution | Rerun enumeration when the phone is available. If ADB reports unauthorized, inspect the device and accept the intended pairing prompt with the operator. Repeat the USB acceptance path before closing. |
| Related changes | USB adapter diagnostics, [[Xiaomi Redmi 5]], [[Roadmap]] |
| Regression risks | Multiple devices, charge-only cables, unauthorized devices, and stale reverse port mappings |

## Reproduction and test result

```powershell
& 'E:/Programs/platform-tools/adb.exe' version
& 'E:/Programs/platform-tools/adb.exe' devices -l
```

Observed on 2026-12-09. ADB 1.0.41 from platform-tools 37.0.1-15733141 started its daemon on port 5037. It printed `List of devices attached` with zero device rows. No device metadata, installation, or output was observed.
