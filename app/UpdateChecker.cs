using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAudio
{
    internal readonly struct SemVer : IComparable<SemVer>
    {
        internal int Major { get; }
        internal int Minor { get; }
        internal int Patch { get; }
        internal string Prerelease { get; }

        internal SemVer(int major, int minor, int patch, string prerelease)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
            Prerelease = prerelease ?? "";
        }

        internal static bool TryParse(string raw, out SemVer version)
        {
            version = default;
            if (String.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int plus = s.IndexOf('+');
            if (plus >= 0) s = s.Substring(0, plus);

            string pre = "";
            int dash = s.IndexOf('-');
            if (dash >= 0)
            {
                pre = s.Substring(dash + 1).Trim();
                if (pre.Length == 0) return false;
                s = s.Substring(0, dash);
            }

            string[] parts = s.Split('.');
            if (parts.Length != 3) return false;
            if (!Int32.TryParse(parts[0], out int maj) || maj < 0) return false;
            if (!Int32.TryParse(parts[1], out int min) || min < 0) return false;
            if (!Int32.TryParse(parts[2], out int pat) || pat < 0) return false;
            version = new SemVer(maj, min, pat, pre);
            return true;
        }

        public int CompareTo(SemVer other)
        {
            int c = Major.CompareTo(other.Major); if (c != 0) return c;
            c = Minor.CompareTo(other.Minor); if (c != 0) return c;
            c = Patch.CompareTo(other.Patch); if (c != 0) return c;
            bool aPre = !String.IsNullOrEmpty(Prerelease);
            bool bPre = !String.IsNullOrEmpty(other.Prerelease);
            if (!aPre && !bPre) return 0;
            if (!aPre) return 1;
            if (!bPre) return -1;

            string[] aParts = Prerelease.Split('.');
            string[] bParts = other.Prerelease.Split('.');
            int len = Math.Min(aParts.Length, bParts.Length);
            for (int i = 0; i < len; i++)
            {
                bool aNum = Int32.TryParse(aParts[i], out int ai);
                bool bNum = Int32.TryParse(bParts[i], out int bi);
                if (aNum && bNum) { c = ai.CompareTo(bi); if (c != 0) return c; }
                else if (aNum != bNum) return aNum ? -1 : 1;
                else { c = String.CompareOrdinal(aParts[i], bParts[i]); if (c != 0) return c; }
            }
            return aParts.Length.CompareTo(bParts.Length);
        }

        public override string ToString()
        {
            return String.IsNullOrEmpty(Prerelease)
                ? Major + "." + Minor + "." + Patch
                : Major + "." + Minor + "." + Patch + "-" + Prerelease;
        }
    }

    internal sealed class UpdateCheckResult
    {
        public bool Succeeded { get; set; }
        public bool UpdateAvailable { get; set; }
        public string InstalledVersion { get; set; }
        public string LatestVersion { get; set; }
        public bool IsPrerelease { get; set; }
        public string ReleaseUrl { get; set; }
        public string InstallerUrl { get; set; }
        public string InstallerFileName { get; set; }
        public string ChecksumsUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string Message { get; set; }
    }

    internal static class UpdateChecker
    {
        internal const string ReleasesApiUrl = "https://api.github.com/repos/afrid995/OmniAudio/releases";
        internal const string ReleasesPageUrl = "https://github.com/afrid995/OmniAudio/releases";

        internal static bool IsAllowedDownloadUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttps) return false;
            string host = uri.Host;
            if (host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                return uri.AbsolutePath.StartsWith("/afrid995/OmniAudio/", StringComparison.OrdinalIgnoreCase);
            return host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
                || host.Equals("release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        }

        internal static UpdateCheckResult ParseReleasesJson(string json, string installedVersion, bool includePrerelease)
        {
            if (!SemVer.TryParse(installedVersion, out SemVer installed))
                return new UpdateCheckResult { Succeeded = false, InstalledVersion = installedVersion, Message = "Invalid installed version." };

            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Array)
                        return new UpdateCheckResult { Succeeded = false, InstalledVersion = installed.ToString(), Message = "Unexpected GitHub release payload." };

                    SemVer? bestVer = null;
                    JsonElement bestRelease = default;
                    foreach (JsonElement rel in doc.RootElement.EnumerateArray())
                    {
                        if (rel.TryGetProperty("draft", out JsonElement draftEl) && draftEl.ValueKind == JsonValueKind.True) continue;
                        bool isPre = rel.TryGetProperty("prerelease", out JsonElement preEl) && preEl.ValueKind == JsonValueKind.True;
                        if (isPre && !includePrerelease) continue;
                        if (!rel.TryGetProperty("tag_name", out JsonElement tagEl)) continue;
                        if (!SemVer.TryParse(tagEl.GetString(), out SemVer candidate)) continue;
                        if (!bestVer.HasValue || candidate.CompareTo(bestVer.Value) > 0)
                        {
                            bestVer = candidate;
                            bestRelease = rel;
                        }
                    }

                    if (!bestVer.HasValue)
                    {
                        return new UpdateCheckResult
                        {
                            Succeeded = true,
                            UpdateAvailable = false,
                            InstalledVersion = installed.ToString(),
                            LatestVersion = installed.ToString(),
                            ReleaseUrl = ReleasesPageUrl,
                            Message = includePrerelease ? "No releases found." : "No stable releases found (enable pre-releases to check validation builds)."
                        };
                    }

                    string releaseUrl = bestRelease.TryGetProperty("html_url", out JsonElement urlEl) ? urlEl.GetString() : ReleasesPageUrl;
                    string notes = bestRelease.TryGetProperty("body", out JsonElement bodyEl) ? (bodyEl.GetString() ?? "") : "";
                    bool bestPre = bestRelease.TryGetProperty("prerelease", out JsonElement bpEl) && bpEl.ValueKind == JsonValueKind.True;

                    string installerUrl = null, installerName = null, checksumsUrl = null;
                    if (bestRelease.TryGetProperty("assets", out JsonElement assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement asset in assetsEl.EnumerateArray())
                        {
                            string name = asset.TryGetProperty("name", out JsonElement nEl) ? nEl.GetString() : null;
                            string dl = asset.TryGetProperty("browser_download_url", out JsonElement dEl) ? dEl.GetString() : null;
                            if (String.IsNullOrEmpty(name) || String.IsNullOrEmpty(dl) || !IsAllowedDownloadUrl(dl)) continue;
                            if (name.StartsWith("OmniAudio-Setup-", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                installerUrl = dl;
                                installerName = name;
                            }
                            else if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                            {
                                checksumsUrl = dl;
                            }
                        }
                    }

                    bool newer = bestVer.Value.CompareTo(installed) > 0;
                    string statusMsg;
                    if (!newer)
                        statusMsg = "Up to date (" + installed + ").";
                    else if (String.IsNullOrEmpty(installerUrl) || String.IsNullOrEmpty(checksumsUrl))
                        statusMsg = "Update " + bestVer.Value + " found, but verified installer/checksum assets are missing.";
                    else
                        statusMsg = "Update available: " + bestVer.Value + (bestPre ? " (pre-release)" : "");

                    return new UpdateCheckResult
                    {
                        Succeeded = true,
                        UpdateAvailable = newer,
                        InstalledVersion = installed.ToString(),
                        LatestVersion = bestVer.Value.ToString(),
                        IsPrerelease = bestPre,
                        ReleaseUrl = IsAllowedDownloadUrl(releaseUrl) ? releaseUrl : ReleasesPageUrl,
                        InstallerUrl = installerUrl,
                        InstallerFileName = installerName,
                        ChecksumsUrl = checksumsUrl,
                        ReleaseNotes = notes.Length > 1200 ? notes.Substring(0, 1200) + "..." : notes,
                        Message = statusMsg
                    };
                }
            }
            catch (JsonException)
            {
                return new UpdateCheckResult { Succeeded = false, InstalledVersion = installed.ToString(), Message = "Invalid JSON received from update server." };
            }
        }

        internal static string ParseSha256Sums(string text, string fileName)
        {
            if (String.IsNullOrWhiteSpace(text) || String.IsNullOrWhiteSpace(fileName)) return null;
            string currentPath = null;
            string currentHash = null;
            foreach (string rawLine in text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("Algorithm", StringComparison.OrdinalIgnoreCase))
                {
                    currentPath = null;
                    currentHash = null;
                    continue;
                }
                if (line.StartsWith("Path", StringComparison.OrdinalIgnoreCase) && line.Contains(":"))
                {
                    currentPath = line.Substring(line.IndexOf(':') + 1).Trim();
                    if (currentHash != null && Path.GetFileName(currentPath).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                        return currentHash;
                    continue;
                }
                if (line.StartsWith("Hash", StringComparison.OrdinalIgnoreCase) && line.Contains(":"))
                {
                    string hash = line.Substring(line.IndexOf(':') + 1).Trim().ToUpperInvariant();
                    if (IsHex64(hash))
                    {
                        currentHash = hash;
                        if (currentPath != null && Path.GetFileName(currentPath).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                            return currentHash;
                    }
                    continue;
                }
                string[] cols = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (cols.Length >= 2 && IsHex64(cols[0]) && Path.GetFileName(cols[1].TrimStart('*')).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                    return cols[0].ToUpperInvariant();
            }
            return null;
        }

        private static bool IsHex64(string value)
        {
            if (value == null || value.Length != 64) return false;
            foreach (char c in value)
            {
                bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
                if (!ok) return false;
            }
            return true;
        }

        internal static async Task<UpdateCheckResult> CheckAsync(string installedVersion, bool includePrerelease, int timeoutSeconds)
        {
            int clamped = Math.Max(2, Math.Min(30, timeoutSeconds));
            using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(clamped)))
            using (HttpClient client = new HttpClient())
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("OmniAudio/" + installedVersion);
                client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                try
                {
                    HttpResponseMessage resp = await client.GetAsync(ReleasesApiUrl, cts.Token);
                    if (!resp.IsSuccessStatusCode)
                        return new UpdateCheckResult { Succeeded = false, InstalledVersion = installedVersion, Message = "Update check failed (HTTP " + (int)resp.StatusCode + ")." };
                    string json = await resp.Content.ReadAsStringAsync(cts.Token);
                    return ParseReleasesJson(json, installedVersion, includePrerelease);
                }
                catch (OperationCanceledException)
                {
                    return new UpdateCheckResult { Succeeded = false, InstalledVersion = installedVersion, Message = "Update check timed out after " + clamped + " s (offline mode preserved)." };
                }
                catch (HttpRequestException ex)
                {
                    return new UpdateCheckResult { Succeeded = false, InstalledVersion = installedVersion, Message = "Offline or network error: " + ex.Message };
                }
            }
        }

        internal static async Task<string> DownloadAndVerifyInstallerAsync(UpdateCheckResult result, string destinationDir, int timeoutSeconds)
        {
            if (result == null || !IsAllowedDownloadUrl(result.InstallerUrl) || !IsAllowedDownloadUrl(result.ChecksumsUrl))
                throw new InvalidDataException("Missing verified GitHub release download or checksum URL.");

            string safeName = Path.GetFileName(result.InstallerFileName);
            if (String.IsNullOrEmpty(safeName) || !safeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Invalid installer filename.");

            Directory.CreateDirectory(destinationDir);
            string destPath = Path.Combine(destinationDir, safeName);
            int clamped = Math.Max(5, Math.Min(60, timeoutSeconds * 3));

            using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(clamped)))
            using (HttpClient client = new HttpClient())
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("OmniAudio/" + result.InstalledVersion);
                string sums;
                using (HttpResponseMessage sumResp = await client.GetAsync(result.ChecksumsUrl, cts.Token))
                {
                    sumResp.EnsureSuccessStatusCode();
                    if (!IsAllowedDownloadUrl(sumResp.RequestMessage?.RequestUri?.AbsoluteUri))
                        throw new InvalidDataException("Untrusted checksum redirect target.");
                    sums = await sumResp.Content.ReadAsStringAsync(cts.Token);
                }
                string expectedHash = ParseSha256Sums(sums, safeName);
                if (expectedHash == null) throw new InvalidDataException("SHA256SUMS.txt does not contain a checksum for " + safeName);

                byte[] bytes;
                using (HttpResponseMessage binResp = await client.GetAsync(result.InstallerUrl, cts.Token))
                {
                    binResp.EnsureSuccessStatusCode();
                    if (!IsAllowedDownloadUrl(binResp.RequestMessage?.RequestUri?.AbsoluteUri))
                        throw new InvalidDataException("Untrusted installer redirect target.");
                    bytes = await binResp.Content.ReadAsByteArrayAsync(cts.Token);
                }
                string actualHash;
                using (SHA256 sha = SHA256.Create())
                    actualHash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToUpperInvariant();

                if (!actualHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 verification failed. Expected " + expectedHash + ", got " + actualHash);

                File.WriteAllBytes(destPath, bytes);
                return destPath;
            }
        }
    }
}
