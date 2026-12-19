package com.nhom5.runemathmage;

import android.app.Activity;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;

/**
 * Mở trình chọn file của Android (bộ nhớ máy, Tải xuống, Google Drive…) để thầy cô chọn file đề Word / Excel ngay trong game.
 * Activity trong suốt: mở trình chọn → chép file đã chọn vào thư mục cache của app → đóng lại.
 * Unity hỏi kết quả bằng poll(): "" chưa chọn · "busy" đang chọn · "ok|đường dẫn|tên file" · "cancel" · "error|lý do".
 */
public class FilePickerActivity extends Activity {
    static final int REQUEST = 4217;
    static final long MAX_BYTES = 8L * 1024 * 1024;   // giống giới hạn của máy chủ
    static volatile String result = "";

    public static void pick(Activity from) {
        result = "busy";
        try {
            from.startActivity(new Intent(from, FilePickerActivity.class));
        } catch (Exception e) {
            result = "error|Không mở được trình chọn file.";
        }
    }

    public static String poll() { return result; }

    public static void clear() { result = ""; }

    @Override
    protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        if (saved != null) return;   // xoay màn hình: trình chọn vẫn đang mở
        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        i.addCategory(Intent.CATEGORY_OPENABLE);
        i.setType("*/*");
        i.putExtra(Intent.EXTRA_MIME_TYPES, new String[] {
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "application/msword", "application/vnd.ms-excel", "application/octet-stream", "application/zip"
        });
        try {
            startActivityForResult(i, REQUEST);
        } catch (Exception e) {
            result = "error|Máy không có trình chọn file.";
            finish();
        }
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != REQUEST) return;
        if (resultCode != RESULT_OK || data == null || data.getData() == null) {
            result = "cancel";
            finish();
            return;
        }
        Uri uri = data.getData();
        String name = "de.docx";
        try (Cursor c = getContentResolver().query(uri, null, null, null, null)) {
            if (c != null && c.moveToFirst()) {
                int idx = c.getColumnIndex(OpenableColumns.DISPLAY_NAME);
                if (idx >= 0 && c.getString(idx) != null) name = c.getString(idx);
            }
        } catch (Exception ignored) { }
        File out = new File(getCacheDir(), "import_upload.bin");
        try (InputStream in = getContentResolver().openInputStream(uri);
             OutputStream o = new FileOutputStream(out)) {
            if (in == null) throw new Exception("null stream");
            byte[] buf = new byte[16384];
            long total = 0;
            int n;
            while ((n = in.read(buf)) > 0) {
                total += n;
                if (total > MAX_BYTES) {
                    result = "error|File lớn quá 8 MB.";
                    finish();
                    return;
                }
                o.write(buf, 0, n);
            }
            result = "ok|" + out.getAbsolutePath() + "|" + name;
        } catch (Exception e) {
            result = "error|Không đọc được file đã chọn.";
        }
        finish();
    }
}
