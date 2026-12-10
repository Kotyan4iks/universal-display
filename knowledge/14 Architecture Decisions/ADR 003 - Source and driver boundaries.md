# ADR 003 - Source and driver boundaries

Accepted as a rollout direction. Render stills and supported animations on independent Host surfaces. Test offscreen Ruffle WebAssembly for live SWF. Evaluate Ruffle's native PNG exporter for compatibility fixtures and desktop-window capture as a fallback for eligible Windows-native sources. See [[SWF rendering]].

WGC is the candidate for exposing an existing capture item. DXGI duplication is a candidate for physical monitor output. A genuine extended Windows monitor requires a separately deployed IddCx package and a supported channel for graphics surfaces. Its release needs positive install and removal evidence. See [[Windows capture and virtual displays]] and [[Known Limitations]].
