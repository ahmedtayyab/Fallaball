using System.Collections.Generic;
using Fallaball.Core;
using NUnit.Framework;

namespace Fallaball.Tests
{
    public class WorldGenerationTests
    {
        private static List<ChunkSpec> Run(GameTuning t, int seed, int count)
        {
            var gen = new ChunkGenerator(t, seed);
            var list = new List<ChunkSpec>();
            ChunkSpec prev = null;
            for (int i = 0; i < count; i++) { prev = gen.Generate(i, prev); list.Add(prev); }
            return list;
        }

        [Test]
        public void EveryChunkIsValid_Over2000Seeds()
        {
            var t = GameTuning.CreateDefault();
            for (int seed = 0; seed < 2000; seed++)
            {
                var chunks = Run(t, seed, 140); // ~ 140 chunks ≈ several thousand metres: covers all hazard unlocks and max difficulty
                for (int i = 0; i < chunks.Count; i++)
                {
                    Assert.IsTrue(ChunkValidator.Validate(chunks[i], i > 0 ? chunks[i - 1] : null, t, out var err),
                        $"seed {seed} chunk {i} (depth {chunks[i].TopDepth:F0}): {err}");
                }
            }
        }

        [Test]
        public void SameSeed_ProducesIdenticalWorld()
        {
            var t = GameTuning.CreateDefault();
            var a = Run(t, 1234, 60);
            var b = Run(t, 1234, 60);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Obstacles.Count, b[i].Obstacles.Count);
                Assert.AreEqual(a[i].Coins.Count, b[i].Coins.Count);
                for (int k = 0; k < a[i].Obstacles.Count; k++) Assert.AreEqual(a[i].Obstacles[k], b[i].Obstacles[k]);
            }
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentWorlds()
        {
            var t = GameTuning.CreateDefault();
            var a = Run(t, 1, 30); var b = Run(t, 2, 30);
            int differing = 0;
            for (int i = 0; i < a.Count; i++) if (a[i].LastRow.Center != b[i].LastRow.Center) differing++;
            Assert.Greater(differing, 15);
        }

        [Test]
        public void OpeningMetres_AreRelaxed_AndHazardsUnlockGradually()
        {
            var t = GameTuning.CreateDefault();
            var chunks = Run(t, 7, 140);
            Assert.IsTrue(chunks[0].Relaxed);
            var seen = new HashSet<ObstacleKind>();
            foreach (var c in chunks)
            {
                foreach (var row in c.Rows)
                {
                    if (c.TopDepth < t.difficulty.moverUnlockDepth) Assert.AreEqual(ObstacleKind.Wall, row.Kind);
                    seen.Add(row.Kind);
                }
            }
            CollectionAssert.IsSupersetOf(seen, new[] { ObstacleKind.Wall, ObstacleKind.Mover, ObstacleKind.Rotor, ObstacleKind.Gate, ObstacleKind.Breakable });
        }

        [Test]
        public void GapNeverBelowMinimumPass_AtAnyDepth()
        {
            var d = new DifficultyModel(GameTuning.CreateDefault());
            for (double depth = 0; depth < 20000; depth += 50) Assert.GreaterOrEqual(d.GapWidth(depth), d.MinPassWidth - 1e-4f);
        }

        [Test]
        public void ActiveObjectCount_IsBoundedPerChunk()
        {
            var t = GameTuning.CreateDefault();
            foreach (var c in Run(t, 99, 140))
            {
                Assert.LessOrEqual(c.Obstacles.Count, 8);
                Assert.LessOrEqual(c.Coins.Count, 30);
            }
        }

        [Test]
        public void Validator_RejectsHazardInsideLane()
        {
            var t = GameTuning.CreateDefault();
            var chunk = Run(t, 3, 5)[3];
            chunk.Obstacles.Add(new ObstacleSpec { Kind = ObstacleKind.Wall, X = chunk.Rows[0].Center, Y = chunk.Rows[0].Y, Width = 1f, Height = 0.9f });
            Assert.IsFalse(ChunkValidator.Validate(chunk, null, t, out _));
        }
    }

    public class GeometryTests
    {
        [Test]
        public void CircleVsBox_Basics()
        {
            var box = new Box(Vector2Of(0, 0), Vector2Of(1, 0.5f));
            Assert.IsTrue(Geometry.CircleOverlapsBox(Vector2Of(1.2f, 0), 0.3f, box));
            Assert.IsFalse(Geometry.CircleOverlapsBox(Vector2Of(1.5f, 0), 0.3f, box));
        }

        [Test]
        public void RotatedBox_UsesOrientation()
        {
            var box = new Box(Vector2Of(0, 0), Vector2Of(1.5f, 0.1f), 90f); // now vertical
            Assert.IsTrue(Geometry.CircleOverlapsBox(Vector2Of(0, 1.4f), 0.2f, box));
            Assert.IsFalse(Geometry.CircleOverlapsBox(Vector2Of(1.4f, 0), 0.2f, box));
        }

        [Test]
        public void FastBall_DoesNotTunnelThroughThinBar()
        {
            var bar = new Box(Vector2Of(0, 0), Vector2Of(3, 0.05f));
            Assert.IsFalse(Geometry.CircleOverlapsBox(Vector2Of(0, 2), 0.4f, bar));
            Assert.IsFalse(Geometry.CircleOverlapsBox(Vector2Of(0, -2), 0.4f, bar)); // endpoints miss…
            Assert.IsTrue(Geometry.SweptCircleOverlapsBox(Vector2Of(0, 2), Vector2Of(0, -2), 0.4f, bar)); // …sweep catches it
        }

        private static UnityEngine.Vector2 Vector2Of(float x, float y) => new UnityEngine.Vector2(x, y);
    }
}
