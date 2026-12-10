# Android Client

Connects to an approved Host and presents authorized images and audio.

## Interface and lifecycle

The native Java application owns connection state, pin validation, capability reports, fullscreen presentation, explicit disconnect and bounded reconnection. It targets the Android API 24 floor. User-visible controls cover endpoint selection and connection state, with source selection on Windows.

Direct dependencies are [[Device Capabilities]], [[Protocol]], [[Security]], [[Audio Playback]].

## Evidence and status

See [[Android Client Build]], [[Transport v1]], and [[Xiaomi Redmi 5]].

Current work and results appear in [[Roadmap]].
