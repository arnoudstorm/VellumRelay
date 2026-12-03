# VellumRelay v0.24.0-alpha.1

VellumRelay is an independent Windows x64 launcher for authorized Windows applications. The first public alpha includes the original CPU graphics fixture, standard and adaptive memory protection, profile selection, session comparisons, JSON and Markdown exports, ZIP save-folder backups and a cache directory for cooperating applications.

Download the installer or portable ZIP and check it against `SHA256SUMS.txt`. The installer is **unsigned**. See [installation and migration](INSTALL.md) for what carries over from the private SixM configuration.

## Measured footprint

Measured on the Ryzen 7 8840HS / Radeon 780M / 16 GB test machine. Each row uses twelve 500 ms samples after a two-second settling period. Active rows sum the launcher and supervisor, with maximum mode retaining only the supervisor. Measurements exclude the workload.

| Mode | Peak private MiB | Peak working set MiB | CPU as % of one logical core |
|---|---:|---:|---:|
| Idle launcher | 27.211 | 43.219 | 0.000 |
| Normal during fixture | 28.746 | 47.941 | 1.267 |
| Gaming during fixture | 27.598 | 45.688 | 0.504 |
| Maximum during fixture | 0.602 | 3.949 | 0.506 |

This sample met all three memory targets and the idle CPU target. The active normal-mode CPU reading was 1.267% of one logical core.

## Graphics evidence

The bundled CPU fixture reports its own frame times and compares its output pixels. A separate, original D3D12 fixture used in Session 26 passed 34/34 reference comparisons across five- and ten-minute runs, with 429,528 fence-completed draws and zero device removals. Its P99 times were 9.86 ms and 9.75 ms. Commercial application compatibility remains unverified.

Send feedback through [GitHub Issues](https://github.com/arnoudstorm/VellumRelay/issues). Include your Windows version and a sanitized report when relevant.
