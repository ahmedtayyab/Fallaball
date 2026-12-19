using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>
    /// Measures real frame times during runs and appends a summary line to persistentDataPath/perf_log.csv.
    /// This is how performance is *measured on a device* instead of claimed: pull the file with adb and read the numbers.
    /// Also drives the Auto graphics tier (drops to Low if the device cannot hold the target frame rate).
    /// </summary>
    public sealed class PerformanceMonitor
    {
        private const int Capacity = 36000; // 10 minutes at 60 fps
        private readonly float[] _frames = new float[Capacity];
        private int _count;
        private float _recentSum; private int _recentCount;
        private readonly string _path;

        public float AverageFps { get; private set; }
        public float WorstFrameMs { get; private set; }
        /// <summary>Raised once when sustained slow frames are detected (used by the Auto tier).</summary>
        public event Action SustainedSlow;
        private bool _slowRaised;

        public PerformanceMonitor() { _path = Path.Combine(Application.persistentDataPath, "perf_log.csv"); }

        private float _runTime;
        /// <summary>Allows the slow-frame event to fire again (after the tier was stepped down).</summary>
        public void ResetSlow() { _slowRaised = false; _runTime = 0f; _recentSum = 0; _recentCount = 0; }

        public void BeginRun() { _runTime = 0f; _count = 0; _recentSum = 0; _recentCount = 0; WorstFrameMs = 0; }

        public void Sample(float unscaledDt, float targetFps)
        {
            if (_count < Capacity) _frames[_count++] = unscaledDt;
            WorstFrameMs = Mathf.Max(WorstFrameMs, unscaledDt * 1000f);
            _recentSum += unscaledDt; _recentCount++; _runTime += unscaledDt;
            if (_recentCount >= 90)
            {
                float avg = _recentSum / _recentCount;
                AverageFps = 1f / Mathf.Max(0.0001f, avg);
                if (!_slowRaised && AverageFps < targetFps * 0.9f && _runTime > 6f) { _slowRaised = true; SustainedSlow?.Invoke(); }
                _recentSum = 0; _recentCount = 0;
            }
        }

        public void EndRun(int depthMeters, string tier, int targetFps)
        {
            if (_count < 120) return;
            var copy = new float[_count]; Array.Copy(_frames, copy, _count);
            double sum = 0; int over = 0; float limit = 1.25f / targetFps;
            foreach (float f in copy) { sum += f; if (f > limit) over++; }
            Array.Sort(copy);
            float p99 = copy[Mathf.Min(copy.Length - 1, (int)(copy.Length * 0.99f))] * 1000f;
            float avgFps = (float)(copy.Length / sum);
            try
            {
                bool exists = File.Exists(_path);
                var sb = new StringBuilder();
                if (!exists) sb.AppendLine("utc,device,gpu,os,unity,tier,target_fps,frames,avg_fps,p99_ms,worst_ms,pct_over_budget,depth_m");
                sb.Append(DateTime.UtcNow.ToString("s")).Append(',')
                  .Append(Escape(SystemInfo.deviceModel)).Append(',').Append(Escape(SystemInfo.graphicsDeviceName)).Append(',').Append(Escape(SystemInfo.operatingSystem)).Append(',')
                  .Append(Application.unityVersion).Append(',').Append(tier).Append(',').Append(targetFps).Append(',').Append(copy.Length).Append(',')
                  .Append(avgFps.ToString("F1")).Append(',').Append(p99.ToString("F1")).Append(',').Append(WorstFrameMs.ToString("F1")).Append(',')
                  .Append((100f * over / copy.Length).ToString("F1")).Append(',').Append(depthMeters).AppendLine();
                File.AppendAllText(_path, sb.ToString());
            }
            catch (Exception e) { Debug.LogWarning("Perf log failed: " + e.Message); }
        }

        private static string Escape(string s) => "\"" + (s ?? "").Replace("\"", "'") + "\"";
    }
}
