# Scene Composer

Composes multiple Host sources into a single target surface.

## Interface and lifecycle

The planned editor persists a versioned scene graph with layer order, normalized positions, transform, alpha and background. The compositor maps it to the target dimensions and publishes the completed frame. Independent source lifetimes prevent one stalled layer from freezing other layers.

Direct dependencies are [[Content Manager]], [[Image Renderer]], [[Animation Renderer]].

## Evidence and status

See [[Content Manager]] and [[Profile Schema]].

Current work and results appear in [[Roadmap]].
