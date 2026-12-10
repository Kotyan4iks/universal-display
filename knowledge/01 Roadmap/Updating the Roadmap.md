# Updating the roadmap

[Status.json](Status.json) is the authoritative state for [[Roadmap]] and the [Russian progress panel](../00%20Dashboard/Панель%20прогресса.html). Add dated result notes with the environment, command or procedure, observed result and version. Link them in the task or acceptance case `evidence` list before setting the exact observed scope to Verified. Keep device scenarios open when only loopback, emulator or static checks ran.

- `stages` contains 0–10 and stage dependency IDs.
- `modules` defines the requested inventory and direct dependencies. Module note names match their English labels.
- `tasks` stores stable task IDs, module IDs, stage, localized descriptions and results, evidence, and related issue IDs.
- `issues` describes record-level failure, resolution or gate. Preserve earlier failures and link the recovery run.
- `acceptance` maps IDs 1–24 to the exact user scenarios and observations. A work item and acceptance case can advance independently.
- `stableBuild` remains null until release acceptance. An accepted build records its version, tag, and evidence note.

Use Python 3.10+ and run from the repository root.

```powershell
python scripts/generate-roadmap.py
python scripts/generate-roadmap.py --check
```

The generator checks IDs, dependencies, all 24 cases, module and evidence links, and deterministic output. Use [[Evidence Record Template]] for test results and link any open defect to the affected module cards. See [[Release History]] for stability criteria.
