package com.jawarajoy.aetherjump.review;

import android.app.Activity;
import android.content.Context;
import android.content.SharedPreferences;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.util.Log;
import androidx.annotation.Keep;
import com.google.android.play.core.review.ReviewInfo;
import com.google.android.play.core.review.ReviewManager;
import com.google.android.play.core.review.ReviewManagerFactory;
import java.util.concurrent.TimeUnit;

@Keep
public final class PlayReview {
    private static final String TAG = "AetherJumpReview";
    private static final long FOCUS_WAIT_MS = 5000;
    private static final long FOCUS_POLL_MS = 150;
    private static final String PREFS = "aetherjump.play.review";
    private static final String LAST_FLOW = "lastFlowCompletedAt";
    private static final long INTERVAL = TimeUnit.DAYS.toMillis(90);
    // Accessed on the Android main thread, including Google's completion listeners.
    private static boolean inFlight;

    private PlayReview() { }

    public static void request(Activity activity) {
        if (activity == null) {
            Log.w(TAG, "No Android activity; request skipped.");
            return;
        }
        activity.runOnUiThread(() -> requestOnUiThread(activity));
    }

    private static void whenFocused(Activity activity, Runnable next) {
        Handler handler = new Handler(Looper.getMainLooper());
        long deadline = SystemClock.elapsedRealtime() + FOCUS_WAIT_MS;
        new Runnable() {
            @Override public void run() {
                if (activity.isFinishing() || activity.isDestroyed()) {
                    inFlight = false;
                    Log.i(TAG, "Activity closed; request cancelled.");
                } else if (activity.hasWindowFocus()) {
                    next.run();
                } else if (SystemClock.elapsedRealtime() < deadline) {
                    handler.postDelayed(this, FOCUS_POLL_MS);
                } else {
                    inFlight = false;
                    Log.i(TAG, "Activity still unfocused; request cancelled.");
                }
            }
        }.run();
    }

    private static void requestOnUiThread(Activity activity) {
        if (inFlight) return;
        SharedPreferences prefs = activity.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
        long last = prefs.getLong(LAST_FLOW, 0);
        long now = System.currentTimeMillis();
        if (last > 0 && now >= last && now - last < INTERVAL) {
            Log.i(TAG, "Skipped: local 90-day interval after a completed Play flow.");
            return;
        }
        inFlight = true;
        whenFocused(activity, () -> acquireReviewInfo(activity, prefs));
    }

    private static void acquireReviewInfo(Activity activity, SharedPreferences prefs) {
        try {
            Log.i(TAG, "Requesting review info from Play.");
            ReviewManager manager = ReviewManagerFactory.create(activity);
            manager.requestReviewFlow().addOnCompleteListener(info -> {
                if (!info.isSuccessful()) {
                    unavailable(info.getException());
                    return;
                }
                whenFocused(activity, () -> launch(activity, manager, info.getResult(), prefs));
            });
        } catch (RuntimeException error) {
            unavailable(error);
        }
    }

    private static void launch(Activity activity, ReviewManager manager, ReviewInfo info, SharedPreferences prefs) {
        try {
            Log.i(TAG, "Launching official Google Play review flow.");
            manager.launchReviewFlow(activity, info).addOnCompleteListener(flow -> {
                inFlight = false;
                if (flow.isSuccessful()) {
                    // Play doesn't disclose whether a dialog appeared or a review was submitted.
                    Log.i(TAG, "Play flow completed; dialog visibility is not reported by Play.");
                    prefs.edit().putLong(LAST_FLOW, System.currentTimeMillis()).apply();
                } else {
                    unavailable(flow.getException());
                }
            });
        } catch (RuntimeException error) {
            unavailable(error);
        }
    }

    private static void unavailable(Exception error) {
        inFlight = false;
        Log.w(TAG, "Google Play review flow unavailable", error);
    }
}
