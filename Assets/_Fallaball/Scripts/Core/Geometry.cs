using System;
using UnityEngine;

namespace Fallaball.Core
{
    /// <summary>Oriented rectangle used for every hazard. Rotation is in degrees, counter-clockwise.</summary>
    public struct Box
    {
        public Vector2 Center;
        public Vector2 Half;
        public float RotationDeg;

        public Box(Vector2 center, Vector2 half, float rotationDeg = 0f)
        {
            Center = center; Half = half; RotationDeg = rotationDeg;
        }
    }

    public static class Geometry
    {
        /// <summary>Exact circle vs oriented-box overlap: rotate the circle centre into box space and clamp.</summary>
        public static bool CircleOverlapsBox(Vector2 circleCenter, float radius, in Box box)
        {
            Vector2 d = circleCenter - box.Center;
            if (box.RotationDeg != 0f)
            {
                float a = -box.RotationDeg * Mathf.Deg2Rad;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                d = new Vector2(c * d.x - s * d.y, s * d.x + c * d.y);
            }
            float cx = Mathf.Clamp(d.x, -box.Half.x, box.Half.x);
            float cy = Mathf.Clamp(d.y, -box.Half.y, box.Half.y);
            float dx = d.x - cx, dy = d.y - cy;
            return dx * dx + dy * dy <= radius * radius;
        }

        /// <summary>
        /// Swept test along from→to. Sub-steps are at most half a radius so a very fast ball (Overdrive) can never tunnel through a thin bar.
        /// </summary>
        public static bool SweptCircleOverlapsBox(Vector2 from, Vector2 to, float radius, in Box box)
        {
            float distance = Vector2.Distance(from, to);
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / (radius * 0.5f)));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
                if (CircleOverlapsBox(p, radius, box)) return true;
            }
            return false;
        }
    }
}
