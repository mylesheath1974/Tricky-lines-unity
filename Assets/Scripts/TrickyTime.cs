using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Keeps Time.timeScale and Time.fixedDeltaTime paired so hit-stop and Uber
    /// slow-mo never leave physics stepping at the wrong rate.
    /// </summary>
    public static class TrickyTime
    {
        public const float BaseFixedDelta = 0.02f;

        public static void Apply(float timeScale)
        {
            float scale = timeScale > 0.001f ? timeScale : 1f;
            Time.timeScale = scale;
            Time.fixedDeltaTime = BaseFixedDelta * scale;
        }

        public static void RestoreGameplay()
        {
            Apply(1f);
        }

        public static void RestoreAfterOverride(UberTrickSystem uberSystem)
        {
            if (uberSystem != null && uberSystem.IsUberActive)
            {
                Apply(uberSystem.uberSlowMoScale);
                return;
            }

            RestoreGameplay();
        }
    }
}
