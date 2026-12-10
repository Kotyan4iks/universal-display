# Device Discovery

Finds usable transport endpoints and presents approval state to the Host.

## Interface and lifecycle

The transport-specific inventory supplies available, unauthorized or offline endpoints. Only the local USB adapter uses the ADB serial to select the authorized device. A LAN discovery response supplies a connection endpoint to pair through [[Security]].

Direct dependencies are [[Transport Manager]].

## Evidence and status

See [[USB Transport]], [[Wi-Fi Transport]], [[Bluetooth Transport]], and [[UD-001 No authorized ADB device]].

Current work and results appear in [[Roadmap]].
