package com.fallaball.notify;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.job.JobParameters;
import android.app.job.JobService;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Build;
import android.util.Log;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.util.Calendar;
import java.util.Scanner;

/** Wakes a few times a day while the game is closed; NotifyPolicy decides whether anything is shown. */
public final class NotifyJob extends JobService {
    private static final String CHANNEL = "fallaball";

    @Override public boolean onStartJob(final JobParameters params) {
        new Thread(new Runnable() {
            @Override public void run() {
                try { check(getApplicationContext()); }
                catch (Exception e) { Log.w("Fallaball", "notification check failed: " + e.getMessage()); }
                jobFinished(params, false);
            }
        }).start();
        return true;
    }

    @Override public boolean onStopJob(JobParameters params) { return false; }

    private static void check(Context context) throws Exception {
        SharedPreferences prefs = context.getSharedPreferences(NotifyBridge.PREFS, Context.MODE_PRIVATE);
        if (!prefs.getBoolean("enabled", false)) return;

        Calendar local = Calendar.getInstance();
        NotifyPolicy.State s = new NotifyPolicy.State();
        s.now = local.getTimeInMillis();
        s.hour = local.get(Calendar.HOUR_OF_DAY);
        s.day = local.get(Calendar.YEAR) * 1000L + local.get(Calendar.DAY_OF_YEAR);
        s.lastOpened = prefs.getLong("lastOpened", 0);
        s.lastSent = prefs.getLong("lastSent", 0);
        s.friendDay = prefs.getLong("friendDay", -1);
        s.rewardDay = prefs.getLong("rewardDay", -1);
        s.nextRewardAt = prefs.getLong("nextRewardAt", 0);
        s.seasonEndsAt = prefs.getLong("seasonEndsAt", 0);
        s.seasonSentFor = prefs.getLong("seasonSentFor", 0);
        s.playedThisWeek = prefs.getBoolean("playedThisWeek", false);

        // Friend news since the last time the player was told. The first call only records the server time.
        String since = prefs.getString("since", "");
        JSONObject news = null;
        if (since.isEmpty() || (NotifyPolicy.maySend(s) && s.friendDay != s.day))
            news = friendNews(prefs, since.isEmpty() ? "2000-01-01T00:00:00Z" : since);
        if (since.isEmpty() && news != null) { prefs.edit().putString("since", news.getString("now")).apply(); news = null; }
        JSONArray friends = news == null ? null : news.getJSONArray("friends");

        int kind = NotifyPolicy.choose(s, friends != null && friends.length() > 0);
        if (kind == NotifyPolicy.NONE) return;

        SharedPreferences.Editor edit = prefs.edit().putLong("lastSent", s.now);
        if (kind == NotifyPolicy.FRIEND) {
            friendMessage(context, friends, news.optInt("my_best"));
            edit.putLong("friendDay", s.day).putString("since", news.getString("now"));
        } else if (kind == NotifyPolicy.SEASON) {
            show(context, 2, "The weekly season ends soon", "Less than a day left. Climb the board for this week's prize.");
            edit.putLong("rewardDay", s.day).putLong("seasonSentFor", s.seasonEndsAt);
        } else {
            show(context, 2, "Your daily reward is ready", "Drop in to collect your coins and keep your streak.");
            edit.putLong("rewardDay", s.day);
        }
        edit.apply();
    }

    private static JSONObject friendNews(SharedPreferences prefs, String since) throws Exception {
        String url = prefs.getString("url", "");
        if (url.isEmpty()) return null;
        HttpURLConnection c = (HttpURLConnection) new URL(url + "/rest/v1/rpc/fb_friend_news").openConnection();
        try {
            c.setConnectTimeout(8000); c.setReadTimeout(8000);
            c.setRequestMethod("POST"); c.setDoOutput(true);
            c.setRequestProperty("Content-Type", "application/json");
            c.setRequestProperty("apikey", prefs.getString("key", ""));
            c.setRequestProperty("Authorization", "Bearer " + prefs.getString("key", ""));
            JSONObject body = new JSONObject().put("p_id", prefs.getString("playerId", ""))
                    .put("p_secret", prefs.getString("secret", "")).put("p_since", since);
            try (OutputStream out = c.getOutputStream()) { out.write(body.toString().getBytes("UTF-8")); }
            if (c.getResponseCode() != 200) return null;
            try (InputStream in = c.getInputStream(); Scanner text = new Scanner(in, "UTF-8").useDelimiter("\\A")) {
                JSONObject result = new JSONObject(text.next());
                return result.optBoolean("ok") ? result : null;
            }
        } finally { c.disconnect(); }
    }

    /** One message however many friends moved. The list arrives highest score first. */
    private static void friendMessage(Context context, JSONArray friends, int myBest) throws Exception {
        JSONObject top = friends.getJSONObject(0);
        String name = top.getString("name");
        int score = top.getInt("score"), ahead = 0;
        for (int i = 0; i < friends.length(); i++) if (friends.getJSONObject(i).getInt("score") > myBest) ahead++;

        if (ahead > 1) show(context, 1, ahead + " friends are ahead of you", name + " leads with a new best of " + score + ".");
        else if (ahead == 1) show(context, 1, name + " is ahead of you", "New best: " + score + ". Can you take it back?");
        else show(context, 1, name + " set a new best", score + " points. You're still in front.");
    }

    private static void show(Context context, int id, String title, String text) {
        NotificationManager manager = (NotificationManager) context.getSystemService(Context.NOTIFICATION_SERVICE);
        Notification.Builder builder;
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            manager.createNotificationChannel(new NotificationChannel(CHANNEL, "Rewards and friends", NotificationManager.IMPORTANCE_DEFAULT));
            builder = new Notification.Builder(context, CHANNEL);
        } else builder = new Notification.Builder(context);

        Intent open = context.getPackageManager().getLaunchIntentForPackage(context.getPackageName());
        builder.setSmallIcon(context.getApplicationInfo().icon).setContentTitle(title).setContentText(text)
               .setStyle(new Notification.BigTextStyle().bigText(text)).setAutoCancel(true)
               .setContentIntent(PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE));
        manager.notify(id, builder.build()); // silently dropped by Android if the player has not allowed notifications
    }
}
