# Audio and codecs

Reviewed 2026-12-09. The foundation has a bounded PCM transport option and bitmap frames. Planned A/V synchronization requires timestamped media with observable clock and drift behavior.

| Choice | Fit | Qualifications |
| --- | --- | --- |
| WASAPI render-endpoint loopback | Capture the Windows output mix | The endpoint determines the captured mix. Test endpoint changes, silence, consent and protected audio behavior. [WASAPI loopback](https://learn.microsoft.com/en-us/windows/win32/coreaudio/loopback-recording) |
| Process loopback | Capture a selected Windows process tree | Microsoft sample requires build 20348 or later. Validate process identity, child selection, app close and protection. [Application Loopback Capture sample](https://learn.microsoft.com/en-us/samples/microsoft/windows-classic-samples/applicationloopbackaudio-sample/) |
| AudioTrack and AudioRecord | Android render sink and optional return mic | Use streaming AudioTrack with bounded queues and flush on stop and reset. Microphone requires explicit approval and platform permission when implemented. [AudioTrack](https://developer.android.com/reference/android/media/AudioTrack), [AudioRecord](https://developer.android.com/reference/android/media/AudioRecord) |
| PCM versus Opus | PCM for simple local experiments, Opus candidate for bandwidth-sensitive audio | Stereo 16-bit PCM at 48 kHz is 1.536 Mb/s before framing. Measure capture-to-play latency and drift before choosing encoded media. [Opus license](https://opus-codec.org/license/) |
| FFmpeg and Media Foundation | Host file decoding and potential hardware encoding | Evaluate exact demuxers/decoders per fixture. Media Foundation and vendor paths require installed hardware and driver support. [FFmpeg formats](https://ffmpeg.org/ffmpeg-formats.html), [Microsoft Media Foundation](https://learn.microsoft.com/en-us/windows/win32/medfound/microsoft-media-foundation-sdk) |
| MediaCodec and codec profiles | Advertise Android support from discovered capabilities | Start H.264 experiments and match profile/level against real capabilities. H.265 and AV1 need separate old-device checks. Hardware classification may depend on API level. [MediaCodecInfo](https://developer.android.com/reference/android/media/MediaCodecInfo) |
| NVENC, AMF and Quick Sync | Optional hardware encoders | Evaluate quality, latency, driver compatibility and vendor-neutral fallback. [NVIDIA Video Codec SDK](https://developer.nvidia.com/video-codec-sdk), [AMD AMF](https://github.com/GPUOpen-LibrariesAndSDKs/AMF), [Intel oneVPL](https://github.com/intel/libvpl) |

See [[Transport v1]], [[Performance Plan]], [[Audio Capture]], and [[Dependency Inventory]].
