# Security model

## Local trust

The Host selects content, grants permissions and manages client trust. The client presents authorized frames and authorized sound and can manage its connection. Its identity is generated per installation. The transport uses TLS with a pinned Host certificate established out of band. Pairing requires an unexpired invitation and a Host decision. Resume uses a separate random credential with a trusted identity.

Use documented frame bounds, avoid blocking indefinitely on malformed input, and fail closed on unknown versions or directions. Store secrets outside Git. Keep diagnostic reports free of keys, invitations, and unnecessary device identifiers. A listener bound to a selected LAN interface still requires the application handshake.

## Permissions

Track output image, sound, touch/control, microphone, camera, files and optional features independently of transport choice. Default to withheld for sensitive inputs and recording. Apply revocation to queued and future operations for the affected session. Bind input to the approved source and its coordinate mapping when that feature is available.

## User-selected runtimes

Run SWF and web content on the PC in a restricted environment. Use isolated storage, disable implicit network and broad file access, and limit subprocess lifetime and content resource budgets. Compatibility measurements hold only for the tested artifacts. Require the restrictions to pass a controlled negative test before calling a runtime isolated.

See [[Permissions]], [[Transport v1]], [[SWF rendering]], and [[Known Limitations]].
