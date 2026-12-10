# Android client build

The Android thin client is built from Java and the Android platform SDK. The first target has minimum API 24. Build notes maintain actual platform and Build Tools provenance in [[Dependency Inventory]]. Follow [README](../../README.md) for release and development commands.

Inspect the built APK's package name, version and min/target SDK. Verify signing using Android Build Tools and check the archive for native ABI-specific libraries. Report developer-key APKs as development builds. On an authorized handset record installation, activity start, capability discovery and clean uninstall separately from build verification. See [[Acceptance Procedure]] and [[Xiaomi Redmi 5]].
