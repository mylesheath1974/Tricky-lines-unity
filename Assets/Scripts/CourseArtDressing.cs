using System.Collections.Generic;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Procedural SSX-inspired alpine neon stadium dressing:
    /// snow-capped low-poly pines, faceted cliff walls, distant mountain silhouettes,
    /// glowing start/finish gates, neon truss arches, sponsor banners, and kicker lip strips.
    /// Meshes are combined per material so the 1,200m run stays mobile-cheap.
    /// </summary>
    public class CourseArtDressing : MonoBehaviour
    {
        [Header("Course")]
        public float slopeLength = 1200f;
        public float slopeWidth = 48f;

        public TrickyFireworksDirector Fireworks { get; private set; }

        public void Build()
        {
            ClearChildren();
            HidePrototypePines();

            Material pineMat = CreateLitMat("AlpinePineFoliageMat", new Color(0.07f, 0.28f, 0.18f), 0.86f, 0.0f);
            Material snowCapMat = CreateSnowCapMat();
            Material trunkMat = CreateLitMat("AlpineTrunkMat", new Color(0.28f, 0.18f, 0.10f), 0.78f, 0.0f);
            Material rockMat = CreateLitMat("AlpineCliffRockMat", new Color(0.22f, 0.26f, 0.34f), 0.72f, 0.08f);
            Material mountainMat = CreateLitMat("DistantMountainMat", new Color(0.10f, 0.13f, 0.24f), 0.92f, 0.0f);
            Material trussMat = CreateLitMat("NeonTrussMat", new Color(0.12f, 0.14f, 0.20f), 0.38f, 0.78f);
            Material cyanGlow = CreateEmissiveMat("DressingCyanNeon", new Color(0.05f, 0.92f, 1.0f), 2.6f);
            Material magentaGlow = CreateEmissiveMat("DressingMagentaNeon", new Color(0.95f, 0.22f, 0.78f), 2.4f);
            Material orangeGlow = CreateEmissiveMat("DressingOrangeNeon", new Color(1.0f, 0.48f, 0.08f), 2.2f);
            Material goldGlow = CreateEmissiveMat("DressingGoldNeon", new Color(1.0f, 0.86f, 0.18f), 2.0f);
            Material bannerCyan = CreateEmissiveMat("BannerCyanMat", new Color(0.04f, 0.18f, 0.28f), 0.55f);
            Material bannerMagenta = CreateEmissiveMat("BannerMagentaMat", new Color(0.22f, 0.05f, 0.20f), 0.55f);
            Material bannerOrange = CreateEmissiveMat("BannerOrangeMat", new Color(0.26f, 0.10f, 0.04f), 0.55f);

            pineMat.enableInstancing = true;
            snowCapMat.enableInstancing = true;
            trunkMat.enableInstancing = true;

            BuildPineForest(pineMat, snowCapMat, trunkMat);
            BuildCliffWalls(rockMat, snowCapMat);
            BuildDistantMountains(mountainMat, snowCapMat);
            EnhanceStartFinishGates(trussMat, cyanGlow, orangeGlow, goldGlow);
            BuildNeonTrussArches(trussMat, cyanGlow, magentaGlow);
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

        private void BuildPineForest(Material pineMat, Material snowCapMat, Material trunkMat)
        {
            Mesh trunkMesh = BuildCylinder(6, 0.22f, 2.4f);
            Mesh foliageMesh = BuildCone(7, 1f, 1f);
            Mesh snowMesh = BuildCone(7, 1f, 1f);

            MeshAccum trunks = new MeshAccum();
            MeshAccum foliage = new MeshAccum();
            MeshAccum snow = new MeshAccum();

            int treeIndex = 0;
            for (float z = 18f; z < slopeLength + 40f; z += 22f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float wobble = Hash01(treeIndex * 17 + side * 9);
                    float px = side * (slopeWidth * 0.5f + 7.2f + wobble * 6.5f);
                    float pz = z + (Hash01(treeIndex * 31) - 0.5f) * 8f;
                    float scale = 0.82f + Hash01(treeIndex * 13 + 4) * 0.55f;
                    AppendPine(trunks, foliage, snow, trunkMesh, foliageMesh, snowMesh, new Vector3(px, 0f, pz), scale, treeIndex);

                    if ((treeIndex % 2) == 0)
                    {
                        float px2 = side * (slopeWidth * 0.5f + 16f + Hash01(treeIndex * 7) * 8f);
                        float scale2 = 1.05f + Hash01(treeIndex * 19) * 0.7f;
                        AppendPine(trunks, foliage, snow, trunkMesh, foliageMesh, snowMesh, new Vector3(px2, 0f, pz + 9f), scale2, treeIndex + 90);
                    }

                    treeIndex++;
                }
            }

            CreateCombined("PineTrunks", trunks.ToMesh("PineTrunks"), trunkMat);
            CreateCombined("PineFoliage", foliage.ToMesh("PineFoliage"), pineMat);
            CreateCombined("PineSnowCaps", snow.ToMesh("PineSnowCaps"), snowCapMat);
        }

        private static void AppendPine(
            MeshAccum trunks, MeshAccum foliage, MeshAccum snow,
            Mesh trunkMesh, Mesh foliageMesh, Mesh snowMesh,
            Vector3 pos, float scale, int seed)
        {
            float yaw = Hash01(seed * 11) * 360f;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

            trunks.AddMesh(trunkMesh, Matrix4x4.TRS(pos + Vector3.up * 1.2f * scale, rot, new Vector3(scale, scale, scale)));

            for (int tier = 0; tier < 3; tier++)
            {
                float tierScale = scale * (1.55f - tier * 0.38f);
                float y = (2.15f + tier * 1.55f) * scale;
                Vector3 foliagePos = pos + Vector3.up * y;
                Quaternion tierRot = rot * Quaternion.Euler(0f, tier * 18f, 0f);
                foliage.AddMesh(foliageMesh, Matrix4x4.TRS(foliagePos, tierRot, new Vector3(tierScale, scale * 1.35f, tierScale)));

                Vector3 snowPos = foliagePos + Vector3.up * (0.55f * scale);
                float snowScale = tierScale * 0.72f;
                snow.AddMesh(snowMesh, Matrix4x4.TRS(snowPos, tierRot, new Vector3(snowScale, scale * 0.42f, snowScale)));
            }
        }

        private void BuildCliffWalls(Material rockMat, Material snowCapMat)
        {
            MeshAccum rock = new MeshAccum();
            MeshAccum snow = new MeshAccum();
            Mesh rockChunk = BuildFacetedRock();
            Mesh snowLedge = BuildBoxMesh();

            for (int side = -1; side <= 1; side += 2)
            {
                for (float z = -10f; z < slopeLength + 60f; z += 16f)
                {
                    int seed = Mathf.RoundToInt(z) * 3 + side * 50;
                    float height = 11f + Hash01(seed) * 10f;
                    float depth = 10f + Hash01(seed + 2) * 6f;
                    float x = side * (slopeWidth * 0.5f + 22f + Hash01(seed + 5) * 5f);
                    float y = height * 0.42f;
                    Quaternion rot = Quaternion.Euler(
                        (Hash01(seed + 8) - 0.5f) * 10f,
                        side * (8f + Hash01(seed + 9) * 16f),
                        side * (-8f + Hash01(seed + 11) * 6f));
                    Vector3 scale = new Vector3(depth, height, 15f + Hash01(seed + 4) * 6f);
                    rock.AddMesh(rockChunk, Matrix4x4.TRS(new Vector3(x, y, z), rot, scale));

                    Vector3 ledgePos = new Vector3(x - side * 1.4f, height * 0.92f, z);
                    snow.AddMesh(snowLedge, Matrix4x4.TRS(ledgePos, rot, new Vector3(depth * 0.72f, 0.55f, scale.z * 0.78f)));
                }
            }

            CreateCombined("AlpineCliffWalls", rock.ToMesh("AlpineCliffWalls"), rockMat);
            CreateCombined("CliffSnowLedges", snow.ToMesh("CliffSnowLedges"), snowCapMat);
        }

        private void BuildDistantMountains(Material mountainMat, Material snowCapMat)
        {
            MeshAccum peaks = new MeshAccum();
            MeshAccum snow = new MeshAccum();
            Mesh peakMesh = BuildCone(6, 1f, 1f);
            Mesh snowMesh = BuildCone(6, 1f, 1f);

            float[] xs = { -210f, -140f, -70f, 70f, 145f, 220f, -40f, 35f };
            float[] zs = { 1280f, 1360f, 1420f, 1410f, 1340f, 1270f, 1480f, 1500f };
            float[] hs = { 92f, 120f, 78f, 84f, 128f, 96f, 150f, 138f };

            for (int i = 0; i < xs.Length; i++)
            {
                float radius = hs[i] * 0.72f;
                Vector3 pos = new Vector3(xs[i], 0f, zs[i]);
                peaks.AddMesh(peakMesh, Matrix4x4.TRS(pos, Quaternion.Euler(0f, i * 17f, 0f), new Vector3(radius, hs[i], radius)));
                snow.AddMesh(snowMesh, Matrix4x4.TRS(pos + Vector3.up * (hs[i] * 0.72f), Quaternion.identity, new Vector3(radius * 0.38f, hs[i] * 0.30f, radius * 0.38f)));
            }

            // Side horizon silhouettes so the stadium reads as a mountain bowl.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 5; i++)
                {
                    float z = 180f + i * 240f;
                    float h = 70f + (i % 3) * 18f;
                    float radius = h * 0.8f;
                    Vector3 pos = new Vector3(side * 260f, -6f, z);
                    peaks.AddMesh(peakMesh, Matrix4x4.TRS(pos, Quaternion.Euler(0f, side * 12f, 0f), new Vector3(radius, h, radius)));
                    snow.AddMesh(snowMesh, Matrix4x4.TRS(pos + Vector3.up * (h * 0.70f), Quaternion.identity, new Vector3(radius * 0.34f, h * 0.28f, radius * 0.34f)));
                }
            }

            CreateCombined("DistantMountainSilhouettes", peaks.ToMesh("DistantMountainSilhouettes"), mountainMat);
            CreateCombined("DistantMountainSnow", snow.ToMesh("DistantMountainSnow"), snowCapMat);
        }

        private void EnhanceStartFinishGates(Material trussMat, Material cyanGlow, Material orangeGlow, Material goldGlow)
        {
            BuildGlowGateDressing("StartGateDressing", 8f, 34f, 11.5f, trussMat, orangeGlow, goldGlow, "TRICKY LINES");
            BuildGlowGateDressing("FinishGateDressing", 1150f, 38f, 13.5f, trussMat, cyanGlow, goldGlow, "FINISH");
        }

        private void BuildGlowGateDressing(string name, float z, float width, float height, Material trussMat, Material glowMat, Material accentMat, string label)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(0f, 0f, z);

            for (int s = -1; s <= 1; s += 2)
            {
                CreateDecorCube(root.transform, "NeonPillar", new Vector3(s * width * 0.5f, height * 0.5f, 0f), new Vector3(0.55f, height, 0.55f), glowMat);
                CreateDecorCube(root.transform, "TrussPillar", new Vector3(s * (width * 0.5f + 0.7f), height * 0.5f, 0f), new Vector3(0.85f, height, 0.85f), trussMat);
            }

            CreateDecorCube(root.transform, "NeonHeader", new Vector3(0f, height + 0.4f, 0f), new Vector3(width + 3.2f, 0.55f, 0.55f), glowMat);
            CreateDecorCube(root.transform, "AccentHeader", new Vector3(0f, height + 1.15f, 0f), new Vector3(width + 1.4f, 0.28f, 0.28f), accentMat);
            CreateBanner(root.transform, "GateBanner", new Vector3(0f, height - 1.4f, 0.2f), new Vector2(width * 0.72f, 2.1f), label, glowMat);
        }

        private void BuildNeonTrussArches(Material trussMat, Material cyanGlow, Material magentaGlow)
        {
            float[] kickerZ = { 160f, 410f, 700f, 960f };
            for (int i = 0; i < kickerZ.Length; i++)
            {
                Material glow = (i % 2 == 0) ? cyanGlow : magentaGlow;
                BuildOverheadTruss($"KickerNeonArch_{i + 1}", kickerZ[i] + 8f, 30f, 12.5f, trussMat, glow);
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
                CreateDecorCube(root.transform, "ArchPillar", new Vector3(s * width * 0.5f, height * 0.5f, 0f), new Vector3(0.7f, height, 0.7f), trussMat);
                CreateDecorCube(root.transform, "ArchNeonPost", new Vector3(s * (width * 0.5f - 0.55f), height * 0.5f, 0f), new Vector3(0.18f, height, 0.18f), glowMat);
            }

            CreateDecorCube(root.transform, "ArchBeam", new Vector3(0f, height, 0f), new Vector3(width + 1.6f, 0.7f, 0.7f), trussMat);
            CreateDecorCube(root.transform, "ArchNeonBeam", new Vector3(0f, height - 0.55f, 0f), new Vector3(width + 0.4f, 0.16f, 0.16f), glowMat);

            for (int i = -2; i <= 2; i++)
            {
                GameObject brace = CreateDecorCube(root.transform, "ArchBrace", new Vector3(i * (width * 0.16f), height - 0.15f, 0f), new Vector3(0.16f, 2.4f, 0.16f), trussMat);
                brace.transform.localRotation = Quaternion.Euler(0f, 0f, i * 18f);
            }
        }

        private void BuildSponsorBanners(Material cyan, Material magenta, Material orange, Material glowCyan, Material glowMagenta, Material glowOrange)
        {
            string[] labels = { "TRICKY LINES", "UBER", "BIG AIR", "TRICKY LINES", "UBER", "BIG AIR" };
            Material[] fills = { cyan, magenta, orange, cyan, magenta, orange };
            Material[] glows = { glowCyan, glowMagenta, glowOrange, glowCyan, glowMagenta, glowOrange };
            float[] zs = { 90f, 250f, 470f, 640f, 820f, 1040f };

            for (int i = 0; i < labels.Length; i++)
            {
                int side = (i % 2 == 0) ? -1 : 1;
                GameObject root = new GameObject($"SponsorBanner_{labels[i]}_{i}");
                root.transform.SetParent(transform, false);
                root.transform.position = new Vector3(side * (slopeWidth * 0.5f - 1.6f), 0f, zs[i]);
                root.transform.rotation = Quaternion.Euler(0f, side * -18f, 0f);

                CreateDecorCube(root.transform, "BannerPost", new Vector3(0f, 4.4f, 0f), new Vector3(0.28f, 8.8f, 0.28f), glows[i]);
                CreateDecorCube(root.transform, "BannerBoard", new Vector3(-side * 2.4f, 6.6f, 0f), new Vector3(5.2f, 2.4f, 0.18f), fills[i]);
                CreateDecorCube(root.transform, "BannerNeon", new Vector3(-side * 2.4f, 7.9f, 0f), new Vector3(5.4f, 0.16f, 0.22f), glows[i]);
                CreateBanner(root.transform, "BannerLabel", new Vector3(-side * 2.4f, 6.6f, -side * 0.12f), new Vector2(4.8f, 1.8f), labels[i], glows[i]);
            }
        }

        private void BuildKickerLipStrips(Material cyanGlow, Material orangeGlow)
        {
            float[] kickerZ = { 160f, 410f, 700f, 960f };
            float[] kickerX = { 0f, -8f, 7f, 0f };
            for (int i = 0; i < kickerZ.Length; i++)
            {
                Material glow = (i % 2 == 0) ? orangeGlow : cyanGlow;
                GameObject strip = CreateDecorCube(
                    transform,
                    $"KickerLipStrip_{i + 1}",
                    new Vector3(kickerX[i], 3.82f, kickerZ[i] + 6.55f),
                    new Vector3(11.6f, 0.22f, 0.55f),
                    glow);
                strip.transform.rotation = Quaternion.Euler(-20f, 0f, 0f);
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

        private void CreateCombined(string name, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.isStatic = true;
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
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
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.94f, 0.98f, 1f, 1f));
            if (mat.HasProperty("_SparkleIntensity")) mat.SetFloat("_SparkleIntensity", 1.1f);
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

        private static Mesh BuildBoxMesh()
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh mesh = Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            mesh.name = "DressingBox";
            DestroySafe(temp);
            return mesh;
        }

        private static Mesh BuildFacetedRock()
        {
            Mesh mesh = BuildBoxMesh();
            Vector3[] verts = mesh.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                float n = Hash01(i * 19 + 7);
                v.x += (n - 0.5f) * 0.28f;
                v.y += (Hash01(i * 23 + 3) - 0.5f) * 0.18f;
                v.z += (Hash01(i * 29 + 5) - 0.5f) * 0.28f;
                verts[i] = v;
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.name = "FacetedCliffRock";
            return mesh;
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
