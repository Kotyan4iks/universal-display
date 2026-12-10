# UD-004 Pairing request outlives client

- Description and affected modules. Closing an unapproved peer left the Host prompt active and could replace a previous credential. [[Session Manager]], [[Security]], [[Android Client]].
- Root cause and dependencies. The server awaited the UI alone. Android retained a consumed invitation after a foreground transition.
- Reproduction and status. Start a real TLS first-pair request and close it before answering on the PC. The regression timed out with the old implementation. Resolved for pending requests.
- Solution and test results. Race approval against a pending TLS read and cancel the prompt on EOF or early data. Android resumes a trusted credential after pausing and asks for a new invite after interrupted first pairing. The pending-close check passed and preserved previous trust.
- Related changes and regression risks. See [[Transport v1]] and [[Foundation Evidence]]. Validate interruption from the Android UI on hardware.
