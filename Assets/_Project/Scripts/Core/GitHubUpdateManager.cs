using System;
using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace ARLaserTag.Core
{
    public struct GitHubReleaseInfo
    {
        public string TagName;
        public string VersionString;
        public string ReleaseTitle;
        public string ReleaseNotes;
        public string ApkDownloadUrl;
        public string ApkFileName;
        public long ApkSizeBytes;
        public string HtmlUrl;
    }

    /// <summary>
    /// Checks GitHub Releases (latest non-draft, non-prerelease) for a newer WildShot AR APK
    /// and opens the direct download link in the device browser when the user confirms update.
    /// Zero sensitive Android permissions required (avoids REQUEST_INSTALL_PACKAGES / Play Protect warnings).
    /// </summary>
    public class GitHubUpdateManager : MonoBehaviour
    {
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/Archivist-Atlas/WildShotAR/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/Archivist-Atlas/WildShotAR/releases/latest";

        [Serializable]
        private class GitHubAssetDto
        {
            public string name;
            public long size;
            public string browser_download_url;
        }

        [Serializable]
        private class GitHubReleaseDto
        {
            public string tag_name;
            public string name;
            public string body;
            public string html_url;
            public bool draft;
            public bool prerelease;
            public GitHubAssetDto[] assets;
        }

        public bool HasUpdateAvailable { get; private set; }
        public bool IsChecking { get; private set; }
        public GitHubReleaseInfo LatestRelease { get; private set; }
        public string CurrentVersion => Application.version;

        public event Action<GitHubReleaseInfo, bool> OnUpdateAvailable;
        public event Action<string, bool> OnStatusChanged;
        public event Action<string> OnToastMessage;

        public void CheckForUpdates(bool userInitiated = false)
        {
            if (IsChecking)
            {
                return;
            }

            if (userInitiated)
            {
                OnToastMessage?.Invoke(LocalizationManager.Get("upd_checking"));
            }

            StartCoroutine(CheckForUpdatesRoutine(userInitiated));
        }

        public void OpenUpdateDownload()
        {
            string url = !string.IsNullOrEmpty(LatestRelease.ApkDownloadUrl)
                ? LatestRelease.ApkDownloadUrl
                : (!string.IsNullOrEmpty(LatestRelease.HtmlUrl) ? LatestRelease.HtmlUrl : ReleasesPageUrl);

            OnStatusChanged?.Invoke(LocalizationManager.Get("upd_fallback_browser"), false);
            Application.OpenURL(url);
        }

        private IEnumerator CheckForUpdatesRoutine(bool userInitiated)
        {
            IsChecking = true;

            using UnityWebRequest req = UnityWebRequest.Get(LatestReleaseApiUrl);
            req.timeout = 10;
            req.SetRequestHeader("User-Agent", $"WildShotAR/{Application.version}");
            req.SetRequestHeader("Accept", "application/vnd.github+json");

            yield return req.SendWebRequest();

            IsChecking = false;

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.Log($"[GitHubUpdateManager] Update check failed: {req.error} (HTTP {req.responseCode})");
                if (userInitiated)
                {
                    OnToastMessage?.Invoke(LocalizationManager.Get("upd_check_failed"));
                }
                yield break;
            }

            GitHubReleaseDto dto;
            try
            {
                dto = JsonUtility.FromJson<GitHubReleaseDto>(req.downloadHandler.text);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GitHubUpdateManager] Failed to parse GitHub release JSON: {ex.Message}");
                if (userInitiated)
                {
                    OnToastMessage?.Invoke(LocalizationManager.Get("upd_check_failed"));
                }
                yield break;
            }

            if (dto == null || dto.draft || dto.prerelease || string.IsNullOrWhiteSpace(dto.tag_name))
            {
                if (userInitiated)
                {
                    OnToastMessage?.Invoke(LocalizationManager.Format("upd_up_to_date", CurrentVersion));
                }
                yield break;
            }

            string cleanRemoteVersion = StripVersionPrefix(dto.tag_name);
            if (!IsRemoteVersionNewer(CurrentVersion, cleanRemoteVersion))
            {
                HasUpdateAvailable = false;
                if (userInitiated)
                {
                    OnToastMessage?.Invoke(LocalizationManager.Format("upd_up_to_date", CurrentVersion));
                }
                yield break;
            }

            GitHubAssetDto apkAsset = FindApkAsset(dto.assets);
            GitHubReleaseInfo info = new GitHubReleaseInfo
            {
                TagName = dto.tag_name.Trim(),
                VersionString = cleanRemoteVersion,
                ReleaseTitle = !string.IsNullOrWhiteSpace(dto.name) ? dto.name.Trim() : $"WildShot AR v{cleanRemoteVersion}",
                ReleaseNotes = FormatNotesForModal(dto.body),
                ApkDownloadUrl = apkAsset != null ? apkAsset.browser_download_url : "",
                ApkFileName = apkAsset != null ? apkAsset.name : "",
                ApkSizeBytes = apkAsset != null ? apkAsset.size : 0L,
                HtmlUrl = !string.IsNullOrWhiteSpace(dto.html_url) ? dto.html_url : ReleasesPageUrl
            };

            LatestRelease = info;
            HasUpdateAvailable = true;
            Debug.Log($"[GitHubUpdateManager] Update available: {CurrentVersion} -> {info.VersionString} (asset={info.ApkFileName})");
            OnUpdateAvailable?.Invoke(info, userInitiated);
        }

        private static GitHubAssetDto FindApkAsset(GitHubAssetDto[] assets)
        {
            if (assets == null) return null;
            for (int i = 0; i < assets.Length; i++)
            {
                GitHubAssetDto a = assets[i];
                if (a != null && !string.IsNullOrEmpty(a.browser_download_url) &&
                    !string.IsNullOrEmpty(a.name) && a.name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                {
                    return a;
                }
            }
            return null;
        }

        public static bool IsRemoteVersionNewer(string currentVersion, string remoteVersion)
        {
            int[] cur = ParseVersionParts(currentVersion);
            int[] rem = ParseVersionParts(remoteVersion);
            if (rem.Length == 0) return false;

            int len = Mathf.Max(cur.Length, rem.Length);
            for (int i = 0; i < len; i++)
            {
                int c = i < cur.Length ? cur[i] : 0;
                int r = i < rem.Length ? rem[i] : 0;
                if (r > c) return true;
                if (r < c) return false;
            }
            return false;
        }

        private static string StripVersionPrefix(string raw)
        {
            string trimmed = (raw ?? "").Trim();
            if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(1).Trim();
            }
            return trimmed;
        }

        private static int[] ParseVersionParts(string version)
        {
            string clean = StripVersionPrefix(version);
            int dash = clean.IndexOf('-');
            if (dash >= 0) clean = clean.Substring(0, dash);
            int plus = clean.IndexOf('+');
            if (plus >= 0) clean = clean.Substring(0, plus);

            string[] tokens = clean.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            int[] parts = new int[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!int.TryParse(tokens[i].Trim(), out parts[i]))
                {
                    parts[i] = 0;
                }
            }
            return parts;
        }

        private static string FormatNotesForModal(string rawMarkdown)
        {
            if (string.IsNullOrWhiteSpace(rawMarkdown))
            {
                return "";
            }

            string text = rawMarkdown.Replace("\r\n", "\n").Replace('\r', '\n');
            text = Regex.Replace(text, @"^\s*#{1,6}\s*", "", RegexOptions.Multiline);
            text = text.Replace("**", "").Replace("`", "");
            text = Regex.Replace(text, @"\n{3,}", "\n\n").Trim();

            const int maxChars = 460;
            if (text.Length > maxChars)
            {
                text = text.Substring(0, maxChars).TrimEnd() + "…";
            }
            return text;
        }
    }
}
