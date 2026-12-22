using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Shared SSX Tricky bluebird-day palette and sun direction.
    /// Scene lighting, the skybox material, course markings, and peak face splits all read from here
    /// so the run stays one crisp afternoon instead of drifting back toward dusk.
    /// </summary>
    public static class AlpineDaylight
    {
        public static Color Hex(int rgb)
        {
            return new Color(
                ((rgb >> 16) & 255) / 255f,
                ((rgb >> 8) & 255) / 255f,
                (rgb & 255) / 255f,
                1f);
        }

        public static readonly Color Zenith = Hex(0x1464D2);
        public static readonly Color SkyCyan = Hex(0x63B8FF);
        public static readonly Color Horizon = Hex(0xDDF2FF);
        public static readonly Color SunGlow = Hex(0xFFE8B5);
        public static readonly Color SunColor = Hex(0xFFF7E6);
        public static readonly Color CloudColor = new Color(0.96f, 0.98f, 1f, 1f);
        public static readonly Color FogColor = Hex(0xC5E6FF);

        public static readonly Color AmbientSky = new Color(0.48f, 0.74f, 1f);
        public static readonly Color AmbientEquator = new Color(0.80f, 0.94f, 0.99f);
        public static readonly Color AmbientGround = new Color(0.52f, 0.74f, 0.96f);

        public static readonly Color PineShadow = Hex(0x1E5B3A);
        public static readonly Color PineSun = Hex(0x2B7A4B);
        public static readonly Color CobaltShadow = new Color(0.22f, 0.48f, 0.92f);
        public static readonly Color SnowWhite = new Color(0.96f, 0.985f, 1f, 1f);
        public static readonly Color LineCyan = new Color(0.05f, 0.92f, 1f, 1f);
        public static readonly Color LineOrange = new Color(1f, 0.48f, 0.06f, 1f);

        public const float SunIntensity = 2.0f;
        public static readonly Vector3 SunEuler = new Vector3(40f, 165f, 0f);

        public static Vector3 ToSun
        {
            get { return -(Quaternion.Euler(SunEuler) * Vector3.forward); }
        }

        public const float FogStart = 120f;
        public const float FogEnd = 450f;

        public static readonly float[] KickerX = { 0f, -8f, 7f, 0f };
        public static readonly float[] KickerZ = { 160f, 410f, 700f, 960f };
    }
}
