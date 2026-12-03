$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$release = Join-Path $root 'release'
$evidence = Join-Path $root ('out/package-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $evidence | Out-Null
$install = Join-Path $evidence 'install'
$portable = Join-Path $evidence 'portable'
$installer = Join-Path $release 'VellumRelay-Setup-0.24.0-alpha.1-x64.exe'
$legacy = Join-Path $env:APPDATA 'SixM/config.json'
$legacyBinary = Join-Path $env:LOCALAPPDATA 'Programs/SixM/SixM.exe'
$registry = 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Uninstall/VellumRelay'
if (Test-Path $registry) { throw 'Uninstall the earlier VellumRelay package before running the clean-install test.' }
$legacyBefore = @($legacy, $legacyBinary | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Get-FileHash -LiteralPath $_ })
function Install-Package {
    $process = Start-Process $installer -WindowStyle Hidden -ArgumentList "/S /D=$install" -PassThru
    if (-not $process.WaitForExit(30000) -or $process.ExitCode) { throw 'Setup failed or timed out.' }
}
function Verify-Payload([string]$path) {
    foreach ($name in 'VellumRelay.exe','RelaySupervisor.exe','RelayFixture.exe') {
        $reference = (Get-FileHash (Join-Path $root "out/$name")).Hash
        if ((Get-FileHash (Join-Path $path $name)).Hash -ne $reference) { throw "Payload mismatch: $name" }
    }
}
function Uninstall-Package {
    $uninstaller = Join-Path $install 'Uninstall.exe'
    if (-not (Test-Path -LiteralPath $uninstaller)) { return }
    $process = Start-Process $uninstaller -ArgumentList '/S' -WindowStyle Hidden -PassThru
    $null = $process.WaitForExit(10000)
    foreach ($attempt in 1..40) {
        if (-not (Test-Path (Join-Path $install 'VellumRelay.exe')) -and -not (Test-Path $registry)) { return }
        Start-Sleep -Milliseconds 250
    }
    throw 'Uninstall left the tested binary or registry entry.'
}
try {
    Install-Package
    Verify-Payload $install
    if (-not (Test-Path $registry)) { throw 'Installed Apps registration missing.' }
    Write-Host 'PASS clean per-user setup and payload identity'
    & (Join-Path $PSScriptRoot 'test.ps1') -BinaryDirectory $install -EvidenceDirectory (Join-Path $evidence 'installed-session')

    $data = Join-Path $env:LOCALAPPDATA 'VellumRelay/settings.json'
    $alreadyInitialized = Test-Path -LiteralPath $data
    $first = Start-Process (Join-Path $install 'VellumRelay.exe') -PassThru
    try {
        $ready = $false
        foreach ($attempt in 1..100) {
            $first.Refresh()
            if ($first.HasExited) { break }
            if ($first.MainWindowHandle -ne [IntPtr]::Zero -and (Test-Path $data)) { $ready = $true; break }
            Start-Sleep -Milliseconds 100
        }
        if (-not $ready) { throw 'First launch failed to initialize configuration or show its main window.' }
        $settings = Get-Content $data -Raw | ConvertFrom-Json
        if (-not $alreadyInitialized -or (@($settings.profiles).Count -eq 1 -and $settings.profiles[0].Synthetic)) {
            $legacySettings = if (Test-Path $legacy) { (Get-Content $legacy -Raw | ConvertFrom-Json).settings }
            $guard = if ($legacySettings.guard -eq 'adaptive') { 'adaptive' } else { 'standard' }
            if ($settings.guard -ne $guard -or @($settings.profiles).Count -ne 1 -or -not $settings.profiles[0].Synthetic) {
                throw 'First-launch migration imported unexpected values or profiles.'
            }
            if ($null -ne $legacySettings.synthSeconds) {
                $seconds = [math]::Max(5,[math]::Min(120,[int]$legacySettings.synthSeconds))
                if ($settings.FixtureSeconds -ne $seconds) { throw 'Prior synthetic duration was not migrated.' }
            }
        }
    } finally {
        if (-not $first.HasExited) { $null = $first.CloseMainWindow() }
        if (-not $first.WaitForExit(4000)) { Stop-Process -InputObject $first -Force }
    }
    $savedData = Get-FileHash -LiteralPath $data
    Write-Host 'PASS installed first launch and supported preference migration'

    $repairTarget = Join-Path $install 'RelayFixture.exe'
    if ((Resolve-Path -LiteralPath $repairTarget).Path -ne $repairTarget) { throw 'Unexpected repair test path.' }
    Remove-Item -LiteralPath $repairTarget
    Install-Package
    Verify-Payload $install
    Write-Host 'PASS repair restores a missing payload file'
    Uninstall-Package
    if ((Get-FileHash -LiteralPath $data).Hash -ne $savedData.Hash) { throw 'Uninstall modified launcher data.' }
    foreach ($file in $legacyBefore) {
        if ((Get-FileHash -LiteralPath $file.Path).Hash -ne $file.Hash) { throw 'Prior installed program or settings changed.' }
    }
    Write-Host 'PASS uninstall and previous installation/data preservation'

    Expand-Archive -LiteralPath (Join-Path $release 'VellumRelay-Portable-0.24.0-alpha.1-x64.zip') -DestinationPath $portable
    Verify-Payload $portable
    & (Join-Path $PSScriptRoot 'test.ps1') -BinaryDirectory $portable -EvidenceDirectory (Join-Path $evidence 'portable-session')
    Write-Host "PASS portable package. Evidence in $evidence"
} finally {
    if (Test-Path $registry) { Uninstall-Package }
}
