# Transport v1

The client opens a TCP connection and immediately starts TLS 1.2 or 1.3. The host supplies its self-signed X.509 certificate. The client compares SHA-256 of the certificate DER with the 32-byte pin from the invitation before sending any identity or credential. The client validates the certificate dates. The local USB endpoint is `127.0.0.1` on Android.

Invitations use `ud1:<IPv4>:<port>:<pin>:<invite>`. Pin and invite are 32 bytes encoded as unpadded base64url. The invitation expires and is single-use. The host confirms the first connection. Only an accepted client stores a trusted host and a separate credential.

Each frame consists of an unsigned one-byte message type followed by a four-byte unsigned big-endian payload length and exactly that number of bytes. UTF-8 JSON has a 65,536-byte cap. Image payloads have an 8,388,608-byte cap. TCP preserves order. Unrecognized types, invalid lengths and unexpected directions terminate the session.

| Type | Sender | Payload |
|---:|---|---|
| 1 Hello | Client | JSON `{"version":1,"deviceId":"UUID","invite":"…","capabilities":{}}`. Resume uses `credential` in place of `invite`. |
| 2 Accepted | Host | JSON `{"version":1,"transport":"USB","credential":"…"}`. Transport is `USB` or `Wi-Fi`. A resume omits the credential. |
| 3 PairingRequired | Host | Empty. Client waits for a decision on the PC. |
| 4 Image | Host | PNG or JPEG bytes. A new image replaces the previous frame. |
| 5 Clear | Host | Empty. Return to the waiting screen and flush audio. |
| 6 Ping | Host | Exactly 8 opaque bytes. |
| 7 Pong | Client | The bytes received in Ping. |
| 8 Rejected | Host | JSON `{"reason":"untrusted"}`. Other reasons include `version`, `invalid`, `denied` and `busy`. |
| 9 Capabilities | Client | JSON capability object, after acceptance. |
| 10 Audio | Host | Optional stereo signed PCM 16-bit little-endian at 48,000 Hz. Nonempty, length divisible by 4, at most 19,200 bytes. |
| 11 AudioReset | Host | Empty. Flush queued audio, leaving the image visible. |

The initial capability object carries `manufacturer`, `model`, `name`, `androidVersion`, `apiLevel`, `clientVersion`, `abis` (array), `width`, `height`, `densityDpi`, `refreshHz`, `orientation` and nullable `batteryPercent`. Optional diagnostics can be nested under `hardware`, `display`, `audio`, `codecs` and `features`. Fields whose Android API cannot establish a value are absent or null. Features use `{"state":"Supported","detail":"…"}`, with states Supported, Unsupported, Unknown, Permission required, and Temporarily unavailable.

The host can send Ping about every five seconds after acceptance. The client reconnects after I/O timeout and clears output promptly. Explicit disconnect stops reconnect. The host can resend the current persistent frame on a trusted resume. A device identifier is randomly generated on app installation. The protocol carries no hardware serial or MAC address.
