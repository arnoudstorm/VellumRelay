param([string]$MakeNsis = 'makensis.exe')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    New-Item -ItemType Directory -Force release | Out-Null
    & $MakeNsis /NOCD /V2 installer/VellumRelay.nsi
    if ($LASTEXITCODE) { throw 'NSIS packaging failed.' }
    Compress-Archive -LiteralPath 'out/VellumRelay.exe','out/RelaySupervisor.exe','out/RelayFixture.exe','LICENSE','LICENSE-EXCEPTION.md','THIRD_PARTY_NOTICES.md' -DestinationPath 'release/VellumRelay-Portable-0.24.0-alpha.1-x64.zip' -Force
    $files = Get-ChildItem release -File | Where-Object Extension -in '.exe','.zip' | Sort-Object Name
    $files | ForEach-Object {
        '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
    } | Set-Content release/SHA256SUMS.txt -Encoding ASCII
} finally { Pop-Location }
