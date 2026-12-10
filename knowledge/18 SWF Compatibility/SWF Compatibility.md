# SWF compatibility

Use a repeatable fixture with known provenance and save its content digest. Engine-wide percentages from the upstream project describe language or API coverage. Record each title's observed compatibility with the actual runtime.

| Fixture scope | Expected observation | Evidence |
| --- | --- | --- |
| Timeline-only SWF | Two distinct rendered frames, expected dimensions and controlled stop | FWS and CWS fixtures passed at 65 × 49 |
| AVM1 ActionScript 1/2 | Approved PC interaction changes visual state | A Host PC pointer press and release activated the AVM1 button fixture |
| AVM2 ActionScript 3 | Approved PC interaction changes visual state | Pending fixture run |
| Infinite repeat | At least two observed wrap points and continuation until stop | Two wrap points, pause/resume and cancellation observed |
| Audio | Authorized samples and independent mute | Pending fixture run |
| Independent runtime | Two sources advance independently while primary desktop stays usable | Pending fixture run |
| Local file, network and process isolation | Invalid resource access fails without escaping the intended execution environment | Startup rejected unlisted same-origin, loopback, local file and privileged access requests |

## Fixture run · 2026-12-10

[`tests/UniversalDisplay.Media.Tests`](../../tests/UniversalDisplay.Media.Tests/Program.cs) generates the two owned fixtures and checks them in Ruffle 0.8.0 on Edge 158.0.4370.61, Windows x64 build 26300.

- Flash 6 timeline fixture SHA-256 `B72AD5B3268FF84E3755CAAE843543E3B771BB4BFD3FC4DA864B9E462C113396`. Two colors, FWS and zlib CWS, no audio expected, change and frame fit verified.
- Interactive AVM1 fixture SHA-256 `204AB188AB4B5D740B8E2EB099AE2B833CC0D4AA347C2CB0EAB476620589D217`. The approved PC pointer activated the button state. Client input and audio were outside the fixture.
- Each player starts with a fresh profile and allowlisted in-memory resources. The browser remains sandboxed. Local processes that already share the Windows account are outside the localhost DevTools origin boundary. See [[UD-005 Flash timing and control]] and [[Foundation Evidence]].

Add a dated entry with SHA-256, runtime and browser versions, AVM generation, frame/output size, sound and input permissions, test Host and Android endpoint, observed result, known failure, and exact notes or command. Prefer fixtures created for tests or explicitly shareable fixtures. See [[SWF rendering]] and [[Evidence Record Template]].
