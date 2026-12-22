using UnityEngine;

namespace Fallaball.Core
{
    /// <summary>Applies the account found at Google sign-in to the local save.</summary>
    public static class AccountRestore
    {
        /// <summary>
        /// This device takes over player <paramref name="id"/> and keeps its own secret. The online progress replaces the
        /// local one unless the local one has more runs (after a log out it always
        /// replaces it, so a guest played in between never overwrites the account). Settings always stay as they are on this device.
        /// Returns true when the online progress was applied.
        /// </summary>
        public static void SignOut(SaveData local)
        {
            var settings = local.settings;
            string settingsJson = JsonUtility.ToJson(settings), seen = local.lastSeenVersion;
            bool tutorial = local.tutorialDone, asked = local.askedNotifications;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new SaveData()), local);
            JsonUtility.FromJsonOverwrite(settingsJson, settings);
            local.settings = settings; // same object: others hold on to it
            local.lastSeenVersion = seen; local.tutorialDone = tutorial; local.askedNotifications = asked;
            local.signedOut = true;
        }

        public static bool Apply(SaveData local, string id, string name, string cloudJson)
        {
            SaveData cloud = null;
            if (!string.IsNullOrEmpty(cloudJson)) { try { cloud = JsonUtility.FromJson<SaveData>(cloudJson); } catch (System.ArgumentException) { cloud = null; } }
            bool useCloud = cloud != null && (local.signedOut || cloud.totalRuns >= local.totalRuns);
            if (useCloud)
            {
                string secret = local.playerSecret;
                string settings = JsonUtility.ToJson(local.settings); // overwrite changes the object in place
                JsonUtility.FromJsonOverwrite(cloudJson, local);
                SaveMigrator.Migrate(local);
                local.playerSecret = secret; local.settings = JsonUtility.FromJson<SettingsData>(settings);
            }
            local.playerId = id; local.playerName = name;
            local.googleLinked = true; local.profileDone = true; local.signedOut = false;
            return useCloud;
        }
    }
}
