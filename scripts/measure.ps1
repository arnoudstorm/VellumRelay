param([string]$EvidenceDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $EvidenceDirectory) { $EvidenceDirectory = Join-Path $root ('out/perf-' + [guid]::NewGuid().ToString('N')) }
New-Item -ItemType Directory -Force $EvidenceDirectory | Out-Null
$destination = (Resolve-Path $EvidenceDirectory).Path
$exe = Join-Path $root 'out/VellumRelay.exe'
$results = foreach ($case in 'idle','normal','gaming','maximum') {
    $folder = Join-Path $destination $case
    $mode = if ($case -eq 'idle') { 'normal' } else { $case }
    $work = if ($case -eq 'idle') { 'idle' } else { 'run' }
    if (@(Get-Process RelaySupervisor -ErrorAction SilentlyContinue).Count) { throw 'Another VellumRelay session is running.' }
    $launcher = Start-Process $exe -ArgumentList @('--benchmark', $mode, ('"{0}"' -f $folder), $work) -PassThru
    $supervisor = $null
    try {
        Start-Sleep -Seconds 2
        $supervisor = Get-Process RelaySupervisor -ErrorAction SilentlyContinue
        if ($work -eq 'run' -and @($supervisor).Count -ne 1) { throw "Expected one supervisor for $case." }
        if ($case -eq 'maximum' -and -not $launcher.HasExited) { throw 'Maximum mode kept the launcher running.' }
        $processes = @($launcher, $supervisor | Where-Object { $_ -and -not $_.HasExited })
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $cpuStart = ($processes | ForEach-Object { $_.TotalProcessorTime.TotalSeconds } | Measure-Object -Sum).Sum
        $samples = for ($i = 0; $i -lt 12; $i++) {
            foreach ($process in $processes) { $process.Refresh() }
            [pscustomobject]@{
                private_mib = ($processes | Measure-Object PrivateMemorySize64 -Sum).Sum / 1MB
                working_mib = ($processes | Measure-Object WorkingSet64 -Sum).Sum / 1MB
            }
            Start-Sleep -Milliseconds 500
        }
        foreach ($process in $processes) { $process.Refresh() }
        $cpuEnd = ($processes | ForEach-Object { $_.TotalProcessorTime.TotalSeconds } | Measure-Object -Sum).Sum
        [pscustomobject]@{
            mode = $case; sample_count = $samples.Count; seconds = [math]::Round($clock.Elapsed.TotalSeconds, 3)
            private_mib_peak = [math]::Round(($samples.private_mib | Measure-Object -Maximum).Maximum, 3)
            working_mib_peak = [math]::Round(($samples.working_mib | Measure-Object -Maximum).Maximum, 3)
            logical_core_percent = [math]::Round(100 * ($cpuEnd - $cpuStart) / $clock.Elapsed.TotalSeconds, 3)
        }
    } finally {
        if ($supervisor -and -not $supervisor.HasExited) {
            $session = Get-ChildItem (Join-Path $folder 'sessions') -Directory | Select-Object -First 1
            Set-Content (Join-Path $session.FullName 'stop.request') stop
            if (-not $supervisor.WaitForExit(5000)) { Stop-Process -InputObject $supervisor -Force }
        }
        if (-not $launcher.HasExited) {
            $null = $launcher.CloseMainWindow()
            if (-not $launcher.WaitForExit(4000)) { Stop-Process -InputObject $launcher -Force }
        }
    }
}
$results | ConvertTo-Json | Set-Content (Join-Path $destination 'performance.json') -Encoding UTF8
$results | Format-Table -AutoSize
