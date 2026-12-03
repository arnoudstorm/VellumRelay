$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    New-Item -ItemType Directory -Force out | Out-Null
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    $vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if (-not $vs) { throw 'MSVC x64 build tools are required.' }
    & (Join-Path $PSScriptRoot 'build-native.cmd') $vs
    if ($LASTEXITCODE) { throw 'Native compile failed.' }
    $sdk = (& dotnet --list-sdks | Select-Object -Last 1) -split ' \[|\]'
    $csc = Join-Path $sdk[1] ($sdk[0].Trim() + '/Roslyn/bincore/csc.dll')
    $framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    $refs = 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Web.Extensions',
        'System.IO.Compression', 'System.IO.Compression.FileSystem', 'System.Xml', 'System.Configuration'
    $arguments = @('/nologo','/nostdlib+','/platform:x64','/optimize+','/deterministic+','/warnaserror+','/target:winexe','/win32manifest:src/Launcher.manifest') +
        @($refs | ForEach-Object { '/reference:' + (Join-Path $framework "$_.dll") })
    & dotnet $csc @arguments '/out:out/VellumRelay.exe' src/Core.cs src/Launcher.cs src/Validation.cs src/Version.cs
    if ($LASTEXITCODE) { throw 'Launcher compile failed.' }
    & dotnet $csc @arguments '/out:out/RelayFixture.exe' src/Fixture.cs src/Version.cs
    if ($LASTEXITCODE) { throw 'Fixture compile failed.' }
} finally { Pop-Location }
