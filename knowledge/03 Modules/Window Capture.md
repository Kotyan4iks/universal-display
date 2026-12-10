# Window Capture

Supplies a render surface from a PC-selected Windows application window.

## Interface and lifecycle

[`WindowsCapture.StreamAsync`](../../src/UniversalDisplay.Capture/WindowsCapture.cs) consumes a selected HWND and owns its Windows Graphics Capture and Direct3D frame-pool lifetime. A size change recreates the pool and session. A minimized source waits for restored frames. The sender limits frame rate and keeps a bounded pending frame. It can scale the image, crop a normalized region and control inclusion of the cursor. Window audio uses the selected process tree.

Direct dependencies are [[Content Manager]], [[Permissions]].

## Evidence and status

The Windows fixture covers occlusion, resize, minimize and resume, source close, crop, and cancellation. The display-move and Android presentation cases still need hardware observations. See [[Foundation Evidence]] and [[Windows capture and virtual displays]].

Current work and results appear in [[Roadmap]].
