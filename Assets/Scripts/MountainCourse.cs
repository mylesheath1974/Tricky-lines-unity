using UnityEngine;

namespace AlpineShred
{
    public enum MountainZone
    {
        GlacierSummit = 0,
        ForestAndCave = 1,
        HalfpipeCanyon = 2,
        SkiVillage = 3
    }

    /// <summary>
    /// Shared parametric 3D mountain surface for Alpine Shred's 2,050m continuous downhill run.
    /// Single source of truth for terrain mesh generation, rider physics, rival AI, ragdoll ground
    /// sampling, camera cave clearance, kickers, rails, trees, rocks, cave, halfpipe, and village.
    /// </summary>
    public static class MountainCourse
    {
        public const float CourseLength = 2050f;
        public const float FinishZ = 2000f;
        public const float SummitElevation = 310f;

        // Zone Z boundaries
        public const float GlacierEndZ = 450f;
        public const float CaveZoneEndZ = 950f;
        public const float HalfpipeStartZ = 950f;
        public const float HalfpipeEndZ = 1450f;
        public const float VillageStartZ = 1660f;

        // Ice Cave Shortcut parameters (cuts straight/inside while main run curves left)
        public const float CaveEntryZ = 560f;
        public const float CaveExitZ = 835f;
        public const float CaveCenterX = 17f;
        public const float CaveHalfWidth = 9.5f;
        public const float CaveCeilingHeight = 11.0f;

        // Halfpipe Canyon parameters
        public const float HalfpipeFlatHalfWidth = 9.0f;
        public const float HalfpipeTotalHalfWidth = 21.0f;
        public const float HalfpipeWallHeight = 8.0f;

        public static MountainZone GetZone(float z)
        {
            if (z < GlacierEndZ) return MountainZone.GlacierSummit;
            if (z < CaveZoneEndZ) return MountainZone.ForestAndCave;
            if (z < HalfpipeEndZ) return MountainZone.HalfpipeCanyon;
            return MountainZone.SkiVillage;
        }

        /// <summary>Smooth C1 centerline X of the main groomed downhill run at distance z.</summary>
        public static float GetMainCenterX(float z)
        {
            // Zone 1 (0..450): gentle right sweep out of the glacier summit (+12m at z=210)
            float g1 = SmoothBell(z, 60f, 430f) * 12f;
            // Zone 2 (450..950): wide left forest sweep (-24m around z=700) opening space for the Ice Cave shortcut on the right (+17m)
            float g2 = -SmoothBell(z, 430f, 940f) * 24f;
            // Zone 3 (950..1450): pure straight Halfpipe Canyon (centerX = 0)
            // Zone 4 (1450..1920): scenic right sweep (+14m around z=1660), straightening into Ski Village finish plaza
            float g4 = SmoothBell(z, 1460f, 1890f) * 14f;
            return g1 + g2 + g4;
        }

        /// <summary>Main groomed run half-width at distance z.</summary>
        public static float GetMainHalfWidth(float z)
        {
            float hp = HalfpipeBlend(z);
            float baseW = Mathf.Lerp(23f, HalfpipeTotalHalfWidth, hp);
            // Slightly wider festive finish plaza at the Ski Village
            float plaza = SmoothStep(1860f, 1980f, z) * 5f;
            return baseW + plaza;
        }

        /// <summary>Rideable lateral bounds [minX, maxX] at distance z, including the Ice Cave split path.</summary>
        public static void GetRideableBounds(float z, out float minX, out float maxX)
        {
            float cx = GetMainCenterX(z);
            float hw = GetMainHalfWidth(z);
            minX = cx - hw;
            maxX = cx + hw;

            // Widen right bound smoothly across the Ice Cave shortcut approach, tunnel, and exit merge
            float caveOpen = SmoothBell(z, 480f, 910f);
            if (caveOpen > 0.01f)
            {
                float caveRight = CaveCenterX + CaveHalfWidth;
                maxX = Mathf.Max(maxX, Mathf.Lerp(cx + hw, caveRight, Mathf.Clamp01(caveOpen * 1.6f)));
            }
        }

        /// <summary>0..1 blend weight for the carved U-shaped Halfpipe Canyon.</summary>
        public static float HalfpipeBlend(float z)
        {
            float fadeIn = SmoothStep(HalfpipeStartZ - 35f, HalfpipeStartZ + 45f, z);
            float fadeOut = 1f - SmoothStep(HalfpipeEndZ - 45f, HalfpipeEndZ + 35f, z);
            return fadeIn * fadeOut;
        }

        /// <summary>Base downhill elevation along the run centerline (continuous, ~300m total drop).</summary>
        public static float SampleBaseElevation(float z)
        {
            float zc = Mathf.Clamp(z, -60f, CourseLength + 80f);
            // Smooth piecewise-integrated downhill slope:
            // Glacier Summit: steeper ~0.195 drop
            // Forest & Cave: lively ~0.145 drop
            // Halfpipe Canyon: steady ~0.135 drop
            // Ski Village Finish: mellow ~0.105 drop into flat finish plaza
            float baseDrop = zc * 0.148f;
            // Extra steepness in Glacier Summit (z < 450)
            float glacierExtra = (1f - SmoothStep(0f, 460f, zc)) * 22f;
            // Gentle leveling at the Ski Village finish plaza (z > 1880)
            float plazaLift = SmoothStep(1860f, 2060f, zc) * 14f;
            // Subtle rolling alpine terrain swells for authentic downhill rhythm
            float swell = Mathf.Sin(zc * 0.014f) * 1.8f * (1f - SmoothStep(1850f, 1980f, zc));
            return SummitElevation - baseDrop + glacierExtra + plazaLift + swell;
        }

        /// <summary>Exact snow surface height Y at world position (x, z).</summary>
        public static float SampleHeight(float x, float z)
        {
            float y = SampleBaseElevation(z);

            // 1. Halfpipe Canyon carved U-walls (z = 950..1450)
            float hp = HalfpipeBlend(z);
            if (hp > 0.0001f)
            {
                float cx = GetMainCenterX(z);
                float adx = Mathf.Abs(x - cx);
                if (adx > HalfpipeFlatHalfWidth)
                {
                    float t = Mathf.Clamp01((adx - HalfpipeFlatHalfWidth) / (HalfpipeTotalHalfWidth - HalfpipeFlatHalfWidth));
                    // Smooth parabolic quarter-pipe transition wall rising +8.0m to the lip
                    float wall = Mathf.Pow(t, 2.05f) * HalfpipeWallHeight;
                    y += wall * hp;
                }
            }

            // 2. Gentle sculpted snowbank shoulders outside the rideable corridor (for natural valley framing)
            GetRideableBounds(z, out float minX, out float maxX);
            float outDist = 0f;
            if (x < minX) outDist = minX - x;
            else if (x > maxX) outDist = x - maxX;
            if (outDist > 0f)
            {
                // Soft snow berm outside run edges (gentler on halfpipe decks which are already elevated)
                float bermMax = Mathf.Lerp(3.2f, 0.0f, hp);
                float bt = Mathf.Clamp01(outDist / 11f);
                y += SmoothStep(0f, 1f, bt) * bermMax;
            }

            return y;
        }

        /// <summary>Analytical finite-difference surface normal at world position (x, z).</summary>
        public static Vector3 SampleNormal(float x, float z)
        {
            const float eps = 0.45f;
            float hL = SampleHeight(x - eps, z);
            float hR = SampleHeight(x + eps, z);
            float hB = SampleHeight(x, z - eps);
            float hF = SampleHeight(x, z + eps);
            Vector3 n = new Vector3(hL - hR, 2f * eps, hB - hF);
            return n.sqrMagnitude > 0.00001f ? n.normalized : Vector3.up;
        }

        /// <summary>Downhill slope dY/dZ and cross-slope dY/dX at (x, z) for smooth grounded velocity projection.</summary>
        public static void SampleSlopeDerivatives(float x, float z, out float dydx, out float dydz)
        {
            const float eps = 0.5f;
            dydx = (SampleHeight(x + eps, z) - SampleHeight(x - eps, z)) / (2f * eps);
            dydz = (SampleHeight(x, z + eps) - SampleHeight(x, z - eps)) / (2f * eps);
        }

        /// <summary>Returns true if (x, z) is inside the Ice Cave Shortcut tunnel footprint.</summary>
        public static bool IsInsideIceCave(float x, float z, out float floorY, out float ceilingY)
        {
            floorY = SampleHeight(x, z);
            ceilingY = floorY + CaveCeilingHeight;
            if (z < CaveEntryZ - 14f || z > CaveExitZ + 14f) return false;
            float dx = Mathf.Abs(x - CaveCenterX);
            if (dx > CaveHalfWidth + 1.5f) return false;
            // Arch profile lowers gently near the side walls
            float u = Mathf.Clamp01(dx / (CaveHalfWidth + 1.5f));
            float arch = Mathf.Sqrt(Mathf.Max(0.15f, 1f - u * u * 0.78f));
            ceilingY = floorY + CaveCeilingHeight * arch;
            return true;
        }

        /// <summary>Normalized lateral coordinate in [-1, 1] relative to the nearest groomed lane (for snow shader corduroy & lines).</summary>
        public static float SampleLaneNormalizedX(float x, float z)
        {
            float cx = GetMainCenterX(z);
            float hw = GetMainHalfWidth(z);
            float mainNorm = (x - cx) / Mathf.Max(1f, hw);

            // Inside the Ice Cave shortcut corridor, map cleanly to [-1, 1] across the cave floor
            if (z >= CaveEntryZ - 35f && z <= CaveExitZ + 35f)
            {
                float caveNorm = (x - CaveCenterX) / CaveHalfWidth;
                if (Mathf.Abs(caveNorm) < Mathf.Abs(mainNorm))
                {
                    return caveNorm;
                }
            }
            return mainNorm;
        }

        /// <summary>Zone tint factor for shader: 0 = crisp alpine snow, 1 = icy glacier/cave blue sheen.</summary>
        public static float SampleGlacierTint(float x, float z)
        {
            float glacier = (1f - SmoothStep(260f, 460f, z)) * 0.55f;
            float cave = 0f;
            if (IsInsideIceCave(x, z, out _, out _))
            {
                float fade = SmoothStep(CaveEntryZ - 14f, CaveEntryZ + 18f, z)
                           * (1f - SmoothStep(CaveExitZ - 18f, CaveExitZ + 14f, z));
                cave = fade * 0.85f;
            }
            return Mathf.Clamp01(Mathf.Max(glacier, cave));
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
            return t * t * (3f - 2f * t);
        }

        private static float SmoothBell(float z, float start, float end)
        {
            if (z <= start || z >= end) return 0f;
            float u = (z - start) / (end - start);
            float s = Mathf.Sin(u * Mathf.PI);
            return s * s;
        }
    }
}
