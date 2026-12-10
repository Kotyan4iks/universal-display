# SWF Runtime

Hosts Flash execution on the Windows side behind a Ruffle adapter.

## Interface and lifecycle

The intended adapter accepts a local SWF and render policy. It supplies rendered frames and optionally sound through host capture. An isolated per-session runtime receives only explicit playback or input controls and loses access at teardown. Any AS1/2 or AS3 claim requires a pinned runtime and title-specific evidence.

Direct dependencies are [[Animation Renderer]], [[Security]].

## Evidence and status

See [[SWF rendering]], [[SWF Compatibility]], and [[Security Model]].

Current work and results appear in [[Roadmap]].
