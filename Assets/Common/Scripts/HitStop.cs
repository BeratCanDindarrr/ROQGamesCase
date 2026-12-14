using DG.Tweening;
using UnityEngine;

namespace RoqCase.Common
{
    // Freezes game time for a few frames on a real impact. Tweens that must keep moving need SetUpdate(true).
    public static class HitStop
    {
        private static Tween _restore;

        public static void Play(float duration = 0.06f, float timeScale = 0.02f)
        {
            _restore?.Kill();
            Time.timeScale = timeScale;
            _restore = DOVirtual.DelayedCall(duration, Reset, ignoreTimeScale: true);
        }

        public static void Reset()
        {
            _restore?.Kill();
            _restore = null;
            Time.timeScale = 1f;
        }
    }
}
