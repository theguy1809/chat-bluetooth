using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace BluetoothChat
{
    /// <summary>Metadata of a newer GitHub release that can be installed by the updater.</summary>
    public sealed class UpdateInfo
    {
        public Version Version { get; set; }
        public string VersionText { get; set; }
        public string TagName { get; set; }
        public string ReleaseName { get; set; }
        public string Notes { get; set; }
        public string AssetName { get; set; }
        public string DownloadUrl { get; set; }
        public long Size { get; set; }
        public string Sha256 { get; set; }
        public string ReleasePageUrl { get; set; }
    }

    /// <summary>
    /// Self-updater for the single-file build. It asks GitHub Releases for the latest version,
    /// downloads the win-x64 exe, checks its SHA-256 digest (published by GitHub as the asset
    /// digest, or "SHA256: ..." in the release notes), and swaps the running exe once the user
    /// confirms a restart. A tiny hidden cmd helper waits for this process to exit, replaces
    /// the exe, relaunches it with "--updated" and removes itself.
    /// All methods are best-effort and report errors to the caller; nothing here ever throws
    /// during an automatic background check.
    /// </summary>
    public static class UpdateService
    {
        public const string DefaultFeedUrl = "https://api.github.com/repos/theguy1809/chat-bluetooth/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/theguy1809/chat-bluetooth/releases";
        private const string UserAgent = "BluetoothChat-Updater";

        /// <summary>
        /// Release feed endpoint. Tests point this at a local server. BLUETOOTHCHAT_UPDATE_URL
        /// can override it for self-hosted mirrors or end-to-end update testing.
        /// </summary>
        public static string FeedUrl { get; set; } = ResolveDefaultFeedUrl();

        private static string ResolveDefaultFeedUrl()
        {
            try
            {
                string configured = Environment.GetEnvironmentVariable("BLUETOOTHCHAT_UPDATE_URL");
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    Uri uri;
                    if (Uri.TryCreate(configured.Trim(), UriKind.Absolute, out uri) &&
                        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
                        return uri.ToString();
                }
            }
            catch
            {
                // Environment access is best effort; fall back to the public feed.
            }
            return DefaultFeedUrl;
        }

        public static TimeSpan CheckTimeout { get; set; } = TimeSpan.FromSeconds(15);
        public static TimeSpan DownloadTimeout { get; set; } = TimeSpan.FromMinutes(10);

        public static string UpdatesDirectory { get; set; } = AppSettings.UpdatesDir;

        public static Version CurrentVersion
        {
            get
            {
                Version version = null;
                try { version = typeof(UpdateService).Assembly.GetName().Version; } catch { }
                return Normalize(version ?? new Version(1, 0, 0, 0));
            }
        }

        public static string CurrentVersionText { get { return FormatVersion(CurrentVersion); } }

        public static Version Normalize(Version version)
        {
            if (version == null) return new Version(0, 0, 0);
            return new Version(Math.Max(0, version.Major), Math.Max(0, version.Minor), Math.Max(0, version.Build));
        }

        public static string FormatVersion(Version version)
        {
            Version v = Normalize(version);
            return v.Build > 0 ? v.Major + "." + v.Minor + "." + v.Build : v.Major + "." + v.Minor;
        }

        public static Version ParseVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            Match match = Regex.Match(text.Trim(), @"^[vV]?(\d+)\.(\d+)(?:\.(\d+))?", RegexOptions.CultureInvariant);
            if (!match.Success) return null;
            int major = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            int minor = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            int build = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
            try { return new Version(major, minor, build); }
            catch { return null; }
        }

        public static bool IsNewer(Version candidate, Version current)
        {
            if (candidate == null || current == null) return false;
            return Normalize(candidate) > Normalize(current);
        }

        /// <summary>
        /// Parses a GitHub "latest release" JSON document. Returns null for drafts, pre-releases,
        /// unparsable tags or releases without a Windows exe asset.
        /// </summary>
        public static UpdateInfo ParseRelease(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            JObject root;
            try { root = JObject.Parse(json); }
            catch { return null; }
            if (root == null) return null;
            if (root.Value<bool?>("draft") == true) return null;
            if (root.Value<bool?>("prerelease") == true) return null;

            string tag = (string)root["tag_name"];
            Version version = ParseVersion(tag);
            if (version == null) return null;

            JObject asset = SelectAsset(root["assets"] as JArray);
            if (asset == null) return null;

            string sha = null;
            string digest = (string)asset["digest"];
            if (!string.IsNullOrWhiteSpace(digest))
            {
                Match dm = Regex.Match(digest, @"sha256:([0-9a-fA-F]{64})");
                if (dm.Success) sha = dm.Groups[1].Value.ToLowerInvariant();
            }
            if (sha == null)
            {
                // Older releases carried "SHA256: <hex>" in the release notes.
                string body = (string)root["body"] ?? string.Empty;
                Match bm = Regex.Match(body, @"SHA256\s*[:\-]?\s*([0-9a-fA-F]{64})");
                if (bm.Success) sha = bm.Groups[1].Value.ToLowerInvariant();
            }

            return new UpdateInfo
            {
                Version = version,
                VersionText = FormatVersion(version),
                TagName = tag,
                ReleaseName = (string)root["name"] ?? tag,
                Notes = (string)root["body"] ?? string.Empty,
                AssetName = (string)asset["name"],
                DownloadUrl = (string)asset["browser_download_url"],
                Size = (long?)asset["size"] ?? 0L,
                Sha256 = sha,
                ReleasePageUrl = (string)root["html_url"] ?? ReleasesPageUrl
            };
        }

        private static JObject SelectAsset(JArray assets)
        {
            if (assets == null) return null;
            var candidates = new List<JObject>();
            foreach (JToken token in assets)
            {
                var asset = token as JObject;
                if (asset == null) continue;
                string name = (string)asset["name"] ?? string.Empty;
                string url = (string)asset["browser_download_url"] ?? string.Empty;
                if (url.Length == 0) continue;
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) candidates.Add(asset);
            }
            if (candidates.Count == 0) return null;
            return candidates.FirstOrDefault(a => HasName(a, "-win-x64") && HasName(a, "BluetoothChat"))
                ?? candidates.FirstOrDefault(a => HasName(a, "BluetoothChat"))
                ?? candidates[0]; // a single exe asset with a custom name is still usable
        }

        private static bool HasName(JObject asset, string part)
        {
            string name = (string)asset["name"] ?? string.Empty;
            return name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Returns the update when the release is newer than currentVersion, otherwise null.</summary>
        public static UpdateInfo FindUpdate(string json, Version currentVersion)
        {
            UpdateInfo info = ParseRelease(json);
            if (info == null || string.IsNullOrWhiteSpace(info.DownloadUrl)) return null;
            return IsNewer(info.Version, currentVersion ?? CurrentVersion) ? info : null;
        }

        private static HttpClient CreateClient()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                AllowAutoRedirect = true
            };
            var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent + "/" + CurrentVersionText);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            return client;
        }

        public static async Task<UpdateInfo> CheckAsync(CancellationToken cancellationToken = default(CancellationToken), Version currentVersion = null)
        {
            using (HttpClient client = CreateClient())
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(CheckTimeout);
                try
                {
                    using (var request = new HttpRequestMessage(HttpMethod.Get, FeedUrl))
                    using (HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                    {
                        if (response.StatusCode == HttpStatusCode.NotFound) return null;
                        if (!response.IsSuccessStatusCode)
                            throw new InvalidOperationException("The update server returned HTTP " + (int)response.StatusCode + ".");
                        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        return FindUpdate(json, currentVersion ?? CurrentVersion);
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TimeoutException("The update server did not respond in time.");
                }
            }
        }

        public static string DownloadPathFor(UpdateInfo info)
        {
            string version = info != null && !string.IsNullOrWhiteSpace(info.VersionText)
                ? info.VersionText
                : (info != null ? FormatVersion(info.Version) : "update");
            return Path.Combine(UpdatesDirectory, "BluetoothChat-" + version + "-win-x64.exe");
        }

        /// <summary>
        /// Downloads the release exe into %LOCALAPPDATA%\BluetoothChat\updates, verifies it and
        /// returns its path. A previously verified download is reused.
        /// </summary>
        public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<int> progress = null, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (info == null || string.IsNullOrWhiteSpace(info.DownloadUrl))
                throw new ArgumentException("The update has no download URL.", "info");

            string directory = UpdatesDirectory;
            Directory.CreateDirectory(directory);
            string finalPath = DownloadPathFor(info);

            if (File.Exists(finalPath) && VerifyFile(finalPath, info))
            {
                if (progress != null) progress.Report(100);
                return finalPath;
            }

            string partPath = finalPath + ".part";
            try
            {
                using (HttpClient client = CreateClient())
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeout.CancelAfter(DownloadTimeout);
                    try
                    {
                        using (HttpResponseMessage response = await client.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                        {
                            if (!response.IsSuccessStatusCode)
                                throw new InvalidOperationException("The update download returned HTTP " + (int)response.StatusCode + ".");
                            long total = response.Content.Headers.ContentLength ?? info.Size;
                            using (Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using (var target = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None))
                            {
                                byte[] buffer = new byte[64 * 1024];
                                long received = 0;
                                int lastPercent = -1;
                                int read;
                                while ((read = await source.ReadAsync(buffer, 0, buffer.Length, timeout.Token).ConfigureAwait(false)) > 0)
                                {
                                    await target.WriteAsync(buffer, 0, read, timeout.Token).ConfigureAwait(false);
                                    received += read;
                                    if (total > 0 && progress != null)
                                    {
                                        int percent = (int)Math.Min(99L, received * 100L / total);
                                        if (percent != lastPercent)
                                        {
                                            lastPercent = percent;
                                            progress.Report(percent);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        throw new TimeoutException("The update download timed out.");
                    }
                }

                if (!VerifyFile(partPath, info))
                    throw new InvalidDataException("The downloaded update failed verification.");

                try
                {
                    if (File.Exists(finalPath)) File.Delete(finalPath);
                    File.Move(partPath, finalPath);
                }
                catch (IOException)
                {
                    // Another instance may have finished the same download; use that copy if it verifies.
                    if (File.Exists(finalPath) && VerifyFile(finalPath, info))
                    {
                        try { File.Delete(partPath); } catch { }
                    }
                    else
                    {
                        throw;
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    if (File.Exists(finalPath) && VerifyFile(finalPath, info))
                    {
                        try { File.Delete(partPath); } catch { }
                    }
                    else
                    {
                        throw;
                    }
                }

                RemoveOldDownloads(finalPath);
                if (progress != null) progress.Report(100);
                return finalPath;
            }
            catch
            {
                try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                throw;
            }
        }

        public static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>
        /// A downloaded update must be a Windows exe (MZ header) and match the published SHA-256
        /// when the release provides one. Without a hash a plausible multi-megabyte PE is required.
        /// </summary>
        public static bool VerifyFile(string path, UpdateInfo info)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
                var file = new FileInfo(path);
                if (file.Length < 64 * 1024) return false;
                using (var stream = File.OpenRead(path))
                {
                    int b0 = stream.ReadByte(), b1 = stream.ReadByte();
                    if (b0 != 'M' || b1 != 'Z') return false;
                }
                if (info != null && !string.IsNullOrWhiteSpace(info.Sha256))
                {
                    string expected = info.Sha256.Trim().ToLowerInvariant();
                    return string.Equals(ComputeSha256(path), expected, StringComparison.Ordinal);
                }
                return file.Length >= 1024 * 1024;
            }
            catch
            {
                return false;
            }
        }

        private static void RemoveOldDownloads(string keepPath)
        {
            try
            {
                foreach (string file in Directory.GetFiles(UpdatesDirectory, "BluetoothChat-*-win-x64.exe"))
                {
                    if (string.Equals(file, keepPath, StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(file); } catch { }
                }
            }
            catch
            {
                // Cleanup is cosmetic.
            }
        }

        // ---------------------------------------------------------------- install

        /// <summary>
        /// Picks the exe to replace. Normally the running BluetoothChat exe; when its folder is
        /// read-only (for example Program Files for a standard user) the updated copy is installed
        /// under %LOCALAPPDATA%\BluetoothChat\updates and launched from there.
        /// </summary>
        public static string ResolveInstallTarget(out string error)
        {
            error = null;
            string processPath = null;
            try { processPath = Environment.ProcessPath; } catch { }
            if (string.IsNullOrWhiteSpace(processPath) || !File.Exists(processPath))
            {
                error = "The path of the running executable is unknown.";
                return null;
            }
            string name = Path.GetFileNameWithoutExtension(processPath);
            if (!name.StartsWith("BluetoothChat", StringComparison.OrdinalIgnoreCase))
            {
                error = "Self-update is only available in the BluetoothChat executable (running: " + Path.GetFileName(processPath) + ").";
                return null;
            }
            string directory = Path.GetDirectoryName(processPath);
            if (CanWriteDirectory(directory)) return processPath;

            try
            {
                Directory.CreateDirectory(UpdatesDirectory);
                if (CanWriteDirectory(UpdatesDirectory))
                    return Path.Combine(UpdatesDirectory, "BluetoothChat.exe");
            }
            catch
            {
                // Reported below.
            }
            error = "The installation folder is not writable: " + directory;
            return null;
        }

        public static bool CanWriteDirectory(string directory)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return false;
                string probe = Path.Combine(directory, ".btchat-write-" + Guid.NewGuid().ToString("N"));
                using (var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.WriteByte(0);
                }
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// The hidden cmd helper. Arguments: 1 PID to wait for, 2 downloaded exe, 3 target exe,
        /// 4 launch arguments ("--no-launch" skips starting the new exe), 5 image name of the
        /// process being waited for (a stable tasklist match even when source/target names differ).
        /// </summary>
        public static string BuildApplyScript()
        {
            return string.Join("\r\n", new[]
            {
                "@echo off",
                "setlocal EnableExtensions",
                "set \"PID=%~1\"",
                "set \"SRC=%~2\"",
                "set \"DST=%~3\"",
                "set \"ARGS=%~4\"",
                "set \"IMG=%~5\"",
                "set /a WAITED=0",
                ":wait",
                "if \"%IMG%\"==\"\" goto swap",
                "tasklist /FI \"PID eq %PID%\" /NH 2>nul | find /I \"%IMG%\" >nul",
                "if errorlevel 1 goto swap",
                "set /a WAITED+=1",
                "if %WAITED% GEQ 120 goto giveup",
                "ping -n 2 127.0.0.1 >nul",
                "goto wait",
                ":swap",
                "set /a TRIES=0",
                ":copy",
                "copy /Y \"%SRC%\" \"%DST%.new\" >nul 2>&1",
                "if errorlevel 1 goto retry",
                "move /Y \"%DST%.new\" \"%DST%\" >nul 2>&1",
                "if not errorlevel 1 goto launch",
                ":retry",
                "set /a TRIES+=1",
                "if %TRIES% GEQ 30 goto giveup",
                "ping -n 2 127.0.0.1 >nul",
                "goto copy",
                ":launch",
                "if /I \"%ARGS%\"==\"--no-launch\" goto done",
                "if \"%ARGS%\"==\"\" goto launch_plain",
                "start \"\" \"%DST%\" %ARGS%",
                "goto done",
                ":launch_plain",
                "start \"\" \"%DST%\"",
                ":done",
                "if exist \"%DST%.new\" del /F /Q \"%DST%.new\" >nul 2>&1",
                "if exist \"%SRC%\" del /F /Q \"%SRC%\" >nul 2>&1",
                "del /F /Q \"%~f0\" >nul 2>&1",
                "exit /b 0",
                ":giveup",
                "if exist \"%DST%.new\" del /F /Q \"%DST%.new\" >nul 2>&1",
                "del /F /Q \"%~f0\" >nul 2>&1",
                "exit /b 1"
            }) + "\r\n";
        }

        /// <summary>Starts the hidden helper that replaces this exe after the current process exits.</summary>
        public static bool StartInstaller(string downloadedExe, string targetExe, UpdateInfo info, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(downloadedExe) || !File.Exists(downloadedExe))
                {
                    error = "The downloaded update file is missing.";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(targetExe))
                {
                    error = "No install target was chosen.";
                    return false;
                }
                int pid = Process.GetCurrentProcess().Id;
                string processPath = null;
                try { processPath = Environment.ProcessPath; } catch { }
                string imageName = string.IsNullOrWhiteSpace(processPath) ? string.Empty : Path.GetFileName(processPath);
                return StartApplyScript(UpdatesDirectory, downloadedExe, targetExe, pid, imageName, "--updated", out error);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>Writes buildApplyScript into scriptDirectory and launches it hidden.</summary>
        public static bool StartApplyScript(string scriptDirectory, string sourceExe, string targetExe,
            int waitProcessId, string waitImageName, string launchArgs, out string error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(scriptDirectory);
                string script = Path.Combine(scriptDirectory, "apply-update-" + Guid.NewGuid().ToString("N") + ".cmd");
                File.WriteAllText(script, BuildApplyScript(), Encoding.ASCII);
                string targetDirectory = Path.GetDirectoryName(targetExe);
                if (!string.IsNullOrEmpty(targetDirectory)) Directory.CreateDirectory(targetDirectory);

                string arguments = "/d /c \"\"" + script + "\" \"" + waitProcessId + "\" \"" +
                                   sourceExe + "\" \"" + targetExe + "\" \"" + (launchArgs ?? string.Empty) +
                                   "\" \"" + (waitImageName ?? string.Empty) + "\"\"";
                var psi = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = scriptDirectory
                };
                using (Process process = Process.Start(psi))
                {
                    if (process == null)
                    {
                        error = "The update helper could not be started.";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
