# Performance plan

The first hardware goal is stable still and motion presentation at Redmi 5 native resolution, reported as 1440 × 720, with motion up to 60 FPS where the client and connection permit. No hardware throughput or latency measurements have been collected for this target. Record settings and effective values independently.

## Workloads and metrics

| Workload | Record |
| --- | --- |
| Idle paired device and unchanged still | Payload message count and bytes, heartbeat interval, CPU/GPU utilization, Host/private and Android PSS memory |
| Animated or captured motion | Source/capture rate, delivered FPS, time to first frame, p50/p95/maximum end-to-end delay, encoded bytes, dropped frames, queue depths and decode time |
| Simultaneous media peers | Active source count, per-session queue, CPU/GPU/VRAM, memory and bandwidth |
| Interruption and recovery | Time to blank, reconnect, first resumed image, A/V reset and resource cleanup |
| Extended run | Duration, test phases, memory time series, thermals or available sensor readings and battery change |

Run sampling on the reported Ryzen 7 9700X/RTX 4070 Ti/32 GB host and a lower-power representative system. Collect a qualified device report before comparing USB and LAN. Start with one target and deterministic moving/color markers. Repeat at 30 and 60 FPS where supported, measure at least a quiet and loaded network, and add independent peers. Profiles should cover maximum quality, balanced, low latency, energy saving, automatic, and custom.

Capture soft bounds in [[Evidence Record Template]]. Use bounded queues, latest-frame replacement, idle suppression, reusable buffers and hardware acceleration only where timing and resource data justify each path.
