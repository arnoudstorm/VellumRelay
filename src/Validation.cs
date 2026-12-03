// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows.Forms;

namespace VellumRelay {
    internal static class Validation {
        static void Check(bool success, string label) {
            if (!success) throw new InvalidOperationException(label);
            Console.WriteLine("PASS " + label);
        }
        public static int Run(string[] args, string legacy) {
            if (args.Length != 3) return 2;
            string root = Path.GetFullPath(args[1]);
            string report = Path.GetFullPath(args[2]);
            Directory.CreateDirectory(root);
            string status = report + ".status";
            try {
                var store = new Store(root);
                string path = Path.Combine(root, "legacy-test.json");
                File.WriteAllText(path, "{\"settings\":{\"guard\":\"adaptive\",\"synthSeconds\":9},\"apps\":[{\"exe\":\"private.exe\"}]}");
                var prefs = store.Load(path);
                Check(prefs.Guard == "adaptive" && prefs.FixtureSeconds == 9 && prefs.Profiles.Count == 1, "allowlisted independent preference migration");
                Check(File.ReadAllText(path).Contains("private.exe"), "legacy configuration left intact");
                var profile = new Profile { Name = "Windows command error", Executable = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                    Arguments = "/d /c exit 17" };
                prefs.Profiles.Add(profile);
                store.Save(prefs);
                Check(store.Load(path).Profiles.Any(p => p.Id == profile.Id), "configuration persistence");
                string session;
                var watcher = store.Start(profile, prefs, out session);
                using (watcher) Check(watcher.WaitForExit(30000), "application supervisor returned");
                var error = store.Report(session);
                Check((string)error["reason"] == "application_error" && (long)error["exit_code"] == 17, "native application selection and exit categorization");
                var fixture = prefs.Profiles.First(p => p.Synthetic);
                prefs.FixtureSeconds = 5;
                watcher = store.Start(fixture, prefs, out session);
                using (watcher) Check(watcher.WaitForExit(30000), "supervised fixture completed");
                var result = store.Report(session);
                Check((string)result["reason"] == "exited" && (string)result["rendering"] == "Verified CPU reference pixels" &&
                      Convert.ToDouble(result["frame_p99_ms"]) > 0 && Convert.ToDouble(result["recorded_log_seconds"]) >= 4 &&
                      Convert.ToDouble(result["launcher_session_seconds"]) >= 5, "fixture percentiles, timestamps and reference pixels");
                File.WriteAllText(report, store.Json(result));
                File.WriteAllText(report + ".md", "# VellumRelay validation session" + Environment.NewLine +
                    String.Join(Environment.NewLine, result.Select(v => "- " + v.Key + " — " + v.Value)));
                watcher = store.Start(fixture, prefs, out session);
                File.WriteAllText(Path.Combine(session, "stop.request"), "stop");
                using (watcher) Check(watcher.WaitForExit(30000), "guarded job can be stopped");
                Check((string)store.Report(session)["reason"] == "user_stop", "independent stop reason recorded");
                Check(store.Sessions().Count() == 3, "session history lists completed cases");
                var source = Path.Combine(root, "save");
                Directory.CreateDirectory(source);
                File.WriteAllText(Path.Combine(source, "original.txt"), "VellumRelay synthetic save");
                var backup = Path.Combine(root, "backup.zip");
                Store.Backup(source, backup);
                var recovered = Path.Combine(root, "recovered");
                Store.Restore(backup, recovered);
                Check(File.ReadAllText(Path.Combine(recovered, "original.txt")) == "VellumRelay synthetic save", "authorized folder ZIP and nondestructive restore");
                var malicious = Path.Combine(root, "invalid.zip");
                using (var zip = ZipFile.Open(malicious, ZipArchiveMode.Create)) zip.CreateEntry("../escaped.txt");
                bool rejected = false;
                try { Store.Restore(malicious, Path.Combine(root, "invalid")); }
                catch (IOException) { rejected = true; }
                Check(rejected && !File.Exists(Path.Combine(root, "escaped.txt")), "ZIP path validation");
                using (var launcher = new Launcher(store, legacy)) {
                    launcher.Show();
                    launcher.CapturePage(Path.Combine(root, "capture.png"), 0);
                    launcher.CapturePage(Path.Combine(root, "history.png"), 1);
                    launcher.Close();
                }
                File.WriteAllText(status, "pass");
                return 0;
            } catch (Exception ex) {
                File.WriteAllText(status, ex.ToString());
                return 1;
            }
        }
    }
}
