package com.aetherjump.share;

import android.app.Activity;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.ClipData;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import androidx.annotation.Keep;
import androidx.core.content.FileProvider;
import java.io.File;
import java.io.IOException;
import java.util.HashMap;
import java.util.Map;
import java.util.UUID;

/** The legacy class name is retained for installed Unity/JNI bindings. */
@Keep
public final class BattleReportInstagram {
    private static final String PNG = "image/png";
    private static final String PREFS = "aj.battle.share";
    private static final String EXTRA_TOKEN = "com.aetherjump.share.TOKEN";
    private static final String EXTRA_PATH = "com.aetherjump.share.PATH";
    private static final String REQUEST_PREFIX = "_flex.request.";
    private static final int SHARE_REQUEST = 4102;
    private static final long RESULT_GRACE_MS = 350L;
    private static final long REQUEST_LIFETIME_MS = 2L * 24 * 60 * 60 * 1000;
    private static final Map<String, Callback> CALLBACKS = new HashMap<>();
    private BattleReportInstagram() {}

    public static String newReportPath(Activity host) throws IOException {
        File dir = new File(host.getCacheDir(), "battle-reports");
        if (!dir.isDirectory() && !dir.mkdirs()) throw new IOException("Cannot create report cache");
        File[] previous = dir.listFiles();
        long cutoff = System.currentTimeMillis() - 2L * 24 * 60 * 60 * 1000;
        if (previous != null) for (File f : previous) {
            if (f.isFile() && f.lastModified() < cutoff) f.delete();
        }
        return File.createTempFile("AetherJump-Flexing-Card-", ".png", dir).getAbsolutePath();
    }

    @Keep public interface Callback { @Keep void complete(String outcome); }

    public static void share(Activity host, String path, String rewardAccount, Callback callback) {
        if (callback == null) return;
        if (host == null || path == null) { callback.complete("failed"); return; }
        host.runOnUiThread(() -> {
            String token = UUID.randomUUID().toString();
            synchronized (BattleReportInstagram.class) { CALLBACKS.put(token, callback); }
            try {
                if (host.isFinishing() || host.isDestroyed()) throw new IllegalStateException("Host unavailable");
                File directory = new File(host.getCacheDir(), "battle-reports").getCanonicalFile();
                File file = new File(path).getCanonicalFile();
                if (!directory.equals(file.getParentFile()) || !file.isFile() || file.length() == 0)
                    throw new IllegalArgumentException("Missing Flexing Card image");
                SharedPreferences prefs = host.getSharedPreferences(PREFS, 0);
                expireRequests(host, prefs);
                if (!prefs.edit().putString(requestKey(token), "pending")
                        .putString(requestKey(token) + ".account", rewardAccount == null ? "" : rewardAccount)
                        .putLong(requestKey(token) + ".created", System.currentTimeMillis()).commit())
                    throw new IllegalStateException("Cannot persist share request");
                Intent launch = new Intent(host, ShareActivity.class)
                    .putExtra(EXTRA_TOKEN, token).putExtra(EXTRA_PATH, file.getAbsolutePath());
                host.startActivity(launch);
            } catch (IOException | RuntimeException unavailable) {
                complete(host, token, "failed");
                clearRequest(host, token);
                Callback waiting;
                synchronized (BattleReportInstagram.class) { waiting = CALLBACKS.remove(token); }
                if (waiting != null) waiting.complete("failed");
            }
        });
    }

    /** Compatibility for old prefab/code entry points: destinations now belong to the system picker. */
    public static void open(Activity host, String path, boolean story, String rewardAccount, Callback callback) {
        share(host, path, rewardAccount, callback);
    }

    public static long pendingLaunch(Activity host, String account) {
        return host.getSharedPreferences(PREFS, 0).getLong(account, 0L);
    }

    public static synchronized long pendingAge(Activity host, String account, long stamp) {
        SharedPreferences prefs = host.getSharedPreferences(PREFS, 0);
        if (prefs.getLong(account, 0L) != stamp) return -1;
        long uptime = prefs.getLong(account + ".elapsed", -1L);
        long now = android.os.SystemClock.elapsedRealtime();
        if (uptime >= 0 && now >= uptime && Math.abs((System.currentTimeMillis() - stamp) - (now - uptime)) < 60000)
            return now - uptime;
        return Math.max(0L, System.currentTimeMillis() - stamp);
    }

    public static synchronized void acknowledgeLaunch(Activity host, String account, long stamp) {
        if (pendingLaunch(host, account) == stamp)
            host.getSharedPreferences(PREFS, 0).edit().remove(account).remove(account + ".elapsed").commit();
    }

    private static String requestKey(String token) { return REQUEST_PREFIX + token; }

    private static synchronized void complete(Context context, String token, String outcome) {
        if (token == null) return;
        SharedPreferences prefs = context.getSharedPreferences(PREFS, 0);
        String previous = prefs.getString(requestKey(token), null);
        // A genuine system selection can arrive after the chooser's cancellation/result callback.
        // Keep that proof recoverable, while the Unity callback is still completed only once.
        if (!"pending".equals(previous) && !("opened".equals(outcome) && "cancelled".equals(previous))) return;
        SharedPreferences.Editor edit = prefs.edit().putString(requestKey(token), outcome);
        if ("opened".equals(outcome)) {
            String account = prefs.getString(requestKey(token) + ".account", "");
            if (!account.isEmpty()) edit.putLong(account, System.currentTimeMillis())
                .putLong(account + ".elapsed", android.os.SystemClock.elapsedRealtime());
        }
        // One atomic receipt survives Unity process death while the destination app is open.
        boolean persisted = edit.commit();
        Callback callback = CALLBACKS.remove(token);
        if (callback != null) callback.complete(persisted ? outcome : "failed");
    }

    private static void clearRequest(Context context, String token) {
        if (token == null) return;
        context.getSharedPreferences(PREFS, 0).edit().remove(requestKey(token))
            .remove(requestKey(token) + ".account").remove(requestKey(token) + ".created").commit();
    }

    private static void expireRequests(Context context, SharedPreferences prefs) {
        long cutoff = System.currentTimeMillis() - REQUEST_LIFETIME_MS;
        for (Map.Entry<String, ?> entry : prefs.getAll().entrySet()) {
            String key = entry.getKey();
            if (key.startsWith(REQUEST_PREFIX) && key.endsWith(".created")
                    && entry.getValue() instanceof Long && (Long) entry.getValue() < cutoff) {
                String token = key.substring(REQUEST_PREFIX.length(), key.length() - ".created".length());
                clearRequest(context, token);
            }
        }
    }

    @Keep
    public static final class ShareReceiver extends BroadcastReceiver {
        @Override public void onReceive(Context context, Intent intent) {
            if (context == null || intent == null) return;
            String token = intent.getStringExtra(EXTRA_TOKEN);
            if (token == null) return;
            ComponentName chosen = intent.getParcelableExtra(Intent.EXTRA_CHOSEN_COMPONENT);
            if (Build.VERSION.SDK_INT >= 35) {
                android.service.chooser.ChooserResult result =
                    intent.getParcelableExtra(Intent.EXTRA_CHOOSER_RESULT, android.service.chooser.ChooserResult.class);
                if (result != null) chosen = result.getType() ==
                    android.service.chooser.ChooserResult.CHOOSER_RESULT_SELECTED_COMPONENT
                    ? result.getSelectedComponent() : null;
            }
            // A chooser opening, Copy/Edit action, or cancellation is not an app handoff.
            if (chosen != null) complete(context, token, "opened");
        }
    }

    /** Hosts the system picker so dismissal can finish the Unity callback without guessing on resume. */
    @Keep
    public static final class ShareActivity extends Activity {
        private final Handler handler = new Handler(Looper.getMainLooper());
        private String token;
        private PendingIntent selection;
        private boolean started;
        private final Runnable finishResult = () -> {
            complete(this, token, "cancelled"); // Ignored after a selected-component receipt.
            finish();
        };

        @Override protected void onCreate(Bundle state) {
            super.onCreate(state);
            token = getIntent().getStringExtra(EXTRA_TOKEN);
            if (token == null || !"pending".equals(getSharedPreferences(PREFS, 0).getString(requestKey(token), null))) {
                finish();
                return;
            }
            started = state != null && state.getBoolean("started");
            if (started) return;
            try {
                File file = new File(getIntent().getStringExtra(EXTRA_PATH));
                if (!file.isFile() || file.length() == 0) throw new IllegalArgumentException("Missing image");
                Uri uri = FileProvider.getUriForFile(this, getPackageName() + ".battlereports", file);
                Intent send = new Intent(Intent.ACTION_SEND).setType(PNG)
                    .putExtra(Intent.EXTRA_STREAM, uri).putExtra(Intent.EXTRA_TITLE, "AetherJump Flexing Card");
                send.setClipData(ClipData.newRawUri("AetherJump Flexing Card", uri));
                send.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                if (getPackageManager().queryIntentActivities(send, PackageManager.MATCH_DEFAULT_ONLY).isEmpty()) {
                    complete(this, token, "missing");
                    finish();
                    return;
                }
                Intent selected = new Intent(this, ShareReceiver.class)
                    .setData(Uri.parse("aetherjump-share://" + token)).putExtra(EXTRA_TOKEN, token);
                int flags = PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_ONE_SHOT;
                if (Build.VERSION.SDK_INT >= 31) flags |= PendingIntent.FLAG_MUTABLE;
                selection = PendingIntent.getBroadcast(this, 0, selected, flags);
                Intent chooser = Intent.createChooser(send, "Share Flexing Card", selection.getIntentSender());
                chooser.setClipData(send.getClipData());
                chooser.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                started = true;
                startActivityForResult(chooser, SHARE_REQUEST);
            } catch (RuntimeException unavailable) {
                complete(this, token, "failed");
                finish();
            }
        }

        @Override protected void onSaveInstanceState(Bundle state) {
            state.putBoolean("started", started);
            super.onSaveInstanceState(state);
        }

        @Override protected void onActivityResult(int request, int result, Intent data) {
            super.onActivityResult(request, result, data);
            if (request == SHARE_REQUEST) {
                // The selected-target broadcast and activity result are dispatched independently.
                handler.removeCallbacks(finishResult);
                handler.postDelayed(finishResult, RESULT_GRACE_MS);
            }
        }

        @Override protected void onDestroy() {
            handler.removeCallbacks(finishResult);
            if (isFinishing()) {
                complete(this, token, "cancelled");
                // Keep a cancelled request long enough for a delayed system selection receipt.
                // No receipt is created by cancellation itself.
                if (!"cancelled".equals(getSharedPreferences(PREFS, 0).getString(requestKey(token), null))) {
                    clearRequest(this, token);
                    if (selection != null) selection.cancel();
                }
            }
            super.onDestroy();
        }
    }
}

