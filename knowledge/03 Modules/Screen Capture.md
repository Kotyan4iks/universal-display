# Screen Capture

Supplies an approved display or desktop region to the Host.

## Interface and lifecycle

[`WindowsCapture`](../../src/UniversalDisplay.Capture/WindowsCapture.cs) enumerates physical monitors with HMONITOR. The same Windows Graphics Capture backend streams the selected display or its selected normalized region with cursor and sizing options. Device removal, protected content and graphics policy are handled by Windows and the adapter.

Direct dependencies are [[Content Manager]], [[Permissions]].

## Evidence and status

See [[Windows capture and virtual displays]] and [[Virtual Display Driver]].

Current work and results appear in [[Roadmap]].
