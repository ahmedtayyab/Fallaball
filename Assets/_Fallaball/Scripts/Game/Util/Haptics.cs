using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>Gentle vibration feedback. Android only (no-op elsewhere); respects the Haptics setting.</summary>
    public static class Haptics
    {
        public static bool Enabled = true;
#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _vibrator;
        private static bool _failed;
#endif

        public static void Light() => Pulse(12);
        public static void Medium() => Pulse(28);
        public static void Heavy() => Pulse(60);

        public static void Pulse(long milliseconds)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_failed) return;
            try
            {
                if (_vibrator == null)
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                _vibrator.Call("vibrate", milliseconds);
            }
            catch (System.Exception) { _failed = true; }
            if (false) Handheld.Vibrate(); // referenced so Unity adds the VIBRATE permission to the manifest
#endif
        }
    }
}
