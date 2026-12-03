# Troubleshooting

| Symptom | What to check |
|---|---|
| An unsigned installer warning | Verify SHA-256 from the official release page before running the file. |
| The session cannot start | Check that the selected file is an existing Windows executable, that its dependencies are installed and that sufficient RAM is available. Run it at your normal user privilege. |
| The memory guard ended a session | In History, inspect the termination reason, minimum physical memory and commit headroom. Close unneeded workloads before retrying. |
| Frame times or log duration show “Unavailable” | The application needs to supply timestamped logs and frame telemetry. Run the original fixture for a self-contained example. |
| A restore is rejected | Choose a VellumRelay ZIP containing regular files, with no traversal, linked paths or reserved names, and a new destination folder. |
| Maximum mode closed the window | The native supervisor keeps watching the session. Reopen VellumRelay after the workload exits to inspect the result. |

Use the [issue tracker](https://github.com/arnoudstorm/VellumRelay/issues) with the version, Windows build and sanitized JSON or Markdown export.
