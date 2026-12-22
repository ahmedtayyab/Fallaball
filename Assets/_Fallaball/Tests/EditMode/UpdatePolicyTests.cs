using Fallaball.Core;
using NUnit.Framework;

namespace Fallaball.Tests
{
    public sealed class UpdatePolicyTests
    {
        private static ReleaseInfo R(string latest, string min = "0") => new ReleaseInfo { latest = latest, min_supported = min };

        [TestCase("0.1.0", "0.2.0", UpdateKind.Optional)]
        [TestCase("0.9.0", "0.10.0", UpdateKind.Optional)]
        [TestCase("0.2.0", "0.2", UpdateKind.None)]
        [TestCase("0.3.0", "0.2.0", UpdateKind.None)]
        [TestCase("0.1.0", "garbage", UpdateKind.None)]
        public void ComparesVersions(string current, string latest, UpdateKind expected) => Assert.AreEqual(expected, UpdatePolicy.Decide(current, R(latest)));

        [Test] public void BelowMinimumIsRequired() => Assert.AreEqual(UpdateKind.Required, UpdatePolicy.Decide("0.1.0", R("0.3.0", "0.2.0")));
        [Test] public void NothingAnnouncedMeansNone() => Assert.AreEqual(UpdateKind.None, UpdatePolicy.Decide("0.1.0", null));
    }
}
