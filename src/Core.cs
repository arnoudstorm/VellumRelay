// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace VellumRelay {
    public sealed class Profile {
        public string Id = Guid.NewGuid().ToString("N");
        public string Name = "New application";
        public string Executable = "";
        public string Runtime = "";
        public string Arguments = "";
        public bool Synthetic;
        public override string ToString() { return Name; }
    }

    public sealed class Preferences {
        public string Guard = "standard";
        public string Mode = "normal";
        public int FixtureSeconds = 8;
        public string Selected = "";
        public List<Profile> Profiles = new List<Profile>();
    }

    public sealed class Session {
        public string Name;
        public bool Synthetic;
        public DateTime StartedUtc;
        public string Guard;
    }

    public sealed class FrameEvidence {
        public double FrameP50Ms, FrameP95Ms, FrameP99Ms, SustainedFps;
        public int CheckedFrames, MismatchedPixels;
        public bool PictureContentDetected;
    }

    internal sealed class Store {
        public readonly string Root;
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        static readonly HashSet<string> NumericFields = new HashSet<string> {
            "exit_code", "elapsed_ms", "available_mib", "start_available_mib", "min_available_mib", "commit_mib",
            "commit_peak_mib", "commit_limit_mib", "min_commit_headroom_mib", "root_private_peak_mib", "root_working_set_peak_mib"
        };
        static readonly HashSet<string> Reasons = new HashSet<string> {
            "running", "exited", "application_error", "physical_floor", "commit_floor", "rapid_physical_drop",
            "memory_unavailable", "memory_start_block", "job_create_failed", "job_attach_failed", "job_query_failed", "launch_failed", "user_stop"
        };
        public string Paths { get { return Path.Combine(Root, "sessions"); } }
        public Store(string root) { Root = root; Directory.CreateDirectory(root); }
        public T Read<T>(string path) where T : class {
            try {
                var input = new FileInfo(path);
                return input.Exists && input.Length <= 4 * 1024 * 1024 ? json.Deserialize<T>(File.ReadAllText(path)) : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException) { return null; }
        }
        public string Json(object value) { return json.Serialize(value); }
        public void Write(string path, object value) {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllText(temp, Json(value), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, path + ".previous");
                else File.Move(temp, path);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public Preferences Load(string legacy) {
            string path = Path.Combine(Root, "settings.json");
            var value = Read<Preferences>(path) ?? Read<Preferences>(path + ".previous");
            if (value == null) {
                value = new Preferences();
                var previous = Read<Dictionary<string, object>>(legacy);
                object raw;
                if (previous != null && previous.TryGetValue("settings", out raw)) {
                    var settings = raw as Dictionary<string, object>;
                    if (settings != null) {
                        if (settings.TryGetValue("synthSeconds", out raw) && raw is int) value.FixtureSeconds = (int)raw;
                        if (settings.TryGetValue("guard", out raw) && Equals(raw, "adaptive")) value.Guard = "adaptive";
                    }
                }
                value.Profiles.Add(new Profile { Name = "Original graphics fixture", Synthetic = true });
                Normalize(value);
                Write(path, value);
            }
            Normalize(value);
            return value;
        }
        static void Normalize(Preferences value) {
            value.FixtureSeconds = Math.Max(5, Math.Min(120, value.FixtureSeconds));
            if (value.Guard != "adaptive") value.Guard = "standard";
            if (value.Mode != "gaming" && value.Mode != "maximum") value.Mode = "normal";
            if (value.Profiles == null) value.Profiles = new List<Profile>();
            value.Profiles.RemoveAll(p => p == null || !Regex.IsMatch(p.Id ?? "", "^[a-f0-9]{32}$"));
        }
        public void Save(Preferences value) { Write(Path.Combine(Root, "settings.json"), value); }
        public IEnumerable<string> Sessions() {
            return Directory.Exists(Paths) ? Directory.GetDirectories(Paths).OrderByDescending(x => x).Take(100) : Enumerable.Empty<string>();
        }
        public Process Start(Profile profile, Preferences preferences, out string directory) {
            string platform = AppDomain.CurrentDomain.BaseDirectory;
            string exe = profile.Synthetic ? Path.Combine(platform, "RelayFixture.exe") : CheckedExecutable(profile.Executable);
            string runner = profile.Synthetic || String.IsNullOrWhiteSpace(profile.Runtime) ? exe : CheckedExecutable(profile.Runtime);
            if (!File.Exists(runner)) throw new FileNotFoundException("The selected program is unavailable.");
            string cache = Cache(profile);
            EnsureNoReparse(cache);
            Directory.CreateDirectory(cache);
            directory = Path.Combine(Paths, DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string args = profile.Synthetic ? Quote(Path.Combine(directory, "fixture.json")) + " " + preferences.FixtureSeconds :
                (runner == exe ? "" : Quote(exe) + " ") + (profile.Arguments ?? "");
            var config = new ProcessStartInfo(Path.Combine(platform, "RelaySupervisor.exe")) {
                UseShellExecute = false, CreateNoWindow = true,
                Arguments = String.Join(" ", new[] {directory, runner, args, Path.GetDirectoryName(exe), preferences.Guard}.Select(Quote)) };
            config.EnvironmentVariables["VELLUMRELAY_LOG"] = Path.Combine(directory, "workload.log");
            config.EnvironmentVariables["VELLUMRELAY_FRAMES"] = Path.Combine(directory, "frames.json");
            config.EnvironmentVariables["VELLUMRELAY_CACHE"] = cache;
            Write(Path.Combine(directory, "metadata.json"), new Session {
                Name = profile.Name, Synthetic = profile.Synthetic, Guard = preferences.Guard, StartedUtc = DateTime.UtcNow });
            return Process.Start(config);
        }
        static string CheckedExecutable(string path) {
            if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                !String.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                throw new ArgumentException("Select an existing Windows .exe file.");
            return Path.GetFullPath(path);
        }
        internal static string Quote(string value) {
            return "\"" + Regex.Replace(value, "(\\\\*)\"|(\\\\+)$", match =>
                match.Groups[1].Success ? match.Groups[1].Value + match.Groups[1].Value + "\\\"" :
                    match.Groups[2].Value + match.Groups[2].Value) + "\"";
        }
        string Cache(Profile profile) {
            if (!Regex.IsMatch(profile.Id ?? "", "^[a-f0-9]{32}$")) throw new ArgumentException("Invalid profile ID.");
            return Path.Combine(Root, "cache", profile.Id);
        }
        public void ClearCache(Profile profile) {
            string path = Cache(profile);
            if (!Directory.Exists(path)) return;
            foreach (var unused in SafeTree(path)) { }
            Directory.Delete(path, true);
        }
        static void EnsureNoReparse(string path) {
            for (var entry = new DirectoryInfo(path); entry != null; entry = entry.Parent)
                if (entry.Exists && (entry.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked directories are unsupported.");
        }
        static IEnumerable<string> SafeTree(string path) {
            EnsureNoReparse(path);
            foreach (var entry in Directory.EnumerateFileSystemEntries(path)) {
                var attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked files or directories are unsupported.");
                if ((attributes & FileAttributes.Directory) != 0) {
                    foreach (var child in SafeTree(entry)) yield return child;
                } else yield return entry;
            }
        }
        public static void Backup(string folder, string output) {
            var prefix = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (Path.GetFullPath(output).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a backup destination outside the source folder.");
            var files = SafeTree(prefix).Take(8193).ToArray();
            if (files.Length > 8192 || files.Sum(file => new FileInfo(file).Length) > 512L * 1024 * 1024)
                throw new IOException("Selected folder exceeds the backup limits.");
            var temp = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                using (var stream = new FileStream(temp, FileMode.CreateNew))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                    foreach (var file in files) zip.CreateEntryFromFile(file, file.Substring(prefix.Length).Replace('\\', '/'));
                File.Move(temp, output);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static void Restore(string file, string destination) {
            using (var archive = ZipFile.OpenRead(file)) {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                long remaining = 512L * 1024 * 1024;
                if (archive.Entries.Count > 8192) throw new IOException("Backup exceeds the file limit.");
                foreach (var entry in archive.Entries) {
                    var parts = entry.FullName.Split('/');
                    if (parts.Any(p => String.IsNullOrEmpty(p) || p == "." || p == ".." ||
                        p.EndsWith(".") || p.EndsWith(" ") || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        Regex.IsMatch(p, @"^(CON|CONIN\$|CONOUT\$|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)", RegexOptions.IgnoreCase)) ||
                        !names.Add(entry.FullName) || (remaining -= entry.Length) < 0)
                        throw new IOException("The backup contains an unsupported path, duplicate or size.");
                }
                if (Directory.Exists(destination) || File.Exists(destination)) throw new IOException("Choose a new folder name.");
                var parent = Path.GetDirectoryName(Path.GetFullPath(destination));
                EnsureNoReparse(parent);
                var staging = Path.Combine(parent, ".relay-restore-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                try {
                    foreach (var entry in archive.Entries) {
                        var target = Path.Combine(staging, entry.FullName.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        using (var input = entry.Open())
                        using (var output = new FileStream(target, FileMode.CreateNew)) {
                            var buffer = new byte[32768];
                            long left = entry.Length;
                            int count;
                            while ((count = input.Read(buffer, 0, buffer.Length)) != 0) {
                                left -= count;
                                if (left < 0) throw new IOException("Backup entry exceeds its declared size.");
                                output.Write(buffer, 0, count);
                            }
                            if (left != 0) throw new IOException("Backup entry is incomplete.");
                        }
                    }
                    Directory.Move(staging, destination);
                } finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
            }
        }
        public Dictionary<string, object> Report(string directory, bool live = false) {
            var session = Read<Session>(Path.Combine(directory, "metadata.json"));
            var supervisor = new FileInfo(Path.Combine(directory, live ? "status.txt" : "session.txt"));
            var result = new Dictionary<string, object>();
            if (supervisor.Exists && supervisor.Length <= 16384) foreach (string line in File.ReadLines(supervisor.FullName)) {
                int split = line.IndexOf('=');
                if (split <= 0) continue;
                var field = line.Substring(0, split);
                var value = line.Substring(split + 1);
                long numeric;
                if (field == "reason" && Reasons.Contains(value)) result[field] = value;
                else if (NumericFields.Contains(field) && Int64.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out numeric))
                    result[field] = numeric;
            }
            var synthetic = session != null && session.Synthetic;
            var frameFile = new FileInfo(Path.Combine(directory, synthetic ? "fixture.json" : "frames.json"));
            var frame = !live && frameFile.Exists && frameFile.Length <= 64 * 1024 ? Read<FrameEvidence>(frameFile.FullName) : null;
            long exit = result.ContainsKey("exit_code") && result["exit_code"] is long ? (long)result["exit_code"] : 0;
            var evidence = LogEvidence(Path.Combine(directory, "workload.log"));
            result["workload"] = synthetic ? "Original CPU graphics fixture" : "Windows application";
            result["guard"] = session == null ? null : session.Guard;
            string reason = result.ContainsKey("reason") ? result["reason"].ToString() : "";
            result["guard_activated"] = reason == "physical_floor" || reason == "commit_floor" || reason == "rapid_physical_drop";
            result["launcher_session_seconds"] = result.ContainsKey("elapsed_ms") ? (double?)(Convert.ToInt64(result["elapsed_ms"]) / 1000.0) : null;
            result["recorded_log_seconds"] = evidence.Item1;
            result["loading_fps"] = null;
            result["sustained_fps"] = frame == null ? null : Positive(frame.SustainedFps);
            result["frame_p50_ms"] = frame == null ? null : Positive(frame.FrameP50Ms);
            result["frame_p95_ms"] = frame == null ? null : Positive(frame.FrameP95Ms);
            result["frame_p99_ms"] = frame == null ? null : Positive(frame.FrameP99Ms);
            result["frame_sample_source"] = frame == null ? null : synthetic ? "Bundled fixture" : "Application-reported";
            result["rendering"] = !synthetic || frame == null || frame.CheckedFrames <= 0 ?
                frame != null && frame.PictureContentDetected ? "Application-reported content" : "Unverified" :
                frame.MismatchedPixels == 0 ? "Verified CPU reference pixels" : "Reference comparison failed";
            result["reference_checks"] = !synthetic || frame == null ? 0 : frame.CheckedFrames;
            result["out_of_memory_reported"] = evidence.Item2 || exit == 0x8007000e;
            result["device_removed_reported"] = evidence.Item3 || exit == 0x887a0005;
            return result;
        }
        static double? Positive(double value) { return !Double.IsInfinity(value) && value > 0 ? (double?)value : null; }
        static Tuple<double?, bool, bool> LogEvidence(string path) {
            DateTimeOffset? first = null, last = null;
            bool oom = false, removed = false;
            try {
                var info = new FileInfo(path);
                if (info.Exists && info.Length <= 4 * 1024 * 1024) foreach (var line in File.ReadLines(path)) {
                    var text = line.Split(' ')[0];
                    DateTimeOffset stamp;
                    if (text.Length > 10 && text.Contains("T") && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out stamp)) {
                        if (!first.HasValue) first = stamp;
                        last = stamp;
                    }
                    oom |= Regex.IsMatch(line, @"0x8007000e|\bE_OUTOFMEMORY\b", RegexOptions.IgnoreCase);
                    removed |= Regex.IsMatch(line, @"0x887a0005|\bDXGI_ERROR_DEVICE_REMOVED\b", RegexOptions.IgnoreCase);
                }
            } catch (IOException) { }
            return Tuple.Create(first.HasValue && last > first ? (double?)(last.Value - first.Value).TotalSeconds : null, oom, removed);
        }
    }
}
