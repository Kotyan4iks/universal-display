# Plugin SDK

Defines a future versioned extension boundary for sources and transports.

## Interface and lifecycle

The planned boundary has a version, declared capabilities, resource ownership, cancellation and authorization checks. Prefer an out-of-process boundary for untrusted code. Preserve Host authority, protocol compatibility and profile versioning.

Direct dependencies are [[Content Manager]], [[Security]].

## Evidence and status

See [[Architecture]], [[Security Model]], and [[ADR 001 - Platform boundaries]].

Current work and results appear in [[Roadmap]].
