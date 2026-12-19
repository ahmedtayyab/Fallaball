using System;
using UnityEngine;

namespace Fallaball.Core
{
    /// <summary>All gameplay numbers live here so designers can tune them in the GameConfig asset without touching code.</summary>
    [Serializable]
    public sealed class GameTuning
    {
        public MovementTuning movement = new MovementTuning();
        public DifficultyTuning difficulty = new DifficultyTuning();
        public WorldTuning world = new WorldTuning();
        public PowerUpTuning powerUps = new PowerUpTuning();
        public EconomyTuning economy = new EconomyTuning();
        public AtmosphereTuning atmosphere = new AtmosphereTuning();

        public static GameTuning CreateDefault() => new GameTuning();
    }

    [Serializable]
    public sealed class MovementTuning
    {
        [Tooltip("Half of the playable width in world units.")] public float fieldHalfWidth = 3.6f;
        public float ballRadius = 0.5f;
        [Tooltip("Collision circle is this fraction of the visual radius, so hits feel fair.")] [Range(0.6f, 1f)] public float hitboxForgiveness = 0.86f;
        public float maxLateralSpeed = 11f;
        [Tooltip("Time constant (seconds) of the critically damped follow towards the finger target.")] public float steerSmoothTime = 0.05f;
        [Tooltip("How far the ball moves for a full-screen-width drag, as a multiple of the field width.")] public float dragGain = 1.35f;
        public float fixedStep = 1f / 120f;
    }

    [Serializable]
    public sealed class DifficultyTuning
    {
        public float startFallSpeed = 7f;
        public float maxFallSpeed = 20f;
        [Tooltip("Depth (m) at which difficulty reaches 1.")] public float depthForMax = 3000f;
        [Tooltip("Ball diameter multiplier that is always guaranteed free: gap never shrinks below this.")] public float minPassMultiplier = 2.4f;
        public float startGapWidth = 4.8f;
        public float startRowSpacing = 8f;
        public float minRowSpacing = 6f;
        [Tooltip("Safety margin on how far the ball can travel sideways between rows (0-1).")] [Range(0.3f, 1f)] public float lateralSafety = 0.65f;
        public float startGraceMeters = 45f;
        public float relaxedEveryMeters = 420f;
        public float relaxedLengthMeters = 70f;
        public float moverUnlockDepth = 120f;
        public float rotorUnlockDepth = 300f;
        public float gateUnlockDepth = 520f;
        public float breakableUnlockDepth = 250f;
    }

    [Serializable]
    public sealed class WorldTuning
    {
        public int chunksAhead = 4;
        public int chunksBehind = 1;
        [Tooltip("When the ball is this far from the origin on Y, the world is shifted back to keep float precision.")] public float floatingOriginThreshold = 2000f;
        public float unitsPerMeter = 1f;
        public float powerUpChancePerChunk = 0.22f;
    }

    [Serializable]
    public sealed class PowerUpTuning
    {
        public float overdriveDuration = 5f;
        public float overdriveSpeedMultiplier = 2.2f;
        public float overdriveRampIn = 0.35f;
        public float overdriveRampOut = 0.6f;
        public float graceAfterOverdrive = 0.75f;
        public float shieldDuration = 8.4f;
        public float graceAfterShield = 0.75f;
        public float secondChanceInvulnerable = 2f;
        public float overdriveWeight = 0.3f;
        public float shieldWeight = 0.55f;
        public float secondChanceWeight = 0.08f;
    }

    [Serializable]
    public sealed class EconomyTuning
    {
        public int scorePerMeter = 1;
        public int scorePerCoin = 5;
        public int coinsPerCoinPickup = 1;
        public int bonusCoinsPer100m = 2;
        public float xpPerTenMeters = 1f;
        public int xpPerCoin = 1;
        public int levelXpBase = 100;
        public float levelXpExponent = 1.35f;
        public int levelRewardCoinsBase = 50;
        public int levelRewardCoinsPerLevel = 10;
        public int newBestBonusCoins = 25;
        public int startingCoins = 0;
        public int maxLevel = 100;
    }
}
