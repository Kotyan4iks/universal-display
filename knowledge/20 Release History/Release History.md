# Release history

The shared status source shows no accepted stable build. [[Roadmap]] links each task to observed evidence as it becomes available.

| Channel | Qualification |
| --- | --- |
| Development | Built and locally inspected artifacts with an exact SDK and dependency provenance |
| Candidate | Reproduced on representative Host and Android configurations, with known limitations and supported install/uninstall steps |
| Stable | Acceptance performed for the claimed scope, rollback verified, release files/version recorded and stable Git tag added |

Record artifact paths, revision, versions, timestamps, SHA-256 values, signing identities, link to installer and hardware acceptance, regressions, and rollback steps. Keep build artifacts and local signing keys out of Git. See [[Project Change History]], [[Dependency Inventory]], and [[Acceptance Procedure]].

## 0.1.0 development · 2026-12-10

| Artifact | Size | SHA-256 | Qualification |
| --- | ---: | --- | --- |
| `artifacts/android/UniversalDisplay-Client-0.1.0.apk` | 275,065 bytes | `EDCBB4BF726DB54D2FC1B2B5C60E1F1B7F74A41917C8B909D0943DB0569BDB00` | APK v2/v3. Development signer `CN=Universal Display Development, O=Universal Display`. API 24 minimum, API 35 target, no ABI-specific native libraries. |
| `artifacts/windows/UniversalDisplay-Host-0.1.0-win-x64.zip` | 76,673,817 bytes | `B8967E8024CF00146CB5578995B80CAFDF907F84389AE62BD83E0DB2A7BA4EAE` | Extracted executable launched twice from the archive. Includes .NET Desktop 10.0.16, WGC, and WASAPI. |

The delivery is on the first-delivery Git history. Rebuild via [README](../../README.md) and see [[Foundation Evidence]] for the test matrix. Roll back by selecting the prior revision and rebuilding to a separate folder. Saved profiles and signing keys are independent of the release archive. Stable status awaits physical acceptance.
