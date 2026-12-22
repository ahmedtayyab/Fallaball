using System;
using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// Android only. Hands the background job (Plugins/Android) what it needs to remind the player about rewards and
    /// friends' scores while the game is closed. How often it may notify is decided there, in NotifyPolicy.
    /// </summary>
    public static class Notifications
    {
        public static void Sync(SaveData save, OnlineService online, int today)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var endpoint = online.Endpoint;
            var now = DateTime.Now;
            var rewardAt = DailyRewards.CanClaim(save, today) ? now : now.Date.AddDays(1);
            var weekEnd = UiManager.NextWeekStartUtc();
            bool playedThisWeek = save.lastRunUtcTicks >= weekEnd.AddDays(-7).Ticks;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.fallaball.notify.NotifyBridge"))
                    bridge.CallStatic("sync", activity, save.settings.notifications, endpoint?.url ?? "", endpoint?.key ?? "",
                        save.playerId, save.playerSecret, ToUnixMs(rewardAt.ToUniversalTime()), ToUnixMs(weekEnd), playedThisWeek);
            }
            catch (Exception e) { Debug.LogWarning("Fallaball: notification sync failed: " + e.Message); }
#endif
        }

        /// <summary>Android 13+ asks the player. Called at moments where a reminder makes sense, and only ever once.</summary>
        public static void AskPermissionOnce(SaveData save)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const string permission = "android.permission.POST_NOTIFICATIONS";
            if (save.askedNotifications || !save.settings.notifications) return;
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                if (version.GetStatic<int>("SDK_INT") < 33) return;
            save.askedNotifications = true;
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission)) UnityEngine.Android.Permission.RequestUserPermission(permission);
#endif
        }

        private static long ToUnixMs(DateTime utc) => (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
    }
}
