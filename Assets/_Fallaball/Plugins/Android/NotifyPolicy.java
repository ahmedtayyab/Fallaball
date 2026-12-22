package com.fallaball.notify;

/**
 * How often the game may notify. Plain Java with no Android types so it can be tested on a desktop JDK.
 * At most two a day (one about friends, one about rewards), at least 5 hours apart, never between 21:00 and 09:00,
 * never soon after playing, and nothing at all once the player has been away for two weeks.
 */
public final class NotifyPolicy {
    public static final long HOUR = 3600000L;
    public static final int NONE = 0, FRIEND = 1, SEASON = 2, REWARD = 3;

    public static final class State {
        public long now, day, lastOpened, lastSent, nextRewardAt, seasonEndsAt, seasonSentFor;
        public long friendDay = -1, rewardDay = -1;
        public int hour;                 // local, 0-23
        public boolean playedThisWeek;
    }

    public static boolean maySend(State s) {
        if (s.hour < 9 || s.hour >= 21) return false;
        if (s.now - s.lastOpened < 3 * HOUR || s.now - s.lastOpened > 14 * 24 * HOUR) return false;
        return s.now - s.lastSent >= 5 * HOUR;
    }

    public static int choose(State s, boolean friendNews) {
        if (!maySend(s)) return NONE;
        if (friendNews && s.friendDay != s.day) return FRIEND;
        if (s.rewardDay == s.day) return NONE;
        long left = s.seasonEndsAt - s.now;
        if (s.playedThisWeek && left > 0 && left <= 24 * HOUR && s.seasonSentFor != s.seasonEndsAt) return SEASON;
        if (s.nextRewardAt > 0 && s.now >= s.nextRewardAt && s.now - s.lastOpened >= 20 * HOUR) return REWARD;
        return NONE;
    }
}
