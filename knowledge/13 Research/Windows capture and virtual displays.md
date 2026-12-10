# Windows capture and virtual displays

Reviewed 2026-12-09. These are distinct surfaces and test targets.

| Facility | Suitable path | Evidence and constraints |
| --- | --- | --- |
| Windows Graphics Capture | WGC window or approved active-display item | Supplies frames from a selected window or display. Test supported status, resizing, loss of a source, occlusion, minimization, focus, protected content and display moves. [Microsoft WGC documentation](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture) |
| DXGI Desktop Duplication | Physical-monitor duplication and region capture | Supplies desktop frames with metadata for changed and moved regions. Check modes, cursor, driver reset and rotated output. [Desktop Duplication API](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/desktop-duplication-api) |
| Direct3D 11 and DWM | Graphics surface handling and window behavior | Reuse native textures where possible. Record whether each test source actually produced frames while minimized, hidden or inactive. Respect OS capture restrictions. |
| IddCx | Real Windows extended monitors | UMDF driver reports monitors, supported modes and swap-chain processing to Windows. Build a separately signed PnP package and a bounded frame handoff to the Host. [IddCx overview](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/indirect-display-driver-model-overview) |

The Microsoft sample demonstrates single-monitor lifecycle and frame callbacks. It must be adapted for real frame delivery, unique INF identity, monitor lifecycle, multiple modes, power management and error handling. Capture should handle missed frames without blocking the driver swap-chain. [IddCx sample](https://learn.microsoft.com/en-us/samples/microsoft/windows-driver-samples/indirect-display-driver-sample/).

Use Microsoft signing routes suitable for rollout. Plan a dedicated test host and explicit operator approval before driver installation or removal. Test the OS extended-desktop state, independent resolution/orientation, restore across disconnects, and clean removal. [Driver signing options](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings). See [[Known Limitations]] and [[Virtual Display Driver]].
