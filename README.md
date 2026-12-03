# VellumRelay

VellumRelay is a Windows launcher for authorized Windows applications and local performance testing. It builds from this repository and includes an original CPU-rendered graphics fixture that you can run without installing another workload.

Founded and led by [arnoudstorm](https://github.com/arnoudstorm).

![VellumRelay application profile](docs/application.png)

## Install

1. Download the Windows x64 setup from [GitHub Releases](https://github.com/arnoudstorm/VellumRelay/releases).
2. Compare its SHA-256 with the release's `SHA256SUMS.txt`.
3. Run setup for your Windows user and open VellumRelay from Start. The alpha installer is unsigned and Windows can show a reputation warning.
4. Choose **Original graphics fixture** to try session monitoring, or select **Add application** and point a profile at an authorized Windows executable.

The portable ZIP can be extracted and run without installation. Both distributions use the same per-user data directory. [Installation, repair and migration](docs/INSTALL.md)

## What it does

- Saves application profiles with executable paths, arguments and an optional Windows runtime executable.
- Shows processor, graphics adapter and RAM information. The memory guard monitors physical RAM and system commit in both standard and adaptive mode.
- Runs the selected application in a Windows job to track its process tree. Gaming mode hides the launcher during the session. Maximum mode closes the launcher and leaves the native supervisor running.
- Compares completed sessions and exports JSON and Markdown diagnostics. A cooperating workload can report frame timings and a timestamped log. The bundled fixture also checks CPU reference pixels.
- Makes ZIP backups of explicitly selected save folders and restores to a new folder. Applications can opt into a dedicated, user-clearable cache directory.

![VellumRelay session diagnostics](docs/history.png)

## Scope and compatibility

VellumRelay launches normal Windows executable profiles with the current user's privileges. It includes its own CPU graphics fixture and operates without a legacy launcher or runtime. Application compatibility depends on the selected executable and its dependencies. The release makes no commercial game compatibility claim. Metrics are shown when their corresponding evidence is available. [Hardware and workload support](docs/COMPATIBILITY.md)

See the [changelog](CHANGELOG.md), [troubleshooting guide](docs/TROUBLESHOOTING.md) and [contribution guide](CONTRIBUTING.md). Use [GitHub Issues](https://github.com/arnoudstorm/VellumRelay/issues) for feedback. Share a sanitized diagnostic export when reporting a session issue.

## Build from source

Build on Windows with .NET SDK, the Windows SDK and Visual Studio 2022 x64 C++ Build Tools. The runtime uses Windows' inbox .NET Framework. NSIS is needed only for packaging.

```powershell
./scripts/build.ps1
./scripts/test.ps1
./scripts/package.ps1 -MakeNsis 'C:/Program Files (x86)/NSIS/makensis.exe'
```

[License](LICENSE) · [Additional permission](LICENSE-EXCEPTION.md) · [Third-party notices](THIRD_PARTY_NOTICES.md) · [Security reporting](SECURITY.md)
