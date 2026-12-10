# UD-006 Windows publish recovery

- Description and affected modules. Self-contained publish demanded an unrelated ASP.NET runtime pack. Reusing the publish folder could include user-supplied media files from a previous build. [[Windows UI]], [[Core]].
- Root cause and dependencies. The .NET SDK expanded transitive framework downloads under the runtime pin. The build script archived the reused output directory.
- Reproduction and status. Run the Windows build with only the real desktop dependencies present. Initial publish reported NU1101. Both build issues were addressed in [build-windows.ps1](../../scripts/build-windows.ps1).
- Solution and test results. Disable transitive framework downloads for this package, stage publish in a new directory, and archive the staged files. The final build passed and contained the native audio/capture and .NET runtime files while excluding a dummy file from the prior destination.
- Related changes and regression risks. See [[Release History]]. An actual new shared framework requires a matching pinned runtime pack.
