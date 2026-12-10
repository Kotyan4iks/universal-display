# Animation Renderer

Turns PC-held animation assets into paced frames for individual sessions.

## Interface and lifecycle

The source consumes a document and playback controls, then emits frames paced by source time. Pause freezes advancement, loop resets to the start, and stop disposes timers and the decoder. Test at least two frame values and frame durations for each supported format.

Direct dependencies are [[Content Manager]].

## Evidence and status

See [[SWF Runtime]], [[Media Formats]], and [[Performance Plan]].

Current work and results appear in [[Roadmap]].
