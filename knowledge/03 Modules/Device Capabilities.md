# Device Capabilities

Collects or interprets a report of available hardware and operating-system features.

## Interface and lifecycle

The Android collector maps documented OS APIs to the JSON contract. Host `DeviceCapabilities.Parse(JsonElement)` inspects bounded values such as display width, height and battery percentage. Optional values are null or absent when unavailable. Feature decisions use Supported, Unsupported, Unknown, Permission required, and Temporarily unavailable.

Direct dependencies are [[Protocol]].

## Evidence and status

See [[Transport v1]], [[Device capability compatibility]], and [[Xiaomi Redmi 5]].

Current work and results appear in [[Roadmap]].
