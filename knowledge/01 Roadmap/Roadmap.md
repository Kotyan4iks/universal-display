# Technical roadmap

Generated from [Status.json](Status.json). Edit the source and run `python scripts/generate-roadmap.py` from the repository root.

Status date **2026-12-10**. Latest stable build **None**.
See [[Release History]] for artifact and tagging criteria.

## Stages

```mermaid
flowchart LR
  s0["0. Research and preparation"]:::verified
  s1["1. Connection"]:::testing
  s2["2. Static images"]:::testing
  s3["3. Animation and SWF"]:::testing
  s4["4. Windows applications and screen capture"]:::testing
  s5["5. Audio"]:::testing
  s6["6. Virtual monitors"]:::blocked
  s7["7. Bluetooth"]:::pending
  s8["8. Multiple devices"]:::active
  s9["9. Additional sources and extensions"]:::testing
  s10["10. Optimization and release"]:::testing
  s0 --> s1
  s1 --> s2
  s2 --> s3
  s1 --> s4
  s1 --> s5
  s3 --> s5
  s4 --> s5
  s4 --> s6
  s1 --> s7
  s1 --> s8
  s2 --> s8
  s5 --> s8
  s3 --> s9
  s4 --> s9
  s8 --> s9
  s5 --> s10
  s6 --> s10
  s7 --> s10
  s8 --> s10
  s9 --> s10
  classDef pending fill:#6b7280,stroke:#6b7280,color:#fff
  classDef active fill:#2563eb,stroke:#2563eb,color:#fff
  classDef implemented fill:#1d4ed8,stroke:#1d4ed8,color:#fff
  classDef testing fill:#a16207,stroke:#a16207,color:#fff
  classDef verified fill:#15803d,stroke:#15803d,color:#fff
  classDef blocked fill:#c2410c,stroke:#c2410c,color:#fff
  classDef failed fill:#b91c1c,stroke:#b91c1c,color:#fff
  classDef unneeded fill:#64748b,stroke:#64748b,color:#fff
  classDef deferred fill:#7e22ce,stroke:#7e22ce,color:#fff
```

## Modules

An arrow points from a prerequisite to the module that uses it.

```mermaid
flowchart TB
  m_core["Core"]:::blocked
  m_protocol["Protocol"]:::verified
  m_device_discovery["Device Discovery"]:::testing
  m_device_capabilities["Device Capabilities"]:::testing
  m_device_registry["Device Registry"]:::verified
  m_device_profiles["Device Profiles"]:::active
  m_session_manager["Session Manager"]:::verified
  m_transport_manager["Transport Manager"]:::testing
  m_usb["USB Transport"]:::testing
  m_wifi["Wi-Fi Transport"]:::testing
  m_bluetooth["Bluetooth Transport"]:::pending
  m_content_manager["Content Manager"]:::testing
  m_image_renderer["Image Renderer"]:::testing
  m_animation_renderer["Animation Renderer"]:::testing
  m_swf_runtime["SWF Runtime"]:::testing
  m_web_runtime["Web Runtime"]:::deferred
  m_media_player["Media Player"]:::testing
  m_scene_composer["Scene Composer"]:::testing
  m_window_capture["Window Capture"]:::testing
  m_screen_capture["Screen Capture"]:::testing
  m_virtual_display["Virtual Display Driver"]:::testing
  m_video_encoder["Video Encoder"]:::blocked
  m_video_decoder["Video Decoder"]:::blocked
  m_audio_capture["Audio Capture"]:::testing
  m_audio_routing["Audio Routing"]:::testing
  m_audio_playback["Audio Playback"]:::testing
  m_input["Input System"]:::testing
  m_permissions["Permissions"]:::testing
  m_security["Security"]:::active
  m_diagnostics["Diagnostics"]:::active
  m_media_library["Media Library"]:::testing
  m_windows_ui["Windows UI"]:::testing
  m_android_client["Android Client"]:::testing
  m_plugin_sdk["Plugin SDK"]:::deferred
  m_core --> m_protocol
  m_transport_manager --> m_device_discovery
  m_protocol --> m_device_capabilities
  m_device_capabilities --> m_device_registry
  m_security --> m_device_registry
  m_device_registry --> m_device_profiles
  m_protocol --> m_session_manager
  m_security --> m_session_manager
  m_permissions --> m_session_manager
  m_device_profiles --> m_session_manager
  m_transport_manager --> m_session_manager
  m_protocol --> m_transport_manager
  m_transport_manager --> m_usb
  m_transport_manager --> m_wifi
  m_transport_manager --> m_bluetooth
  m_session_manager --> m_content_manager
  m_content_manager --> m_image_renderer
  m_content_manager --> m_animation_renderer
  m_animation_renderer --> m_swf_runtime
  m_security --> m_swf_runtime
  m_content_manager --> m_web_runtime
  m_security --> m_web_runtime
  m_content_manager --> m_media_player
  m_content_manager --> m_scene_composer
  m_image_renderer --> m_scene_composer
  m_animation_renderer --> m_scene_composer
  m_content_manager --> m_window_capture
  m_permissions --> m_window_capture
  m_content_manager --> m_screen_capture
  m_permissions --> m_screen_capture
  m_screen_capture --> m_virtual_display
  m_content_manager --> m_video_encoder
  m_device_capabilities --> m_video_encoder
  m_device_capabilities --> m_video_decoder
  m_protocol --> m_video_decoder
  m_permissions --> m_audio_capture
  m_audio_capture --> m_audio_routing
  m_session_manager --> m_audio_routing
  m_permissions --> m_audio_routing
  m_protocol --> m_audio_playback
  m_permissions --> m_audio_playback
  m_session_manager --> m_input
  m_permissions --> m_input
  m_security --> m_permissions
  m_core --> m_security
  m_session_manager --> m_diagnostics
  m_content_manager --> m_media_library
  m_device_profiles --> m_windows_ui
  m_content_manager --> m_windows_ui
  m_diagnostics --> m_windows_ui
  m_device_capabilities --> m_android_client
  m_protocol --> m_android_client
  m_security --> m_android_client
  m_audio_playback --> m_android_client
  m_content_manager --> m_plugin_sdk
  m_security --> m_plugin_sdk
  classDef pending fill:#6b7280,stroke:#6b7280,color:#fff
  classDef active fill:#2563eb,stroke:#2563eb,color:#fff
  classDef implemented fill:#1d4ed8,stroke:#1d4ed8,color:#fff
  classDef testing fill:#a16207,stroke:#a16207,color:#fff
  classDef verified fill:#15803d,stroke:#15803d,color:#fff
  classDef blocked fill:#c2410c,stroke:#c2410c,color:#fff
  classDef failed fill:#b91c1c,stroke:#b91c1c,color:#fff
  classDef unneeded fill:#64748b,stroke:#64748b,color:#fff
  classDef deferred fill:#7e22ce,stroke:#7e22ce,color:#fff
```

| Module | Roll-up | Prerequisites |
| --- | --- | --- |
| [[03 Modules/Core]] | Blocked | — |
| [[03 Modules/Protocol]] | Verified | [[03 Modules/Core]] |
| [[03 Modules/Device Discovery]] | Testing | [[03 Modules/Transport Manager]] |
| [[03 Modules/Device Capabilities]] | Testing | [[03 Modules/Protocol]] |
| [[03 Modules/Device Registry]] | Verified | [[03 Modules/Device Capabilities]], [[03 Modules/Security]] |
| [[03 Modules/Device Profiles]] | In progress | [[03 Modules/Device Registry]] |
| [[03 Modules/Session Manager]] | Verified | [[03 Modules/Protocol]], [[03 Modules/Security]], [[03 Modules/Permissions]], [[03 Modules/Device Profiles]], [[03 Modules/Transport Manager]] |
| [[03 Modules/Transport Manager]] | Testing | [[03 Modules/Protocol]] |
| [[03 Modules/USB Transport]] | Testing | [[03 Modules/Transport Manager]] |
| [[03 Modules/Wi-Fi Transport]] | Testing | [[03 Modules/Transport Manager]] |
| [[03 Modules/Bluetooth Transport]] | Not started | [[03 Modules/Transport Manager]] |
| [[03 Modules/Content Manager]] | Testing | [[03 Modules/Session Manager]] |
| [[03 Modules/Image Renderer]] | Testing | [[03 Modules/Content Manager]] |
| [[03 Modules/Animation Renderer]] | Testing | [[03 Modules/Content Manager]] |
| [[03 Modules/SWF Runtime]] | Testing | [[03 Modules/Animation Renderer]], [[03 Modules/Security]] |
| [[03 Modules/Web Runtime]] | Deferred | [[03 Modules/Content Manager]], [[03 Modules/Security]] |
| [[03 Modules/Media Player]] | Testing | [[03 Modules/Content Manager]] |
| [[03 Modules/Scene Composer]] | Testing | [[03 Modules/Content Manager]], [[03 Modules/Image Renderer]], [[03 Modules/Animation Renderer]] |
| [[03 Modules/Window Capture]] | Testing | [[03 Modules/Content Manager]], [[03 Modules/Permissions]] |
| [[03 Modules/Screen Capture]] | Testing | [[03 Modules/Content Manager]], [[03 Modules/Permissions]] |
| [[03 Modules/Virtual Display Driver]] | Testing | [[03 Modules/Screen Capture]] |
| [[03 Modules/Video Encoder]] | Blocked | [[03 Modules/Content Manager]], [[03 Modules/Device Capabilities]] |
| [[03 Modules/Video Decoder]] | Blocked | [[03 Modules/Device Capabilities]], [[03 Modules/Protocol]] |
| [[03 Modules/Audio Capture]] | Testing | [[03 Modules/Permissions]] |
| [[03 Modules/Audio Routing]] | Testing | [[03 Modules/Audio Capture]], [[03 Modules/Session Manager]], [[03 Modules/Permissions]] |
| [[03 Modules/Audio Playback]] | Testing | [[03 Modules/Protocol]], [[03 Modules/Permissions]] |
| [[03 Modules/Input System]] | Testing | [[03 Modules/Session Manager]], [[03 Modules/Permissions]] |
| [[03 Modules/Permissions]] | Testing | [[03 Modules/Security]] |
| [[03 Modules/Security]] | In progress | [[03 Modules/Core]] |
| [[03 Modules/Diagnostics]] | In progress | [[03 Modules/Session Manager]] |
| [[03 Modules/Media Library]] | Testing | [[03 Modules/Content Manager]] |
| [[03 Modules/Windows UI]] | Testing | [[03 Modules/Device Profiles]], [[03 Modules/Content Manager]], [[03 Modules/Diagnostics]] |
| [[03 Modules/Android Client]] | Testing | [[03 Modules/Device Capabilities]], [[03 Modules/Protocol]], [[03 Modules/Security]], [[03 Modules/Audio Playback]] |
| [[03 Modules/Plugin SDK]] | Deferred | [[03 Modules/Content Manager]], [[03 Modules/Security]] |

## Work and evidence

### 0. Research and preparation

**Verified**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R00-01 Inventory development tools and initialize Git | Verified | [[03 Modules/Core]], [[03 Modules/Diagnostics]] | Windows tools, pinned project-local SDKs, CPU, GPU, and local Git were observed. | [[15 Build and Deployment/Development Environment]], [[09 Testing/Foundation Evidence]], [[07 Bugs/UD-002 .NET runtime without SDK]] |
| R00-02 Inspect first physical device | Verified | [[03 Modules/USB Transport]], [[03 Modules/Device Capabilities]] | The approved Redmi 5A reported Android 7.1.2, API 25, 720 × 1280 and ARM32/ARM64 ABIs. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Redmi 5A USB Acceptance]] |
| R00-03 Document technology choices, boundaries and compatibility references | Verified | [[03 Modules/Core]], [[03 Modules/Protocol]], [[03 Modules/Security]] | Documented the WPF/Java split and transport, renderer, capture and driver decisions. | [[02 Architecture/Architecture]], [[13 Research/Transport and discovery]], [[13 Research/SWF rendering]], [[13 Research/Windows capture and virtual displays]], [[13 Research/Audio and codecs]] |
| R00-04 Generate Obsidian roadmap and Russian progress panel | Verified | [[03 Modules/Diagnostics]] | Generation and consistency checks exited 0 with 11 stages, 34 modules, 41 work items and 24 acceptance cases. | [[09 Testing/Foundation Evidence]] |

### 1. Connection

**Testing**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R01-01 Host application and Windows device controls | Verified | [[03 Modules/Core]], [[03 Modules/Windows UI]] | The extracted self-contained WPF Host launched twice and preserved its identity; Russian, English and themes switched. | [[09 Testing/Foundation Evidence]], [[20 Release History/Release History]] |
| R01-02 Installable API 24 Android thin client | Verified | [[03 Modules/Android Client]] | The signed development APK passes build checks. MIUI on the tested Redmi 5A blocked its USB installation. | [[09 Testing/Acceptance Procedure]], [[09 Testing/Foundation Evidence]], [[20 Release History/Release History]], [[09 Testing/Redmi 5A USB Acceptance]], [[07 Bugs/UD-001 No authorized ADB device]], [[07 Bugs/UD-007 Redmi 5A USB install restriction]] |
| R01-03 ADB USB discovery, diagnosis, and reverse tunnel | Testing | [[03 Modules/Device Discovery]], [[03 Modules/Transport Manager]], [[03 Modules/USB Transport]] | The Redmi 5A exchanged bytes both ways over ADB reverse. Application pairing awaits installation. | [[13 Research/Transport and discovery]], [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]], [[09 Testing/Redmi 5A USB Acceptance]], [[07 Bugs/UD-007 Redmi 5A USB install restriction]] |
| R01-04 Direct IPv4 Wi-Fi connection without internet | Testing | [[03 Modules/Wi-Fi Transport]], [[03 Modules/Transport Manager]] | Direct IPv4 and offline QR implemented. TLS listener and QR round trip exercised locally; LAN device test is open. | [[13 Research/Transport and discovery]], [[09 Testing/Foundation Evidence]] |
| R01-05 Version, TLS, invitations, explicit approval and trust | Verified | [[03 Modules/Protocol]], [[03 Modules/Security]], [[03 Modules/Device Registry]], [[03 Modules/Permissions]], [[03 Modules/Session Manager]] | Real .NET and Java TLS covered rejected pins, approval, canceled pairing, trust, resume and revocation. | [[09 Testing/Foundation Evidence]], [[07 Bugs/UD-003 Schannel server key]], [[07 Bugs/UD-004 Pairing request outlives client]] |
| R01-06 Collect device capabilities and show them on the PC | Testing | [[03 Modules/Device Capabilities]], [[03 Modules/Windows UI]], [[03 Modules/Android Client]] | Android collects capabilities using platform APIs. Java interop sent fixture reports to the real Host; actual device readings are pending. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]] |
| R01-07 Production USB without debugging, Wi-Fi discovery and QR pairing | In progress | [[03 Modules/Device Discovery]], [[03 Modules/USB Transport]], [[03 Modules/Wi-Fi Transport]] | Windows QR encoding and Java invitation decoding passed. Discovery and production USB remain open. | [[13 Research/Transport and discovery]], [[09 Testing/Foundation Evidence]] |

### 2. Static images

**Testing**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R02-01 Host image selection, preview, fit, fill, stretch, rotate and clear | Testing | [[03 Modules/Content Manager]], [[03 Modules/Image Renderer]], [[03 Modules/Windows UI]] | Host picker and preview are implemented. Composition tests passed, including target size, fit/fill, rotation, and alpha. | [[09 Testing/Foundation Evidence]] |
| R02-02 Send still frames on change or reconnect | Verified | [[03 Modules/Protocol]], [[03 Modules/Content Manager]], [[03 Modules/Session Manager]], [[03 Modules/Android Client]] | Real loopback peers received distinct images, clear and replay on trusted reconnect. Stills are sent on content change. | [[09 Testing/Foundation Evidence]] |
| R02-03 Extended raster and SVG coverage, compositing and slideshow | Testing | [[03 Modules/Image Renderer]], [[03 Modules/Media Library]], [[03 Modules/Scene Composer]] | Raster transforms and offline SVG work for the tested fixtures. A list of stills plays as a slideshow. | [[09 Testing/Foundation Evidence]] |

### 3. Animation and SWF

**Testing**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R03-01 GIF playback and Host controls | Verified | [[03 Modules/Animation Renderer]], [[03 Modules/Content Manager]] | FFmpeg changed GIF frames, paused, resumed, crossed two loop boundaries and stopped in Release tests. | [[09 Testing/Foundation Evidence]] |
| R03-02 APNG, Animated WebP and image sequences | Testing | [[03 Modules/Animation Renderer]] | APNG in a PNG container and animated WebP both changed frames with FFmpeg 9.1. The Host offers image playlists. | [[09 Testing/Foundation Evidence]] |
| R03-03 Ruffle SWF offscreen runtime and PC controls | Verified | [[03 Modules/SWF Runtime]], [[03 Modules/Animation Renderer]], [[03 Modules/Security]] | Ruffle 0.8.0 on a fresh headless Edge profile rendered FWS and CWS. Startup resource checks passed. | [[13 Research/SWF rendering]], [[09 Testing/Foundation Evidence]], [[18 SWF Compatibility/SWF Compatibility]], [[07 Bugs/UD-005 Flash timing and control]] |
| R03-04 SWF infinite loop, AS1/2, AS3, input and sound compatibility | Testing | [[03 Modules/SWF Runtime]], [[03 Modules/Input System]], [[03 Modules/Audio Capture]] | Two repeats and PC pointer activation of a real AVM1 fixture passed. AVM2 coverage and Flash audio are open. | [[13 Research/SWF rendering]], [[09 Testing/Foundation Evidence]], [[18 SWF Compatibility/SWF Compatibility]] |

### 4. Windows applications and screen capture

**Testing**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R04-01 Supported windows, launch, preview and crop | Testing | [[03 Modules/Windows UI]], [[03 Modules/Window Capture]] | WGC enumerated and captured the selected fixture window, cropped it, and continued after resize. | [[13 Research/Windows capture and virtual displays]], [[09 Testing/Foundation Evidence]] |
| R04-02 WGC window capture and display mirror | Testing | [[03 Modules/Window Capture]], [[03 Modules/Screen Capture]] | Window capture passed occlusion, resize and minimize recovery. The separate monitor test stopped before capture because a fixture could not cover it fully. | [[13 Research/Windows capture and virtual displays]], [[09 Testing/Foundation Evidence]] |
| R04-03 Hardware video encoding and Android decoding | Not started | [[03 Modules/Video Encoder]], [[03 Modules/Video Decoder]] | Negotiate H.264 first and measure encoder, transport and decoder latency on target devices. | [[13 Research/Audio and codecs]] |
| R04-04 Explicit source-bound input | Deferred | [[03 Modules/Input System]], [[03 Modules/Permissions]] | Define message negotiation, capture-coordinate mapping and immediate input revocation. | — |

### 5. Audio

**Testing**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R05-01 Gated PCM playback and mute without stopping video | Testing | [[03 Modules/Audio Routing]], [[03 Modules/Audio Playback]], [[03 Modules/Permissions]], [[03 Modules/Android Client]] | Video PCM, explicit permission, mute/reset and exact Java receipt passed. Android AudioTrack and speakers remain untested on-device. | [[13 Research/Audio and codecs]], [[09 Testing/Foundation Evidence]] |
| R05-02 System, per-process, SWF and video audio capture | Testing | [[03 Modules/Audio Capture]], [[03 Modules/SWF Runtime]], [[03 Modules/Media Player]] | Video PCM, WASAPI process isolation, and the default endpoint passed synthetic tests. Flash audio remains open. | [[13 Research/Audio and codecs]], [[09 Testing/Foundation Evidence]], [[03 Modules/Audio Capture]] |
| R05-03 Volume, clocked synchronization, Opus and advanced routing | In progress | [[03 Modules/Audio Routing]], [[03 Modules/Audio Playback]], [[03 Modules/Audio Capture]] | Each session has its own source, mute and volume. Timestamped synchronization, Opus and output routing remain open. | [[13 Research/Audio and codecs]], [[09 Testing/Foundation Evidence]] |

### 6. Virtual monitors

**Blocked**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R06-01 Explore IddCx callbacks, modes and deployment | Implemented | [[03 Modules/Virtual Display Driver]], [[03 Modules/Screen Capture]] | Microsoft sample boundaries and driver signing options are documented. No package is installed. | [[13 Research/Windows capture and virtual displays]] |
| R06-02 Implement a multi-monitor IddCx driver and frame handoff | Not started | [[03 Modules/Virtual Display Driver]], [[03 Modules/Video Encoder]] | Implement PnP, monitor arrival and departure, independent modes, swap-chain ingestion and surface ownership. | [[13 Research/Windows capture and virtual displays]] |
| R06-03 Signed installation, extended desktop, and clean removal | Blocked | [[03 Modules/Virtual Display Driver]] | Requires a signed driver package, authorization and a suitable test host. | [[16 Known Limitations/Known Limitations]] |

### 7. Bluetooth

**Not started**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R07-01 Bluetooth discovery, pairing, controls and telemetry | Not started | [[03 Modules/Bluetooth Transport]], [[03 Modules/Device Discovery]] | Check API-floor permissions, OS pairing, telemetry and input latency. | [[13 Research/Transport and discovery]] |
| R07-02 Static transfers, hybrid USB/Wi-Fi and media experiments | Deferred | [[03 Modules/Bluetooth Transport]], [[03 Modules/Transport Manager]] | Measure Classic and BLE by device before assigning a payload or cadence. | [[13 Research/Transport and discovery]] |

### 8. Multiple devices

**In progress**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R08-01 Independent sessions, profiles, reconnect and restoration | Verified | [[03 Modules/Session Manager]], [[03 Modules/Device Profiles]], [[03 Modules/Device Registry]], [[03 Modules/Transport Manager]] | Two independent real localhost sessions, trusted replay, and persistent registry profiles passed. | [[09 Testing/Foundation Evidence]] |
| R08-02 Transport failover and resource-aware scheduling | In progress | [[03 Modules/Transport Manager]], [[03 Modules/Diagnostics]], [[03 Modules/Content Manager]] | USB route recovery and bounded queues are implemented. Seamless transport migration needs device tests and further work. | [[09 Testing/Foundation Evidence]] |

### 9. Additional sources and extensions

**Testing**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R09-01 Video playback, seeking, speed, tracks and subtitles | Testing | [[03 Modules/Media Player]], [[03 Modules/Content Manager]], [[03 Modules/Audio Routing]] | MP4 video and AAC were decoded to JPEG and PCM. Playback speed and playlists exist; seek, tracks and subtitles are open. | [[13 Research/Audio and codecs]], [[09 Testing/Foundation Evidence]] |
| R09-02 Isolated web and animated sources | Deferred | [[03 Modules/Web Runtime]], [[03 Modules/Animation Renderer]], [[03 Modules/Security]] | Add HTML5, Lottie and SVG animation fixtures with file, network and process isolation checks. | [[13 Research/SWF rendering]] |
| R09-03 Scenes, media library, playlist and scheduling | In progress | [[03 Modules/Scene Composer]], [[03 Modules/Media Library]], [[03 Modules/Windows UI]] | Ordered files and slideshows work through the Host session. Scene editor, library, and scheduling are open. | [[09 Testing/Foundation Evidence]] |
| R09-04 PC statistics, diagnostic export, and quality presets | In progress | [[03 Modules/Diagnostics]], [[03 Modules/Windows UI]], [[03 Modules/Device Profiles]] | Session RTT, sent bytes, dropped pending frames, and diagnostic export are implemented. Hardware statistics and quality presets are open. | [[09 Testing/Foundation Evidence]] |
| R09-05 Plugin SDK, additional platforms and input devices | Deferred | [[03 Modules/Plugin SDK]], [[03 Modules/Core]], [[03 Modules/Input System]] | Design extension versioning, permissions and lifecycle after in-tree adapters settle. | — |
| R09-06 Full Windows UI, localization, appearance and tray | In progress | [[03 Modules/Windows UI]], [[03 Modules/Diagnostics]], [[03 Modules/Media Library]] | WPF main workflow provides Russian and English, themes, and a tray entry. Additional source pages are tracked individually. | [[09 Testing/Foundation Evidence]] |

### 10. Optimization and release

**Testing**

| Task | State | Modules | Result or next check | Evidence and defects |
| --- | --- | --- | --- | --- |
| R10-01 Profile throughput, latency, memory, thermals and recovery | Blocked | [[03 Modules/Diagnostics]], [[03 Modules/Video Encoder]], [[03 Modules/Video Decoder]], [[03 Modules/USB Transport]], [[03 Modules/Wi-Fi Transport]] | Representative hardware and a feature-complete path are needed for measured results. Redmi 5 inventory is empty. | [[07 Bugs/UD-001 No authorized ADB device]], [[10 Performance/Performance Plan]] |
| R10-02 Package Windows and Android, verify install and uninstall | Testing | [[03 Modules/Windows UI]], [[03 Modules/Android Client]], [[03 Modules/Virtual Display Driver]] | Both packages were built and inspected. MIUI rejected USB installation on the authorized test phone. | [[20 Release History/Release History]], [[15 Build and Deployment/Build Attempts]], [[09 Testing/Redmi 5A USB Acceptance]], [[07 Bugs/UD-006 Windows publish recovery]], [[07 Bugs/UD-007 Redmi 5A USB install restriction]] |
| R10-03 Complete acceptance, documentation, and stable build | Blocked | [[03 Modules/Core]], [[03 Modules/Diagnostics]] | Hardware, installer lifecycle and release gates are open. Stable build is unset. | [[09 Testing/Acceptance Procedure]], [[20 Release History/Release History]], [[07 Bugs/UD-001 No authorized ADB device]], [[16 Known Limitations/Known Limitations]] |

## Defects and blockers

| ID | Finding | Affected modules | Cause and current disposition |
| --- | --- | --- | --- |
| [[07 Bugs/UD-001 No authorized ADB device\|UD-001]] | No authorized ADB device | [[03 Modules/USB Transport]], [[03 Modules/Device Discovery]], [[03 Modules/Android Client]], [[03 Modules/Device Capabilities]] | The ADB inventory is empty. The physical cause is undetermined and USB acceptance is blocked. |
| [[07 Bugs/UD-002 .NET runtime without SDK\|UD-002]] | .NET runtimes installed without an SDK | [[03 Modules/Core]], [[03 Modules/Windows UI]] | The system dotnet reports runtimes with no SDK. Build commands must invoke the pinned project-local SDK. |
| [[16 Known Limitations/Known Limitations\|GATE-01]] | Virtual display installation and signing | [[03 Modules/Virtual Display Driver]], [[03 Modules/Screen Capture]] | A separately signed driver package and authorization are prerequisites for physical installation and removal. |
| [[07 Bugs/UD-003 Schannel server key\|UD-003]] | Schannel server key | [[03 Modules/Security]], [[03 Modules/Protocol]] | Temporary Windows user-key loading restored TLS after an ephemeral key failed. |
| [[07 Bugs/UD-004 Pairing request outlives client\|UD-004]] | Pairing request outlives client | [[03 Modules/Session Manager]], [[03 Modules/Android Client]] | The aborted-pairing regression passed after resuming trusted targets only and canceling a disconnected prompt. |
| [[07 Bugs/UD-005 Flash timing and control\|UD-005]] | Flash timing and control | [[03 Modules/SWF Runtime]], [[03 Modules/Animation Renderer]] | The offscreen fixture passed after switching control transport and bounding the non-repeat clock. |
| [[07 Bugs/UD-006 Windows publish recovery\|UD-006]] | Windows publish recovery | [[03 Modules/Core]], [[03 Modules/Windows UI]] | The staged self-contained ZIP passed content inspection and ran after extraction. |
| [[07 Bugs/UD-007 Redmi 5A USB install restriction\|UD-007]] | Redmi 5A USB install restriction | [[03 Modules/USB Transport]], [[03 Modules/Android Client]] | The Redmi 5A passed a bidirectional USB probe. MIUI rejected installation in both ADB transfer modes. |

## Acceptance results

| Case | Scenario | State | Observation | Evidence |
| --- | --- | --- | --- | --- |
| 01 | Connect Redmi 5 over USB | Blocked | The approved Redmi 5A was authorized and its bidirectional USB probe passed. The original Redmi 5 and in-app USB pairing remain pending. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]], [[09 Testing/Redmi 5A USB Acceptance]] |
| 02 | Automatically read device capabilities | Blocked | The Java interop reported capabilities. Actual Redmi 5 properties require an authorized device. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]], [[09 Testing/Redmi 5A USB Acceptance]] |
| 03 | Show actual capabilities in Windows | Blocked | The Host capability panel exists. A physical report has not arrived. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]], [[09 Testing/Redmi 5A USB Acceptance]] |
| 04 | Show a PC-selected image | Blocked | JPEG/PNG framing and image rendering passed. No phone was available to verify presentation. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]], [[09 Testing/Redmi 5A USB Acceptance]] |
| 05 | Change the image exclusively on the PC | Blocked | Change and clear passed between real local peers. Confirm the same actions on Android hardware. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]], [[09 Testing/Redmi 5A USB Acceptance]] |
| 06 | Play a GIF | Testing | GIF playback controls passed the Host fixture. Android presentation remains open. | [[09 Testing/Foundation Evidence]] |
| 07 | Play an SWF | Testing | FWS and CWS rendered offscreen in host tests. Android presentation remains open. | [[09 Testing/Foundation Evidence]] |
| 08 | Loop SWF continuously | Testing | At least two SWF loop boundaries were observed. Sustained playback on Android remains open. | [[09 Testing/Foundation Evidence]] |
| 09 | Play an interactive SWF | Testing | An actual AVM1 button reacted to PC pointer input. Further titles and physical presentation remain open. | [[09 Testing/Foundation Evidence]] |
| 10 | Play video | Testing | MP4 with AAC produced moving frames and PCM in tests. Seeking and physical playback are open. | [[09 Testing/Foundation Evidence]] |
| 11 | Enable and disable sound | Testing | Local Windows and Java PCM tests passed. On-device listening awaits successful APK installation. | [[09 Testing/Foundation Evidence]], [[09 Testing/Redmi 5A USB Acceptance]] |
| 12 | Stream a selected Windows application | Testing | The selected HWND produced JPEG while resizing and after minimize/restore. Physical presentation is pending. | [[09 Testing/Foundation Evidence]] |
| 13 | Continue using the primary monitor independently | Testing | Flash runs offscreen and a covered fixture kept rendering. Primary monitor use alongside a physical client is pending. | [[09 Testing/Foundation Evidence]] |
| 14 | Connect over Wi-Fi | Blocked | An offline invitation QR and direct IPv4 listener were tested locally. Direct Wi-Fi on a separate device is pending. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]] |
| 15 | Restore connection | Blocked | Trusted reconnect and frame replay passed on loopback. Cable and radio recovery requires Android hardware. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]], [[09 Testing/Redmi 5A USB Acceptance]] |
| 16 | Use multiple devices concurrently | Blocked | Two independent local sessions passed. Two physical devices have not been attached. | [[07 Bugs/UD-001 No authorized ADB device]], [[09 Testing/Foundation Evidence]] |
| 17 | Create a genuine virtual monitor | Blocked | Requires a signed IddCx package and authorized driver installation. | [[16 Known Limitations/Known Limitations]] |
| 18 | Use a different Android device with unchanged source | Blocked | Requires a second Android model and the same APK. | [[07 Bugs/UD-001 No authorized ADB device]] |
| 19 | Restore settings after restart | Testing | The registry restored profile settings in the restart test, and packaged Host identity persisted across launches. Paired-device resume after restart is pending. | [[09 Testing/Foundation Evidence]] |
| 20 | Terminate the session cleanly | Testing | Loopback rejection, cancel, clear and revoke passed. Verify Android UI teardown and unplug behavior on hardware. | [[09 Testing/Foundation Evidence]] |
| 21 | Uninstall apps and system components cleanly | Blocked | Full installation and removal includes Windows, Android and the signed driver. | [[16 Known Limitations/Known Limitations]] |
| 22 | Client cannot start content independently | Testing | Client UI and code provide invitation and display only. Trusted Host framing is verified. Verify standalone startup on hardware. | [[09 Testing/Foundation Evidence]] |
| 23 | Operate stably during a sustained run | Blocked | No cross-device soak run recorded. | [[10 Performance/Performance Plan]], [[07 Bugs/UD-001 No authorized ADB device]] |
| 24 | Bound memory consumption over time | Blocked | Collect repeatable Host and client memory time series under representative work. | [[10 Performance/Performance Plan]], [[07 Bugs/UD-001 No authorized ADB device]] |

## Status legend

| State | Meaning | Color |
| --- | --- | --- |
| Not started | Work has not begun | `#6b7280` |
| In progress | Work is underway | `#2563eb` |
| Implemented | Code or artifacts exist, pending scenario evidence | `#1d4ed8` |
| Testing | A test run or evidence collection is underway | `#a16207` |
| Verified | The stated scenario was observed and evidence is linked | `#15803d` |
| Blocked | An identified prerequisite prevents progress | `#c2410c` |
| Failed | An attempted check failed and remains open | `#b91c1c` |
| Not required | The task is explicitly outside this scope | `#64748b` |
| Deferred | Work is intentionally scheduled after the current scope | `#7e22ce` |

Stage and module roll-ups surface open failures, testing, active work, blockers or implementation before verified subsets. The task and acceptance rows define the actual scope of evidence.
