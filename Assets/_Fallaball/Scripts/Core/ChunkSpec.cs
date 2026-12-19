using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fallaball.Core
{
    public enum ObstacleKind { Wall, Mover, Rotor, Gate, Breakable }

    public enum PowerUpKind { None, Overdrive, Shield, SecondChance }

    /// <summary>
    /// One hazard inside a chunk. Positions are chunk-local: x is world x, y is the distance BELOW the chunk top
    /// (so the world position of the hazard is chunkTopY - y).
    /// </summary>
    [Serializable]
    public struct ObstacleSpec
    {
        public ObstacleKind Kind;
        public float X, Y, Width, Height;
        /// <summary>Mover: half travel. Gate: how far the door retracts into the wall.</summary>
        public float Amplitude;
        /// <summary>Mover/Gate: radians per second. Rotor: degrees per second.</summary>
        public float Speed;
        public float Phase;
        /// <summary>Gate only: -1 = left door, +1 = right door. X is the door's closed inner edge.</summary>
        public int Side;

        /// <summary>0 = fully open, 1 = fully closed.</summary>
        public float GateClosedness(float time) => Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * Mathf.Sin(Speed * time + Phase));

        /// <summary>Box in chunk-local coordinates (y negative = further down) at the given run time.</summary>
        public Box BoxAt(float time)
        {
            switch (Kind)
            {
                case ObstacleKind.Mover:
                    return new Box(new Vector2(X + Amplitude * Mathf.Sin(Speed * time + Phase), -Y), new Vector2(Width * 0.5f, Height * 0.5f));
                case ObstacleKind.Rotor:
                    return new Box(new Vector2(X, -Y), new Vector2(Width * 0.5f, Height * 0.5f), Phase + Speed * time);
                case ObstacleKind.Gate:
                    float open = 1f - GateClosedness(time);
                    return new Box(new Vector2(X + Side * (Width * 0.5f + open * Amplitude), -Y), new Vector2(Width * 0.5f, Height * 0.5f));
                default:
                    return new Box(new Vector2(X, -Y), new Vector2(Width * 0.5f, Height * 0.5f));
            }
        }

        /// <summary>Conservative bounds (min/max x and y, chunk-local y-down) covering every position this hazard can ever occupy.</summary>
        public Rect SweptBounds()
        {
            switch (Kind)
            {
                case ObstacleKind.Mover:
                    return Rect.MinMaxRect(X - Amplitude - Width * 0.5f, Y - Height * 0.5f, X + Amplitude + Width * 0.5f, Y + Height * 0.5f);
                case ObstacleKind.Rotor:
                    float r = Mathf.Sqrt(Width * Width + Height * Height) * 0.5f;
                    return Rect.MinMaxRect(X - r, Y - r, X + r, Y + r);
                case ObstacleKind.Gate:
                    float a = X, b = X + Side * (Width + Amplitude);
                    return Rect.MinMaxRect(Mathf.Min(a, b), Y - Height * 0.5f, Mathf.Max(a, b), Y + Height * 0.5f);
                default:
                    return Rect.MinMaxRect(X - Width * 0.5f, Y - Height * 0.5f, X + Width * 0.5f, Y + Height * 0.5f);
            }
        }
    }

    [Serializable]
    public struct CoinSpec { public float X, Y; public CoinSpec(float x, float y) { X = x; Y = y; } }

    [Serializable]
    public struct PickupSpec { public PowerUpKind Kind; public float X, Y; }

    /// <summary>A row is one "line" of hazards together with the lane that is GUARANTEED free of any hazard at every moment.</summary>
    [Serializable]
    public struct RowInfo
    {
        public float Y, FreeMin, FreeMax;
        public ObstacleKind Kind;
        public float Center => (FreeMin + FreeMax) * 0.5f;
        public float Width => FreeMax - FreeMin;
    }

    public sealed class ChunkSpec
    {
        public int Index;
        public double TopDepth;
        public float Height;
        public bool Relaxed;
        public List<ObstacleSpec> Obstacles = new List<ObstacleSpec>(8);
        public List<CoinSpec> Coins = new List<CoinSpec>(24);
        public List<PickupSpec> Pickups = new List<PickupSpec>(1);
        public List<RowInfo> Rows = new List<RowInfo>(2);

        public RowInfo LastRow => Rows[Rows.Count - 1];
        public double BottomDepth => TopDepth + Height;
    }
}
