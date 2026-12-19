using System;
using UnityEngine;

namespace Fallaball.Core
{
    /// <summary>Pure functions mapping depth (metres) to speed, gap size and unlocked hazards.</summary>
    public sealed class DifficultyModel
    {
        private readonly GameTuning _t;

        public DifficultyModel(GameTuning tuning) { _t = tuning; }

        public float Difficulty01(double depth) => Mathf.Clamp01((float)(depth / _t.difficulty.depthForMax));

        /// <summary>Steady, linear speed-up from the first metre: the player can feel the run getting faster the whole way down.</summary>
        public float FallSpeed(double depth) =>
            Mathf.Lerp(_t.difficulty.startFallSpeed, _t.difficulty.maxFallSpeed, Difficulty01(depth));

        public float MinPassWidth => _t.movement.ballRadius * 2f * _t.difficulty.minPassMultiplier;

        public float GapWidth(double depth) =>
            Mathf.Max(MinPassWidth, Mathf.Lerp(_t.difficulty.startGapWidth, MinPassWidth, Difficulty01(depth)));

        public float RowSpacing(double depth) =>
            Mathf.Lerp(_t.difficulty.startRowSpacing, _t.difficulty.minRowSpacing, Difficulty01(depth));

        /// <summary>Breather sections (coin ribbons, wide gaps): the opening grace period and then one every N metres.</summary>
        public bool IsRelaxed(double depth)
        {
            var d = _t.difficulty;
            if (depth < d.startGraceMeters) return true;
            double into = depth % d.relaxedEveryMeters;
            return into > d.relaxedEveryMeters - d.relaxedLengthMeters;
        }

        public bool IsUnlocked(ObstacleKind kind, double depth)
        {
            var d = _t.difficulty;
            switch (kind)
            {
                case ObstacleKind.Mover: return depth >= d.moverUnlockDepth;
                case ObstacleKind.Rotor: return depth >= d.rotorUnlockDepth;
                case ObstacleKind.Gate: return depth >= d.gateUnlockDepth;
                case ObstacleKind.Breakable: return depth >= d.breakableUnlockDepth;
                default: return true;
            }
        }

        /// <summary>Furthest the ball can drift sideways while falling dy world units, with a safety margin.</summary>
        public float MaxTravel(float dy, double depth) =>
            _t.movement.maxLateralSpeed * dy / FallSpeed(depth) * _t.difficulty.lateralSafety;
    }
}
