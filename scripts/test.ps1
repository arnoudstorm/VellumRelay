param([string]$BinaryDirectory, [string]$EvidenceDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $BinaryDirectory) { $BinaryDirectory = Join-Path $root 'out' }
if (-not $EvidenceDirectory) { $EvidenceDirectory = Join-Path $root ('out/test-' + [guid]::NewGuid().ToString('N')) }
New-Item -ItemType Directory -Force $EvidenceDirectory | Out-Null
$evidence = (Resolve-Path $EvidenceDirectory).Path
& (Join-Path $BinaryDirectory 'RelaySupervisor.exe') --self-test
if ($LASTEXITCODE) { throw "Memory protection rule test failed: $LASTEXITCODE" }
$result = Join-Path $evidence 'session.json'
$sandbox = Join-Path $evidence 'sandbox'
$launcher = Start-Process (Join-Path $BinaryDirectory 'VellumRelay.exe') -ArgumentList @('--self-test', ('"{0}"' -f $sandbox), ('"{0}"' -f $result)) -PassThru
if (-not $launcher.WaitForExit(55000)) {
    Stop-Process -InputObject $launcher -Force
    throw 'Timed out waiting for the launcher validation suite.'
}
$status = Get-Content "$result.status" -Raw
if ($launcher.ExitCode -ne 0 -or $status -ne 'pass') { throw $status }
Write-Host "Passed Windows application, fixture, session, profile migration and save tests. Evidence in $evidence"
