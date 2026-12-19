using UnityEngine;

namespace Fallaball.Game
{
    public enum BallPattern
    {
        Band, Stripes, Lines, Checker, Panda, Visor, Gradient, Star, Cracks, Rocket, Watermelon, Orange, Strawberry, Peppermint, Donut, Chick, Owl, Penguin, Ladybug, Planet,
        // premium collection
        Sakura, Toxic, Mirror, Glitch, Storm, Frostbite, Neon, Starship, Phantom, Ocean, Meteor, YinYang, Inferno, Thunder, Cyber, Phoenix, Prism, Royale, Aurora, Dragon, BlackHole, Solar, Galaxy, Diamond
    }
    /// <summary>Shape and material of the ball's trail. Purely cosmetic.</summary>
    public enum TrailStyle { Ribbon, Glow, Comet, Twin, Wave, Beam }
    public enum UnlockKind { Starter, Coins, Level, Depth, Reward }
    /// <summary>Particle behaviour that follows the ball. Each kind is a small recipe in FxService (gameplay) and UiBallFx (store preview).</summary>
    public enum BallEffect
    {
        None, Stars, Glitter, Bubbles, Flame, Embers, Lightning, Rainbow, Snow, Explosive,
        Petals, Vapor, Sparks, Bars, Rain, Ghost, Feathers, Plasma, Orbit, Droplets, Debris, Thrust, Shards, Gold, Swirl
    }
    /// <summary>Extra 3D geometry attached to the ball (all cosmetic, outside the collision radius).</summary>
    public enum BallAccessory { None, Ring, Disc, Fins }
    /// <summary>Audio signature for pickups and Overdrive, synthesised in-engine (see SkinSynth).</summary>
    public enum SkinSound { None, Crackle, Zap, Glass, Bubble, Digital, Magic, Gold, Swell, Thrust, Gong }
    public enum Rarity { Common, Rare, Epic, Legendary, Mythic }

    /// <summary>One cosmetic ball. Purely visual: balls never change gameplay. Add a new one with Create → Fallaball → Ball Definition.</summary>
    [CreateAssetMenu(menuName = "Fallaball/Ball Definition", fileName = "Ball_New")]
    public sealed class BallDefinition : ScriptableObject
    {
        public string id = "new_ball";
        public string displayName = "New Ball";
        public Rarity rarity;
        public UnlockKind unlockKind = UnlockKind.Coins;
        [Tooltip("Coins price, required level, or required best depth depending on Unlock Kind.")] public int unlockValue = 300;

        [Header("Surface")]
        public Color baseColor = Color.white;
        public Color accentColor = Color.black;
        public BallPattern pattern;
        [Range(0f, 1.5f)] public float specular = 0.55f;
        [Range(0f, 2f)] public float glint = 0.85f;
        [Tooltip("Emission colour; pulses at Pulse Speed (0 = steady).")] public Color glow = Color.black;
        public float pulseSpeed;
        public BallAccessory accessory;

        [Header("Trail and effects")]
        public Color trailColor = Color.white;
        [Tooltip("Second trail colour (twin trails, gradient end). Alpha 0 = derive from accent.")] public Color trailColor2 = new Color(0, 0, 0, 0);
        public TrailStyle trailStyle;
        public BallEffect effect, effect2;
        public SkinSound sound;
        [Tooltip("Short flavour text shown in the preview screen.")] public string trailName = "Sparkles";

        [Header("Unlock gates (lifetime stats, in addition to the coin price)")]
        public int requireLevel, requireDepth, requireTotalCoins, requirePowerUps, requireRuns;

        public bool HasGates => requireLevel > 0 || requireDepth > 0 || requireTotalCoins > 0 || requirePowerUps > 0 || requireRuns > 0;
    }
}
