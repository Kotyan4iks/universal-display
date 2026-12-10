# Acceptance procedure

Current outcomes are generated from the [status source](../01%20Roadmap/Status.json) in [[Roadmap#Acceptance results]]. Record versions, target hardware, elapsed time, operator-visible output and failure details in a dated note based on [[Evidence Record Template]]. Cases can use an emulator where the scenario permits it. Redmi 5, USB, a second physical model, installed driver, thermals and battery behavior require the corresponding real hardware.

| Case | Procedure | Pass observation |
| ---: | --- | --- |
| 1 | Enumerate and authorize Redmi 5, create the ADB reverse mapping, and pair through the invitation. | Host shows the expected device connected through USB. |
| 2 | Generate capabilities from Android after pairing and compare with its locally visible settings and supported API report. | Report arrives automatically and tracks known fields and unknown values. |
| 3 | Open Windows device details for the paired client. | Host displays the live model, OS, screen and relevant unknown/permission states. |
| 4 | Choose a known image with asymmetric markers in Windows. | Client displays the expected full-screen output and transforms. |
| 5 | Replace the first image with a distinct PC-selected image and then clear. | Client changes and returns to waiting on Host actions. Its own controls only operate the connection. |
| 6 | Play a GIF with distinct frame durations and disposal behavior. | Client shows the expected frame sequence and pause, loop and stop behave as selected in Windows. |
| 7 | Play a local SWF from the pinned compatibility set. | Live output matches expected markers and play remains independent of the primary desktop. |
| 8 | Select unlimited repeat and observe at least two boundaries before stopping. | SWF continues at each boundary and ceases on Host stop. |
| 9 | Exercise a permitted interactive SWF fixture with Host input. | Approved interaction changes the expected state and the session retains its PC-selected source. |
| 10 | Open a known container and codec. Exercise pause, seeking and end. | Client presents expected frames and timeline changes. Record the exact media combination. |
| 11 | Start permitted sound and mute while the image moves. Re-enable. | Audible output changes promptly and the image continues. |
| 12 | Select and stream one Windows application. Exercise close and resize. | Client presents the approved window and handles its lifecycle. |
| 13 | Move focus and use the primary monitor while the selected source runs. | Primary desktop remains usable while target output advances. |
| 14 | Connect to the Host over a LAN on Wi-Fi with internet unavailable. | Pairing, still delivery and clear succeed through the Wi-Fi path. |
| 15 | Interrupt the active transport and restore it. | Output clears, trusted reconnect succeeds and permitted content restores according to the profile. |
| 16 | Connect two clients and select different content and sound settings. | Both devices operate concurrently without source or permission crossover. |
| 17 | On an authorized test host, install a signed IddCx package and add a display. Move a window to it. | Windows shows an independently configurable extended display and the client presents its content. |
| 18 | Connect a second Android model with the same APK. | App installs, pairs, reports capabilities and presents output without a code change. |
| 19 | Save per-device settings, restart the Host and reconnect. | Saved settings restore and the optional content-resume policy is honored. |
| 20 | Disconnect from the Host and from the client in separate runs. | Connections and buffers clear and explicit disconnect ends automatic retry. |
| 21 | Uninstall app packages and an authorized installed driver. | Applications, registered system components and custom display disappear. Verify remaining data according to uninstall choices. |
| 22 | Inspect client permissions, screens and v1 contract, and launch the client standalone. | Client can connect and disconnect. Only a trusted Host can select or start content. |
| 23 | Run a representative load with quiet, busy and interrupted periods and record the duration. | Outputs stay within the thresholds agreed for the scenario across the recorded interval. |
| 24 | Sample Host and client memory with repeated start/stop, media changes and reconnects. | Memory stabilizes over repeats within measured bounds and returns towards baseline after teardown. |

Supplement cases with idle packet capture for stills, negative pairing tests for unknown credentials, and controlled permission-revocation checks. See [[Performance Plan]], [[Session Lifecycle]], and [[Known Limitations]].
