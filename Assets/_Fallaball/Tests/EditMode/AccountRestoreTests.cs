using Fallaball.Core;
using NUnit.Framework;
using UnityEngine;

namespace Fallaball.Tests
{
    public sealed class AccountRestoreTests
    {
        private static string Cloud(int runs, int coins) =>
            JsonUtility.ToJson(new SaveData { totalRuns = runs, coins = coins, playerId = "", playerSecret = "" });

        [Test]
        public void FreshInstallTakesTheOnlineProgressButKeepsItsSecretAndSettings()
        {
            var local = new SaveData { playerId = "new", playerSecret = "mine" };
            local.settings.haptics = false;
            Assert.IsTrue(AccountRestore.Apply(local, "old", "Ace", Cloud(20, 500)));
            Assert.AreEqual(500, local.coins);
            Assert.AreEqual("old", local.playerId);
            Assert.AreEqual("mine", local.playerSecret);
            Assert.AreEqual("Ace", local.playerName);
            Assert.IsFalse(local.settings.haptics);
            Assert.IsTrue(local.googleLinked && local.profileDone);
        }

        [Test]
        public void MoreLocalRunsAreNotOverwritten()
        {
            var local = new SaveData { totalRuns = 30, coins = 900 };
            Assert.IsFalse(AccountRestore.Apply(local, "old", "Ace", Cloud(2, 10)));
            Assert.AreEqual(900, local.coins);
            Assert.AreEqual("old", local.playerId);
        }

        [Test]
        public void MissingOrBrokenCloudSaveKeepsLocalProgress()
        {
            var local = new SaveData { coins = 7 };
            Assert.IsFalse(AccountRestore.Apply(local, "old", "Ace", ""));
            Assert.IsFalse(AccountRestore.Apply(local, "old", "Ace", "not json"));
            Assert.AreEqual(7, local.coins);
        }

        [Test]
        public void LogOutStartsFreshButKeepsDeviceSettings()
        {
            var local = new SaveData { coins = 500, totalRuns = 12, playerId = "a", playerSecret = "s", googleLinked = true, profileDone = true, tutorialDone = true };
            var settings = local.settings;
            settings.haptics = false;
            AccountRestore.SignOut(local);
            Assert.AreEqual(0, local.coins);
            Assert.AreEqual("", local.playerId);
            Assert.AreEqual("", local.playerSecret);
            Assert.IsFalse(local.googleLinked || local.profileDone);
            Assert.IsTrue(local.tutorialDone && local.signedOut);
            Assert.AreSame(settings, local.settings);
            Assert.IsFalse(local.settings.haptics);
        }

        [Test]
        public void SigningBackInAfterLogOutBeatsAGuestWithMoreRuns()
        {
            var local = new SaveData { totalRuns = 30, coins = 9, signedOut = true };
            Assert.IsTrue(AccountRestore.Apply(local, "old", "Ace", Cloud(2, 500)));
            Assert.AreEqual(500, local.coins);
            Assert.IsFalse(local.signedOut);
        }
    }
}
