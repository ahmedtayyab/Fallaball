using System;
using System.Collections.Generic;
using Fallaball.Core;
using UnityEngine;

namespace Fallaball.Game
{
    public sealed class CoinView
    {
        public Transform Transform;
        public Vector2 Position;
        public bool Collected;
    }

    public sealed class PickupView
    {
        public Transform Transform;
        public Vector2 Position;
        public PowerUpKind Kind;
        public bool Collected;
        public float BobPhase;
    }

    /// <summary>One live chunk: its spec plus the pooled objects currently representing it.</summary>
    public sealed class ChunkView
    {
        public ChunkSpec Spec;
        public Transform Root;
        public float TopY;
        public float BottomY => TopY - Spec.Height;
        public readonly List<ObstacleView> Obstacles = new List<ObstacleView>(8);
        public readonly List<CoinView> Coins = new List<CoinView>(24);
        public readonly List<PickupView> Pickups = new List<PickupView>(1);
    }

    /// <summary>
    /// Streams the endless world: generates chunks ahead of the ball, recycles chunks that have scrolled out of view and
    /// periodically shifts the whole world back to the origin so floating point precision never degrades on very long runs.
    /// Everything is pooled: no Instantiate/Destroy while a run is in progress.
    /// </summary>
    public sealed class WorldGenerator
    {
        private readonly GameTuning _tuning;
        private readonly MaterialLibrary _mats;
        private readonly Transform _root;
        private readonly ObjectPool<ObstacleView> _obstaclePool;
        private readonly ObjectPool<Transform> _coinPool, _pickupPool;
        private readonly List<ChunkView> _chunks = new List<ChunkView>(8);
        private ChunkGenerator _generator;
        private ChunkSpec _previous;
        private int _nextIndex;

        public IReadOnlyList<ChunkView> Chunks => _chunks;
        /// <summary>Sum of all floating-origin shifts. World y of a given depth d is OriginShift - d.</summary>
        public float OriginShift { get; private set; }
        public int ObstacleObjectsInUse => _obstaclePool.CountInUse;
        public int TotalChunksGenerated => _nextIndex;

        public event Action<Vector2, ObstacleSpec> ObstacleDestroyed;
        /// <summary>False for the menu's attract mode so the backdrop stays calm behind the title.</summary>
        public bool SpawnCollectibles = true;

        public WorldGenerator(GameTuning tuning, MaterialLibrary mats, Transform root)
        {
            _tuning = tuning; _mats = mats; _root = root;
            _obstaclePool = new ObjectPool<ObstacleView>(() => ObstacleView.Create(mats), root, 20);
            _coinPool = new ObjectPool<Transform>(CreateCoin, root, 80);
            _pickupPool = new ObjectPool<Transform>(CreatePickup, root, 4);
        }

        private Transform CreateCoin()
        {
            var go = new GameObject("Coin");
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Coin;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _mats.Coin;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.transform.localScale = new Vector3(0.3f, 0.3f, 0.06f);
            return go.transform;
        }

        private Transform CreatePickup()
        {
            var go = new GameObject("Pickup");
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.transform.localScale = Vector3.one * 1.15f;
            return go.transform;
        }

        public void Begin(int seed)
        {
            for (int i = _chunks.Count - 1; i >= 0; i--) Recycle(_chunks[i]);
            _chunks.Clear();
            _generator = new ChunkGenerator(_tuning, seed);
            _previous = null; _nextIndex = 0; OriginShift = 0f;
        }

        /// <summary>Spawn ahead, recycle behind, animate what is near the player.</summary>
        public void Tick(float ballWorldY, float runTime)
        {
            float aheadDistance = Mathf.Max(34f, _tuning.world.chunksAhead * 14f);
            while (_chunks.Count == 0 || _chunks[_chunks.Count - 1].BottomY > ballWorldY - aheadDistance) Spawn();

            while (_chunks.Count > 1 && _chunks[0].BottomY > ballWorldY + 16f)
            {
                Recycle(_chunks[0]);
                _chunks.RemoveAt(0);
            }

            for (int c = 0; c < _chunks.Count; c++)
            {
                var chunk = _chunks[c];
                if (chunk.TopY < ballWorldY - 30f || chunk.BottomY > ballWorldY + 14f) continue; // only animate what can be on screen
                foreach (var o in chunk.Obstacles) if (o.Alive && o.IsAnimated) o.Tick(runTime);
                foreach (var coin in chunk.Coins) if (!coin.Collected) coin.Transform.localRotation = Quaternion.Euler(0, runTime * 240f, 0);
                foreach (var p in chunk.Pickups)
                    if (!p.Collected) p.Transform.localPosition = new Vector3(p.Position.x, p.Position.y + Mathf.Sin(runTime * 3f + p.BobPhase) * 0.12f, 0f);
            }
        }

        private void Spawn()
        {
            var spec = _generator.Generate(_nextIndex++, _previous);
            _previous = spec;
            var view = new ChunkView { Spec = spec, TopY = OriginShift - (float)(spec.TopDepth * _tuning.world.unitsPerMeter) };

            foreach (var o in spec.Obstacles)
            {
                var ov = _obstaclePool.Get();
                ov.Setup(o, view.TopY);
                view.Obstacles.Add(ov);
            }
            if (SpawnCollectibles) foreach (var c in spec.Coins)
            {
                var t = _coinPool.Get();
                var pos = new Vector2(c.X, view.TopY - c.Y);
                t.localPosition = new Vector3(pos.x, pos.y, 0f);
                view.Coins.Add(new CoinView { Transform = t, Position = pos });
            }
            if (SpawnCollectibles) foreach (var p in spec.Pickups)
            {
                var t = _pickupPool.Get();
                t.GetComponent<MeshRenderer>().sharedMaterial = _mats.Pickup(p.Kind);
                var pos = new Vector2(p.X, view.TopY - p.Y);
                t.localPosition = new Vector3(pos.x, pos.y, -0.3f);
                view.Pickups.Add(new PickupView { Transform = t, Position = pos, Kind = p.Kind, BobPhase = p.X });
            }
            _chunks.Add(view);
        }

        private void Recycle(ChunkView chunk)
        {
            foreach (var o in chunk.Obstacles) _obstaclePool.Release(o);
            foreach (var c in chunk.Coins) _coinPool.Release(c.Transform);
            foreach (var p in chunk.Pickups) _pickupPool.Release(p.Transform);
            chunk.Obstacles.Clear(); chunk.Coins.Clear(); chunk.Pickups.Clear();
        }

        /// <summary>
        /// Floating origin: if the ball is more than the threshold from y=0, move every live object by +delta so the ball is back near 0.
        /// Depth is tracked separately (double), so scoring never depends on world coordinates.
        /// </summary>
        public bool TryShiftOrigin(float ballWorldY, out float delta)
        {
            delta = 0f;
            if (Mathf.Abs(ballWorldY) < _tuning.world.floatingOriginThreshold) return false;
            delta = -ballWorldY;
            OriginShift += delta;
            foreach (var chunk in _chunks)
            {
                chunk.TopY += delta;
                foreach (var o in chunk.Obstacles) { o.ChunkTopY += delta; if (o.Alive) o.Tick(0f); }
                foreach (var c in chunk.Coins) { c.Position.y += delta; c.Transform.localPosition += new Vector3(0, delta, 0); }
                foreach (var p in chunk.Pickups) { p.Position.y += delta; p.Transform.localPosition += new Vector3(0, delta, 0); }
            }
            return true;
        }

        // ---------------------------------------------------------------- queries used by the run controller

        public bool TestHazards(Vector2 from, Vector2 to, float radius, float time, out ObstacleView hit)
        {
            float minY = Mathf.Min(from.y, to.y) - radius - 1.5f, maxY = Mathf.Max(from.y, to.y) + radius + 1.5f;
            for (int c = 0; c < _chunks.Count; c++)
            {
                var chunk = _chunks[c];
                if (chunk.TopY < minY || chunk.BottomY > maxY) continue;
                foreach (var o in chunk.Obstacles)
                {
                    if (!o.Alive) continue;
                    Box b = o.WorldBox(time);
                    if (Geometry.SweptCircleOverlapsBox(from, to, radius, b)) { hit = o; return true; }
                }
            }
            hit = null;
            return false;
        }

        public void DestroyObstacle(ObstacleView o, float time)
        {
            if (!o.Alive) return;
            Box b = o.WorldBox(time);
            o.Smash();
            o.gameObject.SetActive(false);
            ObstacleDestroyed?.Invoke(b.Center, o.Spec);
        }

        /// <summary>Destroys every live hazard whose centre is within radius of p (Second Chance shockwave).</summary>
        public int ClearHazardsNear(Vector2 p, float radius, float time)
        {
            int n = 0;
            foreach (var chunk in _chunks)
            {
                if (chunk.TopY < p.y - radius - 2f || chunk.BottomY > p.y + radius + 2f) continue;
                foreach (var o in chunk.Obstacles)
                {
                    if (!o.Alive) continue;
                    var b = o.WorldBox(time);
                    if (Vector2.Distance(b.Center, p) < radius + b.Half.x * 0.5f) { DestroyObstacle(o, time); n++; }
                }
            }
            return n;
        }

        public int CollectCoins(Vector2 ballPos, float radius, Action<Vector2> onCollected)
        {
            int n = 0; float r2 = radius * radius;
            foreach (var chunk in _chunks)
            {
                if (chunk.TopY < ballPos.y - 3f || chunk.BottomY > ballPos.y + 3f) continue;
                foreach (var coin in chunk.Coins)
                {
                    if (coin.Collected) continue;
                    if ((coin.Position - ballPos).sqrMagnitude <= r2)
                    {
                        coin.Collected = true; coin.Transform.gameObject.SetActive(false);
                        onCollected?.Invoke(coin.Position); n++;
                    }
                }
            }
            return n;
        }

        public bool CollectPickup(Vector2 ballPos, float radius, out PowerUpKind kind, out Vector2 where)
        {
            foreach (var chunk in _chunks)
            {
                if (chunk.TopY < ballPos.y - 3f || chunk.BottomY > ballPos.y + 3f) continue;
                foreach (var p in chunk.Pickups)
                {
                    if (p.Collected) continue;
                    if ((p.Position - ballPos).magnitude <= radius + 0.6f)
                    {
                        p.Collected = true; p.Transform.gameObject.SetActive(false);
                        kind = p.Kind; where = p.Position; return true;
                    }
                }
            }
            kind = PowerUpKind.None; where = default;
            return false;
        }
    }
}
