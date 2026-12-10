# Bluetooth Transport

Defines a future local-control and experimental media transport.

## Interface and lifecycle

The planned adapter supplies discovered endpoints and connection metrics to [[Transport Manager]]. Platform pairing precedes application authorization. A bounded command and telemetry flow can run alongside authenticated USB or Wi-Fi media.

Direct dependencies are [[Transport Manager]].

## Evidence and status

Classic and BLE require independent throughput, battery, permission and interop evidence before media capability is advertised. See [[Transport and discovery]].

Current work and results appear in [[Roadmap]].
