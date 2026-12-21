package com.arlasertag.prototype;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;

import java.io.File;

/**
 * Helper invoked from Unity C# (AndroidJavaClass) to resolve the update APK cache path,
 * verify/request unknown-app-install permission (API 26+), and launch the Android installer.
 */
public final class ApkUpdateHelper {
    private static final String APK_MIME_TYPE = "application/vnd.android.package-archive";

    private ApkUpdateHelper() {
    }

    public static String getUpdateApkPath(Activity activity) {
        if (activity == null) {
            return "";
        }

        File dir = new File(activity.getCacheDir(), ApkUpdateProvider.UPDATES_SUBDIR);
        if (!dir.exists()) {
            //noinspection ResultOfMethodCallIgnored
            dir.mkdirs();
        }
        return new File(dir, ApkUpdateProvider.UPDATE_APK_NAME).getAbsolutePath();
    }

    public static boolean canRequestPackageInstalls(Activity activity) {
        if (activity == null) {
            return false;
        }
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O) {
            return true;
        }
        return activity.getPackageManager().canRequestPackageInstalls();
    }

    public static boolean openUnknownAppSourcesSettings(Activity activity) {
        if (activity == null) {
            return false;
        }
        try {
            Intent intent = new Intent(
                    Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                    Uri.parse("package:" + activity.getPackageName()));
            intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            activity.startActivity(intent);
            return true;
        } catch (Exception e) {
            return false;
        }
    }

    public static String installApk(Activity activity) {
        if (activity == null) {
            return "Activity is null.";
        }

        try {
            File file = ApkUpdateProvider.getFixedApkFile(activity);
            if (!file.exists() || !file.isFile() || file.length() <= 0L) {
                return "Update APK missing or empty.";
            }

            String authority = activity.getPackageName() + ".apkupdateprovider";
            Uri apkUri = Uri.parse("content://" + authority + "/" + ApkUpdateProvider.UPDATE_APK_NAME);

            Intent intent = new Intent(Intent.ACTION_VIEW);
            intent.setDataAndType(apkUri, APK_MIME_TYPE);
            intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_GRANT_READ_URI_PERMISSION);
            activity.startActivity(intent);
            return "";
        } catch (Exception e) {
            String msg = e.getMessage();
            return (msg != null && !msg.isEmpty()) ? msg : e.getClass().getSimpleName();
        }
    }
}
