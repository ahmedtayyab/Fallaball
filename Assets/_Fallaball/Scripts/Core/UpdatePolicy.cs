using System;

namespace Fallaball.Core
{
    /// <summary>The newest published build for one platform (fb_latest).</summary>
    [Serializable]
    public sealed class ReleaseInfo
    {
        public string latest, min_supported, url, notes;
    }

    public enum UpdateKind { None, Optional, Required }

    public static class UpdatePolicy
    {
        public static UpdateKind Decide(string current, ReleaseInfo release)
        {
            if (release == null || !TryParse(current, out var have)) return UpdateKind.None;
            if (TryParse(release.min_supported, out var min) && Compare(have, min) < 0) return UpdateKind.Required;
            return TryParse(release.latest, out var latest) && Compare(have, latest) < 0 ? UpdateKind.Optional : UpdateKind.None;
        }

        // "1.2" and "1.2.0" are the same version, so missing parts count as zero.
        private static bool TryParse(string text, out int[] parts)
        {
            parts = null;
            if (string.IsNullOrEmpty(text)) return false;
            var split = text.Trim().Split('.');
            var result = new int[split.Length];
            for (int i = 0; i < split.Length; i++) if (!int.TryParse(split[i], out result[i]) || result[i] < 0) return false;
            parts = result;
            return true;
        }

        private static int Compare(int[] a, int[] b)
        {
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int d = (i < a.Length ? a[i] : 0).CompareTo(i < b.Length ? b[i] : 0);
                if (d != 0) return d;
            }
            return 0;
        }
    }
}
