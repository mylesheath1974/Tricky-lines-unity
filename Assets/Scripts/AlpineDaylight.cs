using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Shared crisp afternoon alpine daylight palette and course layout so the scene builder,
    /// slope geometry, skybox, and course dressing stay in lockstep.
    /// </summary>
    public static class AlpineDaylight
    {
        public static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        public static readonly Color Zenith = Hex(0x0A368A);
        public static readonly Color SkyCyan = Hex(0x2E7BE0);
        public static readonly Color Horizon = Hex(0xBDDDF8);
        public static readonly Color SunGlow = Hex(0xFFE7B8);
        public static readonly Color SunColor = Hex(0xFFF3DE);
        public static readonly Color CloudColor = new Color(0.95f, 0.97f, 1f, 1f);
        public static readonly Color FogColor = Hex(0xB8D8F5);

        public static readonly Color AmbientSky = new Color(0.48f, 0.70f, 0.96f);
        public static readonly Color AmbientEquator = new Color(0.66f, 0.80f, 0.94f);
        public static readonly Color AmbientGround = new Color(0.44f, 0.56f, 0.72f);

        public static readonly Color PineShadow = Hex(0x1D5438);
        public static readonly Color PineSun = Hex(0x2E7D50);
        public static readonly Color CobaltShadow = Hex(0x2E3F57);
        public static readonly Color GraniteDark = Hex(0x4C5C72);
        public static readonly Color GraniteLight = Hex(0x708299);
        public static readonly Color GlacierIce = Hex(0x52B6F2);
        public static readonly Color GlacierDeep = Hex(0x1B629E);
        public static readonly Color ChaletWood = Hex(0x6E4226);
        public static readonly Color ChaletRoof = Hex(0x3B2A22);
        public static readonly Color ChaletWindowWarm = Hex(0xFFBE55);
        public static readonly Color SnowWhite = new Color(0.93f, 0.96f, 1.0f, 1f);
        public static readonly Color LineCyan = new Color(0.04f, 0.84f, 0.98f, 1f);
        public static readonly Color LineOrange = new Color(0.98f, 0.45f, 0.06f, 1f);

        public const float SunIntensity = 1.55f;
        public static readonly Vector3 SunEuler = new Vector3(36f, 152f, 0f);

        public static Vector3 ToSun
        {
            get { return -(Quaternion.Euler(SunEuler) * Vector3.forward); }
        }

        public const float FogStart = 180f;
        public const float FogEnd = 820f;

        // Five main-run SSX kickers across the 2,050m downhill mountain (X matches MountainCourse.GetMainCenterX(z)):
        // 0: Glacier Summit (z=190), 1: Forest Entry (z=500), 2: Main Forest Big Air (z=700, DemoKickerIndex=2),
        // 3: Post-Halfpipe Drop (z=1500), 4: Ski Village Finale (z=1760).
        public static readonly float[] KickerX = { 10.2f, -3.6f, -23.7f, 1.4f, 9.8f };
        public static readonly float[] KickerZ = { 190f, 500f, 700f, 1500f, 1760f };
        public static readonly int[] KickerSize = { 1, 0, 3, 2, 1 };
        public static readonly float[] KickerLaunchSpeed = { 21.5f, 17.5f, 32.0f, 26.8f, 22.5f };
        public static readonly float[] KickerAirtime = { 2.0f, 1.6f, 2.95f, 2.5f, 2.1f };
    }
}
