# Image Renderer

Composes PC-selected still images at the requested output dimensions.

## Interface and lifecycle

[StillImage.Render](../../src/UniversalDisplay.Host/StillImage.cs) consumes a PC path, target size and device profile. It composes fit, fill or stretch, zoom, rotation, translation, background and opacity with WPF. Input is capped at 128 MiB and 64 million pixels. Output is PNG with a JPEG fallback when needed. Preview and delivery should use the same rendered output. Publish one frame on initial selection, render-setting changes or explicit resynchronization.

Direct dependencies are [[Content Manager]].

## Evidence and status

See [[Media Formats]] for format evidence and [[Performance Plan]] for idle network observation.

Current work and results appear in [[Roadmap]].
