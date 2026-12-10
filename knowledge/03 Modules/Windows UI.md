# Windows UI

Presents Host pairing, diagnostics, device settings and source controls.

## Interface and lifecycle

The WPF application binds commands to explicit per-device actions, with I/O off the UI thread. Disable actions where capability or permission requirements are unmet. Continue updating device state during capture and long-running media operations.

Direct dependencies are [[Device Profiles]], [[Content Manager]], [[Diagnostics]].

## Evidence and status

See [[Architecture]], [[Acceptance Procedure]], and [[UD-002 .NET runtime without SDK]].

Current work and results appear in [[Roadmap]].
