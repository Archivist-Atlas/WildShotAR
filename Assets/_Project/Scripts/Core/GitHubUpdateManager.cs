using System;
using System.Collections;
using System.IO;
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
    /// Checks GitHub Releases (latest non-draft, non-prerelease) for a newer WildShot AR APK,
    /// streams the APK directly to app cache, validates its ZIP/APK signature, handles Android's
    /// unknown-app-install permission flow, and launches the native package installer via ApkUpdateProvider.
    /// </summary>
    public class GitHubUpdateManager : MonoBehaviour
    {
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/Archivist-Atlas/WildShotAR/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/Archivist-Atlas/WildShotAR/releases/latest";

        private const string UpdateCacheSubdir = "updates";
        private const string UpdateApkFileName = "WildShotAR_update.apk";
        private const long MinValidApkBytes = 1024L * 1024L;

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
        public bool IsDownloading { get; private set; }
        public GitHubReleaseInfo LatestRelease { get; private set; }
        public string CurrentVersion => Application.version;

        public event Action<GitHubReleaseInfo, bool> OnUpdateAvailable;
        public event Action<float, long, long> OnDownloadProgress;
        public event Action<string, bool> OnStatusChanged;
        public event Action<bool> OnDownloadStateChanged;
        public event Action<string> OnToastMessage;

        private UnityWebRequest _activeDownloadRequest;
        private bool _downloadCancelled;
        private bool _pendingInstallAfterPermission;
        private string _cachedApkPath;

        private void Start()
        {
            CleanupStaleCachedApk();
        }

        private void OnDestroy()
        {
            CancelDownload();
        }

        public void CheckForUpdates(bool userInitiated = false)
        {
            if (IsChecking || IsDownloading)
            {
                return;
            }

            if (userInitiated)
            {
                OnToastMessage?.Invoke(LocalizationManager.Get("upd_checking"));
            }

            StartCoroutine(CheckForUpdatesRoutine(userInitiated));
        }

        public void StartDownloadAndInstall()
        {
            if (IsDownloading || !HasUpdateAvailable)
            {
                return;
            }

            if (string.IsNullOrEmpty(LatestRelease.ApkDownloadUrl))
            {
                OpenReleaseInBrowser();
                return;
            }

            StartCoroutine(DownloadAndInstallRoutine());
        }

        public void CancelDownload()
        {
            if (!IsDownloading)
            {
                return;
            }

            _downloadCancelled = true;
            try
            {
                _activeDownloadRequest?.Abort();
            }
            catch
            {
                // Ignored: request may already be disposed.
            }
        }

        public void OpenReleaseInBrowser()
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

        private IEnumerator DownloadAndInstallRoutine()
        {
            _downloadCancelled = false;
            _pendingInstallAfterPermission = false;
            IsDownloading = true;
            OnDownloadStateChanged?.Invoke(true);

            string apkPath = ResolveUpdateApkPath();
            _cachedApkPath = apkPath;
            TryDeleteFile(apkPath);

            long expectedSize = LatestRelease.ApkSizeBytes;
            OnDownloadProgress?.Invoke(0f, 0L, expectedSize);
            OnStatusChanged?.Invoke(LocalizationManager.Format("upd_downloading_indet", 0f), false);

            using UnityWebRequest req = new UnityWebRequest(LatestRelease.ApkDownloadUrl, UnityWebRequest.kHttpVerbGET);
            req.redirectLimit = 10;
            req.SetRequestHeader("User-Agent", $"WildShotAR/{Application.version}");
            req.downloadHandler = new DownloadHandlerFile(apkPath) { removeFileOnAbort = true };

            _activeDownloadRequest = req;
            UnityWebRequestAsyncOperation op = req.SendWebRequest();

            while (!op.isDone)
            {
                if (_downloadCancelled)
                {
                    break;
                }

                long downloaded = (long)req.downloadedBytes;
                long total = expectedSize > 0L ? expectedSize : GetContentLengthHeader(req);
                float progress01 = total > 0L ? Mathf.Clamp01((float)downloaded / total) : Mathf.Clamp01(req.downloadProgress);

                OnDownloadProgress?.Invoke(progress01, downloaded, total);

                float dlMb = downloaded / (1024f * 1024f);
                if (total > 0L)
                {
                    float totalMb = total / (1024f * 1024f);
                    int pct = Mathf.Clamp(Mathf.RoundToInt(progress01 * 100f), 0, 99);
                    OnStatusChanged?.Invoke(LocalizationManager.Format("upd_downloading", pct, dlMb, totalMb), false);
                }
                else
                {
                    OnStatusChanged?.Invoke(LocalizationManager.Format("upd_downloading_indet", dlMb), false);
                }

                yield return null;
            }

            _activeDownloadRequest = null;

            if (_downloadCancelled)
            {
                TryDeleteFile(apkPath);
                IsDownloading = false;
                OnDownloadStateChanged?.Invoke(false);
                OnStatusChanged?.Invoke(LocalizationManager.Get("upd_cancelled"), false);
                yield break;
            }

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[GitHubUpdateManager] APK download failed: {req.error} (HTTP {req.responseCode})");
                TryDeleteFile(apkPath);
                IsDownloading = false;
                OnDownloadStateChanged?.Invoke(false);
                OnStatusChanged?.Invoke(LocalizationManager.Get("upd_download_failed"), true);
                yield break;
            }

            long finalSize = expectedSize > 0L ? expectedSize : (long)req.downloadedBytes;
            OnDownloadProgress?.Invoke(1f, finalSize, finalSize);
            OnStatusChanged?.Invoke(LocalizationManager.Get("upd_verifying"), false);
            yield return null;

            if (!ValidateDownloadedApk(apkPath, expectedSize))
            {
                Debug.LogWarning($"[GitHubUpdateManager] Downloaded APK failed validation: path={apkPath}, expectedSize={expectedSize}");
                TryDeleteFile(apkPath);
                IsDownloading = false;
                OnDownloadStateChanged?.Invoke(false);
                OnStatusChanged?.Invoke(LocalizationManager.Get("upd_download_failed"), true);
                yield break;
            }

            IsDownloading = false;
            OnDownloadStateChanged?.Invoke(false);
            ProceedToInstall();
        }

        private void ProceedToInstall()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using AndroidJavaClass helper = new AndroidJavaClass("com.arlasertag.prototype.ApkUpdateHelper");

                bool canInstall = helper.CallStatic<bool>("canRequestPackageInstalls", activity);
                if (!canInstall)
                {
                    _pendingInstallAfterPermission = true;
                    OnStatusChanged?.Invoke(LocalizationManager.Get("upd_permission_needed"), false);
                    bool opened = helper.CallStatic<bool>("openUnknownAppSourcesSettings", activity);
                    if (!opened)
                    {
                        _pendingInstallAfterPermission = false;
                        OpenReleaseInBrowser();
                    }
                    return;
                }

                OnStatusChanged?.Invoke(LocalizationManager.Get("upd_launching_installer"), false);
                string error = helper.CallStatic<string>("installApk", activity);
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogWarning($"[GitHubUpdateManager] Native installApk failed: {error}");
                    OpenReleaseInBrowser();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GitHubUpdateManager] Android install bridge error: {ex.Message}");
                OpenReleaseInBrowser();
            }
#else
            OpenReleaseInBrowser();
#endif
        }

        private void OnApplicationFocus(bool hasFocus)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!hasFocus || !_pendingInstallAfterPermission)
            {
                return;
            }

            _pendingInstallAfterPermission = false;
            try
            {
                using AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using AndroidJavaClass helper = new AndroidJavaClass("com.arlasertag.prototype.ApkUpdateHelper");

                if (helper.CallStatic<bool>("canRequestPackageInstalls", activity))
                {
                    OnStatusChanged?.Invoke(LocalizationManager.Get("upd_launching_installer"), false);
                    string error = helper.CallStatic<string>("installApk", activity);
                    if (!string.IsNullOrEmpty(error))
                    {
                        Debug.LogWarning($"[GitHubUpdateManager] Deferred installApk failed: {error}");
                        OpenReleaseInBrowser();
                    }
                }
                else
                {
                    OnStatusChanged?.Invoke(LocalizationManager.Get("upd_permission_needed"), true);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GitHubUpdateManager] Deferred permission check failed: {ex.Message}");
                OpenReleaseInBrowser();
            }
#endif
        }

        private string ResolveUpdateApkPath()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using AndroidJavaClass helper = new AndroidJavaClass("com.arlasertag.prototype.ApkUpdateHelper");
                string nativePath = helper.CallStatic<string>("getUpdateApkPath", activity);
                if (!string.IsNullOrEmpty(nativePath))
                {
                    return nativePath;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GitHubUpdateManager] Falling back to Unity cache path: {ex.Message}");
            }
#endif
            string dir = Path.Combine(Application.temporaryCachePath, UpdateCacheSubdir);
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, UpdateApkFileName);
        }

        private void CleanupStaleCachedApk()
        {
            TryDeleteFile(ResolveUpdateApkPath());
            if (!string.IsNullOrEmpty(_cachedApkPath))
            {
                TryDeleteFile(_cachedApkPath);
            }
        }

        private static bool ValidateDownloadedApk(string path, long expectedSize)
        {
            try
            {
                if (!File.Exists(path)) return false;

                FileInfo fi = new FileInfo(path);
                if (fi.Length < MinValidApkBytes) return false;
                if (expectedSize > 0L && fi.Length != expectedSize) return false;

                byte[] header = new byte[4];
                using (FileStream fs = File.OpenRead(path))
                {
                    if (fs.Read(header, 0, 4) != 4) return false;
                }

                // APK is a ZIP archive starting with local file header signature PK\x03\x04
                return header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04;
            }
            catch
            {
                return false;
            }
        }

        private static long GetContentLengthHeader(UnityWebRequest req)
        {
            string val = req.GetResponseHeader("Content-Length");
            return long.TryParse(val, out long parsed) && parsed > 0L ? parsed : 0L;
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

            const int maxChars = 380;
            if (text.Length > maxChars)
            {
                text = text.Substring(0, maxChars).TrimEnd() + "…";
            }
            return text;
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignored: cache cleanup is best-effort.
            }
        }
    }
}
