# Development environment

Inventory on 2026-12-09. The project brief identifies Ryzen 7 9700X, GeForce RTX 4070 Ti and 32 GB RAM. This note records observed software tools independently of the hardware description.

| Check | Observation |
| --- | --- |
| `[Environment]::OSVersion.Version` | 10.0.26300.0 |
| `[System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture` | X64 |
| `Get-ChildItem 'C:/Program Files (x86)/Windows Kits/10/Include' -Name` | Windows SDK 10.0.26100.0 |
| `vswhere -latest -products '*' -find 'MSBuild\**\Bin\MSBuild.exe'` | Visual Studio 2022 Community MSBuild  |
| `dotnet --list-sdks` | No SDK rows on system PATH |
| `dotnet --list-runtimes` | .NETCore and WindowsDesktop include 10.0.11 |
| `Get-ChildItem 'C:/Program Files/Java' -Directory` | JDK 22, 23 and 25.0.5.1 directories |
| `python --version` | 3.12.10 |
| `git --version` | 2.56.1.windows.1 |
| `git rev-parse --is-inside-work-tree` | true |
| `& 'E:/Programs/platform-tools/adb.exe' version` | ADB 1.0.41, platform-tools 37.0.1-15733141 |
| `& 'E:/Programs/platform-tools/adb.exe' devices -l` | Device list empty |
| Microsoft Edge executable product version | 158.0.4370.61 |

Bootstrap downloads belong to the ignored `.deps` folder. The foundation pins a local .NET SDK 10.0.405, Android Platform 35 extension 15 and Build Tools 35.0.0. See [[Build Attempts]] for successful execution and artifacts, [[Android Client Build]] for Android prerequisites, and [[Dependency Inventory]] for upstream sources.
