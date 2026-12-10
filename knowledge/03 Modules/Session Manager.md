# Session Manager

Owns the lifecycle and isolated output buffers of a trusted client connection.

## Interface and lifecycle

[DisplayServer](../../src/UniversalDisplay.Core/DisplayServer.cs) attaches listeners, accepts a transport stream through the versioned handshake and binds an approved identity to its output and current profile. `DisplayConnection` queues image and audio updates and owns stop, clear, reset and disposal. The session replaces stale frames, preserves persistent stills for trusted resume and releases resources when the active connection ends.

Direct dependencies are [[Protocol]], [[Security]], [[Permissions]], [[Device Profiles]], [[Transport Manager]].

## Evidence and status

See [DisplayConnection.cs](../../src/UniversalDisplay.Core/DisplayConnection.cs), [[Session Lifecycle]], and [[Permissions]].

Current work and results appear in [[Roadmap]].
