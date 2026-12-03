# Hardware and workload compatibility

The tested release machine ran Windows 11 x64 with a Ryzen 7 8840HS, Radeon 780M and 16 GB of installed memory. The launcher and CPU graphics fixture use WinForms and Windows GDI+. Desktop timing depends on the local compositor, timer and display mode. Dedicated graphics support is unnecessary for the bundled fixture.

The launcher supports authorized desktop executables and optionally passes the selected executable as the first argument to a user-selected Windows runtime. Select the actual long-running program where possible. Application private memory and working set values describe the root process. Physical and commit counters describe the system.

## Optional diagnostics protocol

The application inherits these environment variables during its session.

| Variable | Contract |
|---|---|
| `VELLUMRELAY_LOG` | Optional UTF-8 session log with ISO 8601 timestamps at the start of each line. The exported log span comes from the first and last timed entry in a log of up to 4 MiB. |
| `VELLUMRELAY_FRAMES` | Optional UTF-8 JSON object, up to 64 KiB, with `FrameP50Ms`, `FrameP95Ms`, `FrameP99Ms`, `SustainedFps` and optional boolean `PictureContentDetected`. This data is labeled application-reported. |
| `VELLUMRELAY_CACHE` | Dedicated writable cache folder. A cooperating application may use it for disposable graphics cache data. |

The ZIP save format is a bounded archive of regular files using relative forward-slash paths. Restore targets a new folder and leaves existing files intact. Profiles referencing unrecognized formats can use their application's authorized backup tools.

## Earlier graphics validation

Session 26 measured a separate, original D3D12 synthetic fixture on the same laptop. The five- and ten-minute stress runs passed all **34/34** deterministic image comparisons with **429,528** combined fence-completed draws. P99 frame times were **9.86 ms** and **9.75 ms**, with **zero device removals**. These measurements apply to that independent synthetic fixture. The public alpha includes a distinct CPU fixture and does not establish commercial game or runtime compatibility.
