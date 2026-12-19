using Fallaball.Core;
using NUnit.Framework;

namespace Fallaball.Tests
{
    public class EngagementTests
    {
        [Test] public void RankTiersFollowThresholds()
        {
            Assert.AreEqual("Bronze", Ranks.NameOf(0)); Assert.AreEqual("Silver", Ranks.NameOf(1500));
            Assert.AreEqual("Legend", Ranks.NameOf(999999)); Assert.AreEqual(1f, Ranks.Progress(999999));
            Assert.AreEqual(0.5f, Ranks.Progress(2750), 0.001f);
        }

        [Test] public void DailyStreakGrowsAndResetsAfterMissedDay()
        {
            var s = new SaveData();
            Assert.AreEqual(50, DailyRewards.Claim(s, 100));
            Assert.AreEqual(0, DailyRewards.Claim(s, 100), "cannot claim twice a day");
            Assert.AreEqual(75, DailyRewards.Claim(s, 101));
            Assert.AreEqual(100, DailyRewards.Claim(s, 102));
            Assert.AreEqual(3, s.loginStreak);
            Assert.AreEqual(50, DailyRewards.Claim(s, 105), "missed days restart the cycle");
            Assert.AreEqual(1, s.loginStreak);
        }

        [Test] public void StreakWrapsAfterSevenDays()
        {
            var s = new SaveData(); int total = 0;
            for (int d = 0; d < 8; d++) total += DailyRewards.Claim(s, 200 + d);
            Assert.AreEqual(50 + 75 + 100 + 150 + 200 + 300 + 500 + 50, total);
        }

        [Test] public void MissionsAreDeterministicAndClaimOnce()
        {
            var a = Missions.ForDay(500); var b = Missions.ForDay(500);
            for (int i = 0; i < 3; i++) Assert.AreEqual(a[i].Target, b[i].Target);
            var s = new SaveData();
            Missions.Report(s, 500, new RunResult { DepthMeters = 5000, CoinsCollected = 500, PowerUpsCollected = 20 });
            for (int i = 0; i < 3; i++) Assert.IsTrue(Missions.IsComplete(s, 500, i));
            int c0 = s.coins;
            Assert.Greater(Missions.Claim(s, 500, 0), 0);
            Assert.AreEqual(0, Missions.Claim(s, 500, 0));
            Assert.Greater(s.coins, c0);
            Missions.Refresh(s, 501);
            Assert.AreEqual(0, s.missionProgress[0]);
        }

        [Test] public void SeasonRewardsByRank()
        {
            Assert.AreEqual("champion", SeasonRewards.BallForRank(1)); Assert.AreEqual("podium", SeasonRewards.BallForRank(3));
            Assert.AreEqual("elite", SeasonRewards.BallForRank(10)); Assert.AreEqual("contender", SeasonRewards.BallForRank(100));
            Assert.IsNull(SeasonRewards.BallForRank(101)); Assert.IsNull(SeasonRewards.BallForRank(0));
        }

        [Test] public void OldSaveMigratesToV2()
        {
            var s = new SaveData { version = 1, missionProgress = null, claimedSeasons = null };
            var m = SaveMigrator.Migrate(s);
            Assert.AreEqual(SaveData.CurrentVersion, m.version); Assert.AreEqual(3, m.missionProgress.Length); Assert.IsNotNull(m.claimedSeasons);
        }
    }
}
