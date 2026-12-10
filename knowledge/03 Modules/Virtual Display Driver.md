# Virtual Display Driver

Connects real independent Windows monitors and delivers their composed frames to the Host.

## Interface and lifecycle

The planned IddCx UMDF driver handles adapter and monitor arrival, available modes, swap-chain assignment and frame completion. The Host boundary requests a monitor lifecycle change and consumes a bounded frame channel. Require a signed INF and package and test extension, independent resolutions, disconnect and uninstall.

Direct dependencies are [[Screen Capture]].

## Evidence and status

See [[Windows capture and virtual displays]] and [[Known Limitations]].

Current work and results appear in [[Roadmap]].
