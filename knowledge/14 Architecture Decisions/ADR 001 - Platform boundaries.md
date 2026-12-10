# ADR 001 - Platform boundaries

Accepted for the foundation. The Host remains authoritative, with media selection, execution, permissions and profiles on Windows. The Android thin client connects, reports capabilities and presents output. Transport adapters share framing and session contracts.

WPF works with Windows dialogs and Windows capture APIs in the Host process. A browser-based Host would increase the dependency surface for capture and device management. Java targets Android API 24 with the platform SDK and a lightweight local build, while adapter boundaries allow Kotlin or other clients later. An Android browser would impose version-specific runtime and capability discovery limits.

Persist device profiles on the Host independently of client installation model. Stream common output types to keep Android TV and other future clients behind the same versioned contract. See [[Architecture]], [[Transport v1]], and [[Profile Schema]].
