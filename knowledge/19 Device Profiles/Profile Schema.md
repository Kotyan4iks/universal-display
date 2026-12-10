# Profile schema

The Host keys profiles by a random Android installation UUID. Separate identification, cryptographic trust, last capability report and settings. Capacity and transport features can change when a client updates or rotates.

| Area | Stored or negotiated values |
| --- | --- |
| Identity and trust | Client installation UUID, hashed credential and last-seen timestamp |
| Device observation | Last received capability snapshot, orientation and related limitations |
| Output | Dimensions, frame cadence, scale/rotation/position, codec or quality selection |
| Audio and permission | Scoped image, sound, volume, input and optional permissions |
| Connectivity | Last and preferred transport, connection history |
| Content restoration | Host-owned reference, layout or scene, explicit enable or disable for automatic playback |

The [current profile and registry](../../src/UniversalDisplay.Core/Devices.cs) store still-image fit, rotation, zoom, offsets, background, opacity, volume, frame rate, quality, slide duration, repeat, speed, last content and optional resume. The registry persists records through a temporary file and atomic replacement. Additional stored permissions, preferred transport and scene state are planned. Treat future profile fields as additive and maintain secure defaults for records created by earlier builds. Test persisted settings using case 19. See [[Device Profiles]] and [[Security Model]].
