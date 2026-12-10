# UD-007 Redmi 5A USB install restriction

- Description and affected modules. An authorized Redmi 5A returns `INSTALL_FAILED_USER_RESTRICTED` for the development APK. [[Android Client]], [[USB Transport]].
- Root cause and dependencies. MIUI V9 rejects the installer session on Android 7.1.2. The owner reported that allowing installation through USB requires a SIM on this device. The bidirectional ADB reverse check is independent of package installation.
- Reproduction. Select the authorized Redmi 5A on the existing ADB server, then run `adb -s <serial> install -r <development.apk>`. Both installer transfer modes returned the same code.
- Status and solution. Open device restriction. Retry with the user's chosen standard Android installer after obtaining the signed APK. Application connection, image, and actual phone audio remain pending.
- Test results and related work. See [[Redmi 5A USB Acceptance]], [[Xiaomi Redmi 5A]], and [[Release History]]. Installation settings were inspected read-only.
- Regression risks. Other Android vendors, MIUI builds, user restrictions, and differences between USB installation and installation from a downloaded APK.
