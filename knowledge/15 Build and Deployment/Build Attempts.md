# Build attempts

2026-12-09. Use this note for exact commands, outputs and recovery of build failures. Keep detailed target acceptance in [[Foundation Evidence]].

## System SDK prerequisite

```powershell
dotnet --list-sdks
dotnet --list-runtimes
```

Observed no SDK rows and installed Windows Desktop runtime 10.0.11. SDK availability on PATH blocks a normal system-dotnet build. The project uses the pinned local SDK. See [[UD-002 .NET runtime without SDK]].

Ran `dotnet build src/UniversalDisplay.Core/UniversalDisplay.Core.csproj --no-restore` on system PATH. Exit code `-2147450725`. The launcher printed “A compatible .NET SDK was not found” and “No .NET SDKs were found.” The build never reached a compiler.

Ran `& '.deps/dotnet/dotnet.exe' --list-sdks`. Output showed `10.0.405` under the project's local SDK path. [global.json](../../global.json) requests 10.0.100 with latest feature-band roll-forward, permitting the selected 10.0.405 SDK.

## Repository build entry points

See [README](../../README.md) for the current host and Android entry points. Add a fresh invocation, exit code, relevant output and artifact here when each entry point runs.

## Observed failures and recovery

| Check | Failure | Recovery and verification |
| --- | --- | --- |
| Project-local .NET restore | Windows sandbox denied the per-user NuGet configuration. The first WPF build within the sandbox also returned exit 1 with no compiler diagnostics. | Approved normal user-context builds used the local SDK and pinned package feed. Release builds completed with zero compiler errors and warnings. |
| .NET TLS | Schannel rejected an ephemeral server key and the first suite passed 2/5. | Load the protected PKCS#12 with a temporary Windows user key. Wrong pins, denial and two simultaneous TLS sessions then passed. See [[UD-003 Schannel server key]]. |
| Android APK validator | Initial exit 1 on legacy `sdkVersion` expectation. QR package audit later found Windows aapt2's nested asset name separator. | Read `minSdkVersion`, flatten the ZXing license asset, and rerun alignment, signature and metadata checks. |
| Pending pairing | Reviewer found a prompt could survive client disconnect. New loopback regression timed out before the fix, 5/6. | Cancellable read during approval and the Android pause policy cleared interrupted invitations. Core suite passed 6/6 and Java interoperability passed. See [[UD-004 Pairing request outlives client]]. |
| SWF transport | Edge 158 did not answer the inherited debugging pipe. A later non-repeating timeline emitted one extra red frame, failing the 11-check suite. | Switched to a fresh profile and ephemeral loopback CDP with browser origin checks and resource filtering. Bounded the renderer clock for non-repeating playback. Full media suite then passed. See [[UD-005 Flash timing and control]]. |
| Windows self-contained publish | First self-contained run exited 1 with NU1101 on an unused transitive ASP.NET runtime pack. Review also identified reuse of the package directory. | Limit downloads to actual framework references, publish into a new staging directory, and verify the ZIP excludes a fixture left in the former output. See [[UD-006 Windows publish recovery]]. |
| Windows capture | Sandboxed WinRT initialization returned `0x80070005`. In the desktop context, a resized static source initially stalled after frame-pool recreation. Monitor-only transport validation stopped on its privacy precondition. | Recreate the capture session on resize. The final automated own-window fixture passed crop, resize, minimize recovery, and close. The monitor fixture needs a desktop it fully covers. |

## Successful build commands

- `& './scripts/bootstrap.ps1'` exited 0 and provided SDK 10.0.405, runtime packs 10.0.16, Android SDK 35 ext15, Build Tools 35.0.0, Platform-Tools 37.0.4, ZXing 3.5.4, Ruffle 0.8.0 and FFmpeg 9.1 in ignored paths. Checksums are in [toolchain.json](../../scripts/toolchain.json).
- `& './scripts/build-android.ps1'` exited 0. The development APK uses a local key, JDK 25.0.5.1 and Android API 24/35, with v2/v3 signatures. The legacy Camera API preserves optional QR access on API 24 and produces a javac deprecation note.
- `& './scripts/build-windows.ps1'` exited 0. The Windows x64 ZIP is self-contained with runtime 10.0.16 and includes the MSVC-built WGC and WASAPI bridges. See [[Release History]] for digests.
