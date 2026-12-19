using System;
using UnityEngine;

namespace Fallaball.Core
{
    /// <summary>
    /// Independent safety check for generated chunks. It does NOT trust the generator: it re-derives that
    /// (1) lanes are wide enough, (2) no hazard can ever enter a lane, (3) consecutive lanes are reachable.
    /// </summary>
    public static class ChunkValidator
    {
        private const float Epsilon = 0.001f;
        private const float RowBand = 2f;

        public static bool Validate(ChunkSpec chunk, ChunkSpec previous, GameTuning tuning, out string error)
        {
            var difficulty = new DifficultyModel(tuning);
            float minPass = difficulty.MinPassWidth;
            float half = tuning.movement.fieldHalfWidth;
            error = null;

            if (chunk.Rows.Count == 0) { error = "chunk has no rows"; return false; }

            foreach (var row in chunk.Rows)
            {
                if (row.Width < minPass - Epsilon) { error = $"lane {row.Width:F2} narrower than {minPass:F2}"; return false; }
                if (row.FreeMin < -half - Epsilon || row.FreeMax > half + Epsilon) { error = "lane outside field"; return false; }
            }

            foreach (var o in chunk.Obstacles)
            {
                Rect b = o.SweptBounds();
                foreach (var row in chunk.Rows)
                {
                    bool sameBand = b.yMin < row.Y + RowBand && b.yMax > row.Y - RowBand;
                    bool intrudes = b.xMin < row.FreeMax - Epsilon && b.xMax > row.FreeMin + Epsilon;
                    if (sameBand && intrudes) { error = $"{o.Kind} at y={o.Y:F2} can enter the guaranteed lane"; return false; }
                }
            }

            if (previous != null)
            {
                float dy = previous.Height - previous.LastRow.Y + chunk.Rows[0].Y;
                if (!Reachable(previous.LastRow, chunk.Rows[0], dy, chunk.BottomDepth, difficulty)) { error = "first lane unreachable from previous chunk"; return false; }
            }
            for (int i = 1; i < chunk.Rows.Count; i++)
            {
                float dy = chunk.Rows[i].Y - chunk.Rows[i - 1].Y;
                if (!Reachable(chunk.Rows[i - 1], chunk.Rows[i], dy, chunk.BottomDepth, difficulty)) { error = "lane unreachable from previous row"; return false; }
            }

            foreach (var coin in chunk.Coins)
                if (Mathf.Abs(coin.X) > half + 0.5f || coin.Y < 0f || coin.Y > chunk.Height) { error = "coin outside chunk"; return false; }
            return true;
        }

        private static bool Reachable(RowInfo from, RowInfo to, float dy, double depth, DifficultyModel d)
        {
            float gapBetweenLanes = Mathf.Max(0f, Mathf.Max(to.FreeMin - from.FreeMax, from.FreeMin - to.FreeMax));
            return gapBetweenLanes <= d.MaxTravel(dy, depth) + Epsilon;
        }
    }
}
