# Project change history

## 2026-12-09 — foundation

| Scope | Prior state | Change and reason |
| --- | --- | --- |
| Project topology | Empty repository | Establish Host and Android boundaries, protocol contract and isolated build tooling. See [[Architecture]] and [[Development Environment]]. |
| Project memory | No cross-session notes | Add an English Obsidian vault, a shared status model and reproducible Russian progress panel. See [[Updating the Roadmap]]. |
| Compatibility | No device or fixture evidence | Identify Redmi 5 and document the ADB inventory result, format-level tests and the release gates. See [[Xiaomi Redmi 5]], [[SWF Compatibility]], and [[Release History]]. |

Use [[Foundation Evidence]] and [[Build Attempts]] for commands and outcomes. Add a focused log row for future changes with the affected paths and modules, previous behavior, new behavior, known limits, test result and rollback reference. Revert the corresponding focused commit when one is available. Generated roadmap views can be recreated from their matching status source.

## 2026-12-10 — first development delivery

| Scope | Prior state | Change and reason |
| --- | --- | --- |
| Connection and trust | Design contract only | `src/UniversalDisplay.Core` and `android/app` establish framed TLS, trust revocation, pairing cancellation, QR and targeted USB. Hardware validation remains open. See [[Foundation Evidence]]. |
| Host display and audio | No source pipeline | `src/UniversalDisplay.Host`, `UniversalDisplay.Media`, `UniversalDisplay.Capture`, and `UniversalDisplay.Audio` provide file sources, explicit capture, and audio grants. Test evidence remains scoped to fixtures. |
| Reproducible builds | System SDK unavailable | `scripts` and the toolchain lock provision and verify local build inputs. Host uses its pinned app-local runtime and staged package. See [[Release History]]. |
