# Core

Owns the shared .NET types and contracts used by the Host and its integration tests.

## Interface and lifecycle

The `UniversalDisplay.Core` assembly exposes framed messages, device capabilities, stored profiles and session services. Platform I/O belongs to an adapter. Core operations accept cancellation when they own a blocking resource and supply integer or timestamp ranges in the contract.

## Evidence and status

Start with [the Core project](../../src/UniversalDisplay.Core/UniversalDisplay.Core.csproj), [[Architecture]], [[Protocol]], and [[Foundation Evidence]].

Current work and results appear in [[Roadmap]].
