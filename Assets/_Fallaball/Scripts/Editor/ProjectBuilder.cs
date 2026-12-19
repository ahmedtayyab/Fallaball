using System;
using System.Collections.Generic;
using System.IO;
using Fallaball.Core;
using Fallaball.Game;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

namespace Fallaball.EditorTools
{
    /// <summary>
    /// One-click, repeatable project setup: TMP resources, fonts, URP assets, ball catalogue, GameConfig, scene and Player Settings.
    /// Run from the menu (Fallaball ▸ Build ▸ ...) or headless: Unity -batchmode -executeMethod Fallaball.EditorTools.ProjectBuilder.SetupAll
    /// The result is committed to git; re-running is safe (assets are updated in place).
    /// </summary>
    public static class ProjectBuilder
    {
        private const string Root = "Assets/_Fallaball";
        private const string ScenePath = Root + "/Scenes/Main.unity";
        private const string ConfigPath = Root + "/Resources/GameConfig.asset";

        [MenuItem("Fallaball/Build/Setup All")]
        public static void SetupAll()
        {
            Directory.CreateDirectory(Root + "/Resources"); Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Data/Balls"); Directory.CreateDirectory(Root + "/Settings"); Directory.CreateDirectory(Root + "/Art/FontAssets");
            ImportTmpEssentials();
            AssetDatabase.Refresh();
            var heading = CreateFontAsset("Baloo2", "Heading");
            var body = heading; // one family (Baloo 2); Nunito was dropped: its default variable instance is too light for small UI text
            var cfg = CreateConfig(heading, body);
            ConfigureRenderPipeline();
            ConfigurePlayerSettings();
            CreateScene();
            AssetDatabase.SaveAssets();
            Debug.Log("Fallaball: setup complete. Balls=" + cfg.balls.Length);
        }

        // ------------------------------------------------------------------ TMP

        /// <summary>Stage 1 (headless): imports the TMP essential resources, then exits. Run before SetupAll on a fresh clone.</summary>
        public static void ImportTmpOnly()
        {
            if (Directory.Exists("Assets/TextMesh Pro/Resources")) { EditorApplication.Exit(0); return; }
            AssetDatabase.importPackageCompleted += _ => EditorApplication.Exit(0);
            AssetDatabase.importPackageFailed += (_, e) => { Debug.LogError(e); EditorApplication.Exit(2); };
            ImportTmpEssentials();
        }

        private static void ImportTmpEssentials()
        {
            if (Directory.Exists("Assets/TextMesh Pro/Resources")) return;
            var guids = AssetDatabase.FindAssets("TMP Essential Resources");
            string pkg = null;
            foreach (var g in guids) { var p = AssetDatabase.GUIDToAssetPath(g); if (p.EndsWith(".unitypackage")) pkg = p; }
            if (pkg == null) pkg = Path.GetFullPath(Directory.GetDirectories("Library/PackageCache", "com.unity.ugui@*")[0] + "/Package Resources/TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(pkg, false);
            AssetDatabase.Refresh();
        }

        private static TMP_FontAsset CreateFontAsset(string fontName, string label)
        {
            string assetPath = Root + "/Art/FontAssets/" + fontName + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;
            var font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/Fonts/" + fontName + ".ttf");
            if (font == null) throw new Exception("Font missing: " + fontName);
            var fa = TMP_FontAsset.CreateFontAsset(font, 96, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = fontName + " SDF";
            AssetDatabase.CreateAsset(fa, assetPath);
            // pre-bake the characters the game uses so there is no glyph-generation hitch on the first frame
            string chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~•·–—";
            fa.TryAddCharacters(chars, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("Font " + fontName + " missing chars: " + missing);
            for (int i = 0; i < fa.atlasTextures.Length; i++)
            {
                fa.atlasTextures[i].name = fontName + " Atlas" + i;
                if (!AssetDatabase.Contains(fa.atlasTextures[i])) AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa);
            }
            fa.material.name = fontName + " Material";
            if (!AssetDatabase.Contains(fa.material)) AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        // ------------------------------------------------------------------ catalogue + config

        private struct BallSpec
        {
            public string id, name, trailName; public Rarity rarity; public UnlockKind kind; public int value;
            public bool prem; public BallEffect fx, fx2; public TrailStyle style; public BallAccessory acc; public SkinSound snd; public string glowHex, trail2Hex; public float pulse, spec, glint; public int rl, rd, rc, rp, rr;
            public string baseHex, accentHex, trailHex; public BallPattern pattern;
        }

        private static BallEffect EffectFor(string id)
        {
            switch (id)
            {
                case "candy": return BallEffect.Bubbles;
                case "court": return BallEffect.Embers;
                case "panda": return BallEffect.Snow;
                case "disco": return BallEffect.Glitter;
                case "astro": return BallEffect.Stars;
                case "sunset": return BallEffect.Flame;
                case "nova": return BallEffect.Explosive;
                case "lava": return BallEffect.Explosive;
                case "aurora": return BallEffect.Rainbow;
                case "frost": return BallEffect.Snow;
                case "crystal": return BallEffect.Glitter;
                case "contender": return BallEffect.Stars;
                case "elite": return BallEffect.Lightning;
                case "podium": return BallEffect.Stars;
                case "champion": return BallEffect.Explosive;
                case "chick": return BallEffect.Stars;
                case "citrus": return BallEffect.Bubbles;
                case "melon": return BallEffect.Embers;
                case "berry": return BallEffect.Stars;
                case "mint": return BallEffect.Bubbles;
                case "donut": return BallEffect.Glitter;
                case "ladybug": return BallEffect.Stars;
                case "owl": return BallEffect.Stars;
                case "penguin": return BallEffect.Snow;
                case "rocket": return BallEffect.Flame;
                case "saturn": return BallEffect.Glitter;
                case "phoenix": return BallEffect.Flame;
                default: return BallEffect.None;
            }
        }

        private static TrailStyle StyleFor(string id)
        {
            switch (id)
            {
                case "disco": case "melon": case "donut": case "penguin": case "nova": return TrailStyle.Glow;
                case "sunset": case "lava": case "owl": case "rocket": case "phoenix": case "champion": return TrailStyle.Comet;
                case "berry": case "aurora": case "elite": return TrailStyle.Twin;
                case "mint": case "candy": case "citrus": return TrailStyle.Wave;
                case "crystal": case "saturn": case "astro": case "podium": return TrailStyle.Beam;
                default: return TrailStyle.Ribbon;
            }
        }

        private static BallDefinition MakeBall(BallSpec s)
        {
            string path = Root + "/Data/Balls/Ball_" + s.id + ".asset";
            var d = AssetDatabase.LoadAssetAtPath<BallDefinition>(path);
            if (d == null) { d = ScriptableObject.CreateInstance<BallDefinition>(); AssetDatabase.CreateAsset(d, path); }
            d.id = s.id; d.displayName = s.name; d.rarity = s.rarity; d.unlockKind = s.kind; d.unlockValue = s.value;
            d.baseColor = MaterialLibrary.Hex(s.baseHex); d.accentColor = MaterialLibrary.Hex(s.accentHex); d.trailColor = MaterialLibrary.Hex(s.trailHex);
            d.pattern = s.pattern; d.trailName = s.trailName;
            d.effect = s.prem ? s.fx : EffectFor(s.id); d.trailStyle = s.prem ? s.style : StyleFor(s.id);
            d.effect2 = s.prem ? s.fx2 : BallEffect.None; d.accessory = s.acc; d.sound = s.snd;
            d.specular = s.spec > 0f ? s.spec : 0.55f; d.glint = s.glint > 0f ? s.glint : 0.85f; d.pulseSpeed = s.pulse;
            d.glow = string.IsNullOrEmpty(s.glowHex) ? Color.black : MaterialLibrary.Hex(s.glowHex);
            d.trailColor2 = string.IsNullOrEmpty(s.trail2Hex) ? new Color(0, 0, 0, 0) : MaterialLibrary.Hex(s.trail2Hex);
            d.requireLevel = s.rl; d.requireDepth = s.rd; d.requireTotalCoins = s.rc; d.requirePowerUps = s.rp; d.requireRuns = s.rr;
            EditorUtility.SetDirty(d);
            return d;
        }

        private static GameConfig CreateConfig(TMP_FontAsset heading, TMP_FontAsset body)
        {
            var balls = new List<BallDefinition>
            {
                MakeBall(new BallSpec { id = "signature", name = "Signature", rarity = Rarity.Common, kind = UnlockKind.Starter, value = 0, baseHex = "#FF7A1F", accentHex = "#FFFFFF", trailHex = "#FFB070", pattern = BallPattern.Stripes, trailName = "Ember puff" }),
                MakeBall(new BallSpec { id = "candy", name = "Candy", rarity = Rarity.Common, kind = UnlockKind.Coins, value = 450, baseHex = "#FF8FC0", accentHex = "#FFFFFF", trailHex = "#FFC2DD", pattern = BallPattern.Stripes, trailName = "Sugar" }),
                MakeBall(new BallSpec { id = "court", name = "Court", rarity = Rarity.Common, kind = UnlockKind.Coins, value = 700, baseHex = "#F58A3A", accentHex = "#2B1A12", trailHex = "#FFC58F", pattern = BallPattern.Lines, trailName = "Dust" }),
                MakeBall(new BallSpec { id = "panda", name = "Panda", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 1400, baseHex = "#FFFFFF", accentHex = "#1E2233", trailHex = "#DDE2F5", pattern = BallPattern.Panda, trailName = "Bamboo" }),
                MakeBall(new BallSpec { id = "astro", name = "Astro", rarity = Rarity.Rare, kind = UnlockKind.Level, value = 5, baseHex = "#F4F6FF", accentHex = "#2A2F52", trailHex = "#9FF5EC", pattern = BallPattern.Visor, trailName = "Ion" }),
                MakeBall(new BallSpec { id = "sunset", name = "Sunset", rarity = Rarity.Epic, kind = UnlockKind.Depth, value = 1500, baseHex = "#FFB347", accentHex = "#8B3FD9", trailHex = "#FFC77A", pattern = BallPattern.Gradient, trailName = "Afterglow" }),
                MakeBall(new BallSpec { id = "nova", name = "Nova", rarity = Rarity.Epic, kind = UnlockKind.Level, value = 12, baseHex = "#2B2F6B", accentHex = "#FFD95A", trailHex = "#FFE48F", pattern = BallPattern.Star, trailName = "Stardust" }),
                MakeBall(new BallSpec { id = "lava", name = "Lava", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 3800, baseHex = "#2A1A1A", accentHex = "#FF6A1F", trailHex = "#FF8A3D", pattern = BallPattern.Cracks, trailName = "Embers" }),
                MakeBall(new BallSpec { id = "frost", name = "Frost", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 3200, baseHex = "#E8F6FF", accentHex = "#5BB8F5", trailHex = "#CDEBFF", pattern = BallPattern.Lines, trailName = "Snowfall" }),
                // Weekly leaderboard rewards: cannot be bought, only earned by placing in the weekly top 100.
                MakeBall(new BallSpec { id = "contender", name = "Contender", rarity = Rarity.Rare, kind = UnlockKind.Reward, value = 0, baseHex = "#3FA9F5", accentHex = "#FFFFFF", trailHex = "#9AD7FF", pattern = BallPattern.Stripes, trailName = "Top 100" }),
                MakeBall(new BallSpec { id = "elite", name = "Elite", rarity = Rarity.Epic, kind = UnlockKind.Reward, value = 0, baseHex = "#6B3FD9", accentHex = "#FFD95A", trailHex = "#C9A6FF", pattern = BallPattern.Checker, trailName = "Top 10" }),
                MakeBall(new BallSpec { id = "podium", name = "Podium", rarity = Rarity.Legendary, kind = UnlockKind.Reward, value = 0, baseHex = "#C0C6D6", accentHex = "#FFFFFF", trailHex = "#F0F3FF", pattern = BallPattern.Star, trailName = "Top 3" }),
                MakeBall(new BallSpec { id = "champion", name = "Champion", rarity = Rarity.Legendary, kind = UnlockKind.Reward, value = 0, baseHex = "#FFC933", accentHex = "#FFF3A6", trailHex = "#FFE48F", pattern = BallPattern.Cracks, trailName = "Weekly #1" }),
                MakeBall(new BallSpec { id = "crystal", name = "Crystal", rarity = Rarity.Legendary, kind = UnlockKind.Depth, value = 3500, baseHex = "#8FE3FF", accentHex = "#FFFFFF", trailHex = "#C6F2FF", pattern = BallPattern.Cracks, trailName = "Frost" }),
                MakeBall(new BallSpec { id = "chick", name = "Chirpy", rarity = Rarity.Common, kind = UnlockKind.Coins, value = 900, baseHex = "#FFD84A", accentHex = "#FF8A2B", trailHex = "#FFE9A0", pattern = BallPattern.Chick, trailName = "Feather puff" }),
                MakeBall(new BallSpec { id = "citrus", name = "Citrus", rarity = Rarity.Common, kind = UnlockKind.Coins, value = 1200, baseHex = "#FF9A1F", accentHex = "#FFE3A0", trailHex = "#FFC060", pattern = BallPattern.Orange, trailName = "Zest wave" }),
                MakeBall(new BallSpec { id = "melon", name = "Melon", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 2200, baseHex = "#7CD65A", accentHex = "#1F7A36", trailHex = "#FF5A6E", pattern = BallPattern.Watermelon, trailName = "Juicy glow" }),
                MakeBall(new BallSpec { id = "berry", name = "Berry", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 2800, baseHex = "#FF3B55", accentHex = "#FFE066", trailHex = "#FF7A90", pattern = BallPattern.Strawberry, trailName = "Twin vines" }),
                MakeBall(new BallSpec { id = "mint", name = "Mint Swirl", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 3400, baseHex = "#FFFFFF", accentHex = "#E8344A", trailHex = "#FF8A9A", pattern = BallPattern.Peppermint, trailName = "Candy wave" }),
                MakeBall(new BallSpec { id = "donut", name = "Sprinkles", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 3800, baseHex = "#D9965B", accentHex = "#FF8FC0", trailHex = "#FFB3D9", pattern = BallPattern.Donut, trailName = "Sugar glow" }),
                MakeBall(new BallSpec { id = "ladybug", name = "Ladybug", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 4200, baseHex = "#E8322F", accentHex = "#1B1B22", trailHex = "#FF7B6B", pattern = BallPattern.Ladybug, trailName = "Lucky" }),
                MakeBall(new BallSpec { id = "owl", name = "Hoot", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 6500, baseHex = "#8A5A3A", accentHex = "#FFD27A", trailHex = "#E3BC8F", pattern = BallPattern.Owl, trailName = "Night flight" }),
                MakeBall(new BallSpec { id = "penguin", name = "Waddle", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 7200, baseHex = "#1E2A4A", accentHex = "#FFFFFF", trailHex = "#9FD8FF", pattern = BallPattern.Penguin, trailName = "Ice glow" }),
                MakeBall(new BallSpec { id = "rocket", name = "Rocket", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 9500, baseHex = "#F4F6FF", accentHex = "#E8392F", trailHex = "#FFB347", pattern = BallPattern.Rocket, trailName = "Thruster comet" }),
                MakeBall(new BallSpec { id = "sakura", name = "Sakura", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 7000, baseHex = "#FFB7D2", accentHex = "#F58DB5", trailHex = "#FFB3CF", pattern = BallPattern.Sakura, trailName = "Petal drift", prem = true, fx = BallEffect.Petals, fx2 = BallEffect.Glitter, style = TrailStyle.Wave, snd = SkinSound.Magic, spec = 0.3f, glint = 0.4f, rl = 4 }),
                MakeBall(new BallSpec { id = "toxic", name = "Toxic", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 8000, baseHex = "#6FD34A", accentHex = "#0E7A2C", trailHex = "#7DFF4F", pattern = BallPattern.Toxic, trailName = "Bubbling vapor", prem = true, fx = BallEffect.Bubbles, fx2 = BallEffect.Vapor, style = TrailStyle.Glow, snd = SkinSound.Bubble, spec = 0.9f, glint = 1.1f, glowHex = "#0A4A12", pulse = 2.0f, rl = 4 }),
                MakeBall(new BallSpec { id = "disco", name = "Disco", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 9000, baseHex = "#8A90C8", accentHex = "#FF6BD6", trailHex = "#FF6BD6", pattern = BallPattern.Mirror, trailName = "Mirror lights", prem = true, fx = BallEffect.Glitter, fx2 = BallEffect.Stars, style = TrailStyle.Glow, snd = SkinSound.Glass, spec = 1.0f, glint = 1.5f, trail2Hex = "#6BD6FF", rl = 5 }),
                MakeBall(new BallSpec { id = "glitch", name = "Glitch", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 9000, baseHex = "#2B3050", accentHex = "#00F0FF", trailHex = "#00F0FF", pattern = BallPattern.Glitch, trailName = "Pixel tear", prem = true, fx = BallEffect.Bars, fx2 = BallEffect.Sparks, style = TrailStyle.Beam, snd = SkinSound.Digital, glowHex = "#003A44", pulse = 6.0f, spec = 0.6f, rl = 5 }),
                MakeBall(new BallSpec { id = "storm", name = "Storm Cloud", rarity = Rarity.Rare, kind = UnlockKind.Coins, value = 6000, baseHex = "#A6ABD8", accentHex = "#4A4E86", trailHex = "#9BC4FF", pattern = BallPattern.Storm, trailName = "Thunder rain", prem = true, fx = BallEffect.Rain, fx2 = BallEffect.Lightning, style = TrailStyle.Wave, snd = SkinSound.Zap, spec = 0.3f, glint = 0.5f, rl = 4 }),
                MakeBall(new BallSpec { id = "frostbite", name = "Frostbite", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 15000, baseHex = "#BDEBFF", accentHex = "#2F78D0", trailHex = "#DFF6FF", pattern = BallPattern.Frostbite, trailName = "Icy mist", prem = true, fx = BallEffect.Snow, fx2 = BallEffect.Vapor, style = TrailStyle.Glow, snd = SkinSound.Glass, spec = 1.0f, glint = 1.3f, glowHex = "#1A4A80", pulse = 1.5f, rl = 8 }),
                MakeBall(new BallSpec { id = "neon", name = "Neon Pulse", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 18000, baseHex = "#1A1F4E", accentHex = "#00F0FF", trailHex = "#00F0FF", pattern = BallPattern.Neon, trailName = "Light ribbons", prem = true, fx = BallEffect.Sparks, fx2 = BallEffect.Glitter, style = TrailStyle.Twin, snd = SkinSound.Magic, spec = 0.9f, glint = 1.1f, glowHex = "#0A5A66", pulse = 4.0f, trail2Hex = "#FF2BD6", rl = 10 }),
                MakeBall(new BallSpec { id = "starship", name = "Starship", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 20000, baseHex = "#FFFFFF", accentHex = "#E8392F", trailHex = "#FFB347", pattern = BallPattern.Starship, trailName = "Thrusters", prem = true, fx = BallEffect.Thrust, fx2 = BallEffect.Sparks, style = TrailStyle.Comet, snd = SkinSound.Thrust, spec = 0.9f, glint = 1.1f, acc = BallAccessory.Fins, rl = 12 }),
                MakeBall(new BallSpec { id = "saturn", name = "Saturn", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 22000, baseHex = "#B58CFF", accentHex = "#F2D9A0", trailHex = "#D9C2FF", pattern = BallPattern.Planet, trailName = "Ring dust", prem = true, fx = BallEffect.Orbit, fx2 = BallEffect.Glitter, style = TrailStyle.Beam, snd = SkinSound.Swell, spec = 0.5f, glint = 0.6f, acc = BallAccessory.Ring, rl = 14 }),
                MakeBall(new BallSpec { id = "phantom", name = "Phantom", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 24000, baseHex = "#F4FFFF", accentHex = "#7CD3F2", trailHex = "#A8F0FF", pattern = BallPattern.Phantom, trailName = "Afterimages", prem = true, fx = BallEffect.Ghost, fx2 = BallEffect.Vapor, style = TrailStyle.Glow, snd = SkinSound.Magic, spec = 0.3f, glint = 0.5f, glowHex = "#2A6A8A", pulse = 2.5f, rl = 15 }),
                MakeBall(new BallSpec { id = "ocean", name = "Ocean Spirit", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 26000, baseHex = "#35C2E8", accentHex = "#0B3F9A", trailHex = "#5FF0E6", pattern = BallPattern.Ocean, trailName = "Water ribbon", prem = true, fx = BallEffect.Droplets, fx2 = BallEffect.Bubbles, style = TrailStyle.Wave, snd = SkinSound.Bubble, spec = 1.0f, glint = 1.2f, rl = 16 }),
                MakeBall(new BallSpec { id = "meteor", name = "Meteor", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 28000, baseHex = "#6B5A66", accentHex = "#FF7A1F", trailHex = "#FF8A2B", pattern = BallPattern.Meteor, trailName = "Re-entry", prem = true, fx = BallEffect.Flame, fx2 = BallEffect.Debris, style = TrailStyle.Comet, snd = SkinSound.Crackle, glowHex = "#5A1E00", pulse = 3.0f, spec = 0.35f, rl = 18 }),
                MakeBall(new BallSpec { id = "yinyang", name = "Yin Yang", rarity = Rarity.Epic, kind = UnlockKind.Coins, value = 30000, baseHex = "#F7F8FF", accentHex = "#0E1020", trailHex = "#F2F4FF", pattern = BallPattern.YinYang, trailName = "Twin flow", prem = true, fx = BallEffect.Orbit, fx2 = BallEffect.None, style = TrailStyle.Twin, snd = SkinSound.Gong, spec = 0.9f, glint = 1.1f, trail2Hex = "#0E1020", rl = 20 }),
                MakeBall(new BallSpec { id = "inferno", name = "Inferno", rarity = Rarity.Legendary, kind = UnlockKind.Coins, value = 45000, baseHex = "#4A2E32", accentHex = "#FF5A12", trailHex = "#FF7A1F", pattern = BallPattern.Inferno, trailName = "Molten", prem = true, fx = BallEffect.Flame, fx2 = BallEffect.Embers, style = TrailStyle.Comet, snd = SkinSound.Crackle, glowHex = "#7A2000", pulse = 3.5f, spec = 0.7f, rd = 3000, rl = 12 }),
                MakeBall(new BallSpec { id = "thunder", name = "Thunderbolt", rarity = Rarity.Legendary, kind = UnlockKind.Coins, value = 50000, baseHex = "#3A4A84", accentHex = "#2FA8FF", trailHex = "#7FD4FF", pattern = BallPattern.Thunder, trailName = "Arc storm", prem = true, fx = BallEffect.Lightning, fx2 = BallEffect.Sparks, style = TrailStyle.Beam, snd = SkinSound.Zap, glowHex = "#0A3A66", pulse = 7.0f, spec = 0.9f, rp = 60, rl = 14 }),
                MakeBall(new BallSpec { id = "cyber", name = "Cyber Core", rarity = Rarity.Legendary, kind = UnlockKind.Coins, value = 55000, baseHex = "#C7CEE6", accentHex = "#4FFFD0", trailHex = "#4FFFD0", pattern = BallPattern.Cyber, trailName = "Data stream", prem = true, fx = BallEffect.Bars, fx2 = BallEffect.Sparks, style = TrailStyle.Beam, snd = SkinSound.Digital, glowHex = "#0A4A3C", pulse = 4.0f, spec = 1.2f, glint = 1.4f, rc = 5000, rl = 16 }),
                MakeBall(new BallSpec { id = "phoenix", name = "Phoenix", rarity = Rarity.Legendary, kind = UnlockKind.Coins, value = 60000, baseHex = "#FFD23F", accentHex = "#C4161C", trailHex = "#FF7A1F", pattern = BallPattern.Phoenix, trailName = "Rising fire", prem = true, fx = BallEffect.Feathers, fx2 = BallEffect.Embers, style = TrailStyle.Twin, snd = SkinSound.Crackle, glowHex = "#5A2000", pulse = 3.0f, trail2Hex = "#FFD23F", rp = 100, rl = 18 }),
                MakeBall(new BallSpec { id = "prism", name = "Prism", rarity = Rarity.Legendary, kind = UnlockKind.Coins, value = 58000, baseHex = "#EAF0FF", accentHex = "#9B6BFF", trailHex = "#FFFFFF", pattern = BallPattern.Prism, trailName = "Light split", prem = true, fx = BallEffect.Rainbow, fx2 = BallEffect.Shards, style = TrailStyle.Beam, snd = SkinSound.Glass, spec = 1.3f, glint = 1.8f, rc = 8000, rl = 20 }),
                MakeBall(new BallSpec { id = "royale", name = "Golden Royale", rarity = Rarity.Legendary, kind = UnlockKind.Coins, value = 65000, baseHex = "#FFE79A", accentHex = "#C98A18", trailHex = "#FFD23F", pattern = BallPattern.Royale, trailName = "Gold dust", prem = true, fx = BallEffect.Gold, fx2 = BallEffect.Glitter, style = TrailStyle.Glow, snd = SkinSound.Gold, spec = 1.4f, glint = 1.7f, rl = 30, rd = 2000 }),
                MakeBall(new BallSpec { id = "aurora", name = "Aurora", rarity = Rarity.Legendary, kind = UnlockKind.Coins, value = 62000, baseHex = "#14295F", accentHex = "#3CFFA8", trailHex = "#3CFFA8", pattern = BallPattern.Aurora, trailName = "Northern lights", prem = true, fx = BallEffect.Vapor, fx2 = BallEffect.Stars, style = TrailStyle.Twin, snd = SkinSound.Magic, glowHex = "#0A3A30", pulse = 1.8f, trail2Hex = "#B06BFF", rd = 2500, rl = 22 }),
                MakeBall(new BallSpec { id = "dragon", name = "Dragon Egg", rarity = Rarity.Legendary, kind = UnlockKind.Coins, value = 68000, baseHex = "#2FA395", accentHex = "#FF6A1F", trailHex = "#FF8A2B", pattern = BallPattern.Dragon, trailName = "Ember scales", prem = true, fx = BallEffect.Embers, fx2 = BallEffect.Debris, style = TrailStyle.Wave, snd = SkinSound.Crackle, glowHex = "#5A2000", pulse = 2.5f, spec = 0.7f, rr = 150, rl = 24 }),
                MakeBall(new BallSpec { id = "blackhole", name = "Black Hole", rarity = Rarity.Mythic, kind = UnlockKind.Coins, value = 150000, baseHex = "#16161F", accentHex = "#FF9A2E", trailHex = "#B06BFF", pattern = BallPattern.BlackHole, trailName = "Event horizon", prem = true, fx = BallEffect.Swirl, fx2 = BallEffect.Orbit, style = TrailStyle.Beam, snd = SkinSound.Swell, glowHex = "#1A0A33", pulse = 1.5f, spec = 0.4f, glint = 0.5f, acc = BallAccessory.Disc, rl = 30, rd = 4000, rc = 20000 }),
                MakeBall(new BallSpec { id = "solar", name = "Solar Flare", rarity = Rarity.Mythic, kind = UnlockKind.Coins, value = 160000, baseHex = "#FFE27A", accentHex = "#FF7A1F", trailHex = "#FFCF3F", pattern = BallPattern.Solar, trailName = "Plasma flare", prem = true, fx = BallEffect.Plasma, fx2 = BallEffect.Embers, style = TrailStyle.Comet, snd = SkinSound.Crackle, glowHex = "#7A3A00", pulse = 2.5f, spec = 0.3f, rl = 35, rd = 4500, rp = 200 }),
                MakeBall(new BallSpec { id = "galaxy", name = "Galaxy", rarity = Rarity.Mythic, kind = UnlockKind.Coins, value = 180000, baseHex = "#251F63", accentHex = "#8F5BFF", trailHex = "#9B6BFF", pattern = BallPattern.Galaxy, trailName = "Nebula", prem = true, fx = BallEffect.Stars, fx2 = BallEffect.Vapor, style = TrailStyle.Twin, snd = SkinSound.Magic, glowHex = "#1A1260", pulse = 1.2f, trail2Hex = "#4FC3FF", rl = 40, rd = 5000, rr = 300 }),
                MakeBall(new BallSpec { id = "diamond", name = "Diamond", rarity = Rarity.Mythic, kind = UnlockKind.Coins, value = 200000, baseHex = "#EAF8FF", accentHex = "#8EC6F2", trailHex = "#E6F7FF", pattern = BallPattern.Diamond, trailName = "Brilliant cut", prem = true, fx = BallEffect.Shards, fx2 = BallEffect.Glitter, style = TrailStyle.Beam, snd = SkinSound.Glass, spec = 1.5f, glint = 2.0f, rl = 45, rd = 5000, rc = 50000 })
            };

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<GameConfig>(); AssetDatabase.CreateAsset(cfg, ConfigPath); }
            cfg.balls = balls.ToArray();
            cfg.softLit = Shader.Find("Fallaball/SoftLit"); cfg.hazard = Shader.Find("Fallaball/Hazard"); cfg.sky = Shader.Find("Fallaball/SkyGradient");
            cfg.particle = Shader.Find("Fallaball/Particle"); cfg.fresnel = Shader.Find("Fallaball/Fresnel");
            if (cfg.softLit == null || cfg.hazard == null || cfg.sky == null || cfg.particle == null || cfg.fresnel == null) throw new Exception("A Fallaball shader failed to compile; check the console.");
            cfg.headingFont = heading; cfg.bodyFont = body;
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        // ------------------------------------------------------------------ URP / graphics

        private static void ConfigureRenderPipeline()
        {
            string rendererPath = Root + "/Settings/Fallaball_Renderer.asset";
            string assetPath = Root + "/Settings/Fallaball_URP.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null) { renderer = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(renderer, rendererPath); }
            var ppData = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (ppData != null)
            {
                var rso = new SerializedObject(renderer); var pp = rso.FindProperty("postProcessData");
                if (pp != null) { pp.objectReferenceValue = ppData; rso.ApplyModifiedPropertiesWithoutUndo(); }
            }
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null) { urp = UniversalRenderPipelineAsset.Create(renderer); AssetDatabase.CreateAsset(urp, assetPath); }

            // Mobile-first: no shadows, no extra lights, no HDR, no depth/opaque textures, modest MSAA.
            var so = new SerializedObject(urp);
            void Set(string prop, int v) { var p = so.FindProperty(prop); if (p != null) p.intValue = v; else Debug.LogWarning("URP property missing: " + prop); }
            void SetB(string prop, bool v) { var p = so.FindProperty(prop); if (p != null) p.boolValue = v; else Debug.LogWarning("URP property missing: " + prop); }
            SetB("m_MainLightShadowsSupported", false); SetB("m_AdditionalLightShadowsSupported", false);
            Set("m_AdditionalLightsRenderingMode", 0);
            SetB("m_SupportsHDR", true); SetB("m_RequireDepthTexture", false); SetB("m_RequireOpaqueTexture", false);
            Set("m_MSAA", 2); SetB("m_UseSRPBatcher", true);
            SetB("m_SoftShadowsSupported", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            urp.renderScale = 1f;
            EditorUtility.SetDirty(urp); EditorUtility.SetDirty(renderer);

            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ player settings

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "Nexivologics";
            PlayerSettings.productName = "Fallaball";
            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/AppIcon.png");
            if (appIcon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { appIcon }, UnityEditor.IconKind.Application);
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.defaultScreenWidth = 540; PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;
            try
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.fallaball.endlessdrop");
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
                PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
                PlayerSettings.Android.useCustomKeystore = false; // debug keystore until the user creates a release one (see docs/07)
                PlayerSettings.bundleVersion = "0.1.0";
                PlayerSettings.Android.bundleVersionCode = 1;
            }
            catch (Exception e) { Debug.LogWarning("Android player settings skipped: " + e.Message); }
        }

        // ------------------------------------------------------------------ scene

        private static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var boot = new GameObject("GameBootstrap");
            boot.AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ------------------------------------------------------------------ builds

        [MenuItem("Fallaball/Build/Windows Development Build")]
        public static void BuildWindowsDev()
        {
            Directory.CreateDirectory("Builds/Windows");
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, locationPathName = "Builds/Windows/Fallaball.exe", target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };
            Report(BuildPipeline.BuildPlayer(opts));
        }

        [MenuItem("Fallaball/Build/Windows Release Build")]
        public static void BuildWindowsRelease()
        {
            Directory.CreateDirectory("Builds/WindowsRelease");
            var opts = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/WindowsRelease/Fallaball.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None };
            Report(BuildPipeline.BuildPlayer(opts));
        }

        [MenuItem("Fallaball/Build/Android Development APK")]
        public static void BuildAndroidDev() => BuildAndroid(true);

        [MenuItem("Fallaball/Build/Android Release APK")]
        public static void BuildAndroidRelease() => BuildAndroid(false);

        private static void BuildAndroid(bool dev)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("Android Build Support is not installed for this Unity editor. Install it via Unity Hub (Add modules) and rerun.");
                EditorApplication.Exit(3); return;
            }
            ConfigureAndroidTools();
            Directory.CreateDirectory("Builds/Android");
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, locationPathName = "Builds/Android/Fallaball" + (dev ? "_dev" : "") + ".apk", target = BuildTarget.Android,
                options = dev ? BuildOptions.Development : BuildOptions.None
            };
            Report(BuildPipeline.BuildPlayer(opts));
        }

        /// <summary>Points Unity at external JDK/SDK/NDK folders (env FB_ANDROID_ROOT, default D:/Android) so they need not live in the editor folder.</summary>
        private static void ConfigureAndroidTools()
        {
            string root = System.Environment.GetEnvironmentVariable("FB_ANDROID_ROOT") ?? "D:/Android";
            var t = System.Type.GetType("UnityEditor.Android.AndroidExternalToolsSettings, UnityEditor.Android.Extensions");
            if (t == null || !Directory.Exists(root)) { Debug.LogWarning("Android external tools not configured (using editor defaults)."); return; }
            void Set(string name, string value)
            {
                var prop = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (prop != null && prop.CanWrite) prop.SetValue(null, value); else Debug.LogWarning("Android setting not found: " + name);
            }
            Set("jdkRootPath", root + "/OpenJDK"); Set("sdkRootPath", root + "/SDK"); Set("ndkRootPath", root + "/NDK");
            Debug.Log("Android tools: " + root);
        }

        private static void Report(UnityEditor.Build.Reporting.BuildReport r)
        {
            var s = r.summary;
            Debug.Log($"Fallaball build {s.result}: {s.outputPath} size={s.totalSize / 1048576f:F1} MB time={s.totalTime} errors={s.totalErrors} warnings={s.totalWarnings}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
