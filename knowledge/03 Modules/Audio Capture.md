# Audio Capture

Produces audio from a Host-approved source or Windows endpoint.

## Interface and lifecycle

[`LoopbackAudio.StreamAsync`](../../src/UniversalDisplay.Audio/LoopbackAudio.cs) accepts either the selected process ID or the default Windows multimedia render endpoint. It yields owned 48 kHz stereo signed PCM packets up to 19,200 bytes. Process mode uses WASAPI activation on the process tree and ends when the selected process exits. Endpoint mode binds to the default endpoint when the stream starts. Cancellation releases the Windows capture session.

Direct dependencies are [[Permissions]].

## Evidence and status

Synthetic process-tree isolation and cancellation are recorded in [[Foundation Evidence]]. See [[Audio and codecs]] and [[Audio Routing]] for the endpoint and presentation tests.

Current work and results appear in [[Roadmap]].
