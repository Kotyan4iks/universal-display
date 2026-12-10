# Audio Routing

Applies permission, source selection, mute and volume independently to each authorized session.

## Interface and lifecycle

[`SessionAudio`](../../src/UniversalDisplay.Host/SessionAudio.cs) selects one route per paired client. The choices are decoded video, the authorized captured application's process tree, or the system's default render endpoint. A source change resets the explicit grant. Mute, stop, reconnect, and revocation gate the 48 kHz stereo PCM path and flush queued samples. Each active route applies its own volume.

Direct dependencies are [[Audio Capture]], [[Session Manager]], [[Permissions]].

## Evidence and status

See [[Transport v1]], [[Permissions]], and [[Audio Playback]].

Current work and results appear in [[Roadmap]].
