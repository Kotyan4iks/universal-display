# Device Registry

Owns trusted installation identities, last observed capability reports and trust lifecycle.

## Interface and lifecycle

`DeviceRegistry` lists and authenticates devices, updates capabilities, stores profiles and revokes trust by installation UUID. Android hardware serials and MAC addresses stay out of the protocol. Revocation must affect socket and resume authorization.

Direct dependencies are [[Device Capabilities]], [[Security]].

## Evidence and status

See [Devices.cs](../../src/UniversalDisplay.Core/Devices.cs), [[Device Profiles]], and [[Security Model]].

Current work and results appear in [[Roadmap]].
