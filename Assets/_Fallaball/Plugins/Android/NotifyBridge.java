package com.fallaball.notify;

import android.app.NotificationManager;
import android.app.job.JobInfo;
import android.app.job.JobScheduler;
import android.content.ComponentName;
import android.content.Context;
import android.content.SharedPreferences;

/** Called from Unity whenever the game is opened or left: stores what the background job needs and keeps it scheduled. */
public final class NotifyBridge {
    static final String PREFS = "fb_notify";
    private static final int JOB_ID = 4201;

    public static void sync(Context context, boolean enabled, String url, String key, String playerId, String secret,
                            long nextRewardAt, long seasonEndsAt, boolean playedThisWeek) {
        SharedPreferences prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
        prefs.edit().putBoolean("enabled", enabled).putString("url", url).putString("key", key)
             .putString("playerId", playerId).putString("secret", secret)
             .putLong("nextRewardAt", nextRewardAt).putLong("seasonEndsAt", seasonEndsAt)
             .putBoolean("playedThisWeek", playedThisWeek).putLong("lastOpened", System.currentTimeMillis()).apply();

        NotificationManager notifications = (NotificationManager) context.getSystemService(Context.NOTIFICATION_SERVICE);
        notifications.cancelAll(); // the player is here; whatever was waiting in the tray is stale

        JobScheduler scheduler = (JobScheduler) context.getSystemService(Context.JOB_SCHEDULER_SERVICE);
        if (!enabled) { scheduler.cancel(JOB_ID); return; }
        if (scheduler.getPendingJob(JOB_ID) != null) return; // rescheduling would restart the period
        scheduler.schedule(new JobInfo.Builder(JOB_ID, new ComponentName(context, NotifyJob.class))
                .setPeriodic(3 * NotifyPolicy.HOUR)
                .setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY)
                .setPersisted(true)
                .build());
    }
}
