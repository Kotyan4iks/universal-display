# Content Manager

Routes a Host-selected source to one authorized device session.

## Interface and lifecycle

[ContentController](../../src/UniversalDisplay.Host/ContentController.cs) starts a Host-selected set of paths with an output size, device profile and playback options. It owns controls, volume and stop by device ID. A replacement cancels the previous producer and prevents a late frame from resurfacing. Clear returns the peer to its waiting state. Muting audio preserves the source and image.

Direct dependencies are [[Session Manager]].

## Evidence and status

See [[Image Renderer]], [[Animation Renderer]], [[Media Player]], and [[Session Lifecycle]].

Current work and results appear in [[Roadmap]].
