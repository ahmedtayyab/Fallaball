using Fallaball.Core;
using TMPro;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// The single content/balance asset. Everything designers tune lives here: gameplay numbers (GameTuning),
    /// the ball catalogue and the shader/font references (direct references so they are always included in builds).
    /// </summary>
    [CreateAssetMenu(menuName = "Fallaball/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        public GameTuning tuning = GameTuning.CreateDefault();
        public BallDefinition[] balls;
        [Header("Shaders")]
        public Shader softLit, hazard, sky, particle, fresnel;
        [Header("Fonts")]
        public TMP_FontAsset headingFont, bodyFont;

        public const string ResourcePath = "GameConfig";

        public static GameConfig Load()
        {
            var cfg = Resources.Load<GameConfig>(ResourcePath);
            if (cfg == null) Debug.LogError("GameConfig asset missing in Resources. Run Fallaball ▸ Build ▸ Create Content.");
            return cfg;
        }

        public BallDefinition FindBall(string id)
        {
            foreach (var b in balls) if (b != null && b.id == id) return b;
            return balls.Length > 0 ? balls[0] : null;
        }
    }
}
