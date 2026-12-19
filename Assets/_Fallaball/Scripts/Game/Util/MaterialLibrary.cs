using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Fallaball.Core;

namespace Fallaball.Game
{
    /// <summary>Creates and owns every runtime material so objects share them (SRP batcher / fewer SetPass calls).</summary>
    public sealed class MaterialLibrary
    {
        private readonly GameConfig _cfg;
        private readonly Dictionary<string, Material> _ball = new Dictionary<string, Material>();
        private readonly Dictionary<PowerUpKind, Material> _pickup = new Dictionary<PowerUpKind, Material>();

        public Material Steel, Chevron, Outline, OutlineBox, OutlineSoft, Stone, StoneTop, Crate, CrateTop, Hazard, Coin, Island, Sky, Bubble;
        public Material SoftCircleAlpha, SoftCircleAdd, RingAdd, CloudAlpha, StreakAdd, StreakAlpha, VignetteAlpha, FlatAlpha, FlatAdd;
        public Material SparkleAdd, RingDiscSaturn, RingDiscHole; public Texture2D StreakTexture, VignetteTexture, CloudTexture, SoftCircleTexture, RingTexture;

        public MaterialLibrary(GameConfig cfg)
        {
            _cfg = cfg;
            Outline = Lit(Hex("#232651"), 0f, 0f); Outline.SetFloat("_Cull", 1f); Outline.SetColor("_RimColor", Hex("#232651"));
            OutlineSoft = Lit(Hex("#3A2A10"), 0f, 0f); OutlineSoft.SetFloat("_Cull", 1f); OutlineSoft.SetColor("_RimColor", Hex("#3A2A10"));
            OutlineBox = Lit(Hex("#232651"), 0f, 0f); OutlineBox.SetFloat("_Cull", 1f); OutlineBox.SetColor("_RimColor", Hex("#232651")); OutlineBox.SetFloat("_Round", 0.26f);
            var rock = ProceduralTextures.Rock(); var grass = ProceduralTextures.Grass(); var wood = ProceduralTextures.Wood();
            Stone = Slab(Hex("#EDE6F5"), rock, 0.45f, 0.18f, 0.22f, 0.55f);
            StoneTop = Slab(Hex("#76D88A"), grass, 0.7f, 0.11f, 0.2f, 0.25f);
            Crate = Slab(Hex("#F0BE74"), wood, 0.5f, 0.14f, 0.22f, 0.3f);
            CrateTop = Slab(Hex("#FFE3A8"), wood, 0.5f, 0.11f, 0.2f, 0.15f);
            Island = Lit(Color.white, 0.3f); Island.SetFloat("_UseVertexColor", 1f); Island.SetFloat("_Env", 0.25f); Island.SetFloat("_Spec", 0.12f); Island.SetFloat("_Gloss", 20f);
            Steel = Lit(Hex("#8A95AB"), 0.4f, 0.55f); Steel.SetFloat("_Spec", 0.9f); Steel.SetFloat("_Gloss", 40f); Steel.SetFloat("_Env", 0.6f);
            Chevron = Lit(Color.white, 0.2f, 0.5f); Chevron.mainTexture = ProceduralTextures.Chevrons(); Chevron.SetFloat("_TexMix", 1f); Chevron.SetFloat("_TexScale", 1f);
            Coin = Lit(Hex("#FFD23F"), 0.3f, 0.6f); Coin.SetFloat("_Spec", 0.6f); Coin.SetFloat("_Gloss", 50f); Coin.SetFloat("_Glint", 0.35f); Coin.SetFloat("_Env", 0.5f); Coin.SetColor("_EmissionColor", Hex("#4A3000")); Coin.SetColor("_RimColor", Hex("#FFD36A")); Coin.mainTexture = ProceduralTextures.CoinFace(256); Coin.SetFloat("_TexMix", 1f); Coin.SetFloat("_TexScale", 1f);
            Hazard = new Material(cfg.hazard) { name = "Hazard" };
            Sky = new Material(cfg.sky) { name = "Sky" };
            Bubble = new Material(cfg.fresnel) { name = "Bubble" }; Bubble.SetColor("_Color", new Color(0.12f, 0.85f, 0.85f, 1f)); Bubble.SetFloat("_Power", 1.8f); Bubble.SetFloat("_Body", 0.1f);

            SoftCircleTexture = ProceduralTextures.SoftCircle();
            RingTexture = ProceduralTextures.Ring();
            StreakTexture = ProceduralTextures.Streak();
            VignetteTexture = ProceduralTextures.Vignette();
            CloudTexture = ProceduralTextures.Cloud();
            RingDiscSaturn = Particle(ProceduralTextures.PlanetRing(false), false); RingDiscHole = Particle(ProceduralTextures.PlanetRing(true), true);
            SoftCircleAlpha = Particle(SoftCircleTexture, false);
            SoftCircleAdd = Particle(SoftCircleTexture, true);
            RingAdd = Particle(RingTexture, true);
            CloudAlpha = Particle(CloudTexture, false);
            StreakAdd = Particle(StreakTexture, true);
            StreakAlpha = Particle(StreakTexture, false);
            VignetteAlpha = Particle(VignetteTexture, false);
            var white = ProceduralTextures.White();
            SparkleAdd = Particle(ProceduralTextures.Sparkle(), true);
            FlatAlpha = Particle(white, false);
            FlatAdd = Particle(white, true);
        }

        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        private Material Slab(Color color, Texture tex, float texScale, float round, float bevel, float vgrad)
        {
            var m = Lit(color, 0.25f, 0.6f);
            m.SetFloat("_Spec", 0.45f); m.SetFloat("_Gloss", 38f); m.SetFloat("_Env", 0.35f);
            m.mainTexture = tex; m.SetFloat("_TexMix", 1f); m.SetFloat("_TexScale", texScale);
            m.SetFloat("_Round", round); m.SetFloat("_Bevel", bevel); m.SetFloat("_VGrad", vgrad);
            return m;
        }

        public Material Lit(Color color, float rim = 0.35f, float shade = 0.55f)
        {
            var m = new Material(_cfg.softLit);
            m.SetColor("_BaseColor", color);
            m.SetColor("_RimColor", Color.Lerp(color, Color.white, 0.55f));
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_Shade", shade);
            return m;
        }

        public Material Particle(Texture tex, bool additive)
        {
            var m = new Material(_cfg.particle) { mainTexture = tex };
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (tex != null) tex.wrapMode = tex == StreakTexture ? TextureWrapMode.Repeat : tex.wrapMode;
            return m;
        }

        public Material Ball(BallDefinition d)
        {
            if (_ball.TryGetValue(d.id, out var m)) return m;
            m = Lit(Color.white, 0.55f, 0.6f);
            m.mainTexture = ProceduralTextures.BallSkin(d);
            m.SetFloat("_TexMix", 1f);
            m.SetFloat("_Spec", d.specular); m.SetFloat("_Gloss", 70f); m.SetFloat("_Glint", d.glint); m.SetFloat("_Env", 0.9f);
            if (d.glow.maxColorComponent > 0.01f) m.SetColor("_EmissionColor", d.glow);
            m.SetColor("_RimColor", Color.Lerp(d.baseColor, Color.white, 0.6f));
            m.name = "Ball_" + d.id;
            _ball[d.id] = m;
            return m;
        }

        public Material Pickup(PowerUpKind kind)
        {
            if (_pickup.TryGetValue(kind, out var m)) return m;
            IconKind icon; Color col;
            switch (kind)
            {
                case PowerUpKind.Overdrive: icon = IconKind.Bolt; col = Hex("#FF9A2E"); break;
                case PowerUpKind.Shield: icon = IconKind.Shield; col = Hex("#2EC4B6"); break;
                default: icon = IconKind.Heart; col = Hex("#E0589B"); break;
            }
            m = Particle(ProceduralTextures.PickupBadge(icon, col), false);
            _pickup[kind] = m;
            return m;
        }
    }
}
