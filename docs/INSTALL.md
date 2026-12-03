# Installation

Use an x64 Windows 11 PC with the Windows-supplied .NET Framework. Download the setup and checksum list from the [release page](https://github.com/arnoudstorm/VellumRelay/releases).

```powershell
Get-FileHash .\VellumRelay-Setup-0.24.0-alpha.1-x64.exe -Algorithm SHA256
```

Compare the result with `SHA256SUMS.txt`, then run setup. The unsigned installer creates a per-user Start Menu entry. For the portable build, extract the ZIP and open `VellumRelay.exe`.

## First launch and migration

VellumRelay stores settings and sessions under `%LOCALAPPDATA%\VellumRelay`. On first use it can import the synthetic duration and adaptive guard preference from an existing SixM configuration. It creates a separate library with an original fixture. Add approved applications explicitly. Your SixM installation and files stay in place.

## Repair, updates and uninstall

Close the launcher and its active session. Run the same setup into the existing directory to replace a damaged program file. A later compatible VellumRelay installer can use the same app directory. Back up the data directory before changing versions.

Uninstall via Windows Installed Apps or the installed uninstaller. Program files and Start Menu entries are removed. Your per-user application data can be backed up or removed separately.
