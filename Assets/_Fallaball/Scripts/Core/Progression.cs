using System;
using UnityEngine;

namespace Fallaball.Core
{
    [Serializable]
    public struct RunResult
    {
        public int DepthMeters;
        public int CoinsCollected;
        public int PowerUpsCollected;
        public int Score;
        public int CoinsEarned;
        public int XpEarned;
        public bool NewBestDepth;
        public int PreviousBestDepth;
    }

    public readonly struct LevelProgress
    {
        public readonly int Level;
        public readonly int XpIntoLevel;
        public readonly int XpForNext;
        public readonly int LevelsGained;
        public readonly int RewardCoins;
        public float Fraction => XpForNext <= 0 ? 1f : (float)XpIntoLevel / XpForNext;

        public LevelProgress(int level, int into, int next, int gained, int reward)
        { Level = level; XpIntoLevel = into; XpForNext = next; LevelsGained = gained; RewardCoins = reward; }
    }

    /// <summary>Converts a finished run into coins, XP and score using only EconomyTuning numbers.</summary>
    public sealed class ProgressionService
    {
        private readonly EconomyTuning _e;
        public ProgressionService(EconomyTuning economy) { _e = economy; }

        public int XpForLevel(int level) => Mathf.RoundToInt(_e.levelXpBase * Mathf.Pow(Mathf.Max(1, level), _e.levelXpExponent));

        public RunResult CalculateRun(double depthMeters, int coinsCollected, int powerUps, int previousBestDepth)
        {
            int depth = Mathf.Max(0, (int)depthMeters);
            var r = new RunResult
            {
                DepthMeters = depth,
                CoinsCollected = coinsCollected,
                PowerUpsCollected = powerUps,
                PreviousBestDepth = previousBestDepth,
                Score = depth * _e.scorePerMeter + coinsCollected * _e.scorePerCoin,
                CoinsEarned = coinsCollected * _e.coinsPerCoinPickup + depth / 100 * _e.bonusCoinsPer100m,
                XpEarned = Mathf.RoundToInt(depth / 10f * _e.xpPerTenMeters) + coinsCollected * _e.xpPerCoin,
                NewBestDepth = depth > previousBestDepth && depth > 0
            };
            if (r.NewBestDepth && previousBestDepth > 0) r.CoinsEarned += _e.newBestBonusCoins;
            return r;
        }

        /// <summary>Adds XP, carrying overflow into new levels (capped at maxLevel).</summary>
        public LevelProgress AddXp(int level, int xpIntoLevel, int gained)
        {
            int gainedLevels = 0, reward = 0;
            int xp = xpIntoLevel + Mathf.Max(0, gained);
            while (level < _e.maxLevel && xp >= XpForLevel(level))
            {
                xp -= XpForLevel(level);
                level++;
                gainedLevels++;
                reward += _e.levelRewardCoinsBase + _e.levelRewardCoinsPerLevel * level;
            }
            if (level >= _e.maxLevel) xp = 0;
            return new LevelProgress(level, xp, level >= _e.maxLevel ? 0 : XpForLevel(level), gainedLevels, reward);
        }
    }
}
