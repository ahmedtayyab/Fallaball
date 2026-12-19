using Fallaball.Core;
using NUnit.Framework;

namespace Fallaball.Tests
{
    public class PowerUpRulesTests
    {
        private static PowerUpState New() => new PowerUpState(new PowerUpTuning());

        [Test] public void NoProtection_HitIsFatal() => Assert.AreEqual(HitOutcome.Fatal, New().ResolveHit());

        [Test]
        public void Shield_AbsorbsExactlyOneHit_ThenGrace()
        {
            var p = New(); p.Collect(PowerUpKind.Shield);
            Assert.AreEqual(HitOutcome.ShieldConsumed, p.ResolveHit());
            Assert.AreEqual(HitOutcome.Ignored, p.ResolveHit());      // grace window
            p.Tick(1f);
            Assert.AreEqual(HitOutcome.Fatal, p.ResolveHit());
        }

        [Test]
        public void ResolutionOrder_ShieldBeforeSecondChance()
        {
            var p = New(); p.Collect(PowerUpKind.SecondChance); p.Collect(PowerUpKind.Shield);
            Assert.AreEqual(HitOutcome.ShieldConsumed, p.ResolveHit());
            p.Tick(1f);
            Assert.AreEqual(HitOutcome.SecondChanceUsed, p.ResolveHit());
        }

        [Test]
        public void SecondChance_OnlyOncePerRun_AndCannotStack()
        {
            var p = New();
            Assert.IsTrue(p.Collect(PowerUpKind.SecondChance));
            Assert.IsFalse(p.Collect(PowerUpKind.SecondChance));
            Assert.AreEqual(HitOutcome.SecondChanceUsed, p.ResolveHit());
            p.Tick(5f);
            Assert.IsFalse(p.Collect(PowerUpKind.SecondChance));
            Assert.AreEqual(HitOutcome.Fatal, p.ResolveHit());
        }

        [Test]
        public void Overdrive_IgnoresHits_ExpiresWithGrace_AndRefreshesInsteadOfStacking()
        {
            var t = new PowerUpTuning();
            var p = new PowerUpState(t);
            p.Collect(PowerUpKind.Overdrive);
            p.Tick(1f);
            Assert.AreEqual(HitOutcome.Ignored, p.ResolveHit());
            p.Collect(PowerUpKind.Overdrive);
            Assert.AreEqual(t.overdriveDuration, p.OverdriveRemaining, 1e-4f);
            p.Tick(t.overdriveDuration + 0.01f);
            Assert.IsFalse(p.IsOverdrive);
            Assert.IsTrue(p.IsInvulnerable);                          // post-Overdrive grace
            p.Tick(t.graceAfterOverdrive + 0.01f);
            Assert.AreEqual(HitOutcome.Fatal, p.ResolveHit());
        }

        [Test]
        public void ShieldTimer_IsFrozenDuringOverdrive()
        {
            var p = New(); p.Collect(PowerUpKind.Shield); p.Collect(PowerUpKind.Overdrive);
            float before = p.ShieldRemaining;
            p.Tick(2f);
            Assert.AreEqual(before, p.ShieldRemaining, 1e-4f);
        }

        [Test]
        public void SpeedMultiplier_RampsSmoothly_NeverExceedsPeak()
        {
            var t = new PowerUpTuning(); var p = new PowerUpState(t);
            Assert.AreEqual(1f, p.SpeedMultiplier());
            p.Collect(PowerUpKind.Overdrive);
            float last = 1f;
            for (int i = 0; i < 100; i++)
            {
                p.Tick(0.05f);
                float m = p.SpeedMultiplier();
                Assert.LessOrEqual(m, t.overdriveSpeedMultiplier + 1e-4f);
                Assert.GreaterOrEqual(m, 1f);
                Assert.Less(System.Math.Abs(m - last), 0.35f, "no sudden jump");
                last = m;
            }
        }
    }

    public class ProgressionTests
    {
        private static ProgressionService New() => new ProgressionService(new EconomyTuning());

        [Test]
        public void RunRewards_FollowConfig()
        {
            var e = new EconomyTuning();
            var r = New().CalculateRun(1234.7, 40, 2, 500);
            Assert.AreEqual(1234, r.DepthMeters);
            Assert.AreEqual(1234 * e.scorePerMeter + 40 * e.scorePerCoin, r.Score);
            Assert.AreEqual(40 * e.coinsPerCoinPickup + 12 * e.bonusCoinsPer100m + e.newBestBonusCoins, r.CoinsEarned);
            Assert.IsTrue(r.NewBestDepth);
        }

        [Test] public void FirstRun_IsNotCelebratedAsRecordBonus()
        {
            var r = New().CalculateRun(300, 10, 0, 0);
            Assert.IsTrue(r.NewBestDepth);
            Assert.AreEqual(10 + 6, r.CoinsEarned); // no new-best bonus for the very first run
        }

        [Test]
        public void LevelUps_CarryOverflow_AndPayRewards()
        {
            var p = New();
            int need1 = p.XpForLevel(1);
            var res = p.AddXp(1, 0, need1 + 10);
            Assert.AreEqual(2, res.Level);
            Assert.AreEqual(10, res.XpIntoLevel);
            Assert.AreEqual(1, res.LevelsGained);
            Assert.Greater(res.RewardCoins, 0);
        }

        [Test]
        public void LevelCurve_IsMonotonic_AndCappedAtMaxLevel()
        {
            var p = New();
            for (int l = 1; l < 100; l++) Assert.Greater(p.XpForLevel(l + 1), p.XpForLevel(l));
            var capped = p.AddXp(100, 0, 1_000_000);
            Assert.AreEqual(100, capped.Level);
        }
    }

    public class AtmosphereTests
    {
        [Test]
        public void Deterministic_ForSameSeed_AndContinuous()
        {
            var a = new AtmosphereModel(new AtmosphereTuning(), 5);
            var b = new AtmosphereModel(new AtmosphereTuning(), 5);
            AtmosphereState prev = a.Evaluate(0);
            for (float t = 0; t < 900; t += 0.5f)
            {
                var sa = a.Evaluate(t); var sb = b.Evaluate(t);
                Assert.AreEqual(sa.SkyTop, sb.SkyTop);
                Assert.AreEqual(sa.Weather, sb.Weather);
                Assert.Less(UnityEngine.Mathf.Abs(sa.Fog - prev.Fog), 0.05f, "fog must fade, not pop");
                Assert.Less(UnityEngine.Mathf.Abs(sa.Rain - prev.Rain), 0.12f);
                prev = sa;
            }
        }

        [Test]
        public void Fog_NeverExceedsCap_AndOpeningIsClear()
        {
            var tun = new AtmosphereTuning();
            var m = new AtmosphereModel(tun, 11);
            Assert.AreEqual(WeatherKind.Clear, m.Evaluate(5f).Weather);
            for (float t = 0; t < 5000; t += 1f) Assert.LessOrEqual(m.Evaluate(t).Fog, tun.maxFog + 1e-4f);
        }

        [Test]
        public void ForcedOverrides_Work()
        {
            var m = new AtmosphereModel(new AtmosphereTuning(), 1) { ForcedTime = TimeOfDay.Night, ForcedWeather = WeatherKind.Aurora };
            var s = m.Evaluate(123f);
            Assert.AreEqual(TimeOfDay.Night, s.Time);
            Assert.Greater(s.Aurora, 0.9f);
        }
    }

    public class SaveTests
    {
        [Test]
        public void RoundTrip_PreservesData()
        {
            var store = new MemorySaveStore();
            var s = new SaveService(store);
            s.Data.coins = 321; s.Data.bestDepth = 999; s.Data.ownedBalls.Add("watermelon");
            s.Save();
            var s2 = new SaveService(store); s2.Load();
            Assert.AreEqual(321, s2.Data.coins);
            Assert.AreEqual(999, s2.Data.bestDepth);
            CollectionAssert.Contains(s2.Data.ownedBalls, "watermelon");
        }

        [Test]
        public void CorruptMain_FallsBackToBackup()
        {
            var store = new MemorySaveStore();
            var s = new SaveService(store);
            s.Data.coins = 10; s.Save();
            s.Data.coins = 20; s.Save();           // main=20, backup=10
            store.Main = store.Main.Replace("20", "99"); // tamper → hash mismatch
            var s2 = new SaveService(store); s2.Load();
            Assert.IsTrue(s2.RecoveredFromCorruption);
            Assert.AreEqual(10, s2.Data.coins);
        }

        [Test]
        public void Garbage_YieldsFreshProfile()
        {
            var store = new MemorySaveStore { Main = "{not json" };
            var s = new SaveService(store); s.Load();
            Assert.AreEqual(0, s.Data.coins);
            Assert.AreEqual("signature", s.Data.equippedBall);
        }

        [Test]
        public void Migration_FillsMissingFieldsFromOldVersion()
        {
            var old = new SaveData { version = 0, ownedBalls = null, settings = null, equippedBall = "" };
            var m = SaveMigrator.Migrate(old);
            Assert.AreEqual(SaveData.CurrentVersion, m.version);
            Assert.IsNotNull(m.settings);
            CollectionAssert.Contains(m.ownedBalls, "signature");
        }

        [Test]
        public void FileStore_WritesAtomically_AndKeepsBackup()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fallaball_test_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var s = new SaveService(new FileSaveStore(dir));
                s.Data.coins = 5; s.Save(); s.Data.coins = 6; s.Save();
                Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(dir, "save.json.bak")));
                Assert.IsFalse(System.IO.File.Exists(System.IO.Path.Combine(dir, "save.json.tmp")));
                var s2 = new SaveService(new FileSaveStore(dir)); s2.Load();
                Assert.AreEqual(6, s2.Data.coins);
            }
            finally { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); }
        }
    }
}
