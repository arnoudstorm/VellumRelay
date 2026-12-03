# Alpha validation

| Test | Result |
|---|---|
| Win32 supervisor | Standard physical floor, commit floor and adaptive drop rules passed deterministic input cases. Real supervision, normal exit, nonzero exit and a user-requested job stop passed. |
| Launcher | Application selection, profile persistence, first launch, historical comparisons, timestamped log spans, frame timing, CPU reference pixels and sanitized exports passed. |
| Saves | A generated save folder survived ZIP backup and restore, and a traversal entry was rejected. |
| Clean per-user installation | The installer registered the application and placed binaries matching the release build on Windows 11 x64. |
| Previous installation | Supported SixM preferences migrated. The installed v0.23.0 executable and settings hashes stayed unchanged. VellumRelay installs alongside it. |
| Repair and uninstall | Running setup again replaced a deliberately removed fixture. The uninstaller removed the candidate binaries and its registration and preserved per-user data. |
| Portable package | Extracted package passed the same native and launcher suite. |

During the release sample, launcher private memory stayed below 29 MiB across modes. Maximum mode left a 0.602 MiB private, 3.949 MiB working-set native supervisor. Idle launcher CPU measured 0% of one logical core over the sampling interval. [Full measurements and scope](RELEASE_NOTES.md)

The installer and portable ZIP carry release-specific SHA-256 values. The setup bootstrap is unsigned. Hardware coverage currently consists of one physical Windows 11 x64 test machine. Each cooperating application remains responsible for its own installation, support and authorization.
