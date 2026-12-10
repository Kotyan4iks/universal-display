# Xiaomi Redmi 5A

Physical USB test target approved on 2026-12-10.

| Property | Observed value |
| --- | --- |
| Model and ADB product | Redmi 5A, `riva` |
| Operating system | Android 7.1.2, API 25, MIUI V9 |
| ADB ABI list | `arm64-v8a,armeabi-v7a,armeabi` |
| Physical size | 720 × 1280 in the portrait coordinate system |
| Windows device | Xiaomi ADB interface, WinUSB service, started |
| Authorized ADB state | `device` on the existing server on port 5037 |

A bidirectional ADB reverse probe passed on the USB cable. The phone rejected streamed and push-based APK installation with `INSTALL_FAILED_USER_RESTRICTED`. The owner reported that the MIUI USB-install option was unavailable without a SIM on this phone. See [[Redmi 5A USB Acceptance]] and [[UD-007 Redmi 5A USB install restriction]].
