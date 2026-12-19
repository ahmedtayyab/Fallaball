using Fallaball.Core;
using NUnit.Framework;

namespace Fallaball.Tests
{
    public class ZoneAndSpeedTests
    {
        [Test]
        public void FallSpeed_RisesSteadilyAndNeverDrops()
        {
            var d = new DifficultyModel(GameTuning.CreateDefault());
            float prev = d.FallSpeed(0);
            Assert.AreEqual(7f, prev, 0.001f);
            for (int m = 10; m <= 4000; m += 10)
            {
                float s = d.FallSpeed(m);
                Assert.GreaterOrEqual(s, prev, "speed dropped at " + m + " m");
                prev = s;
            }
            Assert.AreEqual(20f, d.FallSpeed(3000), 0.001f);
            Assert.Greater(d.FallSpeed(300), d.FallSpeed(0) + 0.5f, "the ramp must be noticeable early");
        }

        [Test]
        public void Zones_FollowFixedOrder_AndRepeat()
        {
            AtmosphereModel.ZoneAt(0, out int z0, out float t0);
            Assert.AreEqual(0, z0); Assert.AreEqual(0f, t0);
            AtmosphereModel.ZoneAt(AtmosphereModel.ZoneLength + 100, out int z1, out _);
            Assert.AreEqual(1, z1);
            AtmosphereModel.ZoneAt(AtmosphereModel.ZoneLength * AtmosphereModel.Zones.Length + 100, out int zWrap, out _);
            Assert.AreEqual(0, zWrap, "zone sequence repeats after the last zone");
        }

        [Test]
        public void ZoneTransition_IsContinuous()
        {
            var m = new AtmosphereModel(new AtmosphereTuning(), 1);
            var prev = m.EvaluateAtDepth(0, out _, out _, out _, out _);
            for (int depth = 1; depth < 2500; depth++)
            {
                var s = m.EvaluateAtDepth(depth, out _, out _, out _, out _);
                Assert.Less(UnityEngine.Mathf.Abs(s.SkyTop.r - prev.SkyTop.r), 0.05f, "sky colour jumped at " + depth + " m");
                Assert.Less(UnityEngine.Mathf.Abs(s.Rain - prev.Rain), 0.05f, "rain jumped at " + depth + " m");
                prev = s;
            }
        }

        [Test]
        public void Atmosphere_IsDeterministicByDepth()
        {
            var a = new AtmosphereModel(new AtmosphereTuning(), 3).EvaluateAtDepth(777, out int za, out _, out _, out _);
            var b = new AtmosphereModel(new AtmosphereTuning(), 99).EvaluateAtDepth(777, out int zb, out _, out _, out _);
            Assert.AreEqual(za, zb); Assert.AreEqual(a.SkyTop, b.SkyTop);
        }
    }
}
