# Device Profiles

Defines and stores Host settings per trusted device independently of output state.

## Interface and lifecycle

`DeviceProfile` records the available settings and `DeviceRegistry.GetProfile` and `SaveProfile` map the settings to an installation UUID. A changed schema requires safe defaults for earlier versions and atomic persistence. Playback remains a Host decision, including optional restoration.

Direct dependencies are [[Device Registry]].

## Evidence and status

See [[Profile Schema]] for policy and migration expectations.

Current work and results appear in [[Roadmap]].
