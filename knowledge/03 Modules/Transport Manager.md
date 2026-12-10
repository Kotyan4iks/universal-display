# Transport Manager

Adapts physical connection methods to the common session contract.

## Interface and lifecycle

An adapter accepts or connects a byte channel and reports transport identity, connection state and diagnostics. TLS and application handshake are shared. Transport selection and any future failover preserve the authenticated device identity and keep output authorization per session.

Direct dependencies are [[Protocol]].

## Evidence and status

Default transport priority is USB, Wi-Fi, then Bluetooth when adapters support an eligible path. See [[Transport and discovery]].

Current work and results appear in [[Roadmap]].
