using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Fallaball.Core
{
    [Serializable]
    public sealed class SettingsData
    {
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.85f;
        public bool haptics = true;
        public bool voiceOvers = true;
        public bool reduceEffects;
        public bool reduceShake;
        public float sensitivity = 1f;
        /// <summary>0 = Automatic, 1 = Low, 2 = High.</summary>
        public int graphicsTier;
        public bool notifications = true;
        /// <summary>30 or 60 (120 only offered if the device sustains it).</summary>
        public int targetFps = 60;
    }

    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public int coins;
        public int level = 1;
        public int xpIntoLevel;
        public int bestDepth;
        public int bestScore;
        public int totalRuns;
        public int totalCoinsCollected;
        public bool tutorialDone;
        public string equippedBall = "signature";
        public List<string> ownedBalls = new List<string> { "signature" };
        public List<string> seenBiomes = new List<string> { "sky_gardens" };
        public SettingsData settings = new SettingsData();

        // ---- v2: profile, rewards, missions
        public string playerId = "";
        public string playerSecret = "";
        public string playerName = "";
        public int lastClaimDay = -1;
        public int loginStreak;
        public int missionDay = -1;
        public int[] missionProgress = new int[3];
        public bool[] missionClaimed = new bool[3];
        public List<string> claimedSeasons = new List<string>();
        public List<string> achievements = new List<string>();
        public int totalPowerUps;
        public long lastRunUtcTicks;
        public bool askedNotifications;
        public bool bestSynced;
        public bool profileDone;
        public bool googleLinked;
        public bool signedOut; // logged out of Google here: the account's progress wins at the next sign-in
        public string lastSeenVersion = "";
    }

    /// <summary>Upgrades older saves step by step. Add one case per version bump.</summary>
    public static class SaveMigrator
    {
        public static SaveData Migrate(SaveData data)
        {
            if (data == null) return new SaveData();
            if (data.ownedBalls == null || data.ownedBalls.Count == 0) data.ownedBalls = new List<string> { "signature" };
            if (data.settings == null) data.settings = new SettingsData();
            if (data.seenBiomes == null) data.seenBiomes = new List<string> { "sky_gardens" };
            if (string.IsNullOrEmpty(data.equippedBall)) data.equippedBall = "signature";
            if (data.level < 1) data.level = 1;
            // version 1 -> 2: profile/missions fields default sensibly; make sure arrays exist after old saves load.
            if (data.missionProgress == null || data.missionProgress.Length != 3) data.missionProgress = new int[3];
            if (data.missionClaimed == null || data.missionClaimed.Length != 3) data.missionClaimed = new bool[3];
            if (data.claimedSeasons == null) data.claimedSeasons = new List<string>();
            if (data.achievements == null) data.achievements = new List<string>();
            if (data.playerId == null) data.playerId = "";
            if (data.playerSecret == null) data.playerSecret = "";
            if (data.playerName == null) data.playerName = "";
            // version 0 -> 1: fields above were added; nothing else to transform yet.
            data.version = SaveData.CurrentVersion;
            return data;
        }
    }

    [Serializable]
    internal sealed class SaveEnvelope
    {
        public string payload;
        public string hash;
    }

    public interface ISaveStore
    {
        string ReadMain();
        string ReadBackup();
        void Write(string text);
    }

    /// <summary>Atomic file store: write temp → replace main (previous main becomes .bak). A crash mid-write never destroys the old save.</summary>
    public sealed class FileSaveStore : ISaveStore
    {
        private readonly string _main, _tmp, _bak;

        public FileSaveStore(string directory, string fileName = "save.json")
        {
            Directory.CreateDirectory(directory);
            _main = Path.Combine(directory, fileName);
            _tmp = _main + ".tmp";
            _bak = _main + ".bak";
        }

        public string ReadMain() => File.Exists(_main) ? File.ReadAllText(_main) : null;
        public string ReadBackup() => File.Exists(_bak) ? File.ReadAllText(_bak) : null;

        public void Write(string text)
        {
            File.WriteAllText(_tmp, text);
            if (File.Exists(_main)) File.Replace(_tmp, _main, _bak);
            else File.Move(_tmp, _main);
        }
    }

    public sealed class MemorySaveStore : ISaveStore
    {
        public string Main, Backup;
        public string ReadMain() => Main;
        public string ReadBackup() => Backup;
        public void Write(string text) { Backup = Main; Main = text; }
    }

    public sealed class SaveService
    {
        private readonly ISaveStore _store;
        public SaveData Data { get; private set; } = new SaveData();
        /// <summary>True if the main file was unreadable and the backup (or a fresh profile) was used.</summary>
        public bool RecoveredFromCorruption { get; private set; }

        public SaveService(ISaveStore store) { _store = store; }

        public void Load()
        {
            RecoveredFromCorruption = false;
            if (TryParse(_store.ReadMain(), out var data)) { Data = SaveMigrator.Migrate(data); return; }
            if (_store.ReadMain() != null) RecoveredFromCorruption = true;
            if (TryParse(_store.ReadBackup(), out data)) { Data = SaveMigrator.Migrate(data); RecoveredFromCorruption = true; return; }
            Data = new SaveData();
        }

        public void Save() => _store.Write(Serialize(Data));

        public static string Serialize(SaveData data)
        {
            string payload = JsonUtility.ToJson(data);
            return JsonUtility.ToJson(new SaveEnvelope { payload = payload, hash = Hash(payload) });
        }

        private static bool TryParse(string text, out SaveData data)
        {
            data = null;
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                var env = JsonUtility.FromJson<SaveEnvelope>(text);
                if (env == null || string.IsNullOrEmpty(env.payload)) return false;
                if (env.hash != null && env.hash != Hash(env.payload)) return false; // corrupted or hand-edited
                data = JsonUtility.FromJson<SaveData>(env.payload);
                return data != null;
            }
            catch (Exception) { return false; }
        }

        private static string Hash(string s)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
