# Redmi 5A USB acceptance

Date 2026-12-10. The user approved testing on the connected Redmi 5A. Observed model, API, ABIs and display size are recorded in [[Xiaomi Redmi 5A]].

| Check | Result |
| --- | --- |
| Windows USB inventory | Plug and Play showed the Xiaomi composite device, a started WinUSB ADB interface, and the Redmi 5A MTP entry. |
| Authorized ADB inventory | The pinned ADB client queried the existing server on port 5037. The device had state `device`, product `riva`, and model Redmi 5A. Additional private ADB servers showed empty inventories while the main server was present. The legacy trace reported Windows access error 5 opening the interface. |
| Bidirectional USB data | A temporary `adb reverse` route passed a nonce from a stock Android shell TCP client to Windows and an exact acknowledgment back to the phone. The route was removed at the end. An initial probe closed its stdin before verifying the acknowledgment. The second probe kept stdin open and passed. |
| APK installation | The 0.1.0 development APK SHA-256 matched [[Release History]]. Both `adb install -r` and `adb install --no-streaming -r` returned `INSTALL_FAILED_USER_RESTRICTED: Install canceled by user`. The package manager showed no installed path for `org.universaldisplay.client`. |
| Application pairing, display, and audio | Pending successful installation. A portrait four-color PNG and an eight-second MPEG-4/AAC test video with a 440 Hz tone were prepared on the PC. |

Use the already running local ADB server for this USB device. Resume the application checks after installing the same signed APK through a user-approved Android installation flow. See [[Acceptance Procedure]].
