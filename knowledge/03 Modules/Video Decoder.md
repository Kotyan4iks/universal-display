# Video Decoder

Renders negotiated compressed video on supported clients.

## Interface and lifecycle

The planned Android adapter configures `MediaCodec` from negotiated profile, level, dimensions, timed access units and a `Surface`. On loss or source replacement, flush old frames and wait for matching configuration and a keyframe.

Direct dependencies are [[Device Capabilities]], [[Protocol]].

## Evidence and status

Image-frame presentation under [[Transport v1]] uses bitmap decoding. Hardware video support requires codec-specific observations. See [[Device capability compatibility]].

Current work and results appear in [[Roadmap]].
