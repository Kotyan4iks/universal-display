# Permissions

Applies independent capability gates to each authenticated session.

## Interface and lifecycle

Pairing establishes trust. Output permissions determine which authorized data paths can run. Unsupported or unspecified sensitive permissions default to withheld. The Host enforces policy when queuing data and again when applying events after a permission change.

Direct dependencies are [[Security]].

## Evidence and status

See [[Security Model]], [[Device Profiles]], and [[Session Lifecycle]].

Current work and results appear in [[Roadmap]].
