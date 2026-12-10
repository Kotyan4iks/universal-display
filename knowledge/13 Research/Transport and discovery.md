# Transport and discovery

Reviewed 2026-12-09 for Windows 11 and an Android API 24 floor. Retain the findings for these inputs and revisit if app support floors, hardware or transport versions change. No throughput benchmark is available.

| Path | Strength | Constraint and evidence needed |
| --- | --- | --- |
| ADB reverse | Fastest development route to the same loopback TLS listener | Developer authorization and device selection required. Measure connected state, cable modes, charging, and recovery on hardware. [ADB tools](https://developer.android.com/tools/adb) |
| Android Open Accessory | USB without requiring Android to act as USB host | Host needs to operate as the Android accessory and charge/power the bus. Validate accessory mode, permissions, Windows driver bindings, speed and simultaneous charging per phone. [Android accessory mode](https://developer.android.com/develop/connectivity/usb/accessory) |
| USB tethering | Reuses IP-level session code with a USB link | User or device policy may restrict tethering and interface access. Measure setup, trust, and automatic recovery on target hardware. |
| Direct TCP with TLS | Same local endpoint model over USB and LAN | Retransmission can hold later media data behind missing packets. Measure queue age and latency under controlled loss before adding parallel media channels. |
| DNS-SD/mDNS | Local discovery without internet dependency | Discovery results convey endpoint location. Session trust remains in pinned TLS. Compare AP isolation, name collision, permission and multicast behavior. [Android Network Service Discovery](https://developer.android.com/develop/connectivity/wifi/use-nsd), [DNS-SD](https://www.rfc-editor.org/rfc/rfc6763) |
| Raw UDP | Application control over loss and packet deadlines | Requires an explicit security and congestion-control design. Prefer measuring a mature media stack before building one from primitives. |
| QUIC | Multiplexes independent streams over UDP with encrypted transport | Select a supported Android library and profile handshake, recovery, overhead and device compatibility. [RFC 9000](https://www.rfc-editor.org/rfc/rfc9000) |
| WebRTC | Browser and native real-time media ecosystem with media and signaling tradeoffs | Adds setup and dependency surface. Measure local-only operation, low-end decoding and resource use. [WebRTC protocol overview](https://www.rfc-editor.org/rfc/rfc8825) |
| Bluetooth Classic/RFCOMM and BLE | Candidate for commands and low-bandwidth data | Validate Android and Windows pairing/permissions, negotiated throughput, queueing and energy cost. Use USB/Wi-Fi for media until supported measured Bluetooth profiles exist. [Android Bluetooth overview](https://developer.android.com/develop/connectivity/bluetooth) |

The selected foundation uses [[Transport v1]] over ADB reverse and direct LAN TCP. Candidate research is reusable as long as the versions and adapter constraints still apply. See [[ADR 002 - Pinned local transports]] and [[Performance Plan]].
