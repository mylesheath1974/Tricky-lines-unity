using System.Collections.Generic;
using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Procedural alpine course art for the full 2,050m continuous downhill mountain:
    /// Zone 1 Glacier Summit blue-ice walls, Zone 2 layered pine forest & glowing Ice Cave shortcut,
    /// Zone 3 Halfpipe Canyon deck banners & rim markers, Zone 4 overhead Ski-Lift & Alpine Ski Village
    /// timber chalets with warm glowing windows, multi-ridge distant alpine peaks, and fireworks.
    /// </summary>
    public class CourseArtDressing : MonoBehaviour
    {
        public float slopeLength = MountainCourse.CourseLength;
        public float slopeWidth = 48f;
        public float pineCullBehind = 50f;
        public float pineCullAhead = 320f;

        public TrickyFireworksDirector Fireworks { get; private set; }

        private Transform _player;
        private Transform[] _pineChunks;
        private float[] _pineChunkCenterZ;
        private float _nextCullTime;

        private void Start()
        {
            EnsureChunkedForest();
        }

        public void EnsureChunkedForest()
        {
            if (transform.Find("PineChunk_0") == null) Build();
            CachePineChunks();
            CullPineChunks();
        }

        private void LateUpdate()
        {
            if (_pineChunks == null || _pineChunks.Length == 0) return;
            if (Time.unscaledTime < _nextCullTime) return;
            _nextCullTime = Time.unscaledTime + 0.25f;
            CullPineChunks();
        }

        public void Build()
        {
            ClearChildren();
            HidePrototypePines();
            slopeLength = MountainCourse.CourseLength;

            Material pineShade = CreateLitMat("AlpinePineShadeMat", AlpineDaylight.PineShadow, 0.78f, 0.0f);
            Material pineSun = CreateLitMat("AlpinePineSunMat", AlpineDaylight.PineSun, 0.72f, 0.0f);
            Material snowCapMat = CreateSnowCapMat();
            Material trunkMat = CreateLitMat("AlpineTrunkMat", new Color(0.27f, 0.17f, 0.10f), 0.84f, 0.0f);
            Material rockDark = CreateLitMat("AlpinePeakRockDarkMat", AlpineDaylight.GraniteDark, 0.82f, 0.04f);
            Material rockLight = CreateLitMat("AlpinePeakRockLightMat", AlpineDaylight.GraniteLight, 0.76f, 0.05f);
            Material glacierIce = CreateEmissiveMat("GlacierBlueIceMat", AlpineDaylight.GlacierIce, 0.35f);
            Material glacierDeep = CreateEmissiveMat("GlacierDeepIceMat", AlpineDaylight.GlacierDeep, 0.22f);
            Material caveGlowIce = CreateEmissiveMat("IceCaveInteriorGlowMat", new Color(0.22f, 0.78f, 1.0f), 0.85f);
            Material metalMat = CreateLitMat("AlpineGateMetalMat", new Color(0.14f, 0.18f, 0.26f), 0.34f, 0.68f);
            Material woodMat = CreateLitMat("SlalomWoodMat", new Color(0.42f, 0.26f, 0.14f), 0.80f, 0.0f);
            Material chaletWood = CreateLitMat("ChaletWoodMat", AlpineDaylight.ChaletWood, 0.76f, 0.0f);
            Material chaletRoof = CreateLitMat("ChaletRoofMat", AlpineDaylight.ChaletRoof, 0.72f, 0.05f);
            Material chaletWindow = CreateEmissiveMat("ChaletWarmWindowMat", AlpineDaylight.ChaletWindowWarm, 1.85f);
            Material cyanGlow = CreateEmissiveMat("DressingCyanNeon", AlpineDaylight.LineCyan, 1.9f);
            Material magentaGlow = CreateEmissiveMat("DressingMagentaNeon", new Color(0.98f, 0.24f, 0.66f), 1.8f);
            Material orangeGlow = CreateEmissiveMat("DressingOrangeNeon", AlpineDaylight.LineOrange, 1.85f);
            Material goldGlow = CreateEmissiveMat("DressingGoldNeon", new Color(1.0f, 0.80f, 0.22f), 1.75f);
            Material bannerFrame = CreateLitMat("BannerFrameMat", new Color(0.09f, 0.13f, 0.20f), 0.38f, 0.55f);
            Material netOrange = CreateNetMat("SafetyNetOrange", new Color(0.98f, 0.44f, 0.05f, 0.82f));
            Material netCyan = CreateNetMat("SafetyNetCyan", new Color(0.08f, 0.80f, 0.98f, 0.78f));
            Material flagOrange = CreateEmissiveMat("SlalomFlagOrange", new Color(1f, 0.44f, 0.05f), 0.45f);
            Material flagCyan = CreateEmissiveMat("SlalomFlagCyan", new Color(0.05f, 0.84f, 1f), 0.45f);

            pineShade.enableInstancing = true;
            pineSun.enableInstancing = true;
            snowCapMat.enableInstancing = true;
            trunkMat.enableInstancing = true;
            rockDark.enableInstancing = true;
            rockLight.enableInstancing = true;

            BuildPineForest(pineShade, pineSun, snowCapMat, trunkMat);
            BuildDistantMountains(rockDark, rockLight, snowCapMat);
            BuildGlacierSummitWalls(glacierIce, glacierDeep, snowCapMat);
            BuildIceCaveShortcut(glacierIce, glacierDeep, caveGlowIce, snowCapMat, metalMat, cyanGlow);
            BuildHalfpipeCanyonDressing(bannerFrame, cyanGlow, orangeGlow, rockDark);
            BuildSkiLiftLine(metalMat, orangeGlow, cyanGlow);
            BuildSkiVillage(chaletWood, chaletRoof, chaletWindow, rockDark, snowCapMat, woodMat, goldGlow);
            BuildEdgeRocksAndSnowbanks(rockDark, rockLight, snowCapMat);
            BuildSafetyNettingAndSlalom(woodMat, netOrange, netCyan, flagOrange, flagCyan);
            EnhanceStartFinishGates(metalMat, cyanGlow, orangeGlow, goldGlow);
            BuildNeonTrussArches(metalMat, cyanGlow, magentaGlow);
            BuildSponsorBanners(bannerFrame, cyanGlow, magentaGlow, orangeGlow);
            BuildKickerLipStrips(cyanGlow, orangeGlow);
            Fireworks = BuildFireworksRig();
        }

        private void HidePrototypePines()
        {
            VerticalSliceSlope slope = FindObjectOfType<VerticalSliceSlope>();
            if (slope == null) return;
            Transform root = slope.transform;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                if (child.name == "AlpinePine") DestroySafe(child.gameObject);
            }
        }

        // ============================================================ ZONE 1: GLACIER SUMMIT WALLS
        private void BuildGlacierSummitWalls(Material glacierIce, Material glacierDeep, Material snowCapMat)
        {
            Mesh spireHex = BuildTaperedCylinder(6, 1.0f, 0.14f, 1.0f);
            Mesh spirePent = BuildTaperedCylinder(5, 1.0f, 0.18f, 1.0f);
            Mesh snowDrift = BuildTaperedCylinder(7, 1.25f, 0.55f, 1.0f);
            MeshAccum brightIce = new MeshAccum();
            MeshAccum deepIce = new MeshAccum();
            MeshAccum drifts = new MeshAccum();

            int seed = 19001;
            for (int i = 0; i < 26; i++)
            {
                float z = 10f + i * 17.2f;
                MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                for (int side = -1; side <= 1; side += 2)
                {
                    float r1 = Hash01(seed++);
                    float r2 = Hash01(seed++);
                    float r3 = Hash01(seed++);
                    float x = (side < 0 ? minX : maxX) + side * (6.2f + r1 * 11.5f);
                    float y = MountainCourse.SampleHeight(x, z);
                    float h = Mathf.Lerp(9.0f, 22.0f, r2);
                    float rad = Mathf.Lerp(3.2f, 6.4f, r1);
                    Quaternion rot = Quaternion.Euler((r1 - 0.5f) * 14f, r2 * 360f, -side * (10f + r3 * 14f));
                    Mesh m = (i % 2 == 0) ? spireHex : spirePent;
                    MeshAccum bucket = ((i + (side > 0 ? 1 : 0)) % 2 == 0) ? brightIce : deepIce;
                    bucket.AddMesh(m, Matrix4x4.TRS(new Vector3(x, y - 2.6f, z), rot, new Vector3(rad, h, rad * Mathf.Lerp(0.85f, 1.3f, r3))));

                    // Secondary jagged crystal shard clustered beside main serac
                    float sx = x + side * (2.4f + r3 * 3.0f);
                    float sy = MountainCourse.SampleHeight(sx, z + 3.5f);
                    float sh = h * Mathf.Lerp(0.55f, 0.82f, r1);
                    MeshAccum bucket2 = (bucket == brightIce) ? deepIce : brightIce;
                    bucket2.AddMesh(spirePent, Matrix4x4.TRS(new Vector3(sx, sy - 2.2f, z + 3.5f),
                        Quaternion.Euler((r3 - 0.5f) * 18f, r1 * 360f, -side * (14f + r2 * 16f)),
                        new Vector3(rad * 0.72f, sh, rad * 0.78f)));

                    // Grounded wind-carved snow drift hugging the base of the glacier wall
                    drifts.AddMesh(snowDrift, Matrix4x4.TRS(new Vector3(x - side * 1.4f, y - 1.2f, z), Quaternion.Euler(0f, r3 * 180f, 0f),
                        new Vector3(rad * 1.15f, 2.8f + r1 * 2.0f, rad * 1.25f)));
                }
            }

            CreateCombined("GlacierWallsBright", brightIce.ToMesh("GlacierWallsBright"), glacierIce, true);
            CreateCombined("GlacierWallsDeep", deepIce.ToMesh("GlacierWallsDeep"), glacierDeep, true);
            CreateCombined("GlacierWallSnowDrifts", drifts.ToMesh("GlacierWallSnowDrifts"), snowCapMat, false);
        }

        // ============================================================ ZONE 2: GLOWING ICE CAVE SHORTCUT
        private void BuildIceCaveShortcut(
            Material glacierIce, Material glacierDeep, Material caveGlowIce,
            Material snowCapMat, Material metalMat, Material cyanGlow)
        {
            const float zStart = MountainCourse.CaveEntryZ;
            const float zEnd = MountainCourse.CaveExitZ;
            const float cx = MountainCourse.CaveCenterX;
            const float hw = MountainCourse.CaveHalfWidth;
            const float ceilH = MountainCourse.CaveCeilingHeight;

            const int zSlices = 24;
            const int arcSteps = 12;

            var innerV = new List<Vector3>(); var innerN = new List<Vector3>(); var innerT = new List<int>();
            var outerV = new List<Vector3>(); var outerN = new List<Vector3>(); var outerT = new List<int>();
            var snowV = new List<Vector3>(); var snowN = new List<Vector3>(); var snowT = new List<int>();

            Vector3[,] innerGrid = new Vector3[zSlices + 1, arcSteps + 1];
            Vector3[,] outerGrid = new Vector3[zSlices + 1, arcSteps + 1];

            for (int iz = 0; iz <= zSlices; iz++)
            {
                float tz = iz / (float)zSlices;
                float z = Mathf.Lerp(zStart, zEnd, tz);
                float baseFloorY = MountainCourse.SampleHeight(cx, z);

                for (int ia = 0; ia <= arcSteps; ia++)
                {
                    float u = ia / (float)arcSteps; // 0 = left base .. 0.5 = crown .. 1 = right base
                    float angle = Mathf.PI * (1f - u); // PI .. 0
                    float cosA = Mathf.Cos(angle);
                    float sinA = Mathf.Sin(angle);

                    float jitter = (Hash01(7700 + iz * 37 + ia * 13) - 0.5f) * 1.15f;
                    float ix = cx + cosA * (hw + 1.1f + jitter * 0.45f);
                    float iy = baseFloorY + sinA * (ceilH + jitter * 0.55f) - (ia == 0 || ia == arcSteps ? 2.2f : 0f);
                    innerGrid[iz, ia] = new Vector3(ix, iy, z);

                    // Thick sculpted glacier-rock roof & exterior ridge
                    float thickness = 3.8f + Hash01(8800 + iz * 29 + ia * 17) * 3.4f;
                    float ox = cx + cosA * (hw + thickness + 1.4f);
                    float oy = baseFloorY + sinA * (ceilH + thickness * 1.15f) - (ia == 0 || ia == arcSteps ? 3.5f : 0f);
                    outerGrid[iz, ia] = new Vector3(ox, oy, z);
                }
            }

            for (int iz = 0; iz < zSlices; iz++)
            {
                for (int ia = 0; ia < arcSteps; ia++)
                {
                    // Inner glowing ice tunnel walls (winding inward so rider sees them from inside!)
                    AddFlatTri(innerV, innerN, innerT, innerGrid[iz, ia], innerGrid[iz, ia + 1], innerGrid[iz + 1, ia]);
                    AddFlatTri(innerV, innerN, innerT, innerGrid[iz, ia + 1], innerGrid[iz + 1, ia + 1], innerGrid[iz + 1, ia]);

                    // Outer glacier crust & snow-draped cave roof
                    bool isRoof = ia >= 3 && ia <= arcSteps - 4;
                    var tv = isRoof ? snowV : outerV;
                    var tn = isRoof ? snowN : outerN;
                    var tt = isRoof ? snowT : outerT;
                    AddFlatTri(tv, tn, tt, outerGrid[iz, ia], outerGrid[iz + 1, ia], outerGrid[iz, ia + 1]);
                    AddFlatTri(tv, tn, tt, outerGrid[iz, ia + 1], outerGrid[iz + 1, ia], outerGrid[iz + 1, ia + 1]);
                }
            }

            // Close entrance & exit arch faces so the cave shell looks thick & solid from outside
            for (int ia = 0; ia < arcSteps; ia++)
            {
                AddFlatTri(outerV, outerN, outerT, innerGrid[0, ia], outerGrid[0, ia], innerGrid[0, ia + 1]);
                AddFlatTri(outerV, outerN, outerT, outerGrid[0, ia], outerGrid[0, ia + 1], innerGrid[0, ia + 1]);
                AddFlatTri(outerV, outerN, outerT, innerGrid[zSlices, ia], innerGrid[zSlices, ia + 1], outerGrid[zSlices, ia]);
                AddFlatTri(outerV, outerN, outerT, outerGrid[zSlices, ia], innerGrid[zSlices, ia + 1], outerGrid[zSlices, ia + 1]);
            }

            GameObject caveRoot = new GameObject("IceCaveShortcut");
            caveRoot.transform.SetParent(transform, false);
            CreateCombined(caveRoot.transform, "IceCaveInteriorWalls", MakeFacetMesh("IceCaveInteriorWalls", innerV, innerN, innerT), caveGlowIce, false);
            CreateCombined(caveRoot.transform, "IceCaveExteriorShell", MakeFacetMesh("IceCaveExteriorShell", outerV, outerN, outerT), glacierDeep, true);
            CreateCombined(caveRoot.transform, "IceCaveSnowRoof", MakeFacetMesh("IceCaveSnowRoof", snowV, snowN, snowT), snowCapMat, false);

            // Hanging crystalline icicles along entrance mouth, interior ceiling ribs, and exit mouth
            Mesh icicleMesh = BuildTaperedCylinder(5, 0.02f, 0.32f, 2.2f);
            MeshAccum icicles = new MeshAccum();
            int iSeed = 51200;
            for (int r = 0; r <= 12; r++)
            {
                float z = Mathf.Lerp(zStart + 1f, zEnd - 1f, r / 12f);
                float floorY = MountainCourse.SampleHeight(cx, z);
                int count = (r == 0 || r == 12) ? 9 : 4;
                for (int k = 0; k < count; k++)
                {
                    float frac = (k + 0.5f) / count;
                    float angle = Mathf.Lerp(0.22f * Mathf.PI, 0.78f * Mathf.PI, frac);
                    float ix = cx + Mathf.Cos(angle) * (hw + 0.4f);
                    float iy = floorY + Mathf.Sin(angle) * (ceilH - 0.1f);
                    float len = Mathf.Lerp(0.65f, 1.55f, Hash01(iSeed++));
                    icicles.AddMesh(icicleMesh, Matrix4x4.TRS(new Vector3(ix, iy - len * 2.0f, z), Quaternion.identity, new Vector3(0.9f, len, 0.9f)));
                }
            }
            CreateCombined(caveRoot.transform, "IceCaveIcicles", icicles.ToMesh("IceCaveIcicles"), glacierIce, false);

            // Glowing glacial crystal clusters along the lower interior tunnel walls for dramatic depth perspective
            Mesh crystalSpire = BuildTaperedCylinder(5, 0.55f, 0.08f, 3.2f);
            MeshAccum wallCrystals = new MeshAccum();
            for (int r = 1; r <= 10; r++)
            {
                float z = Mathf.Lerp(zStart + 14f, zEnd - 14f, r / 11f);
                float floorY = MountainCourse.SampleHeight(cx, z);
                for (int side = -1; side <= 1; side += 2)
                {
                    float wx = cx + side * (hw + 0.15f);
                    float len = Mathf.Lerp(0.85f, 1.45f, Hash01(iSeed++));
                    wallCrystals.AddMesh(crystalSpire, Matrix4x4.TRS(
                        new Vector3(wx, floorY - 0.2f, z),
                        Quaternion.Euler(0f, r * 37f, side * 26f),
                        new Vector3(0.95f, len, 0.95f)));
                }
            }
            CreateCombined(caveRoot.transform, "IceCaveWallCrystals", wallCrystals.ToMesh("IceCaveWallCrystals"), cyanGlow, false);

            // Rocky/icy divider ridge strictly between the main left forest run (cx ~ -24) and the right Ice Cave (left wall x = 7.5)
            Mesh rockMesh = BuildBoulderMesh(9, 1.0f, 33);
            MeshAccum divider = new MeshAccum();
            for (int i = 0; i < 14; i++)
            {
                float z = Mathf.Lerp(zStart + 14f, zEnd - 14f, i / 13f);
                float rx = -3.2f + (Hash01(6000 + i) - 0.5f) * 2.2f;
                float ry = MountainCourse.SampleHeight(rx, z);
                Vector3 sc = new Vector3(3.4f, 4.6f + Hash01(6100 + i) * 3.0f, 5.2f);
                divider.AddMesh(rockMesh, Matrix4x4.TRS(new Vector3(rx, ry + sc.y * 0.25f - 1.4f, z), Quaternion.Euler(0f, i * 29f, 0f), sc));
            }
            CreateCombined(caveRoot.transform, "IceCaveDividerRidge", divider.ToMesh("IceCaveDividerRidge"), glacierDeep, true);

            // Glowing entrance portal & bold "ICE CAVE SHORTCUT" sign so players spot the split path from afar!
            float entryY = MountainCourse.SampleHeight(cx, zStart - 8f);
            GameObject portal = new GameObject("IceCaveEntrancePortal");
            portal.transform.SetParent(caveRoot.transform, false);
            portal.transform.position = new Vector3(cx, entryY, zStart - 8f);
            for (int s = -1; s <= 1; s += 2)
            {
                CreateDecorCube(portal.transform, "PortalPillar", new Vector3(s * (hw + 1.2f), 5.2f, 0f), new Vector3(0.7f, 10.4f, 0.7f), metalMat);
                CreateDecorCube(portal.transform, "PortalBeacon", new Vector3(s * (hw + 0.7f), 5.2f, -0.25f), new Vector3(0.24f, 9.8f, 0.24f), cyanGlow);
            }
            CreateDecorCube(portal.transform, "PortalCrossbar", new Vector3(0f, 10.2f, 0f), new Vector3(hw * 2f + 3.6f, 0.65f, 0.65f), metalMat);
            CreateBanner(portal.transform, "IceCaveBanner", new Vector3(0f, 8.6f, -0.45f), new Vector2(15.5f, 2.5f), "ICE CAVE SHORTCUT",
                new Color(0.10f, 0.96f, 1.0f, 1f), new Color(0.10f, 0.96f, 1.0f, 1f));
        }

        // ============================================================ ZONE 3: HALFPIPE CANYON DRESSING
        private void BuildHalfpipeCanyonDressing(Material frameMat, Material cyanGlow, Material orangeGlow, Material rockDark)
        {
            GameObject root = new GameObject("HalfpipeCanyonDressing");
            root.transform.SetParent(transform, false);

            float[] bannerZs = { 990f, 1130f, 1280f, 1410f };
            string[] labels = { "HALFPIPE", "ALPINE SHRED", "BIG AIR", "HALFPIPE" };

            for (int i = 0; i < bannerZs.Length; i++)
            {
                float z = bannerZs[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (MountainCourse.HalfpipeTotalHalfWidth + 1.8f);
                    float y = MountainCourse.SampleHeight(x, z);
                    GameObject b = new GameObject($"HalfpipeDeckBanner_{i}_{side}");
                    b.transform.SetParent(root.transform, false);
                    b.transform.position = new Vector3(x, y, z);
                    b.transform.rotation = Quaternion.Euler(0f, side * -84f, 0f);

                    CreateDecorCube(b.transform, "PostL", new Vector3(-3.8f, 1.6f, 0f), new Vector3(0.26f, 3.6f, 0.26f), frameMat);
                    CreateDecorCube(b.transform, "PostR", new Vector3(3.8f, 1.6f, 0f), new Vector3(0.26f, 3.6f, 0.26f), frameMat);
                    Color ink = (side < 0) ? new Color(0.08f, 0.94f, 1.0f, 1f) : new Color(1.0f, 0.68f, 0.14f, 1f);
                    CreateBanner(b.transform, "DeckSign", new Vector3(0f, 2.3f, 0f), new Vector2(8.4f, 2.1f), labels[i], ink, ink);
                }
            }

            // Glowing lip-height marker pylons along both sides of the carved halfpipe
            for (float z = 975f; z <= 1425f; z += 45f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (MountainCourse.HalfpipeTotalHalfWidth + 0.6f);
                    float y = MountainCourse.SampleHeight(x, z);
                    CreateDecorCube(root.transform, "PipeLipMarker", new Vector3(x, y + 0.55f, z),
                        new Vector3(0.35f, 1.1f, 0.35f), side < 0 ? cyanGlow : orangeGlow);
                }
            }
        }

        // ============================================================ ZONE 4a: OVERHEAD SKI-LIFT / GONDOLA LINE
        private void BuildSkiLiftLine(Material metalMat, Material orangeGlow, Material cyanGlow)
        {
            GameObject root = new GameObject("AlpineSkiLift");
            root.transform.SetParent(transform, false);

            // Lift line follows the right edge of the lower run, between the village chalets
            Vector3[] towerTops = new Vector3[4];
            float[] tz = { 1490f, 1643f, 1793f, 1943f };
            float[] tx = { -34f, -12f, 14f, 36f };

            for (int i = 0; i < tz.Length; i++)
            {
                MountainCourse.GetRideableBounds(tz[i], out _, out float liftRight);
                float x = liftRight + 4.0f;
                float y = MountainCourse.SampleHeight(x, tz[i]);
                float h = 21f;
                GameObject tower = new GameObject($"LiftTower_{i + 1}");
                tower.transform.SetParent(root.transform, false);
                tower.transform.position = new Vector3(x, y, tz[i]);

                CreateDecorCube(tower.transform, "Mast", new Vector3(0f, h * 0.5f - 1f, 0f), new Vector3(0.95f, h + 2f, 0.95f), metalMat);
                CreateDecorCube(tower.transform, "Crossarm", new Vector3(0f, h, 0f), new Vector3(8.5f, 0.55f, 0.55f), metalMat);
                towerTops[i] = new Vector3(x, y + h, tz[i]);
            }

            // Steel haul cables + silhouetted gondola cabins between towers
            for (int i = 0; i < towerTops.Length - 1; i++)
            {
                Vector3 a = towerTops[i];
                Vector3 b = towerTops[i + 1];
                Vector3 mid = (a + b) * 0.5f;
                float dist = Vector3.Distance(a, b);
                Quaternion dirRot = Quaternion.LookRotation((b - a).normalized, Vector3.up);

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 off = new Vector3(side * 3.2f, 0f, 0f);
                    GameObject cable = CreateDecorCube(root.transform, $"LiftCable_{i}_{side}", mid + off, new Vector3(0.14f, 0.14f, dist), metalMat);
                    cable.transform.rotation = dirRot;

                    // Hang 2 gondola cabins per span
                    for (int g = 0; g < 2; g++)
                    {
                        float t = (g == 0) ? 0.32f : 0.72f;
                        Vector3 cp = Vector3.Lerp(a, b, t) + off;
                        GameObject cabin = new GameObject($"Gondola_{i}_{side}_{g}");
                        cabin.transform.SetParent(root.transform, false);
                        cabin.transform.position = cp;
                        CreateDecorCube(cabin.transform, "Hanger", new Vector3(0f, -1.6f, 0f), new Vector3(0.12f, 3.2f, 0.12f), metalMat);
                        CreateDecorCube(cabin.transform, "CabinBody", new Vector3(0f, -3.8f, 0f), new Vector3(2.1f, 2.3f, 2.4f), metalMat);
                        CreateDecorCube(cabin.transform, "CabinStripe", new Vector3(0f, -3.8f, 0f), new Vector3(2.18f, 0.55f, 2.48f), side < 0 ? orangeGlow : cyanGlow);
                    }
                }
            }
        }

        // ============================================================ ZONE 4b: ALPINE SKI VILLAGE
        private void BuildSkiVillage(
            Material woodMat, Material roofMat, Material windowGlow,
            Material stoneMat, Material snowCapMat, Material fenceWood, Material lampGlow)
        {
            GameObject village = new GameObject("AlpineSkiVillage");
            village.transform.SetParent(transform, false);

            Mesh roofMesh = BuildGableRoofMesh(1f, 1f, 1f);
            MeshAccum foundations = new MeshAccum();
            MeshAccum walls = new MeshAccum();
            MeshAccum roofs = new MeshAccum();
            MeshAccum roofSnow = new MeshAccum();
            MeshAccum windows = new MeshAccum();
            MeshAccum lampPosts = new MeshAccum();
            MeshAccum lampBulbs = new MeshAccum();

            GameObject tmpCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = tmpCube.GetComponent<MeshFilter>().sharedMesh;
            DestroySafe(tmpCube);

            int seed = 82001;
            // 16 timber-frame ski chalets lining both sides of the lower run & finish plaza (z = 1665..2030)
            for (int i = 0; i < 8; i++)
            {
                float z = 1668f + i * 50f;
                MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                for (int side = -1; side <= 1; side += 2)
                {
                    float r1 = Hash01(seed++);
                    float r2 = Hash01(seed++);
                    float r3 = Hash01(seed++);

                    float w = Mathf.Lerp(9.5f, 14.0f, r1);
                    float d = Mathf.Lerp(11.0f, 16.5f, r2);
                    float h = Mathf.Lerp(6.2f, 9.5f, r3);
                    float x = (side < 0 ? minX - w * 0.5f - 6.5f : maxX + w * 0.5f + 6.5f) + side * (r2 * 4.5f);
                    float y = MountainCourse.SampleHeight(x, z);
                    float yaw = (side < 0 ? 12f : -12f) + (r1 - 0.5f) * 14f;
                    Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                    Vector3 basePos = new Vector3(x, y, z);

                    // Grounded stone foundation extending deep into sloped snow + timber balcony facing the run
                    foundations.AddMesh(cube, Matrix4x4.TRS(basePos + new Vector3(0f, -2.0f, 0f), rot, new Vector3(w + 0.8f, 6.2f, d + 0.8f)));
                    walls.AddMesh(cube, Matrix4x4.TRS(basePos + rot * new Vector3(-side * (w * 0.5f + 0.85f), h * 0.45f, 0f), rot, new Vector3(1.6f, 0.32f, d * 0.72f)));
                    walls.AddMesh(cube, Matrix4x4.TRS(basePos + rot * new Vector3(-side * (w * 0.5f + 1.55f), h * 0.45f + 0.65f, 0f), rot, new Vector3(0.22f, 1.05f, d * 0.72f)));
                    // Warm timber walls
                    walls.AddMesh(cube, Matrix4x4.TRS(basePos + new Vector3(0f, h * 0.5f + 0.8f, 0f), rot, new Vector3(w, h, d)));
                    // Steep pitched gable roof + thick snow cap
                    Vector3 roofPos = basePos + new Vector3(0f, h + 0.8f, 0f);
                    float roofH = h * 0.62f;
                    roofs.AddMesh(roofMesh, Matrix4x4.TRS(roofPos, rot, new Vector3(w + 2.0f, roofH, d + 2.0f)));
                    roofSnow.AddMesh(roofMesh, Matrix4x4.TRS(roofPos + new Vector3(0f, 0.38f, 0f), rot, new Vector3(w + 1.8f, roofH * 0.96f, d + 1.8f)));
                    // Stone chimney
                    foundations.AddMesh(cube, Matrix4x4.TRS(roofPos + rot * new Vector3(w * 0.25f, roofH * 0.65f, d * 0.15f), rot, new Vector3(1.4f, roofH * 0.9f, 1.4f)));

                    // Warm glowing amber windows facing the snow run (2 floors x 3 windows)
                    float faceX = -side * (w * 0.5f + 0.08f);
                    for (int fl = 0; fl < 2; fl++)
                    {
                        float wy = 2.6f + fl * (h * 0.42f);
                        for (int wi = -1; wi <= 1; wi++)
                        {
                            Vector3 wp = basePos + rot * new Vector3(faceX, wy, wi * (d * 0.28f));
                            windows.AddMesh(cube, Matrix4x4.TRS(wp, rot, new Vector3(0.18f, 1.55f, 1.45f)));
                        }
                    }
                    // Glowing front gable window facing uphill toward approaching riders!
                    Vector3 gableWin = basePos + rot * new Vector3(0f, h * 0.62f + 0.6f, -(d * 0.5f + 0.08f));
                    windows.AddMesh(cube, Matrix4x4.TRS(gableWin, rot, new Vector3(w * 0.36f, 1.8f, 0.18f)));

                    // Warm village lamp post between chalet and run edge
                    float lx = (side < 0 ? minX - 2.4f : maxX + 2.4f);
                    float ly = MountainCourse.SampleHeight(lx, z);
                    lampPosts.AddMesh(cube, Matrix4x4.TRS(new Vector3(lx, ly + 2.6f, z), Quaternion.identity, new Vector3(0.24f, 5.4f, 0.24f)));
                    lampBulbs.AddMesh(cube, Matrix4x4.TRS(new Vector3(lx, ly + 5.4f, z), Quaternion.identity, new Vector3(0.75f, 0.75f, 0.75f)));
                }
            }

            CreateCombined(village.transform, "VillageFoundations", foundations.ToMesh("VillageFoundations"), stoneMat, true);
            CreateCombined(village.transform, "VillageTimberWalls", walls.ToMesh("VillageTimberWalls"), woodMat, true);
            CreateCombined(village.transform, "VillageRoofs", roofs.ToMesh("VillageRoofs"), roofMat, true);
            CreateCombined(village.transform, "VillageRoofSnow", roofSnow.ToMesh("VillageRoofSnow"), snowCapMat, false);
            CreateCombined(village.transform, "VillageWarmWindows", windows.ToMesh("VillageWarmWindows"), windowGlow, false);
            CreateCombined(village.transform, "VillageLampPosts", lampPosts.ToMesh("VillageLampPosts"), fenceWood, false);
            CreateCombined(village.transform, "VillageLampBulbs", lampBulbs.ToMesh("VillageLampBulbs"), lampGlow, false);
        }

        private static Mesh BuildGableRoofMesh(float width, float height, float depth)
        {
            float hx = width * 0.5f;
            float hz = depth * 0.5f;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();

            Vector3 fl = new Vector3(-hx, 0f, -hz);
            Vector3 fr = new Vector3(hx, 0f, -hz);
            Vector3 bl = new Vector3(-hx, 0f, hz);
            Vector3 br = new Vector3(hx, 0f, hz);
            Vector3 ft = new Vector3(0f, height, -hz);
            Vector3 bt = new Vector3(0f, height, hz);

            // Left slope
            AddFlatTri(v, n, t, fl, bl, ft);
            AddFlatTri(v, n, t, bl, bt, ft);
            // Right slope
            AddFlatTri(v, n, t, fr, ft, br);
            AddFlatTri(v, n, t, br, ft, bt);
            // Front & back gable triangles
            AddFlatTri(v, n, t, fl, ft, fr);
            AddFlatTri(v, n, t, bl, br, bt);

            return MakeFacetMesh("ChaletGableRoof", v, n, t);
        }

        // ============================================================ LAYERED PINE FOREST ALONG 2,050m MOUNTAIN
        private void BuildPineForest(Material pineShade, Material pineSun, Material snowCapMat, Material trunkMat)
        {
            Mesh trunkMesh = BuildTaperedCylinder(7, 0.28f, 0.10f, 3.6f);
            Mesh[] boughVariants =
            {
                BuildLobedBoughTier(7, 1f, 1f, 0.34f, 11),
                BuildLobedBoughTier(8, 1f, 1f, 0.30f, 29),
                BuildLobedBoughTier(6, 1f, 1f, 0.38f, 53)
            };
            Mesh[] snowVariants =
            {
                BuildLobedBoughTier(7, 0.88f, 0.56f, 0.28f, 11),
                BuildLobedBoughTier(8, 0.88f, 0.56f, 0.24f, 29),
                BuildLobedBoughTier(6, 0.88f, 0.56f, 0.30f, 53)
            };

            const float chunkLength = 100f;
            int chunkCount = Mathf.CeilToInt((slopeLength + 60f) / chunkLength);
            MeshAccum[] trunks = new MeshAccum[chunkCount];
            MeshAccum[] foliageShade = new MeshAccum[chunkCount];
            MeshAccum[] foliageSun = new MeshAccum[chunkCount];
            MeshAccum[] snow = new MeshAccum[chunkCount];
            for (int c = 0; c < chunkCount; c++)
            {
                trunks[c] = new MeshAccum();
                foliageShade[c] = new MeshAccum();
                foliageSun[c] = new MeshAccum();
                snow[c] = new MeshAccum();
            }

            int seed = 104729;
            // Near & mid forest along the full 2,050m curved valley
            for (int row = 0; row < 168; row++)
            {
                float z = -10f + row * 12.4f;
                // Lighter treeline up on the high Glacier Summit, dense in Forest & Lower Timber, spaced around Village chalets
                bool isGlacier = z < 360f;
                bool isVillage = z > 1650f;
                int chunk = Mathf.Clamp(Mathf.FloorToInt((z + 20f) / chunkLength), 0, chunkCount - 1);
                MountainCourse.GetRideableBounds(z, out float minX, out float maxX);

                for (int side = -1; side <= 1; side += 2)
                {
                    float r1 = Hash01(seed++);
                    float r2 = Hash01(seed++);
                    float r3 = Hash01(seed++);
                    float r4 = Hash01(seed++);
                    if (isGlacier && r1 < 0.45f) continue;

                    float margin = isVillage ? (21f + r1 * 18f) : (5.0f + r1 * 16.0f);
                    float x = (side < 0 ? minX - margin : maxX + margin);
                    float zJitter = z + (r2 - 0.5f) * 7.5f;

                    // Strictly keep the entire Ice Cave tunnel + exterior shell clear of pines
                    if (zJitter >= MountainCourse.CaveEntryZ - 28f && zJitter <= MountainCourse.CaveExitZ + 28f &&
                        Mathf.Abs(x - MountainCourse.CaveCenterX) < MountainCourse.CaveHalfWidth + 7.5f) continue;

                    float y = MountainCourse.SampleHeight(x, zJitter) - 0.45f;
                    float height = Mathf.Lerp(7.0f, 15.5f, r3);
                    float width = height * Mathf.Lerp(0.32f, 0.43f, r4);
                    int variant = (row + (side > 0 ? 1 : 0)) % boughVariants.Length;
                    float yaw = r1 * 360f;

                    AppendPine(trunks[chunk], foliageShade[chunk], foliageSun[chunk], snow[chunk],
                        trunkMesh, boughVariants[variant], snowVariants[variant],
                        new Vector3(x, y, zJitter), height, width, yaw, (r2 - 0.5f) * 4f, (r4 - 0.5f) * 4f, seed++);

                    if (!isGlacier && r4 > 0.42f)
                    {
                        float cx = x + side * (3.2f + r3 * 5.2f);
                        float cz = zJitter + (r1 - 0.5f) * 5.5f;
                        if (!(cz >= MountainCourse.CaveEntryZ - 28f && cz <= MountainCourse.CaveExitZ + 28f && Mathf.Abs(cx - MountainCourse.CaveCenterX) < MountainCourse.CaveHalfWidth + 7.5f))
                        {
                            float cy = MountainCourse.SampleHeight(cx, cz) - 0.45f;
                            float ch = height * Mathf.Lerp(0.58f, 0.84f, r2);
                            AppendPine(trunks[chunk], foliageShade[chunk], foliageSun[chunk], snow[chunk],
                                trunkMesh, boughVariants[(variant + 1) % boughVariants.Length],
                                snowVariants[(variant + 1) % snowVariants.Length],
                                new Vector3(cx, cy, cz), ch, ch * 0.39f, yaw + 53f, 0f, 0f, seed++);
                        }
                    }
                }
            }

            for (int c = 0; c < chunkCount; c++)
            {
                GameObject chunkRoot = new GameObject($"PineChunk_{c}");
                chunkRoot.transform.SetParent(transform, false);
                CreateCombined(chunkRoot.transform, $"AlpinePineTrunks_{c}", trunks[c].ToMesh($"AlpinePineTrunks_{c}"), trunkMat, false);
                CreateCombined(chunkRoot.transform, $"AlpinePineShade_{c}", foliageShade[c].ToMesh($"AlpinePineShade_{c}"), pineShade, true);
                CreateCombined(chunkRoot.transform, $"AlpinePineSun_{c}", foliageSun[c].ToMesh($"AlpinePineSun_{c}"), pineSun, true);
                CreateCombined(chunkRoot.transform, $"AlpinePineSnow_{c}", snow[c].ToMesh($"AlpinePineSnow_{c}"), snowCapMat, false);
            }

            CachePineChunks();
        }

        private void CachePineChunks()
        {
            var chunks = new List<Transform>();
            var centers = new List<float>();
            const float chunkLength = 100f;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || !child.name.StartsWith("PineChunk_")) continue;
                int index;
                if (!int.TryParse(child.name.Substring("PineChunk_".Length), out index)) continue;
                chunks.Add(child);
                centers.Add(index * chunkLength + chunkLength * 0.5f - 20f);
            }
            _pineChunks = chunks.ToArray();
            _pineChunkCenterZ = centers.ToArray();
        }

        private void CullPineChunks()
        {
            if (_pineChunks == null || _pineChunks.Length == 0) return;
            if (_player == null)
            {
                SnowboardController rider = FindObjectOfType<SnowboardController>();
                if (rider != null) _player = rider.transform;
            }
            if (_player == null) return;

            float pz = _player.position.z;
            for (int i = 0; i < _pineChunks.Length; i++)
            {
                if (_pineChunks[i] == null) continue;
                float dz = _pineChunkCenterZ[i] - pz;
                bool visible = dz >= -(pineCullBehind + 55f) && dz <= (pineCullAhead + 55f);
                if (_pineChunks[i].gameObject.activeSelf != visible)
                {
                    _pineChunks[i].gameObject.SetActive(visible);
                }
            }
        }

        private static void AppendPine(
            MeshAccum trunks, MeshAccum foliageShade, MeshAccum foliageSun, MeshAccum snow,
            Mesh trunkMesh, Mesh boughMesh, Mesh snowMesh,
            Vector3 pos, float height, float width, float yaw, float leanX, float leanZ, int seed)
        {
            Quaternion treeRot = Quaternion.Euler(leanX, yaw, leanZ);
            float trunkH = height * 0.34f;
            trunks.AddMesh(trunkMesh, Matrix4x4.TRS(pos, treeRot, new Vector3(width * 0.24f, trunkH / 3.6f, width * 0.24f)));

            const int tiers = 5;
            for (int t = 0; t < tiers; t++)
            {
                float frac = t / (float)(tiers - 1);
                float tierY = height * Mathf.Lerp(0.18f, 0.78f, frac);
                float tierR = width * Mathf.Lerp(1.06f, 0.28f, Mathf.Pow(frac, 0.85f));
                float tierH = height * Mathf.Lerp(0.32f, 0.24f, frac);
                float tierYaw = yaw + t * 39f + Hash01(seed + t * 7) * 18f;
                Quaternion tierRot = treeRot * Quaternion.Euler(0f, tierYaw - yaw, 0f);
                Vector3 tierPos = pos + treeRot * new Vector3(0f, tierY, 0f);

                MeshAccum target = (t <= 1) ? foliageShade : foliageSun;
                target.AddMesh(boughMesh, Matrix4x4.TRS(tierPos, tierRot, new Vector3(tierR, tierH, tierR)));

                Vector3 snowPos = pos + treeRot * new Vector3(0f, tierY + tierH * 0.44f, 0f);
                snow.AddMesh(snowMesh, Matrix4x4.TRS(snowPos, tierRot, new Vector3(tierR * 0.92f, tierH * 0.96f, tierR * 0.92f)));
            }
        }

        // ============================================================ DISTANT MULTI-RIDGE ALPINE MOUNTAIN RANGE
        private void BuildDistantMountains(Material rockDark, Material rockLight, Material snowCapMat)
        {
            MeshAccum snow = new MeshAccum();
            MeshAccum darkRock = new MeshAccum();
            MeshAccum lightRock = new MeshAccum();
            Vector3 toSun = AlpineDaylight.ToSun;

            int seed = 7001;
            for (int i = 0; i < 18; i++)
            {
                float z = 40f + i * 120f;
                float baseY = MountainCourse.SampleBaseElevation(z) - 24f;
                float cx = MountainCourse.GetMainCenterX(z);
                for (int side = -1; side <= 1; side += 2)
                {
                    float r1 = Hash01(seed++);
                    float r2 = Hash01(seed++);
                    float r3 = Hash01(seed++);
                    float x = cx + side * (162f + r1 * 80f);
                    float radius = 74f + r2 * 44f;
                    float height = 105f + r3 * 95f;
                    AddAlpineMassif(snow, darkRock, lightRock, new Vector3(x, baseY, z), radius, height, seed++, toSun);
                }
            }

            // Dramatic towering high-alpine range behind the Ski Village horizon
            float horizonY = MountainCourse.SampleBaseElevation(2050f) - 28f;
            Vector3[] horizonPeaks =
            {
                new Vector3(-360f, horizonY, 2340f),
                new Vector3(-190f, horizonY, 2440f),
                new Vector3(-20f, horizonY, 2520f),
                new Vector3(150f, horizonY, 2460f),
                new Vector3(330f, horizonY, 2360f),
            };
            float[] horizonRadii = { 175f, 165f, 195f, 175f, 170f };
            float[] horizonHeights = { 210f, 245f, 285f, 240f, 200f };
            for (int i = 0; i < horizonPeaks.Length; i++)
            {
                AddAlpineMassif(snow, darkRock, lightRock, horizonPeaks[i], horizonRadii[i], horizonHeights[i], 9100 + i * 37, toSun);
            }

            CreateCombined("AlpineMountainSnow", snow.ToMesh("AlpineMountainSnow"), snowCapMat, false);
            CreateCombined("AlpineMountainRockDark", darkRock.ToMesh("AlpineMountainRockDark"), rockDark, false);
            CreateCombined("AlpineMountainRockLight", lightRock.ToMesh("AlpineMountainRockLight"), rockLight, false);

        }

        private static void AddAlpineMassif(
            MeshAccum snow,
            MeshAccum darkRock,
            MeshAccum lightRock,
            Vector3 basePos,
            float radius,
            float height,
            int seed,
            Vector3 toSun)
        {
            const int slices = 18;
            const int rings = 6;
            int ridgeCount = 4 + (seed % 3); // 4..6 radiating arêtes
            float phaseA = Hash01(seed + 1) * Mathf.PI * 2f;
            float phaseB = Hash01(seed + 2) * Mathf.PI * 2f;
            float summitOffX = (Hash01(seed + 3) - 0.5f) * radius * 0.16f;
            float summitOffZ = (Hash01(seed + 4) - 0.5f) * radius * 0.16f;

            Vector3[,] grid = new Vector3[rings + 1, slices];
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings; // 0 = base, 1 = summit
                for (int s = 0; s < slices; s++)
                {
                    float angle = (s / (float)slices) * Mathf.PI * 2f;
                    // Sharp radiating mountain ridges (arêtes) + secondary craggy ribs
                    float ridgeA = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * ridgeCount * 0.5f + phaseA)), 0.72f);
                    float ridgeB = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * (ridgeCount + 2) * 0.5f + phaseB)), 1.1f);
                    float jitter = (Hash01(seed * 31 + r * 23 + s * 7) - 0.5f) * 0.14f;

                    float radialScale = (1f - t) * (0.76f + 0.34f * ridgeA + 0.16f * ridgeB + jitter);
                    float localR = radius * Mathf.Max(0f, radialScale);

                    // Concave alpine slope profile with dramatic jagged shoulder ridges
                    float elevProfile = Mathf.Pow(t, 1.18f);
                    float shoulderBoost = (1f - t) * t * (0.48f * ridgeA + 0.22f * ridgeB);
                    float y = height * Mathf.Clamp01(elevProfile + shoulderBoost * 0.55f);
                    if (r == rings) y = height;

                    float cx = Mathf.Lerp(0f, summitOffX, t);
                    float cz = Mathf.Lerp(0f, summitOffZ, t);
                    grid[r, s] = basePos + new Vector3(cx + Mathf.Cos(angle) * localR, y, cz + Mathf.Sin(angle) * localR);
                }
            }

            var snowV = new List<Vector3>(); var snowN = new List<Vector3>(); var snowT = new List<int>();
            var darkV = new List<Vector3>(); var darkN = new List<Vector3>(); var darkT = new List<int>();
            var lightV = new List<Vector3>(); var lightN = new List<Vector3>(); var lightT = new List<int>();

            for (int r = 0; r < rings; r++)
            {
                float elevMid = (r + 0.5f) / rings;
                for (int s = 0; s < slices; s++)
                {
                    int sn = (s + 1) % slices;
                    Vector3 a = grid[r, s];
                    Vector3 b = grid[r, sn];
                    Vector3 c = grid[r + 1, s];
                    Vector3 d = grid[r + 1, sn];

                    AppendMountainTri(a, c, b, elevMid, toSun, snowV, snowN, snowT, darkV, darkN, darkT, lightV, lightN, lightT);
                    if (r < rings - 1)
                    {
                        AppendMountainTri(b, c, d, elevMid, toSun, snowV, snowN, snowT, darkV, darkN, darkT, lightV, lightN, lightT);
                    }
                }
            }

            if (snowV.Count > 0) snow.AddMesh(MakeFacetMesh("MassifSnow", snowV, snowN, snowT), Matrix4x4.identity);
            if (darkV.Count > 0) darkRock.AddMesh(MakeFacetMesh("MassifDarkRock", darkV, darkN, darkT), Matrix4x4.identity);
            if (lightV.Count > 0) lightRock.AddMesh(MakeFacetMesh("MassifLightRock", lightV, lightN, lightT), Matrix4x4.identity);
        }

        private static void AppendMountainTri(
            Vector3 p0, Vector3 p1, Vector3 p2,
            float elev01, Vector3 toSun,
            List<Vector3> snowV, List<Vector3> snowN, List<int> snowT,
            List<Vector3> darkV, List<Vector3> darkN, List<int> darkT,
            List<Vector3> lightV, List<Vector3> lightN, List<int> lightT)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.sqrMagnitude < 0.0001f) return;
            n.Normalize();

            float sunDot = Vector3.Dot(n, toSun);
            // Snow clings to gentler slopes, upper glacier ridges, and sunlit high faces;
            // steep crags and shadowed faces expose dark alpine granite.
            bool isSnow = (elev01 > 0.62f && n.y > 0.30f) || (n.y > 0.56f && elev01 > 0.22f) || (elev01 > 0.44f && sunDot > 0.32f && n.y > 0.36f);
            List<Vector3> v; List<Vector3> nm; List<int> tr;
            if (isSnow)
            {
                v = snowV; nm = snowN; tr = snowT;
            }
            else if (sunDot > 0.10f)
            {
                v = lightV; nm = lightN; tr = lightT;
            }
            else
            {
                v = darkV; nm = darkN; tr = darkT;
            }

            int i0 = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2);
            nm.Add(n); nm.Add(n); nm.Add(n);
            tr.Add(i0); tr.Add(i0 + 1); tr.Add(i0 + 2);
        }

        private void BuildEdgeRocksAndSnowbanks(Material rockDark, Material rockLight, Material snowCapMat)
        {
            Mesh rockA = BuildBoulderMesh(10, 1.0f, 17);
            Mesh rockB = BuildBoulderMesh(10, 1.0f, 43);
            Mesh driftMesh = BuildSnowdriftMesh(12);

            MeshAccum darkRocks = new MeshAccum();
            MeshAccum lightRocks = new MeshAccum();
            MeshAccum drifts = new MeshAccum();

            float edgeX = slopeWidth * 0.5f;
            int seed = 44201;

            for (int i = 0; i < 68; i++)
            {
                float z = 18f + i * 17.2f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float r1 = Hash01(seed++);
                    float r2 = Hash01(seed++);
                    float r3 = Hash01(seed++);
                    float r4 = Hash01(seed++);

                    // Rocky alpine outcrop emerging from outer snow berm (well outside rideable lane)
                    if (r1 > 0.28f)
                    {
                        float x = side * (edgeX + 1.8f + r2 * 6.5f);
                        float zj = z + (r3 - 0.5f) * 8f;
                        Vector3 scale = new Vector3(
                            Mathf.Lerp(1.4f, 3.8f, r1),
                            Mathf.Lerp(1.3f, 3.4f, r4),
                            Mathf.Lerp(1.6f, 4.2f, r3));
                        Quaternion rot = Quaternion.Euler((r2 - 0.5f) * 18f, r4 * 360f, (r1 - 0.5f) * 16f);
                        Mesh mesh = (i % 2 == 0) ? rockA : rockB;
                        MeshAccum bucket = (r4 > 0.45f) ? darkRocks : lightRocks;
                        bucket.AddMesh(mesh, Matrix4x4.TRS(new Vector3(x, scale.y * 0.22f - 0.25f, zj), rot, scale));

                        // Snowbank drifted against the downhill side of the boulder
                        Vector3 dScale = new Vector3(scale.x * 1.45f, scale.y * 0.55f, scale.z * 1.85f);
                        drifts.AddMesh(driftMesh, Matrix4x4.TRS(new Vector3(x - side * 0.9f, -0.15f, zj + 1.4f), Quaternion.Euler(0f, side * 12f, 0f), dScale));
                    }
                    else
                    {
                        // Sculpted snowbank mound along the course shoulder
                        float x = side * (edgeX + 2.6f + r2 * 6.5f);
                        Vector3 dScale = new Vector3(Mathf.Lerp(3.2f, 6.2f, r3), Mathf.Lerp(0.8f, 1.8f, r4), Mathf.Lerp(5.0f, 10.5f, r2));
                        drifts.AddMesh(driftMesh, Matrix4x4.TRS(new Vector3(x, -0.2f, z), Quaternion.Euler(0f, (r1 - 0.5f) * 20f, 0f), dScale));
                    }
                }
            }

            CreateCombined("AlpineEdgeRocksDark", darkRocks.ToMesh("AlpineEdgeRocksDark"), rockDark, true);
            CreateCombined("AlpineEdgeRocksLight", lightRocks.ToMesh("AlpineEdgeRocksLight"), rockLight, true);
            CreateCombined("AlpineEdgeSnowbanks", drifts.ToMesh("AlpineEdgeSnowbanks"), snowCapMat, false);
        }

        private static Mesh MakeFacetMesh(string name, List<Vector3> verts, List<Vector3> norms, List<int> tris)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildSafetyNettingAndSlalom(Material woodMat, Material netOrange, Material netCyan, Material flagOrange, Material flagCyan)
        {
            Mesh postMesh = BuildTaperedCylinder(6, 0.08f, 0.06f, 2.05f);
            Mesh netQuad = BuildDoubleQuad(8f, 1.45f, false);
            Mesh flagQuad = BuildDoubleQuad(1.35f, 0.85f, false);

            MeshAccum posts = new MeshAccum();
            MeshAccum orangeNets = new MeshAccum();
            MeshAccum cyanNets = new MeshAccum();
            MeshAccum orangeFlags = new MeshAccum();
            MeshAccum cyanFlags = new MeshAccum();

            float[][] netSpans =
            {
                new[] { 35f, 130f },
                new[] { 230f, 320f },
                new[] { 460f, 540f },
                new[] { 865f, 940f },
                new[] { 1500f, 1620f },
                new[] { 1840f, 1970f }
            };

            for (int s = 0; s < netSpans.Length; s++)
            {
                float start = netSpans[s][0];
                float end = netSpans[s][1];
                for (int side = -1; side <= 1; side += 2)
                {
                    MeshAccum netTarget = ((s + (side > 0 ? 1 : 0)) % 2 == 0) ? orangeNets : cyanNets;
                    for (float z = start; z <= end; z += 8f)
                    {
                        MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                        float x = (side < 0 ? minX - 1.35f : maxX + 1.35f);
                        float y = MountainCourse.SampleHeight(x, z);
                        posts.AddMesh(postMesh, Matrix4x4.TRS(new Vector3(x, y - 0.15f, z), Quaternion.identity, Vector3.one));
                        if (z + 8f <= end + 0.01f)
                        {
                            float zm = z + 4f;
                            MountainCourse.GetRideableBounds(zm, out float mMinX, out float mMaxX);
                            float xm = (side < 0 ? mMinX - 1.35f : mMaxX + 1.35f);
                            float ym = MountainCourse.SampleHeight(xm, zm);
                            MountainCourse.SampleSlopeDerivatives(xm, zm, out _, out float dydz);
                            float pitch = -Mathf.Atan(dydz) * Mathf.Rad2Deg;
                            Quaternion rot = Quaternion.Euler(0f, 90f, pitch);
                            netTarget.AddMesh(netQuad, Matrix4x4.TRS(new Vector3(xm, ym + 0.92f, zm), rot, Vector3.one));
                        }
                    }
                }
            }

            for (int i = 0; i < 28; i++)
            {
                float z = 55f + i * 68f;
                if (z >= MountainCourse.HalfpipeStartZ && z <= MountainCourse.HalfpipeEndZ) continue;
                int side = (i % 2 == 0) ? -1 : 1;
                MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                float x = (side < 0 ? minX + 1.2f : maxX - 1.2f);
                if (z >= MountainCourse.CaveEntryZ - 40f && z <= MountainCourse.CaveExitZ + 45f &&
                    Mathf.Abs(x - MountainCourse.CaveCenterX) < MountainCourse.CaveHalfWidth + 3f) continue;
                float y = MountainCourse.SampleHeight(x, z);
                posts.AddMesh(postMesh, Matrix4x4.TRS(new Vector3(x, y - 0.15f, z), Quaternion.identity, new Vector3(0.85f, 1.35f, 0.85f)));
                MeshAccum flagTarget = (side < 0) ? cyanFlags : orangeFlags;
                Quaternion rot = Quaternion.Euler(0f, side * 14f, 0f);
                flagTarget.AddMesh(flagQuad, Matrix4x4.TRS(new Vector3(x + side * 0.72f, y + 2.05f, z), rot, Vector3.one));
            }

            CreateCombined("CourseWoodPosts", posts.ToMesh("CourseWoodPosts"), woodMat, false);
            CreateCombined("SafetyNetOrange", orangeNets.ToMesh("SafetyNetOrange"), netOrange, false);
            CreateCombined("SafetyNetCyan", cyanNets.ToMesh("SafetyNetCyan"), netCyan, false);
            CreateCombined("SlalomFlagsOrange", orangeFlags.ToMesh("SlalomFlagsOrange"), flagOrange, false);
            CreateCombined("SlalomFlagsCyan", cyanFlags.ToMesh("SlalomFlagsCyan"), flagCyan, false);
        }

        private void EnhanceStartFinishGates(Material trussMat, Material cyanGlow, Material orangeGlow, Material goldGlow)
        {
            BuildGlowGateDressing("StartGateDressing", 8f, 34f, 11.5f, trussMat, orangeGlow, goldGlow, "ALPINE SHRED",
                new Color(0.06f, 0.92f, 1.0f, 1f), new Color(1.0f, 0.76f, 0.16f, 1f));
            BuildGlowGateDressing("FinishGateDressing", MountainCourse.FinishZ, 38f, 13.5f, trussMat, cyanGlow, goldGlow, "FINISH",
                new Color(1.0f, 0.86f, 0.22f, 1f), new Color(0.06f, 0.92f, 1.0f, 1f));
        }

        private void BuildGlowGateDressing(
            string name, float z, float width, float height,
            Material trussMat, Material glowMat, Material accentMat,
            string label, Color textInk, Color borderColor)
        {
            float cx = MountainCourse.GetMainCenterX(z);
            float cy = MountainCourse.SampleHeight(cx, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(cx, cy, z);

            for (int s = -1; s <= 1; s += 2)
            {
                float px = cx + s * width * 0.5f;
                float py = MountainCourse.SampleHeight(px, z) - cy;
                float pillarH = height - py + 1.4f;
                CreateDecorCube(root.transform, "MetalSleeve", new Vector3(s * width * 0.5f, py + pillarH * 0.5f - 1.4f, 0f), new Vector3(0.85f, pillarH, 0.85f), trussMat);
                CreateDecorCube(root.transform, "NeonPillar", new Vector3(s * (width * 0.5f - 0.45f), height * 0.5f, -0.22f), new Vector3(0.18f, height * 0.96f, 0.24f), glowMat);
            }

            CreateDecorCube(root.transform, "NeonHeader", new Vector3(0f, height + 0.35f, 0f), new Vector3(width + 2.4f, 0.65f, 0.75f), trussMat);
            CreateDecorCube(root.transform, "AccentHeader", new Vector3(0f, height + 0.82f, 0f), new Vector3(width + 1.8f, 0.20f, 0.28f), accentMat);
            CreateBanner(root.transform, "GateBanner", new Vector3(0f, height - 1.55f, -0.42f), new Vector2(width * 0.66f, 2.6f), label, textInk, borderColor);
        }

        private void BuildNeonTrussArches(Material trussMat, Material cyanGlow, Material magentaGlow)
        {
            for (int i = 0; i < AlpineDaylight.KickerZ.Length; i++)
            {
                Material glow = (i % 2 == 0) ? cyanGlow : magentaGlow;
                BuildOverheadTruss($"KickerNeonArch_{i + 1}", AlpineDaylight.KickerZ[i] + 10f, 32f, 12.5f, trussMat, glow);
            }
        }

        private void BuildOverheadTruss(string name, float z, float width, float height, Material trussMat, Material glowMat)
        {
            float cx = MountainCourse.GetMainCenterX(z);
            float cy = MountainCourse.SampleHeight(cx, z);
            GameObject root = new GameObject(name);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(cx, cy, z);

            for (int s = -1; s <= 1; s += 2)
            {
                CreateDecorCube(root.transform, "ArchMetalPost", new Vector3(s * width * 0.5f, height * 0.5f - 0.8f, 0f), new Vector3(0.68f, height + 1.6f, 0.68f), trussMat);
                CreateDecorCube(root.transform, "ArchPillar", new Vector3(s * (width * 0.5f - 0.38f), height * 0.5f, -0.18f), new Vector3(0.16f, height * 0.94f, 0.22f), glowMat);
            }

            CreateDecorCube(root.transform, "ArchBeam", new Vector3(0f, height, 0f), new Vector3(width + 1.4f, 0.58f, 0.58f), trussMat);
            CreateDecorCube(root.transform, "ArchAccentBeam", new Vector3(0f, height + 0.38f, 0f), new Vector3(width + 0.8f, 0.16f, 0.24f), glowMat);

            for (int i = -2; i <= 2; i++)
            {
                GameObject brace = CreateDecorCube(root.transform, "ArchBrace", new Vector3(i * (width * 0.16f), height - 0.15f, 0f), new Vector3(0.16f, 2.2f, 0.16f), trussMat);
                brace.transform.localRotation = Quaternion.Euler(0f, 0f, i * 18f);
            }
        }

        private void BuildSponsorBanners(Material frameMat, Material glowCyan, Material glowMagenta, Material glowOrange)
        {
            string[] labels = { "ALPINE SHRED", "GLACIER DROP", "BIG AIR", "UBER", "SKI VILLAGE", "BIG AIR" };
            Material[] glows = { glowCyan, glowMagenta, glowOrange, glowCyan, glowMagenta, glowOrange };
            Color[] inks =
            {
                new Color(0.08f, 0.94f, 1.0f, 1f),
                new Color(1.0f, 0.36f, 0.78f, 1f),
                new Color(1.0f, 0.74f, 0.18f, 1f),
                new Color(0.08f, 0.94f, 1.0f, 1f),
                new Color(1.0f, 0.36f, 0.78f, 1f),
                new Color(1.0f, 0.74f, 0.18f, 1f)
            };
            float[] zs = { 105f, 340f, 520f, 895f, 1620f, 1870f };

            for (int i = 0; i < labels.Length; i++)
            {
                int side = (i % 2 == 0) ? -1 : 1;
                MountainCourse.GetRideableBounds(zs[i], out float minX, out float maxX);
                float bx = (side < 0 ? minX - 2.4f : maxX + 2.4f);
                float by = MountainCourse.SampleHeight(bx, zs[i]);
                GameObject root = new GameObject($"SponsorBanner_{labels[i]}_{i}");
                root.transform.SetParent(transform, false);
                root.transform.position = new Vector3(bx, by, zs[i]);
                root.transform.rotation = Quaternion.Euler(0f, side * -18f, 0f);

                CreateDecorCube(root.transform, "BannerPost", new Vector3(0f, 4.0f, 0f), new Vector3(0.32f, 9.2f, 0.32f), frameMat);
                CreateDecorCube(root.transform, "BannerBoard", new Vector3(-side * 2.7f, 6.6f, 0f), new Vector3(5.8f, 2.5f, 0.22f), frameMat);
                CreateDecorCube(root.transform, "BannerNeon", new Vector3(-side * 2.7f, 7.98f, 0f), new Vector3(5.9f, 0.16f, 0.26f), glows[i]);
                CreateBanner(root.transform, "BannerLabel", new Vector3(-side * 2.7f, 6.6f, -0.16f), new Vector2(5.4f, 2.1f), labels[i], inks[i], inks[i]);
            }
        }

        private void BuildKickerLipStrips(Material cyanGlow, Material orangeGlow)
        {
            float[] kickerZ = AlpineDaylight.KickerZ;
            float[] kickerX = AlpineDaylight.KickerX;
            Material darkEdge = CreateLitMat("KickerSideTrimMat", new Color(0.13f, 0.17f, 0.24f), 0.38f, 0.55f);

            for (int i = 0; i < kickerZ.Length; i++)
            {
                Material glow = (i % 2 == 0) ? orangeGlow : cyanGlow;
                int size = AlpineDaylight.KickerSize[i];
                float length = 12f + size * 3.2f;
                float height = 2.4f + size * 1.15f;
                float width = 12f + size * 1.4f;
                float pitch = 16f + size * 3f;
                float baseY = MountainCourse.SampleHeight(kickerX[i], kickerZ[i]);

                GameObject strip = CreateDecorCube(
                    transform,
                    $"KickerLipStrip_{i + 1}",
                    new Vector3(kickerX[i], MountainCourse.SampleHeight(kickerX[i], kickerZ[i] + length * 0.46f) + height * 0.85f + 0.18f, kickerZ[i] + length * 0.46f),
                    new Vector3(width + 0.6f, 0.26f, 0.68f),
                    glow);
                strip.transform.rotation = Quaternion.Euler(-pitch, 0f, 0f);

                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject rail = CreateDecorCube(
                        transform,
                        $"KickerSideRail_{i + 1}_{s}",
                        new Vector3(kickerX[i] + s * (width * 0.5f + 0.18f), baseY + height * 0.44f, kickerZ[i]),
                        new Vector3(0.32f, 0.85f, length),
                        darkEdge);
                    rail.transform.rotation = Quaternion.Euler(-pitch, 0f, 0f);
                }
            }
        }

        private TrickyFireworksDirector BuildFireworksRig()
        {
            GameObject root = new GameObject("FireworksRig");
            root.transform.SetParent(transform, false);
            TrickyFireworksDirector director = root.AddComponent<TrickyFireworksDirector>();
            director.finishPoint = new Vector3(0f, MountainCourse.SampleHeight(0f, MountainCourse.FinishZ) + 14f, MountainCourse.FinishZ);
            director.BuildEmitters();
            return director;
        }

        private void CreateBanner(Transform parent, string name, Vector3 localPos, Vector2 size, string label, Color inkColor, Color borderColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.isStatic = true;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildDoubleQuad(size.x, size.y, true);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // High-contrast dark navy plaque with crisp neon border & bold text on Unlit URP shader
            Texture2D tex = ArcadeBannerFont.Bake(
                label, 512, 128,
                inkColor,
                new Color(0.05f, 0.09f, 0.17f, 1f),
                borderColor);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            Material mat = new Material(unlit) { name = name + "_LabelMat" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mr.sharedMaterial = mat;
        }

        private GameObject CreateDecorCube(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            DestroyCollider(go);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        private void CreateCombined(string name, Mesh mesh, Material mat, bool castShadows)
        {
            CreateCombined(transform, name, mesh, mat, castShadows);
        }

        private void CreateCombined(Transform parent, string name, Mesh mesh, Material mat, bool castShadows)
        {
            if (mesh == null) return;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private void ClearChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                DestroySafe(transform.GetChild(i).gameObject);
            }
        }

        private static void DestroySafe(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        private static float Hash01(int seed)
        {
            uint x = (uint)seed * 747796405u + 2891336453u;
            x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0x00FFFFFFu) / 16777215f;
        }

        private static Material CreateSnowCapMat()
        {
            Shader snow = Shader.Find("TrickyLines/TrickySnowURP");
            if (snow == null) return CreateLitMat("AlpineSnowCapMat", AlpineDaylight.SnowWhite, 0.45f, 0f);
            Material mat = new Material(snow) { name = "AlpineSnowCapMat" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", AlpineDaylight.SnowWhite);
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", new Color(0.44f, 0.60f, 0.82f, 1f));
            if (mat.HasProperty("_SparkleIntensity")) mat.SetFloat("_SparkleIntensity", 0f);
            if (mat.HasProperty("_DetailStrength")) mat.SetFloat("_DetailStrength", 0.25f);
            if (mat.HasProperty("_CorduroyStrength")) mat.SetFloat("_CorduroyStrength", 0f);
            if (mat.HasProperty("_Markings")) mat.SetFloat("_Markings", 0f);
            return mat;
        }

        private static Material CreateLitMat(string name, Color color, float roughness, float metallic)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f - roughness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        private static Material CreateEmissiveMat(string name, Color color, float intensity)
        {
            Material mat = CreateLitMat(name, color, 0.25f, 0.1f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * intensity);
            return mat;
        }

        /// <summary>
        /// Organic star-lobed alpine pine bough tier with irregular branch tips and gentle droop.
        /// </summary>
        private static Mesh BuildLobedBoughTier(int lobes, float baseRadius, float height, float lobeDepth, int seed)
        {
            int ringCount = lobes * 2;
            var verts = new List<Vector3>(ringCount * 3 + ringCount * 3);
            var norms = new List<Vector3>(ringCount * 3 + ringCount * 3);
            var tris = new List<int>(ringCount * 6);

            Vector3 apex = new Vector3(0f, height, 0f);
            Vector3[] ring = new Vector3[ringCount];
            for (int i = 0; i < ringCount; i++)
            {
                float a = (i / (float)ringCount) * Mathf.PI * 2f;
                bool tip = (i % 2 == 0);
                float jitter = (Hash01(seed + i * 13) - 0.5f) * 0.16f;
                float r = baseRadius * ((tip ? 1.0f : (1.0f - lobeDepth)) + jitter);
                float droop = tip ? -height * (0.14f + Hash01(seed + i * 17) * 0.08f) : height * 0.04f;
                ring[i] = new Vector3(Mathf.Cos(a) * r, droop, Mathf.Sin(a) * r);
            }

            // Faceted outer boughs (crisp stylized alpine pine planes)
            for (int i = 0; i < ringCount; i++)
            {
                Vector3 b = ring[i];
                Vector3 c = ring[(i + 1) % ringCount];
                Vector3 n = Vector3.Cross(b - apex, c - apex);
                if (n.sqrMagnitude < 0.0001f) n = Vector3.up;
                else n.Normalize();

                int i0 = verts.Count;
                verts.Add(apex); verts.Add(b); verts.Add(c);
                norms.Add(n); norms.Add(n); norms.Add(n);
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            }

            // Underside cap so boughs look solid from below during big air
            Vector3 bottomCenter = new Vector3(0f, 0.06f, 0f);
            for (int i = 0; i < ringCount; i++)
            {
                Vector3 b = ring[i];
                Vector3 c = ring[(i + 1) % ringCount];
                int i0 = verts.Count;
                verts.Add(bottomCenter); verts.Add(c); verts.Add(b);
                norms.Add(Vector3.down); norms.Add(Vector3.down); norms.Add(Vector3.down);
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            }

            return MakeFacetMesh("LobedBoughTier", verts, norms, tris);
        }

        private static Mesh BuildTaperedCylinder(int segments, float bottomRadius, float topRadius, float height)
        {
            Mesh mesh = new Mesh { name = "ProcTaperedCylinder" };
            var verts = new Vector3[segments * 2];
            var norms = new Vector3[segments * 2];
            var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i] = new Vector3(c * bottomRadius, 0f, s * bottomRadius);
                verts[segments + i] = new Vector3(c * topRadius, height, s * topRadius);
                norms[i] = new Vector3(c, 0f, s);
                norms[segments + i] = new Vector3(c, 0f, s);
                int n = (i + 1) % segments;
                int t = i * 6;
                tris[t] = i;
                tris[t + 1] = segments + i;
                tris[t + 2] = n;
                tris[t + 3] = n;
                tris[t + 4] = segments + i;
                tris[t + 5] = segments + n;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildBoulderMesh(int slices, float radius, int seed)
        {
            const int rings = 4;
            Vector3[,] grid = new Vector3[rings + 1, slices];
            for (int r = 0; r <= rings; r++)
            {
                float phi = (r / (float)rings) * Mathf.PI;
                float sinP = Mathf.Sin(phi);
                float cosP = Mathf.Cos(phi);
                for (int s = 0; s < slices; s++)
                {
                    float theta = (s / (float)slices) * Mathf.PI * 2f;
                    float disp = 0.72f + Hash01(seed + r * 31 + s * 11) * 0.48f;
                    float y = cosP * radius * disp;
                    if (y < -radius * 0.45f) y = -radius * 0.45f; // Flat grounded base
                    grid[r, s] = new Vector3(Mathf.Cos(theta) * sinP * radius * disp, y, Mathf.Sin(theta) * sinP * radius * disp);
                }
            }

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < slices; s++)
                {
                    int sn = (s + 1) % slices;
                    AddFlatTri(verts, norms, tris, grid[r, s], grid[r + 1, s], grid[r, sn]);
                    AddFlatTri(verts, norms, tris, grid[r, sn], grid[r + 1, s], grid[r + 1, sn]);
                }
            }
            return MakeFacetMesh("AlpineBoulder", verts, norms, tris);
        }

        private static Mesh BuildSnowdriftMesh(int slices)
        {
            const int rings = 3;
            Vector3[,] grid = new Vector3[rings + 1, slices];
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings; // 0 = base, 1 = crest
                float rad = Mathf.Cos(t * Mathf.PI * 0.5f);
                float y = Mathf.Sin(t * Mathf.PI * 0.5f);
                for (int s = 0; s < slices; s++)
                {
                    float a = (s / (float)slices) * Mathf.PI * 2f;
                    grid[r, s] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                }
            }

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < slices; s++)
                {
                    int sn = (s + 1) % slices;
                    AddFlatTri(verts, norms, tris, grid[r, s], grid[r + 1, s], grid[r, sn]);
                    if (r < rings - 1)
                        AddFlatTri(verts, norms, tris, grid[r, sn], grid[r + 1, s], grid[r + 1, sn]);
                }
            }
            return MakeFacetMesh("AlpineSnowdrift", verts, norms, tris);
        }

        private static void AddFlatTri(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 0.00001f) return;
            n.Normalize();
            int i0 = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
        }

        private static Mesh BuildDoubleQuad(float width, float height, bool centerX)
        {
            Mesh mesh = new Mesh { name = "ProcDoubleQuad" };
            float x0 = centerX ? -width * 0.5f : -width * 0.5f;
            float x1 = x0 + width;
            float y0 = -height * 0.5f;
            float y1 = height * 0.5f;
            // Front face (-Z, facing rider approaching along +Z) + Back face (+Z, mirrored UVs so text reads cleanly from both sides)
            mesh.vertices = new[]
            {
                new Vector3(x0, y0, 0f), new Vector3(x1, y0, 0f), new Vector3(x1, y1, 0f), new Vector3(x0, y1, 0f),
                new Vector3(x1, y0, 0f), new Vector3(x0, y0, 0f), new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f)
            };
            mesh.normals = new[]
            {
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateNetMat(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
            Material mat = new Material(shader) { name = name };
            Texture2D tex = BuildNetTexture(name + "_Tex", color);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = 2450;
            return mat;
        }

        private static Texture2D BuildNetTexture(string name, Color color)
        {
            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            Color clear = new Color(color.r, color.g, color.b, 0f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool bar = (x % 8) < 2 || (y % 8) < 2 || y < 3 || y >= size - 3;
                    pixels[y * size + x] = bar ? color : clear;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private sealed class MeshAccum
        {
            private readonly List<CombineInstance> _combines = new List<CombineInstance>(128);

            public void AddMesh(Mesh mesh, Matrix4x4 matrix)
            {
                CombineInstance ci = new CombineInstance
                {
                    mesh = mesh,
                    transform = matrix
                };
                _combines.Add(ci);
            }

            public Mesh ToMesh(string name)
            {
                if (_combines.Count == 0) return null;
                Mesh mesh = new Mesh { name = name };
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.CombineMeshes(_combines.ToArray(), true, true);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }

    /// <summary>
    /// Crisp high-contrast arcade bitmap font baked into banner textures with neon border & drop shadow.
    /// </summary>
    public static class ArcadeBannerFont
    {
        public static Texture2D Bake(string text, int width, int height, Color ink, Color background)
        {
            return Bake(text, width, height, ink, background, ink);
        }

        public static Texture2D Bake(string text, int width, int height, Color ink, Color background, Color borderColor)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Banner_" + text,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[width * height];
            int border = Mathf.Max(3, height / 14);
            for (int y = 0; y < height; y++)
            {
                float grad = Mathf.Lerp(0.75f, 1.15f, y / (float)height);
                Color bgRow = new Color(background.r * grad, background.g * grad, background.b * grad, 1f);
                for (int x = 0; x < width; x++)
                {
                    bool isBorder = x < border || x >= width - border || y < border || y >= height - border;
                    pixels[y * width + x] = isBorder ? borderColor : bgRow;
                }
            }

            if (string.IsNullOrEmpty(text)) text = " ";
            text = text.ToUpperInvariant();

            int glyphW = 5;
            int glyphH = 7;
            int spacing = 1;
            int totalW = text.Length * (glyphW + spacing) - spacing;
            int padX = border * 3;
            int padY = border * 3;
            int scale = Mathf.Max(1, Mathf.Min((width - padX * 2) / Mathf.Max(1, totalW), (height - padY * 2) / glyphH));
            int drawW = totalW * scale;
            int drawH = glyphH * scale;
            int originX = (width - drawW) / 2;
            int originY = (height - drawH) / 2;
            Color shadow = new Color(0.01f, 0.02f, 0.05f, 1f);
            int shOff = Mathf.Max(2, scale / 3);

            for (int c = 0; c < text.Length; c++)
            {
                byte[] rows = Glyph(text[c]);
                int gx = originX + c * (glyphW + spacing) * scale;
                for (int y = 0; y < glyphH; y++)
                {
                    byte row = rows[y];
                    for (int x = 0; x < glyphW; x++)
                    {
                        if (((row >> (glyphW - 1 - x)) & 1) == 0) continue;
                        for (int sy = 0; sy < scale; sy++)
                        {
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int px = gx + x * scale + sx;
                                int py = originY + (glyphH - 1 - y) * scale + sy;
                                int spx = px + shOff;
                                int spy = py - shOff;
                                if (spx >= border && spy >= border && spx < width - border && spy < height - border)
                                    pixels[spy * width + spx] = shadow;
                            }
                        }
                    }
                }
            }

            for (int c = 0; c < text.Length; c++)
            {
                byte[] rows = Glyph(text[c]);
                int gx = originX + c * (glyphW + spacing) * scale;
                for (int y = 0; y < glyphH; y++)
                {
                    byte row = rows[y];
                    for (int x = 0; x < glyphW; x++)
                    {
                        if (((row >> (glyphW - 1 - x)) & 1) == 0) continue;
                        for (int sy = 0; sy < scale; sy++)
                        {
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int px = gx + x * scale + sx;
                                int py = originY + (glyphH - 1 - y) * scale + sy;
                                if (px >= border && py >= border && px < width - border && py < height - border)
                                    pixels[py * width + px] = ink;
                            }
                        }
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static byte[] Glyph(char c)
        {
            switch (c)
            {
                case 'A': return new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'B': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E };
                case 'C': return new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E };
                case 'D': return new byte[] { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E };
                case 'E': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F };
                case 'F': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 };
                case 'G': return new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0E };
                case 'H': return new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
                case 'I': return new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E };
                case 'K': return new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 };
                case 'L': return new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F };
                case 'M': return new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 };
                case 'N': return new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 };
                case 'O': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
                case 'P': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 };
                case 'R': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 };
                case 'S': return new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E };
                case 'T': return new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
                case 'U': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
                case 'V': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 };
                case 'W': return new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 };
                case 'X': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 };
                case 'Y': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 };
                case 'Z': return new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F };
                case ' ': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
                case '!': return new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 };
                default: return new byte[] { 0x1F, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1F };
            }
        }
    }
}
