# Xiaomi Redmi 5

First physical test target. Its specification below originates from the project brief. ADB has yet to report an attached authorized unit.

| Property | Brief or observation | Evidence |
| --- | --- | --- |
| Manufacturer and model | Xiaomi Redmi 5 | Brief |
| Display | 1440 × 720, touch | Brief |
| Connection interfaces | Micro-USB, Wi-Fi, Bluetooth | Brief |
| Sound | Built-in speaker and microphone | Brief |
| Device inventory | No authorized Android device enumerated on 2026-12-09 or 2026-12-10 | [[UD-001 No authorized ADB device]] |
| Android release, API and ABI list | Unknown | Read from the installed client and compare against documented Android APIs |
| Actual display mode, density, refresh and orientation | Unknown | Read from the installed client across portrait and landscape |
| CPU/GPU, RAM, codec profiles and battery state | Unknown | Read only surfaced values through Android APIs |
| USB modes, transport throughput and audio behavior | Unknown | Check on hardware with the release identified |

Connect a data-capable cable, record the authorized ADB result, install the signed development APK, and store a redacted capability report. Compare Host display against the live report. Run acceptance cases 1–5 and record actual render cadence and resource use for the 1440 × 720, up-to-60 FPS target.

See [[Acceptance Procedure]], [[Device capability compatibility]], and [[Performance Plan]].
