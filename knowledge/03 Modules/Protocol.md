# Protocol

Defines interoperable framing and the direction, dimensions and limits of each message.

## Interface and lifecycle

On .NET, `WireProtocol.ReadAsync` and `WriteAsync` use a `Stream` and cancellation token. `WireMessage` carries a discriminated message type and payload. The Android equivalent implements the same framing and version rules. Receive code rejects unknown types, invalid lengths, malformed JSON and messages sent in the wrong direction.

Direct dependencies are [[Core]].

## Evidence and status

Treat [[Transport v1]] as the wire contract. Cross-language test vectors should cover empty messages, maximum sizes, short reads, and endian order.

Current work and results appear in [[Roadmap]].
