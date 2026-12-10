# Session lifecycle

1. The Host advertises an explicitly chosen endpoint to the operator. USB connects the Android loopback socket through a selected ADB reverse mapping.
2. The Android peer connects and checks the expected Host certificate pin before writing its first application message. Pairing uses a short-lived invitation. A known installation attempts resume with a separate credential.
3. The Host attaches an approved identity and profile to a live session. It can send or clear output and change separately authorized sound. Commands are scoped to that session.
4. A replacement source cancels its predecessor. Clear returns the device to a waiting presentation and flushes sound. Sound reset flushes sound while image presentation continues.
5. On network loss the client clears stale output and can try trusted resume. The Host may replay a persistent still. Explicit disconnect stops reconnect. Revoked credentials must fail on further resumes and lose current access.

Use [[Transport v1]] for message order and sizes. See [[Security Model]], [[Device Profiles]], and [[Session Manager]] for policy and ownership.
