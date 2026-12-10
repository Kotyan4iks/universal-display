# Evidence record template

Copy to a dated note for each run. Include failed attempts alongside recoveries.

| Field | Value |
| --- | --- |
| Test date and timezone | YYYY-MM-DD HH:MM and offset |
| Task or acceptance ID | Rnn-nn or case number |
| Revision and artifact | Commit or local revision, filenames, hashes and versions |
| Environment | Host OS/build, tools, graphics/audio drivers, device model and Android API/ABI |
| Preconditions | Connection path, consent for sensitive resources, source fixtures and their provenance |
| Procedure | Exact command and arguments or reproducible UI steps |
| Expected result | Observable pass condition |
| Observed result | Exit code, output, timings, visible behavior and whether the endpoint was physical |
| Status | Use the canonical roadmap vocabulary |
| Reproduction details | Repetitions, duration, transport, fixture, quality selection, and relevant logs |
| Related notes | Module, defect, compatibility card and previous attempt |

Keep tokens, pins, serials, local IPs when sensitive, and user file paths out of shared reports. An exit code proves the command's scope. Report rendering, AC waveform or profile evidence separately where the test requires a human-observed output.
