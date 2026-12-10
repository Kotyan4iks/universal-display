# Security

Provides identity, invitation validation and secure session establishment.

## Interface and lifecycle

Use pinned TLS, a short-lived high-entropy invitation, explicit Host approval and an independent credential for resume. Protect certificate keys and device credentials with local storage permissions. Keep networking and files constrained for untrusted Host-side runtimes.

Direct dependencies are [[Core]].

## Evidence and status

See [[Transport v1]], [[Security Model]], and [[ADR 002 - Pinned local transports]].

Current work and results appear in [[Roadmap]].
