# First delivery

Use the [[Architecture]] and [[Transport v1]] notes as execution contracts. Respect the Android API 24 floor, Windows 11 host target, PC authority, and explicit permission for sensitive resources. Ship software and real evidence for each completed slice.

1. Establish the build environment and the project memory. Confirm the OS, SDKs and ADB inventory. Initialize Git and record architecture choices. Make the roadmap views reproducible from one state file.
2. Implement framing, invite/credential validation, explicit host approval, and separate session output. Prove the exact wire bytes and invalid-length handling. Exercise unknown/revoked credentials, failed certificate pins, disconnected peers, and simultaneous peers over real loopback TLS.
3. Implement Android discovery of local capabilities, pinned TLS, approval, rendering and reconnection. Build and verify the APK with min API 24 and no architecture-specific native libraries. Use device instrumentation when a device is available.
4. Implement the Windows UI, ADB permission-aware steps, host profiles, still rendering, preview and change/clear behavior. Test fit/fill/rotation and behavior after a reconnect. Package the Host.
5. Add playback sources in order of readiness. Verify animated frames and pause or loop against deterministic fixtures, then integrate offscreen Flash and video. Record codec, input and capture limitations against the acceptance matrix.
6. Confirm every build, run the available tests and smoke checks, preserve exact commands and outputs, and update both roadmap views. Keep hardware and signing gates visible.
