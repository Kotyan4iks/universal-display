# Media Player

Decodes PC-selected media and supplies presentation frames and approved audio.

## Interface and lifecycle

[MediaPlayer.PlayAsync](../../src/UniversalDisplay.Media/MediaPlayer.cs) takes a Host local path, playback controls, output settings, image and audio callbacks, and cancellation. The FFmpeg adapter uses the selected demuxer and reports decoder failure. Exact container, video codec, audio codec and subtitle behavior belong in compatibility evidence.

Direct dependencies are [[Content Manager]].

## Evidence and status

See [[Media Formats]], [[Audio and codecs]], and [[Audio Routing]].

Current work and results appear in [[Roadmap]].
