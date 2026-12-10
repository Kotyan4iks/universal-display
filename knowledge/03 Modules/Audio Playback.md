# Audio Playback

Plays the Host-authorized audio stream on the client.

## Interface and lifecycle

The Android sink owns its `AudioTrack` and a bounded queue. It consumes v1 PCM and flushes on AudioReset, Clear, stop and disconnect. A future codec extension must preserve these controls and handle route change and underrun observations.

Direct dependencies are [[Protocol]], [[Permissions]].

## Evidence and status

See [[Audio and codecs]], [[Transport v1]], and [[Audio Routing]].

Current work and results appear in [[Roadmap]].
