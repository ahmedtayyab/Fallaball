using System.Collections.Generic;
using Fallaball.Core;
using NUnit.Framework;
using UnityEngine;

namespace Fallaball.Tests
{
    /// <summary>
    /// End-to-end fairness proof for the *simulation*: a simple bot that only knows the guaranteed lane, driven through the
    /// real ball dynamics (SmoothDamp steering, same constants as BallController) must never touch a hazard, for many seeds, to 4000 m.
    /// If a generator change ever makes a section unwinnable at the intended speed, this fails.
    /// </summary>
    public class BotSimulationTests
    {
        private static int RunBot(GameTuning t, int seed, double maxDepth, out string failure)
        {
            failure = null;
            var gen = new ChunkGenerator(t, seed);
            var diff = new DifficultyModel(t);
            var chunks = new List<ChunkSpec>();
            ChunkSpec prev = null;
            Vector2 pos = Vector2.zero; float vx = 0f, target = 0f, time = 0f; double depth = 0;
            float dt = t.movement.fixedStep, radius = t.movement.ballRadius * t.movement.hitboxForgiveness;
            float limit = t.movement.fieldHalfWidth - t.movement.ballRadius;
            int steps = 0;
            while (depth < maxDepth && steps++ < 4_000_000)
            {
                while (chunks.Count == 0 || chunks[chunks.Count - 1].BottomDepth < depth + 60) { var c = gen.Generate(chunks.Count, prev); chunks.Add(c); prev = c; }
                // choose the next row at or below the ball
                float best = float.MaxValue;
                foreach (var c in chunks)
                {
                    if (c.BottomDepth < depth - 5) continue;
                    foreach (var r in c.Rows) { float dy = (float)(c.TopDepth + r.Y - depth); if (dy > -0.5f && dy < best) { best = dy; target = r.Center; } }
                }
                time += dt;
                Vector2 prevPos = pos;
                float x = Mathf.SmoothDamp(pos.x, Mathf.Clamp(target, -limit, limit), ref vx, t.movement.steerSmoothTime, t.movement.maxLateralSpeed, dt);
                float speed = diff.FallSpeed(depth);
                pos = new Vector2(Mathf.Clamp(x, -limit, limit), pos.y - speed * dt);
                depth += speed * dt;
                // world y = -depth; chunk top world y = -TopDepth
                foreach (var c in chunks)
                {
                    if (c.BottomDepth < depth - 8 || c.TopDepth > depth + 8) continue;
                    foreach (var o in c.Obstacles)
                    {
                        var b = o.BoxAt(time); b.Center.y += (float)-c.TopDepth;
                        if (Geometry.SweptCircleOverlapsBox(prevPos, pos, radius, b)) { failure = $"seed {seed}: {o.Kind} hit at {depth:F0} m (t={time:F1}s)"; return (int)depth; }
                    }
                }
            }
            return (int)depth;
        }

        [Test]
        public void LaneBotSurvivesFourKilometresOnManySeeds()
        {
            var t = GameTuning.CreateDefault();
            for (int seed = 1; seed <= 40; seed++)
            {
                RunBot(t, seed * 7919, 4000, out string failure);
                Assert.IsNull(failure, failure);
            }
        }
    }
}
