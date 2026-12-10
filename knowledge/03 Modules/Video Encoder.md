# Video Encoder

Converts Host graphics frames into negotiated compressed video.

## Interface and lifecycle

The planned boundary takes native frames, timestamps and target profile. It emits access units, configuration and keyframe boundaries. Probe hardware encoders before choosing a supported Media Foundation or vendor-specific path and report dropped frames and queue time.

Direct dependencies are [[Content Manager]], [[Device Capabilities]].

## Evidence and status

See [[Audio and codecs]], [[Video Decoder]], and [[Performance Plan]].

Current work and results appear in [[Roadmap]].
