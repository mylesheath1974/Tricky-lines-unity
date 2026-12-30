using System.Collections.Generic;
using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Procedural SSX Tricky alpine dressing:
    /// dense snow-capped pines along both berms, cobalt-and-white peaks, orange/cyan
    /// safety netting and slalom banners, neon gates, sponsor banners, and kicker lips.
    /// Meshes are combined per material so the 1,200m run stays mobile-cheap.
    /// </summary>
    public class CourseArtDressing : MonoBehaviour
    {
        [Header("Course")]
        public float slopeLength = 1200f;
        public float slopeWidth = 48f;

        public TrickyFireworksDirector Fireworks { get; private set; }

        private Transform[] _pineChunks;
        private Renderer[] _pineRenderers;
        private float _nextCull;
        private Transform _player;

        private void Start()
        {
            if (Application.isPlaying) EnsureChunkedForest();
        }

        public void EnsureChunkedForest()
        {
            if (transform.Find("PineChunk_0") == null) Build();
            CachePineChunks();
        }

        private void LateUpdate()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.CourseArtDressing);
            if (Time.unscaledTime >= _nextCull)
            {
                _nextCull = Time.unscaledTime + 0.2f;
                CullPineChunks();
            }
            FrameTimingProbe.End(FrameTimingProbe.CourseArtDressing);
        }

        public void Build()
        {
            ClearChildren();
            HidePrototypePines();

            Material pineShade = CreateLitMat("AlpinePineShadeMat", AlpineDaylight.PineShadow, 0.72f, 0.0f);
            Material pineSun = CreateLitMat("AlpinePineSunMat", AlpineDaylight.PineSun, 0.68f, 0.0f);
            Material snowCapMat = CreateSnowCapMat();
            Material trunkMat = CreateLitMat("AlpineTrunkMat", new Color(0.42f, 0.26f, 0.13f), 0.74f, 0.0f);
            Material peakShade = CreateLitMat("AlpinePeakShadeMat", AlpineDaylight.CobaltShadow, 0.42f, 0.02f);
            Material metalMat = CreateLitMat("AlpineGateMetalMat", new Color(0.80f, 0.86f, 0.92f), 0.30f, 0.58f);
            Material woodMat = CreateLitMat("SlalomWoodMat", new Color(0.48f, 0.30f, 0.16f), 0.78f, 0.0f);
            Material cyanGlow = CreateEmissiveMat("DressingCyanNeon", AlpineDaylight.LineCyan, 3.8f);
            Material magentaGlow = CreateEmissiveMat("DressingMagentaNeon", new Color(1f, 0.28f, 0.72f), 3.5f);
            Material orangeGlow = CreateEmissiveMat("DressingOrangeNeon", AlpineDaylight.LineOrange, 3.6f);
            Material goldGlow = CreateEmissiveMat("DressingGoldNeon", AlpineDaylight.SunGlow, 2.8f);
            Material bannerCyan = CreateEmissiveMat("BannerCyanMat", new Color(0.05f, 0.78f, 0.98f), 1.9f);
            Material bannerMagenta = CreateEmissiveMat("BannerMagentaMat", new Color(0.96f, 0.20f, 0.62f), 1.8f);
            Material bannerOrange = CreateEmissiveMat("BannerOrangeMat", new Color(1f, 0.50f, 0.10f), 1.8f);
            Material netOrange = CreateNetMat("SafetyNetOrange", new Color(1f, 0.46f, 0.05f, 0.82f));
            Material netCyan = CreateNetMat("SafetyNetCyan", new Color(0.10f, 0.82f, 1f, 0.78f));
            Material flagOrange = CreateEmissiveMat("SlalomFlagOrange", new Color(1f, 0.42f, 0.04f), 0.65f);
            Material flagCyan = CreateEmissiveMat("SlalomFlagCyan", new Color(0.05f, 0.85f, 1f), 0.6f);

            pineShade.enableInstancing = true;
            pineSun.enableInstancing = true;
            snowCapMat.enableInstancing = true;
            trunkMat.enableInstancing = true;

            BuildPineForest(pineShade, pineSun, snowCapMat, trunkMat);
            BuildDistantMountains(peakShade, snowCapMat);
            BuildSafetyNettingAndSlalom(woodMat, netOrange, netCyan, flagOrange, flagCyan);
            EnhanceStartFinishGates(metalMat, cyanGlow, orangeGlow, goldGlow);
            BuildNeonTrussArches(metalMat, cyanGlow, magentaGlow);
            BuildSponsorBanners(bannerCyan, bannerMagenta, bannerOrange, cyanGlow, magentaGlow, orangeGlow);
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
                if (child.name == "AlpinePine")
                {
                    DestroySafe(child.gameObject);
                }
            }
        }

        private void BuildPineForest(Material pineShade, Material pineSun, Material snowCapMat, Material trunkMat)
        {
            Mesh trunkMesh = BuildCylinder(6, 0.22f, 2.4f);
            Mesh foliageMesh = BuildCone(7, 1f, 1f);
            Mesh snowMesh = BuildCone(7, 1f, 1f);

            const float chunkLength = 80f;
            int chunkCount = Mathf.CeilToInt((slopeLength + 40f) / chunkLength);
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

            float berm = slopeWidth * 0.5f + 3.15f;
            int treeIndex = 0;
            for (float z = 6f; z < slopeLength + 24f; z += 8.5f)
            {
                int chunk = Mathf.Clamp(Mathf.FloorToInt(z / chunkLength), 0, chunkCount - 1);
                for (int side = -1; side <= 1; side += 2)
                {
                    float wobble = Hash01(treeIndex * 17 + side * 9);
                    float px = side * (berm + wobble * 1.6f);
                    float pz = z + (Hash01(treeIndex * 31) - 0.5f) * 3.2f;
                    float scale = 0.95f + Hash01(treeIndex * 13 + 4) * 0.5f;
                    MeshAccum front = (treeIndex % 2 == 0) ? foliageSun[chunk] : foliageShade[chunk];
                    AppendPine(trunks[chunk], front, snow[chunk], trunkMesh, foliageMesh, snowMesh, new Vector3(px, 0f, pz), scale, treeIndex);

                    if ((treeIndex % 2) == 0)
                    {
                        float px2 = side * (berm + 7.2f + Hash01(treeIndex * 7) * 2.4f);
                        float scale2 = 1.15f + Hash01(treeIndex * 19) * 0.65f;
                        MeshAccum mid = (treeIndex % 4 == 0) ? foliageShade[chunk] : foliageSun[chunk];
                        AppendPine(trunks[chunk], mid, snow[chunk], trunkMesh, foliageMesh, snowMesh, new Vector3(px2, 0f, pz + 4.5f), scale2, treeIndex + 90);
                    }

                    if ((treeIndex % 3) == 0)
                    {
                        float px3 = side * (berm + 13.5f + Hash01(treeIndex * 5) * 3f);
                        float scale3 = 1.35f + Hash01(treeIndex * 23) * 0.7f;
                        AppendPine(trunks[chunk], foliageShade[chunk], snow[chunk], trunkMesh, foliageMesh, snowMesh, new Vector3(px3, 0f, pz + 2f), scale3, treeIndex + 140);
                    }

                    treeIndex++;
                }
            }

            for (int c = 0; c < chunkCount; c++)
            {
                GameObject chunkRoot = new GameObject("PineChunk_" + c);
                chunkRoot.transform.SetParent(transform, false);
                chunkRoot.isStatic = true;
                CreateCombined(chunkRoot.transform, "PineTrunks", trunks[c].ToMesh("PineTrunks"), trunkMat, false);
                CreateCombined(chunkRoot.transform, "PineFoliageShade", foliageShade[c].ToMesh("PineFoliageShade"), pineShade, false);
                CreateCombined(chunkRoot.transform, "PineFoliageSun", foliageSun[c].ToMesh("PineFoliageSun"), pineSun, false);
                CreateCombined(chunkRoot.transform, "PineSnowCaps", snow[c].ToMesh("PineSnowCaps"), snowCapMat, false);
            }

            CachePineChunks();
        }

        private void CachePineChunks()
        {
            int count = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                if (transform.GetChild(i).name.StartsWith("PineChunk_")) count++;
            }

            _pineChunks = new Transform[count];
            _pineRenderers = new Renderer[count * 4];
            int w = 0;
            int r = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (!child.name.StartsWith("PineChunk_")) continue;
                _pineChunks[w++] = child;
                Renderer[] rends = child.GetComponentsInChildren<Renderer>(true);
                for (int k = 0; k < rends.Length && r < _pineRenderers.Length; k++) _pineRenderers[r++] = rends[k];
            }
        }

        private void CullPineChunks()
        {
            if (_pineChunks == null) return;
            if (_player == null)
            {
                SnowboardController player = FindObjectOfType<SnowboardController>();
                if (player != null) _player = player.transform;
            }
            if (_player == null) return;

            float pz = _player.position.z;
            for (int i = 0; i < _pineChunks.Length; i++)
            {
                Transform chunk = _pineChunks[i];
                if (chunk == null) continue;
                float chunkZ = i * 80f + 40f;
                float dz = chunkZ - pz;
                bool visible = dz > -50f && dz < 140f;
                if (chunk.gameObject.activeSelf != visible) chunk.gameObject.SetActive(visible);
            }
        }

        private static void AppendPine(
            MeshAccum trunks, MeshAccum foliage, MeshAccum snow,
            Mesh trunkMesh, Mesh foliageMesh, Mesh snowMesh,
            Vector3 pos, float scale, int seed)
        {
            float yaw = Hash01(seed * 11) * 360f;
            float lean = (Hash01(seed * 3 + 2) - 0.5f) * 7f;
            Quaternion rot = Quaternion.Euler(lean, yaw, (Hash01(seed * 5) - 0.5f) * 6f);

            trunks.AddMesh(trunkMesh, Matrix4x4.TRS(pos + Vector3.up * 1.2f * scale, rot, new Vector3(scale, scale, scale)));

            for (int tier = 0; tier < 3; tier++)
            {
                float tierScale = scale * (1.72f - tier * 0.40f);
                float y = (2.15f + tier * 1.55f) * scale;
                Vector3 foliagePos = pos + Vector3.up * y;
                Quaternion tierRot = rot * Quaternion.Euler(0f, tier * 18f, 0f);
                foliage.AddMesh(foliageMesh, Matrix4x4.TRS(foliagePos, tierRot, new Vector3(tierScale, scale * 1.35f, tierScale)));

                Vector3 snowPos = foliagePos + Vector3.up * (0.55f * scale);
                float snowScale = tierScale * 0.72f;
                snow.AddMesh(snowMesh, Matrix4x4.TRS(snowPos, tierRot, new Vector3(snowScale, scale * 0.42f, snowScale)));
            }
        }

        private void BuildDistantMountains(Material shadeMat, Material snowCapMat)
        {
            MeshAccum snow = new MeshAccum();
            MeshAccum shade = new MeshAccum();
            Mesh cap = BuildCone(7, 1f, 1f);
            Vector3 toSun = AlpineDaylight.ToSun;

            // Near ridges sit just behind the tree line so frame 1 already has sunlit peaks.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 9; i++)
                {
                    float z = 28f + i * 130f;
                    float height = 42f + (i % 3) * 16f + Hash01(i * 9 + side) * 12f;
                    float radius = height * (0.52f + (i % 2) * 0.08f);
                    float x = side * (72f + (i % 2) * 28f + Hash01(i * 4 + 3) * 10f);
                    AddSplitPeak(snow, shade, new Vector3(x, -6f, z), radius, height, side * (12f + i * 7f), toSun);
                    snow.AddMesh(cap, Matrix4x4.TRS(
                        new Vector3(x, -6f + height * 0.62f, z),
                        Quaternion.Euler(0f, i * 18f, 0f),
                        new Vector3(radius * 0.40f, height * 0.42f, radius * 0.40f)));
                }
            }

            float[] xs = { -180f, -110f, -40f, 36f, 120f, 190f };
            float[] zs = { 980f, 1120f, 1240f, 1200f, 1080f, 1320f };
            float[] hs = { 120f, 156f, 138f, 170f, 148f, 128f };
            for (int i = 0; i < xs.Length; i++)
            {
                float radius = hs[i] * 0.62f;
                Vector3 pos = new Vector3(xs[i], -10f, zs[i]);
                AddSplitPeak(snow, shade, pos, radius, hs[i], i * 19f, toSun);
                snow.AddMesh(cap, Matrix4x4.TRS(pos + Vector3.up * (hs[i] * 0.64f), Quaternion.identity, new Vector3(radius * 0.36f, hs[i] * 0.38f, radius * 0.36f)));
            }

            CreateCombined("AlpinePeakSnow", snow.ToMesh("AlpinePeakSnow"), snowCapMat, true);
            CreateCombined("AlpinePeakShade", shade.ToMesh("AlpinePeakShade"), shadeMat, true);
        }

        private static void AddSplitPeak(MeshAccum snow, MeshAccum shade, Vector3 pos, float radius, float height, float yaw, Vector3 toSun)
        {
            const int segments = 8;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 apex = pos + Vector3.up * height;
            Vector3[] ring = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                ring[i] = pos + rot * new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }

            var snowV = new List<Vector3>();
            var snowN = new List<Vector3>();
            var snowT = new List<int>();
            var shadeV = new List<Vector3>();
            var shadeN = new List<Vector3>();
            var shadeT = new List<int>();

            for (int i = 0; i < segments; i++)
            {
                Vector3 b = ring[i];
                Vector3 c = ring[(i + 1) % segments];
                Vector3 n = Vector3.Cross(b - apex, c - apex);
                if (n.sqrMagnitude < 0.0001f) continue;
                n.Normalize();
                bool sunlit = Vector3.Dot(n, toSun) > 0.05f || n.y > 0.48f;
                List<Vector3> verts = sunlit ? snowV : shadeV;
                List<Vector3> norms = sunlit ? snowN : shadeN;
                List<int> tris = sunlit ? snowT : shadeT;
                int i0 = verts.Count;
                verts.Add(apex);
                verts.Add(b);
                verts.Add(c);
                norms.Add(n);
                norms.Add(n);
                norms.Add(n);
                tris.Add(i0);
                tris.Add(i0 + 1);
                tris.Add(i0 + 2);
            }

            if (snowV.Count > 0) snow.AddMesh(MakeFacetMesh("PeakSnowFace", snowV, snowN, snowT), Matrix4x4.identity);
            if (shadeV.Count > 0) shade.AddMesh(MakeFacetMesh("PeakShadeFace", shadeV, shadeN, shadeT), Matrix4x4.identity);
        }

        private static Mesh MakeFacetMesh(string name, List<Vector3> verts, List<Vector3> norms, List<int> tris)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildSafetyNettingAndSlalom(Material woodMat, Material netOrange, Material netCyan, Material flagOrange, Material flagCyan)
        {
            Mesh post = BuildCylinder(6, 0.07f, 1.7f);
            Mesh pole = BuildCylinder(6, 0.055f, 2.35f);
            Mesh flag = BuildDoubleQuad(1.45f, 0.62f, false);
            Mesh net = BuildDoubleQuad(1f, 1f, true);

            MeshAccum posts = new MeshAccum();
            MeshAccum orangeNets = new MeshAccum();
            MeshAccum cyanNets = new MeshAccum();
            MeshAccum orangeFlags = new MeshAccum();
            MeshAccum cyanFlags = new MeshAccum();

            float edge = slopeWidth * 0.5f + 2.35f;
            int span = 0;
            for (float z = 14f; z < slopeLength - 10f; z += 22f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (edge + Hash01(span + side * 3) * 0.4f);
                    posts.AddMesh(post, Matrix4x4.TRS(new Vector3(x, 0f, z), Quaternion.identity, Vector3.one));

                    // Intermittent net panels so the pines stay visible through the fence line.
                    if ((span % 3) == 0)
                    {
                        MeshAccum nets = side < 0 ? orangeNets : cyanNets;
                        Vector3 center = new Vector3(side * edge, 0.95f, z + 11f);
                        Quaternion faceIn = Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f);
                        nets.AddMesh(net, Matrix4x4.TRS(center, faceIn, new Vector3(20.5f, 1.15f, 1f)));
                    }
                }

                span++;
            }

            int gate = 0;
            for (float z = 36f; z < slopeLength - 20f; z += 52f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float stagger = side > 0 ? 18f : 0f;
                    float pz = z + stagger;
                    float x = side * (slopeWidth * 0.5f + 0.55f);
                    posts.AddMesh(pole, Matrix4x4.TRS(new Vector3(x, 0f, pz), Quaternion.identity, Vector3.one));

                    bool orange = ((gate + (side < 0 ? 0 : 1)) % 2) == 0;
                    MeshAccum flags = orange ? orangeFlags : cyanFlags;
                    Quaternion hang = Quaternion.Euler(10f, side < 0 ? 78f : -78f, side * 8f);
                    flags.AddMesh(flag, Matrix4x4.TRS(new Vector3(x, 1.95f, pz), hang, Vector3.one));
                }

                gate++;
            }

            CreateCombined("SlalomPosts", posts.ToMesh("SlalomPosts"), woodMat, true);
            CreateCombined("SafetyNetOrange", orangeNets.ToMesh("SafetyNetOrange"), netOrange, false);
            CreateCombined("SafetyNetCyan", cyanNets.ToMesh("SafetyNetCyan"), netCyan, false);
            CreateCombined("SlalomFlagsOrange", orangeFlags.ToMesh("SlalomFlagsOrange"), flagOrange, false);
            CreateCombined("SlalomFlagsCyan", cyanFlags.ToMesh("SlalomFlagsCyan"), flagCyan, false);
        }

        private void EnhanceStartFinishGates(Material trussMat, Material cyanGlow, Material orangeGlow, Material goldGlow)
        {
            BuildGlowGateDressing("StartGateDressing", 8f, 34f, 11.5f, trussMat, orangeGlow, goldGlow, "ALPINE SHRED");
            BuildGlowGateDressing("FinishGateDressing", 1150f, 38f, 13.5f, trussMat, cyanGlow, goldGlow, "FINISH");
        }

        private void BuildGlowGateDressing(string name, float z, float width, float height, Material trussMat, Material glowMat, Material accentMat, string label)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(0f, 0f, z);

            for (int s = -1; s <= 1; s += 2)
            {
                CreateDecorCube(root.transform, "NeonPillar", new Vector3(s * width * 0.5f, height * 0.5f, 0f), new Vector3(0.7f, height, 0.7f), glowMat);
                CreateDecorCube(root.transform, "MetalSleeve", new Vector3(s * (width * 0.5f + 0.55f), height * 0.5f, 0f), new Vector3(0.22f, height, 0.22f), trussMat);
            }

            CreateDecorCube(root.transform, "NeonHeader", new Vector3(0f, height + 0.35f, 0f), new Vector3(width + 2.4f, 0.48f, 0.48f), glowMat);
            CreateDecorCube(root.transform, "AccentHeader", new Vector3(0f, height + 0.95f, 0f), new Vector3(width + 1.1f, 0.18f, 0.18f), accentMat);
            CreateBanner(root.transform, "GateBanner", new Vector3(0f, height - 1.4f, 0.2f), new Vector2(width * 0.72f, 2.1f), label, glowMat);
        }

        private void BuildNeonTrussArches(Material trussMat, Material cyanGlow, Material magentaGlow)
        {
            for (int i = 0; i < AlpineDaylight.KickerZ.Length; i++)
            {
                Material glow = (i % 2 == 0) ? cyanGlow : magentaGlow;
                BuildOverheadTruss($"KickerNeonArch_{i + 1}", AlpineDaylight.KickerZ[i] + 8f, 30f, 12.5f, trussMat, glow);
            }

            BuildOverheadTruss("FinishChuteArch_A", 1088f, 36f, 13.5f, trussMat, cyanGlow);
            BuildOverheadTruss("FinishChuteArch_B", 1124f, 36f, 14.0f, trussMat, magentaGlow);
        }

        private void BuildOverheadTruss(string name, float z, float width, float height, Material trussMat, Material glowMat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(0f, 0f, z);

            for (int s = -1; s <= 1; s += 2)
            {
                CreateDecorCube(root.transform, "ArchPillar", new Vector3(s * width * 0.5f, height * 0.5f, 0f), new Vector3(0.62f, height, 0.62f), glowMat);
                CreateDecorCube(root.transform, "ArchMetalPost", new Vector3(s * (width * 0.5f + 0.48f), height * 0.5f, 0f), new Vector3(0.16f, height, 0.16f), trussMat);
            }

            CreateDecorCube(root.transform, "ArchBeam", new Vector3(0f, height, 0f), new Vector3(width + 1.4f, 0.55f, 0.55f), glowMat);
            CreateDecorCube(root.transform, "ArchAccentBeam", new Vector3(0f, height + 0.48f, 0f), new Vector3(width + 0.2f, 0.14f, 0.14f), trussMat);

            for (int i = -2; i <= 2; i++)
            {
                GameObject brace = CreateDecorCube(root.transform, "ArchBrace", new Vector3(i * (width * 0.16f), height - 0.15f, 0f), new Vector3(0.16f, 2.4f, 0.16f), trussMat);
                brace.transform.localRotation = Quaternion.Euler(0f, 0f, i * 18f);
            }
        }

        private void BuildSponsorBanners(Material cyan, Material magenta, Material orange, Material glowCyan, Material glowMagenta, Material glowOrange)
        {
            string[] labels = { "ALPINE SHRED", "UBER", "BIG AIR", "ALPINE SHRED", "UBER", "BIG AIR" };
            Material[] fills = { cyan, magenta, orange, cyan, magenta, orange };
            Material[] glows = { glowCyan, glowMagenta, glowOrange, glowCyan, glowMagenta, glowOrange };
            float[] zs = { 90f, 250f, 470f, 640f, 820f, 1040f };

            for (int i = 0; i < labels.Length; i++)
            {
                int side = (i % 2 == 0) ? -1 : 1;
                GameObject root = new GameObject($"SponsorBanner_{labels[i]}_{i}");
                root.transform.SetParent(transform, false);
                root.transform.position = new Vector3(side * (slopeWidth * 0.5f + 2.4f), 0f, zs[i]);
                root.transform.rotation = Quaternion.Euler(0f, side * -18f, 0f);

                CreateDecorCube(root.transform, "BannerPost", new Vector3(0f, 4.4f, 0f), new Vector3(0.28f, 8.8f, 0.28f), glows[i]);
                CreateDecorCube(root.transform, "BannerBoard", new Vector3(-side * 2.4f, 6.6f, 0f), new Vector3(5.2f, 2.4f, 0.18f), fills[i]);
                CreateDecorCube(root.transform, "BannerNeon", new Vector3(-side * 2.4f, 7.9f, 0f), new Vector3(5.4f, 0.16f, 0.22f), glows[i]);
                CreateBanner(root.transform, "BannerLabel", new Vector3(-side * 2.4f, 6.6f, -side * 0.12f), new Vector2(4.8f, 1.8f), labels[i], glows[i]);
            }
        }

        private void BuildKickerLipStrips(Material cyanGlow, Material orangeGlow)
        {
            float[] kickerZ = AlpineDaylight.KickerZ;
            float[] kickerX = AlpineDaylight.KickerX;
            for (int i = 0; i < kickerZ.Length; i++)
            {
                Material glow = (i % 2 == 0) ? orangeGlow : cyanGlow;
                int size = AlpineDaylight.KickerSize[i];
                float length = 12f + size * 3.2f;
                float height = 2.4f + size * 1.15f;
                GameObject strip = CreateDecorCube(
                    transform,
                    $"KickerLipStrip_{i + 1}",
                    new Vector3(kickerX[i], height + 0.2f, kickerZ[i] + length * 0.46f),
                    new Vector3(12.4f + size, 0.22f, 0.55f),
                    glow);
                strip.transform.rotation = Quaternion.Euler(-(16f + size * 3f), 0f, 0f);
            }
        }

        private TrickyFireworksDirector BuildFireworksRig()
        {
            GameObject root = new GameObject("FireworksRig");
            root.transform.SetParent(transform, false);
            TrickyFireworksDirector director = root.AddComponent<TrickyFireworksDirector>();
            director.finishPoint = new Vector3(0f, 14f, 1150f);
            director.BuildEmitters();
            return director;
        }

        private void CreateBanner(Transform parent, string name, Vector3 localPos, Vector2 size, string label, Material glowMat)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPos;
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            DestroyCollider(quad);

            Texture2D tex = ArcadeBannerFont.Bake(label, 256, 64, Color.white, new Color(0.02f, 0.04f, 0.08f, 0.15f));
            Material mat = new Material(glowMat) { name = name + "_LabelMat" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(0.55f, 0.9f, 1f) * 1.6f);
            mat.EnableKeyword("_EMISSION");
            quad.GetComponent<Renderer>().sharedMaterial = mat;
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
            if (mesh == null || mesh.vertexCount == 0) return;

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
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
            if (go == null) return;
            DestroyImmediate(go);
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        private static float Hash01(int seed)
        {
            float x = Mathf.Sin(seed * 12.9898f) * 43758.5453f;
            return x - Mathf.Floor(x);
        }

        private static Material CreateSnowCapMat()
        {
            Shader snowShader = Shader.Find("TrickyLines/TrickySnowURP");
            if (snowShader == null)
            {
                return CreateLitMat("PineSnowCapMat", new Color(0.93f, 0.97f, 1f), 0.55f, 0f);
            }

            Material mat = new Material(snowShader) { name = "PineSnowCapMat" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.98f, 0.995f, 1f, 1f));
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", new Color(0.62f, 0.80f, 1f, 1f));
            if (mat.HasProperty("_SparkleIntensity")) mat.SetFloat("_SparkleIntensity", 1.45f);
            if (mat.HasProperty("_Markings")) mat.SetFloat("_Markings", 0f);
            if (mat.HasProperty("_CorduroyStrength")) mat.SetFloat("_CorduroyStrength", 0f);
            mat.enableInstancing = true;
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
            mat.enableInstancing = true;
            return mat;
        }

        private static Material CreateEmissiveMat(string name, Color color, float intensity)
        {
            Material mat = CreateLitMat(name, color, 0.18f, 0.12f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * intensity);
            return mat;
        }

        private static Mesh BuildCone(int segments, float radius, float height)
        {
            Mesh mesh = new Mesh { name = "LowPolyCone" };
            Vector3[] verts = new Vector3[segments + 2];
            Vector3[] norms = new Vector3[verts.Length];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[segments * 6];

            verts[0] = new Vector3(0f, height, 0f);
            norms[0] = Vector3.up;
            verts[1] = Vector3.zero;
            norms[1] = Vector3.down;

            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                verts[i + 2] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                norms[i + 2] = new Vector3(Mathf.Cos(a), 0.45f, Mathf.Sin(a)).normalized;
                uvs[i + 2] = new Vector2(i / (float)segments, 0f);
            }

            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int cur = 2 + i;
                int next = 2 + ((i + 1) % segments);
                tris[t++] = 0;
                tris[t++] = next;
                tris[t++] = cur;
                tris[t++] = 1;
                tris[t++] = cur;
                tris[t++] = next;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCylinder(int segments, float radius, float height)
        {
            Mesh mesh = new Mesh { name = "LowPolyCylinder" };
            int ring = segments;
            Vector3[] verts = new Vector3[ring * 2];
            Vector3[] norms = new Vector3[verts.Length];
            int[] tris = new int[ring * 6];

            for (int i = 0; i < ring; i++)
            {
                float a = (i / (float)ring) * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i] = n * radius;
                verts[i + ring] = n * radius + Vector3.up * height;
                norms[i] = n;
                norms[i + ring] = n;
            }

            int t = 0;
            for (int i = 0; i < ring; i++)
            {
                int i0 = i;
                int i1 = (i + 1) % ring;
                int i2 = i + ring;
                int i3 = i1 + ring;
                tris[t++] = i0;
                tris[t++] = i2;
                tris[t++] = i1;
                tris[t++] = i1;
                tris[t++] = i2;
                tris[t++] = i3;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildDoubleQuad(float width, float height, bool centerX)
        {
            float x0 = centerX ? -width * 0.5f : 0f;
            float x1 = centerX ? width * 0.5f : width;
            Mesh mesh = new Mesh { name = "DoubleQuad" };
            mesh.vertices = new[]
            {
                new Vector3(x0, 0f, 0f),
                new Vector3(x1, 0f, 0f),
                new Vector3(x0, height, 0f),
                new Vector3(x1, height, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateNetMat(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = name };
            Texture2D tex = BuildNetTexture(name, color);
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", new Vector2(7f, 1.6f));
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", tex);
                mat.SetTextureScale("_MainTex", new Vector2(7f, 1.6f));
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.enableInstancing = true;
            return mat;
        }

        private static Texture2D BuildNetTexture(string name, Color color)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name + "_Tex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            Color[] pixels = new Color[size * size];
            Color line = new Color(color.r, color.g, color.b, 0.88f);
            Color gap = new Color(color.r, color.g, color.b, 0.05f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool cord = (x % 8) == 0 || (y % 8) == 0;
                    pixels[y * size + x] = cord ? line : gap;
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
    /// Tiny 5x7 arcade bitmap font baked into banner textures so world labels stay readable in URP
    /// without relying on TextMesh shaders or imported TMP essentials.
    /// </summary>
    public static class ArcadeBannerFont
    {
        public static Texture2D Bake(string text, int width, int height, Color ink, Color background)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Banner_" + text,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = background;

            if (string.IsNullOrEmpty(text)) text = " ";
            text = text.ToUpperInvariant();

            int glyphW = 5;
            int glyphH = 7;
            int spacing = 1;
            int totalW = text.Length * (glyphW + spacing) - spacing;
            int scale = Mathf.Max(1, Mathf.Min((width - 8) / Mathf.Max(1, totalW), (height - 8) / glyphH));
            int drawW = totalW * scale;
            int drawH = glyphH * scale;
            int originX = (width - drawW) / 2;
            int originY = (height - drawH) / 2;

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
                                if (px < 0 || py < 0 || px >= width || py >= height) continue;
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
                case 'N': return new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 };
                case 'O': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
                case 'R': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 };
                case 'S': return new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E };
                case 'T': return new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
                case 'U': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
                case 'Y': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 };
                case ' ': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
                case '!': return new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 };
                default: return new byte[] { 0x1F, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1F };
            }
        }
    }
}
