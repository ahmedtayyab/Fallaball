using System.Collections;
using Fallaball.Core;
using Fallaball.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Fallaball.Tests
{
    /// <summary>Boots the real scene and drives the real run loop with the autopilot (no mocks).</summary>
    public class RunFlowTests
    {
        private IEnumerator Boot()
        {
            SceneManager.LoadScene("Main");
            yield return null; yield return null;
            Assert.IsNotNull(GameBootstrap.Instance, "GameBootstrap did not start");
        }

        [UnityTest]
        public IEnumerator MenuAttractModeRunsWithoutErrors()
        {
            yield return Boot();
            var run = GameBootstrap.Instance.Run;
            Assert.AreEqual(RunState.Menu, run.State);
            double d0 = run.Depth;
            yield return new WaitForSeconds(2f);
            Assert.Greater(run.Depth, d0 + 5, "attract-mode ball should be falling behind the menu");
        }

        [UnityTest]
        public IEnumerator AutopilotRunSurvivesAndScores()
        {
            yield return Boot();
            var g = GameBootstrap.Instance;
            g.StartRunFromMenu();
            g.Run.Autopilot = true;
            Time.timeScale = 4f;
            float t0 = Time.realtimeSinceStartup;
            // wait on simulated progress, not wall time: frame rate in batch mode is not guaranteed
            while (g.Run.Depth < 200 && g.Run.State == RunState.Playing && Time.realtimeSinceStartup - t0 < 90f) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(RunState.Playing, g.Run.State, "autopilot must not die on the easy opening");
            Assert.Greater(g.Run.Depth, 150);
            Assert.Greater(g.Run.Coins, 0, "autopilot passes through coin lines");
        }

        [UnityTest]
        public IEnumerator FloatingOriginKeepsBallNearZeroAndDepthContinuous()
        {
            yield return Boot();
            var g = GameBootstrap.Instance;
            var cfg = GameConfig.Load();
            float old = cfg.tuning.world.floatingOriginThreshold;
            cfg.tuning.world.floatingOriginThreshold = 120f;
            try
            {
                g.StartRunFromMenu();
                g.Run.Autopilot = true; g.Run.Invincible = true;
                Time.timeScale = 6f;
                double lastDepth = 0; float maxAbsY = 0f;
                float t0 = Time.realtimeSinceStartup;
                while (lastDepth < 500 && Time.realtimeSinceStartup - t0 < 90f)
                {
                    yield return null;
                    Assert.GreaterOrEqual(g.Run.Depth, lastDepth, "depth must never go backwards when the origin shifts");
                    lastDepth = g.Run.Depth;
                    maxAbsY = Mathf.Max(maxAbsY, Mathf.Abs(g.Run.Ball.Position.y));
                }
                Time.timeScale = 1f;
                Assert.Greater(Mathf.Abs(g.Run.World.OriginShift), 100f, "origin should have shifted at least once");
                Assert.Less(maxAbsY, 120f + 10f, "ball must stay near the origin");
                Assert.Greater(lastDepth, 450);
            }
            finally { cfg.tuning.world.floatingOriginThreshold = old; Time.timeScale = 1f; }
        }

        [UnityTest]
        public IEnumerator DeathProducesResultsAndSavesProgress()
        {
            yield return Boot();
            var g = GameBootstrap.Instance;
            int runsBefore = g.Save.totalRuns;
            g.StartRunFromMenu();
            g.Run.Autopilot = false;
            // never steer: ball falls straight and eventually hits a wall/obstacle
            Time.timeScale = 6f;
            float t0 = Time.realtimeSinceStartup;
            while (g.Run.State != RunState.Ended && Time.realtimeSinceStartup - t0 < 40f) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(RunState.Ended, g.Run.State);
            Assert.AreEqual(runsBefore + 1, g.Save.totalRuns);
            Assert.GreaterOrEqual(g.Save.bestDepth, g.Run.LastResult.DepthMeters);
        }
    }
}
