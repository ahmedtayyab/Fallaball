using System;
using UnityEngine;

namespace Fallaball.Core
{
    public enum HitOutcome { Ignored, ShieldConsumed, SecondChanceUsed, Fatal }

    /// <summary>
    /// Pure rules for power-ups. Damage resolution order is fixed:
    /// invulnerable (Overdrive / grace) → Shield → Second Chance → death.
    /// Shield time is frozen while Overdrive is active so the player never loses it for free.
    /// </summary>
    public sealed class PowerUpState
    {
        private readonly PowerUpTuning _t;

        public float OverdriveRemaining { get; private set; }
        public float OverdriveElapsed { get; private set; }
        public float ShieldRemaining { get; private set; }
        public float GraceRemaining { get; private set; }
        public bool SecondChanceHeld { get; private set; }
        public bool SecondChanceUsedThisRun { get; private set; }

        public bool IsOverdrive => OverdriveRemaining > 0f;
        public bool HasShield => ShieldRemaining > 0f;
        public bool IsInvulnerable => IsOverdrive || GraceRemaining > 0f;

        /// <summary>Raised when an effect ends (Overdrive timeout, Shield timeout).</summary>
        public event Action<PowerUpKind> Expired;

        public PowerUpState(PowerUpTuning tuning) { _t = tuning; }

        /// <summary>Returns false if the pickup was refused (e.g. a second Second Chance).</summary>
        public bool Collect(PowerUpKind kind)
        {
            switch (kind)
            {
                case PowerUpKind.Overdrive:
                    OverdriveRemaining = _t.overdriveDuration; // refresh, never stack the multiplier
                    OverdriveElapsed = 0f;
                    return true;
                case PowerUpKind.Shield:
                    ShieldRemaining = _t.shieldDuration;
                    return true;
                case PowerUpKind.SecondChance:
                    if (SecondChanceHeld || SecondChanceUsedThisRun) return false;
                    SecondChanceHeld = true;
                    return true;
                default:
                    return false;
            }
        }

        public void Tick(float dt)
        {
            if (GraceRemaining > 0f) GraceRemaining = Mathf.Max(0f, GraceRemaining - dt);

            if (OverdriveRemaining > 0f)
            {
                OverdriveElapsed += dt;
                OverdriveRemaining -= dt;
                if (OverdriveRemaining <= 0f)
                {
                    OverdriveRemaining = 0f;
                    GraceRemaining = Mathf.Max(GraceRemaining, _t.graceAfterOverdrive);
                    Expired?.Invoke(PowerUpKind.Overdrive);
                }
            }
            else if (ShieldRemaining > 0f)
            {
                ShieldRemaining -= dt;
                if (ShieldRemaining <= 0f)
                {
                    ShieldRemaining = 0f;
                    Expired?.Invoke(PowerUpKind.Shield);
                }
            }
        }

        public HitOutcome ResolveHit()
        {
            if (IsInvulnerable) return HitOutcome.Ignored;
            if (HasShield)
            {
                ShieldRemaining = 0f;
                GraceRemaining = _t.graceAfterShield;
                return HitOutcome.ShieldConsumed;
            }
            if (SecondChanceHeld && !SecondChanceUsedThisRun)
            {
                SecondChanceHeld = false;
                SecondChanceUsedThisRun = true;
                GraceRemaining = _t.secondChanceInvulnerable;
                return HitOutcome.SecondChanceUsed;
            }
            return HitOutcome.Fatal;
        }

        /// <summary>Fall-speed multiplier with eased ramp in and out so Overdrive never snaps.</summary>
        public float SpeedMultiplier()
        {
            if (!IsOverdrive) return 1f;
            float peak = _t.overdriveSpeedMultiplier;
            float rampIn = Mathf.Clamp01(OverdriveElapsed / Mathf.Max(0.01f, _t.overdriveRampIn));
            float rampOut = Mathf.Clamp01(OverdriveRemaining / Mathf.Max(0.01f, _t.overdriveRampOut));
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(rampIn, rampOut));
            return Mathf.Lerp(1f, peak, k);
        }
    }
}
