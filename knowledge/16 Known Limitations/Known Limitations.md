# Known limitations

- USB is initially a development transport through ADB. Production accessory/tethering compatibility, charging behavior and automated recovery need representative hardware. [[UD-001 No authorized ADB device]] blocks the Redmi 5 physical path.
- Direct local IPv4 and offline QR invitation onboarding are implemented. Multicast discovery, adaptive media, and automatic transport migration are tracked in [[Roadmap]].
- Image packets and PCM use bounded queues. Hardware video coding, time-stamped A/V synchronization, advanced routing, and Android speaker output require separate evidence. The video-file PCM path operates at 1×. The system loopback route binds to the default multimedia endpoint at stream start. See [[Audio and codecs]].
- SWF support is scoped to the pinned runtime, timeline, and AVM1 fixtures. Arbitrary AVM2 files, Flash audio, and remote input each require dedicated work. The non-repeating path is bounded by the nominal root timeline. See [[SWF Compatibility]].
- True Windows extension depends on an IddCx driver. **GATE-01** requires a suitable signed package, explicit installation authorization and a test host. Maintain Secure Boot, signature verification and normal endpoint protections during the test.
- Platform expansion, monitoring, additional remote input, plugin loading and quality adaptation depend on the relevant native adapters. See [[Roadmap]].
- [[Performance Plan]] contains the test targets. Record measured USB, LAN, thermal, memory and latency results before advertising a limit.
