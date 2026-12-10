# SWF rendering

Reviewed 2026-12-09 against the Ruffle source and its published compatibility documentation. Ruffle supports both AVM families across its backends with per-API gaps. Preserve the exact build and backend in [[SWF Compatibility]]. [Project source and license](https://github.com/ruffle-rs/ruffle), [ActionScript compatibility](https://ruffle.rs/compatibility).

| Candidate | Use | Qualification |
| --- | --- | --- |
| Ruffle WebAssembly with isolated Chromium | Preferred live Host-side offscreen rendering and potential input | Launch an isolated renderer, obtain meaningful frame updates, bound capture rate, control playback and test source lifetime. Check audio independently. Preserve a restricted network and filesystem trust boundary. |
| Native Ruffle headless exporter | Offline reference frames and fixture generation | Upstream documents GPU-backed headless frame export. Export alone does not establish a live interactive player or audio path. [Exporter documentation](https://github.com/ruffle-rs/ruffle#exporter) |
| Native Rust embedding or render-to-texture | Candidate for graphics and resource control if browser overhead is high | Quantify ABI and upgrade burden and test engine API coverage against a pinned revision. |
| Visible or virtual-desktop player with WGC | Fallback when a specific title needs a desktop renderer | Requires Windows capture compatibility and independent desktop behavior. Treat window visibility, minimization, sound and input as separate tests. |
| WebView2 | Candidate embedded browser runtime | Choose Evergreen or Fixed Version and test distribution, sandbox boundaries and rendering overhead. [WebView2 runtime distribution](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution) |

Define isolation tests using harmless fixtures that request disallowed local content or network access. Record restrictions where established. For looping, verify two actual boundaries with a varying frame sequence and observe prompt stop. For games, independently test PC input and the eventual client input permission. See [[Security Model]], [[ADR 003 - Source and driver boundaries]], and [[Dependency Inventory]].
