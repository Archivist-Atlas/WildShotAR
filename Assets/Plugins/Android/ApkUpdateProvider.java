package com.arlasertag.prototype;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Context;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;

import java.io.File;
import java.io.FileNotFoundException;

/**
 * Minimal zero-dependency read-only ContentProvider that exposes only the cached
 * WildShotAR_update.apk file to the Android package installer without needing androidx.core.
 */
public class ApkUpdateProvider extends ContentProvider {
    public static final String UPDATES_SUBDIR = "updates";
    public static final String UPDATE_APK_NAME = "WildShotAR_update.apk";
    private static final String APK_MIME_TYPE = "application/vnd.android.package-archive";

    static File getFixedApkFile(Context context) {
        File dir = new File(context.getCacheDir(), UPDATES_SUBDIR);
        return new File(dir, UPDATE_APK_NAME);
    }

    @Override
    public boolean onCreate() {
        return true;
    }

    @Override
    public String getType(Uri uri) {
        return APK_MIME_TYPE;
    }

    @Override
    public Cursor query(Uri uri, String[] projection, String selection, String[] selectionArgs, String sortOrder) {
        Context context = getContext();
        if (context == null) {
            return null;
        }

        File file = getFixedApkFile(context);
        if (!file.exists() || !file.isFile()) {
            return null;
        }

        String[] cols = (projection != null && projection.length > 0)
                ? projection
                : new String[]{OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE};

        String[] matchedCols = new String[cols.length];
        Object[] values = new Object[cols.length];
        int count = 0;

        for (String col : cols) {
            if (OpenableColumns.DISPLAY_NAME.equals(col)) {
                matchedCols[count] = OpenableColumns.DISPLAY_NAME;
                values[count] = UPDATE_APK_NAME;
                count++;
            } else if (OpenableColumns.SIZE.equals(col)) {
                matchedCols[count] = OpenableColumns.SIZE;
                values[count] = file.length();
                count++;
            }
        }

        String[] finalCols = new String[count];
        Object[] finalVals = new Object[count];
        System.arraycopy(matchedCols, 0, finalCols, 0, count);
        System.arraycopy(values, 0, finalVals, 0, count);

        MatrixCursor cursor = new MatrixCursor(finalCols, 1);
        cursor.addRow(finalVals);
        return cursor;
    }

    @Override
    public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        if (!"r".equals(mode)) {
            throw new SecurityException("ApkUpdateProvider is strictly read-only.");
        }

        Context context = getContext();
        if (context == null) {
            throw new FileNotFoundException("Provider context unavailable.");
        }

        File file = getFixedApkFile(context);
        if (!file.exists() || !file.isFile() || file.length() <= 0L) {
            throw new FileNotFoundException("Update APK not found.");
        }

        return ParcelFileDescriptor.open(file, ParcelFileDescriptor.MODE_READ_ONLY);
    }

    @Override
    public Uri insert(Uri uri, ContentValues values) {
        return null;
    }

    @Override
    public int delete(Uri uri, String selection, String[] selectionArgs) {
        return 0;
    }

    @Override
    public int update(Uri uri, ContentValues values, String selection, String[] selectionArgs) {
        return 0;
    }
}
