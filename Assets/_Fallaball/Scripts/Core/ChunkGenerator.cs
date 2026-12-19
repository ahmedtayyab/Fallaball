using System;
using UnityEngine;

namespace Fallaball.Core
{
    /// <summary>
    /// Builds a deterministic chunk (two hazard rows + coins + optional pickup) from (seed, chunk index, previous chunk).
    ///
    /// FAIRNESS MODEL: every row owns a "guaranteed lane" that no hazard can ever enter, at any moment of its animation.
    /// Moving hazards only occupy space OUTSIDE that lane, and consecutive lanes are always reachable given the ball's
    /// maximum lateral speed and the fall speed. <see cref="ChunkValidator"/> re-checks this independently.
    /// </summary>
    public sealed class ChunkGenerator
    {
        private const float WallThickness = 0.9f;
        private const float WallOverhang = 2f;
        private const float DoorWidth = 1.4f;
        private const float DoorTravel = 1.2f;
        private const float BreakableWidth = 1.3f;
        private const float FieldMargin = 0.15f;
        private const float RotorLength = 2.6f;
        private const float RotorThickness = 0.5f;
        private const float MoverThickness = 0.7f;

        private readonly GameTuning _t;
        private readonly DifficultyModel _d;
        private readonly int _seed;

        public ChunkGenerator(GameTuning tuning, int runSeed)
        {
            _t = tuning;
            _d = new DifficultyModel(tuning);
            _seed = runSeed;
        }

        public ChunkSpec Generate(int index, ChunkSpec previous)
        {
            var rng = new SeededRandom(SeededRandom.Mix(_seed, index));
            var c = new ChunkSpec { Index = index, TopDepth = previous == null ? 0.0 : previous.BottomDepth };
            double depth = c.TopDepth;
            float d01 = _d.Difficulty01(depth);
            float spacing = _d.RowSpacing(depth);
            c.Height = spacing * 2f;
            c.Relaxed = _d.IsRelaxed(depth);

            float half = _t.movement.fieldHalfWidth;
            float prevCenter = previous == null ? 0f : previous.LastRow.Center;
            float prevMin = previous == null ? -1.2f : previous.LastRow.FreeMin;
            float prevMax = previous == null ? 1.2f : previous.LastRow.FreeMax;
            ObstacleKind lastKind = previous == null ? ObstacleKind.Wall : previous.LastRow.Kind;

            for (int k = 0; k < 2; k++)
            {
                float rowY = spacing * (0.5f + k);
                float dy = k == 1 ? spacing : (previous == null ? rowY + 6f : previous.Height - previous.LastRow.Y + rowY);

                float gap = c.Relaxed ? 5.4f : Mathf.Max(_d.MinPassWidth, _d.GapWidth(depth) * rng.Range(0.92f, 1.12f));
                gap = Mathf.Min(gap, half * 2f - 0.6f);

                float travel = _d.MaxTravel(dy, c.BottomDepth);
                float limit = half - gap * 0.5f - FieldMargin;
                float center = Mathf.Clamp(prevCenter + rng.Range(-travel, travel), -limit, limit);

                // Re-centre towards the previous lane if clamping left the edge-to-edge distance too large.
                float edgeDistance = Mathf.Max(0f, Mathf.Max(center - gap * 0.5f - prevMax, prevMin - (center + gap * 0.5f)));
                if (edgeDistance > travel) center += (center > prevCenter ? -1f : 1f) * (edgeDistance - travel + 0.01f);

                float fmin = center - gap * 0.5f, fmax = center + gap * 0.5f;
                ObstacleKind kind = c.Relaxed ? ObstacleKind.Wall : PickKind(rng, depth, d01, lastKind);
                kind = BuildRow(c, rng, kind, rowY, fmin, fmax, half, d01);

                c.Rows.Add(new RowInfo { Y = rowY, FreeMin = fmin, FreeMax = fmax, Kind = kind });
                lastKind = kind;
                prevCenter = center; prevMin = fmin; prevMax = fmax;
            }

            AddCoins(c, rng, previous);
            AddPickup(c, rng);
            return c;
        }

        private ObstacleKind PickKind(SeededRandom rng, double depth, float d01, ObstacleKind last)
        {
            Span<float> w = stackalloc float[5];
            w[(int)ObstacleKind.Wall] = 1f - 0.5f * d01;
            w[(int)ObstacleKind.Mover] = _d.IsUnlocked(ObstacleKind.Mover, depth) ? 0.7f : 0f;
            w[(int)ObstacleKind.Rotor] = _d.IsUnlocked(ObstacleKind.Rotor, depth) ? 0.6f : 0f;
            w[(int)ObstacleKind.Gate] = _d.IsUnlocked(ObstacleKind.Gate, depth) ? 0.6f : 0f;
            w[(int)ObstacleKind.Breakable] = _d.IsUnlocked(ObstacleKind.Breakable, depth) ? 0.5f : 0f;
            if (last != ObstacleKind.Wall) w[(int)last] = 0f; // avoid the same special hazard twice in a row

            float total = 0f;
            for (int i = 0; i < 5; i++) total += w[i];
            float roll = rng.Value * total;
            for (int i = 0; i < 5; i++)
            {
                roll -= w[i];
                if (roll <= 0f) return (ObstacleKind)i;
            }
            return ObstacleKind.Wall;
        }

        private ObstacleKind BuildRow(ChunkSpec c, SeededRandom rng, ObstacleKind kind, float y, float fmin, float fmax, float half, float d01)
        {
            float roomL = fmin + half, roomR = half - fmax;
            switch (kind)
            {
                case ObstacleKind.Mover:
                {
                    float room = Mathf.Max(roomL, roomR);
                    if (room < 1.5f) break;
                    int side = roomL >= roomR ? -1 : 1;
                    float width = Mathf.Min(1.6f, room * 0.7f);
                    c.Obstacles.Add(new ObstacleSpec
                    {
                        Kind = ObstacleKind.Mover, X = side < 0 ? fmin - room * 0.5f : fmax + room * 0.5f, Y = y,
                        Width = width, Height = MoverThickness, Amplitude = (room - width) * 0.5f,
                        Speed = rng.Range(1.0f, 1.7f) * (1f + d01 * 0.8f), Phase = rng.Range(0f, 6.28f)
                    });
                    AddWalls(c, y, side < 0 ? fmin - room : fmin, side < 0 ? fmax : fmax + room, half);
                    return ObstacleKind.Mover;
                }
                case ObstacleKind.Rotor:
                {
                    float radius = Mathf.Sqrt(RotorLength * RotorLength + RotorThickness * RotorThickness) * 0.5f;
                    int s = rng.Sign();
                    float offset = (fmax - fmin) * 0.5f + radius + 0.05f;
                    float center = (fmin + fmax) * 0.5f;
                    AddRotor(c, rng, center + s * offset, y, d01);
                    if (d01 > 0.35f) AddRotor(c, rng, center - s * offset, y, d01);
                    return ObstacleKind.Rotor;
                }
                case ObstacleKind.Gate:
                {
                    bool left = roomL >= DoorWidth, right = roomR >= DoorWidth;
                    if (!left && !right) break;
                    if (left) AddDoor(c, rng, fmin, -1, y);
                    if (right) AddDoor(c, rng, fmax, 1, y);
                    AddWalls(c, y, left ? fmin - DoorWidth : fmin, right ? fmax + DoorWidth : fmax, half);
                    return ObstacleKind.Gate;
                }
                case ObstacleKind.Breakable:
                {
                    int side = roomL >= roomR ? -1 : 1;
                    float room = side < 0 ? roomL : roomR;
                    if (room < BreakableWidth + 0.2f) break;
                    float bx = side < 0 ? fmin - BreakableWidth * 0.5f : fmax + BreakableWidth * 0.5f;
                    c.Obstacles.Add(new ObstacleSpec { Kind = ObstacleKind.Breakable, X = bx, Y = y, Width = BreakableWidth, Height = WallThickness });
                    AddWalls(c, y, side < 0 ? fmin - BreakableWidth : fmin, side < 0 ? fmax : fmax + BreakableWidth, half);
                    for (int i = 0; i < 3; i++) c.Coins.Add(new CoinSpec(bx, y + 0.9f + i * 0.6f)); // reward hidden behind the crate
                    return ObstacleKind.Breakable;
                }
            }
            AddWalls(c, y, fmin, fmax, half);
            return ObstacleKind.Wall;
        }

        private void AddWalls(ChunkSpec c, float y, float leftEdge, float rightEdge, float half)
        {
            if (leftEdge > -half + 0.05f)
            {
                float from = -half - WallOverhang;
                c.Obstacles.Add(new ObstacleSpec { Kind = ObstacleKind.Wall, X = (from + leftEdge) * 0.5f, Y = y, Width = leftEdge - from, Height = WallThickness });
            }
            if (rightEdge < half - 0.05f)
            {
                float to = half + WallOverhang;
                c.Obstacles.Add(new ObstacleSpec { Kind = ObstacleKind.Wall, X = (rightEdge + to) * 0.5f, Y = y, Width = to - rightEdge, Height = WallThickness });
            }
        }

        private static void AddRotor(ChunkSpec c, SeededRandom rng, float x, float y, float d01)
        {
            c.Obstacles.Add(new ObstacleSpec
            {
                Kind = ObstacleKind.Rotor, X = x, Y = y, Width = RotorLength, Height = RotorThickness,
                Speed = rng.Range(40f, 70f) * rng.Sign() * (1f + d01 * 0.7f), Phase = rng.Range(0f, 180f)
            });
        }

        private static void AddDoor(ChunkSpec c, SeededRandom rng, float innerEdge, int side, float y)
        {
            c.Obstacles.Add(new ObstacleSpec
            {
                Kind = ObstacleKind.Gate, X = innerEdge, Y = y, Width = DoorWidth, Height = WallThickness,
                Amplitude = DoorTravel, Side = side, Speed = rng.Range(1.1f, 1.7f), Phase = rng.Range(0f, 6.28f)
            });
        }

        private void AddCoins(ChunkSpec c, SeededRandom rng, ChunkSpec previous)
        {
            RowInfo r0 = c.Rows[0], r1 = c.Rows[1];
            float startX = previous == null ? 0f : previous.LastRow.Center;
            int n0 = c.Relaxed ? 9 : rng.Range(2, 5);
            int n1 = c.Relaxed ? 9 : rng.Range(3, 6);
            Ribbon(c, startX, 0.8f, r0.Center, r0.Y - 1.1f, n0, c.Relaxed ? 1.3f : 0f);
            Ribbon(c, r0.Center, r0.Y + 1.1f, r1.Center, r1.Y - 1.1f, n1, c.Relaxed ? 1.6f : 0.0f);
            Ribbon(c, r1.Center, r1.Y + 1.1f, r1.Center, c.Height - 0.4f, c.Relaxed ? 6 : 2, 0f);
        }

        private static void Ribbon(ChunkSpec c, float x0, float y0, float x1, float y1, int n, float wave)
        {
            if (y1 <= y0) return;
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0.5f : i / (float)(n - 1);
                float x = Mathf.Lerp(x0, x1, Mathf.SmoothStep(0f, 1f, t)) + Mathf.Sin(t * Mathf.PI * 2f) * wave;
                c.Coins.Add(new CoinSpec(x, Mathf.Lerp(y0, y1, t)));
            }
        }

        private void AddPickup(ChunkSpec c, SeededRandom rng)
        {
            if (c.Relaxed || c.Index < 2 || !rng.Chance(_t.world.powerUpChancePerChunk)) return;
            var p = _t.powerUps;
            float total = p.overdriveWeight + p.shieldWeight + p.secondChanceWeight;
            float roll = rng.Value * total;
            PowerUpKind kind = roll < p.overdriveWeight ? PowerUpKind.Overdrive
                : roll < p.overdriveWeight + p.shieldWeight ? PowerUpKind.Shield : PowerUpKind.SecondChance;
            RowInfo r0 = c.Rows[0], r1 = c.Rows[1];
            c.Pickups.Add(new PickupSpec { Kind = kind, X = (r0.Center + r1.Center) * 0.5f, Y = (r0.Y + r1.Y) * 0.5f });
        }
    }
}
