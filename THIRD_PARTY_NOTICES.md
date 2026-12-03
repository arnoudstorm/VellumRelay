# Third-party notices

The VellumRelay launcher, supervisor, CPU graphics fixture and installer script are original GPL-3.0-or-later source. The binary packages are built from the corresponding source tag.

| Component | Use | License or distribution basis |
|---|---|---|
| Microsoft .NET Framework 4.8 or newer | Windows-supplied runtime for the launcher and fixture | The .NET Framework binaries are supplied by Windows. |
| Windows SDK and Microsoft Visual C++ 2022 | Build toolchain and native Win32 APIs | The supervisor statically links the Microsoft Visual C++ runtime as permitted by the Visual Studio license and applicable REDIST list. |
| Nullsoft Scriptable Install System 3.13 | Installer and uninstaller stubs, stock NSIS interface resources and zlib compressor | [Bundled NSIS license and notices](licenses/NSIS-COPYING.txt). The modern UI and compressor come from the upstream NSIS 3.13 build. |

[Microsoft redistributable files](https://learn.microsoft.com/en-us/visualstudio/releases/2022/redistribution)

[NSIS license](https://nsis.sourceforge.io/License)
