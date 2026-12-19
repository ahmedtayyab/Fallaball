using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fallaball.Core
{
    /// <summary>Rank tiers shown next to a player's name. Based on best score, so it is easy to explain: "reach 4,000 points for Gold".</summary>
    public static class Ranks
    {
        public static readonly string[] Names = { "Bronze", "Silver", "Gold", "Platinum", "Diamond", "Master", "Legend" };
        public static readonly int[] Thresholds = { 0, 1500, 4000, 8000, 15000, 30000, 60000 };

        public static int TierOf(int bestScore)
        {
            int t = 0;
            for (int i = 0; i < Thresholds.Length; i++) if (bestScore >= Thresholds[i]) t = i;
            return t;
        }

        public static string NameOf(int bestScore) => Names[TierOf(bestScore)];

        /// <summary>0..1 progress toward the next tier (1 at the top tier).</summary>
        public static float Progress(int bestScore)
        {
            int t = TierOf(bestScore);
            if (t >= Thresholds.Length - 1) return 1f;
            return Mathf.InverseLerp(Thresholds[t], Thresholds[t + 1], bestScore);
        }

        public static int NextThreshold(int bestScore) { int t = TierOf(bestScore); return t >= Thresholds.Length - 1 ? Thresholds[t] : Thresholds[t + 1]; }
    }

    /// <summary>7-day login streak. Missing a day restarts the cycle (gently: day 1 again), so returning players are never punished harshly.</summary>
    public static class DailyRewards
    {
        public static readonly int[] Coins = { 50, 75, 100, 150, 200, 300, 500 };

        /// <param name="today">days since epoch in the player's local time</param>
        public static bool CanClaim(SaveData s, int today) => s.lastClaimDay != today;

        /// <summary>Which cycle day (0..6) would be claimed today.</summary>
        public static int PendingDayIndex(SaveData s, int today)
        {
            if (s.lastClaimDay == today - 1) return s.loginStreak % Coins.Length;
            if (s.lastClaimDay == today) return (s.loginStreak - 1 + Coins.Length) % Coins.Length;
            return 0;
        }

        public static int Claim(SaveData s, int today)
        {
            if (!CanClaim(s, today)) return 0;
            int index = PendingDayIndex(s, today);
            s.loginStreak = (s.lastClaimDay == today - 1) ? s.loginStreak + 1 : 1;
            s.lastClaimDay = today;
            int reward = Coins[index];
            s.coins += reward;
            return reward;
        }
    }

    public enum MissionKind { ReachDepth, CollectCoins, UsePowerUps, PlayRuns }

    public struct Mission
    {
        public MissionKind Kind; public int Target; public int RewardCoins;
        public string Describe()
        {
            switch (Kind)
            {
                case MissionKind.ReachDepth: return $"Reach {Target} m in one run";
                case MissionKind.CollectCoins: return $"Collect {Target} coins";
                case MissionKind.UsePowerUps: return $"Grab {Target} power-ups";
                default: return $"Play {Target} runs";
            }
        }
    }

    /// <summary>Three daily missions, chosen deterministically from the day number (same for every player, no server needed).</summary>
    public static class Missions
    {
        public static Mission[] ForDay(int day)
        {
            var rng = new SeededRandom(day * 7919 + 13);
            int depth = 300 + 100 * rng.Range(0, 5);
            int coins = 40 + 10 * rng.Range(0, 8);
            var third = rng.Chance(0.5f) ? new Mission { Kind = MissionKind.UsePowerUps, Target = 3 + rng.Range(0, 3), RewardCoins = 80 }
                                         : new Mission { Kind = MissionKind.PlayRuns, Target = 4 + rng.Range(0, 4), RewardCoins = 70 };
            return new[]
            {
                new Mission { Kind = MissionKind.ReachDepth, Target = depth, RewardCoins = 100 },
                new Mission { Kind = MissionKind.CollectCoins, Target = coins, RewardCoins = 60 },
                third
            };
        }

        public static void Refresh(SaveData s, int today)
        {
            if (s.missionDay == today) return;
            s.missionDay = today;
            s.missionProgress = new int[3]; s.missionClaimed = new bool[3];
        }

        public static void Report(SaveData s, int today, RunResult run)
        {
            Refresh(s, today);
            var m = ForDay(today);
            for (int i = 0; i < 3; i++)
            {
                switch (m[i].Kind)
                {
                    case MissionKind.ReachDepth: s.missionProgress[i] = Mathf.Max(s.missionProgress[i], run.DepthMeters); break;
                    case MissionKind.CollectCoins: s.missionProgress[i] += run.CoinsCollected; break;
                    case MissionKind.UsePowerUps: s.missionProgress[i] += run.PowerUpsCollected; break;
                    default: s.missionProgress[i] += 1; break;
                }
            }
        }

        public static bool IsComplete(SaveData s, int today, int i) => s.missionProgress[i] >= ForDay(today)[i].Target;

        public static int Claim(SaveData s, int today, int i)
        {
            Refresh(s, today);
            if (s.missionClaimed[i] || !IsComplete(s, today, i)) return 0;
            s.missionClaimed[i] = true;
            int r = ForDay(today)[i].RewardCoins; s.coins += r; return r;
        }
    }

    // ------------------------------------------------------------------ leaderboard model (shared by local and online backends)

    [Serializable]
    public sealed class LeaderboardEntry
    {
        public int rank; public string id; public string name; public int score; public int depth; public string equipped_ball; public int level;
    }

    [Serializable]
    public sealed class PublicProfile
    {
        public string id; public string name; public int best_score; public int best_depth; public int level; public int total_runs;
        public string equipped_ball; public string[] owned_balls;
    }

    /// <summary>Season rewards for the weekly board. Cosmetic only: never affects gameplay.</summary>
    public static class SeasonRewards
    {
        public const string Champion = "champion"; // rank 1
        public const string Podium = "podium";     // top 3
        public const string Elite = "elite";       // top 10
        public const string Contender = "contender"; // top 100

        public static string BallForRank(int rank)
        {
            if (rank <= 0) return null;
            if (rank == 1) return Champion;
            if (rank <= 3) return Podium;
            if (rank <= 10) return Elite;
            if (rank <= 100) return Contender;
            return null;
        }

        public static int BonusCoinsForRank(int rank) => rank <= 0 ? 0 : rank == 1 ? 2000 : rank <= 3 ? 1200 : rank <= 10 ? 600 : rank <= 100 ? 250 : 0;
    }
}
