using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Builds the Gate 1 vertical slice SSX-inspired alpine slope:
    /// 1,200m groomed snow run, low sculpted snow berms with invisible guardrails,
    /// a glowing Start Gate, 4 Big Air kickers, grind rails, checkpoint arches,
    /// and a checkered finish. Pines, peaks, and race netting live on CourseArtDressing.
    /// </summary>
    public class VerticalSliceSlope : MonoBehaviour
    {
        [Header("Slope Dimensions")]
        public float slopeLength = 1200f;
        public float slopeWidth = 48f;
        public float slopeDropAngleDeg = 14f;

        private void Start()
        {
            if (!Application.isPlaying) return;
            if (GetComponentInChildren<KickerLaunch>() != null && CountKickers() >= AlpineDaylight.KickerZ.Length) return;
            BuildSlopeGeometry();
        }

        private int CountKickers()
        {
            int count = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                if (transform.GetChild(i).name.StartsWith("BigAirKicker_")) count++;
            }
            return count;
        }

        public void BuildSlopeGeometry()
        {
            // Clear existing children if rebuilt
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(transform.GetChild(i).gameObject);
            }

            Material snowMat = CreateSnowMat("SnowRunMat", AlpineDaylight.SnowWhite, 0.48f, true);
            Material bermMat = CreateSnowMat("BermSnowMat", new Color(0.84f, 0.90f, 0.97f, 1f), 0.52f, false);
            Material brightMetal = CreateLitMat("AlpineMetalMat", new Color(0.14f, 0.18f, 0.26f), 0.34f, 0.68f);
            Material cyanGlowMat = CreateEmissiveMat("CyanNeonMat", AlpineDaylight.LineCyan, 1.9f);
            Material orangeGlowMat = CreateEmissiveMat("OrangeAccentMat", AlpineDaylight.LineOrange, 1.85f);
            Material magentaGlowMat = CreateEmissiveMat("MagentaAccentMat", new Color(0.98f, 0.24f, 0.66f), 1.8f);
            Material railMat = CreateLitMat("GrindRailMat", new Color(0.86f, 0.91f, 0.97f), 0.16f, 0.88f);
            Material finishMat = CreateEmissiveMat("FinishBannerMat", new Color(1f, 0.82f, 0.22f), 1.7f);

            // 1. Main wide snow run (flat in physics space; downhill speed driven cleanly by arcade controller)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "SnowSlopeFloor";
            ground.tag = "SnowGround";
            ground.transform.SetParent(transform, false);
            ground.transform.position = new Vector3(0f, -0.5f, slopeLength * 0.5f - 20f);
            ground.transform.localScale = new Vector3(slopeWidth, 1f, slopeLength + 80f);
            Renderer groundRenderer = ground.GetComponent<Renderer>();
            groundRenderer.sharedMaterial = snowMat;
            groundRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            groundRenderer.receiveShadows = true;

            // 2. Low sculpted snow berms. Course lines live in the snow shader.
            //    Invisible guardrails keep riders on the run without a concrete chute.
            BuildSnowBerms(bermMat);
            BuildInvisibleGuardrails();

            // 3. Illuminated START GATE at Z = 8m
            BuildArchway("StartGate", 8f, slopeWidth * 0.65f, 10f, brightMetal, orangeGlowMat, magentaGlowMat, false, null);

            // 4. Five SSX kickers, mixed sizes, spaced for a hit every 6-8 seconds.
            for (int i = 0; i < AlpineDaylight.KickerZ.Length; i++)
            {
                Material lip = (i % 2 == 0) ? orangeGlowMat : cyanGlowMat;
                int size = AlpineDaylight.KickerSize[i];
                BuildKicker(
                    $"BigAirKicker_{i + 1}",
                    new Vector3(AlpineDaylight.KickerX[i], 0f, AlpineDaylight.KickerZ[i]),
                    bermMat,
                    lip,
                    size,
                    AlpineDaylight.KickerLaunchSpeed[i],
                    AlpineDaylight.KickerAirtime[i]);
            }

            // 5. Three Elevated Grind Rails
            BuildGrindRail("GrindRail_1", new Vector3(8.5f, 1.3f, 270f), 42f, railMat, cyanGlowMat);
            BuildGrindRail("GrindRail_2", new Vector3(-7.5f, 1.5f, 560f), 50f, railMat, orangeGlowMat);
            BuildGrindRail("GrindRail_3", new Vector3(0f, 1.6f, 840f), 56f, railMat, cyanGlowMat);

            // 6. Five Glowing Checkpoint Arches
            for (int c = 1; c <= 5; c++)
            {
                float cz = c * 200f;
                Material glow = (c % 2 == 0) ? magentaGlowMat : cyanGlowMat;
                BuildArchway($"CheckpointArch_{c}", cz, 26f, 9.5f, brightMetal, glow, orangeGlowMat, true, "Checkpoint");
            }

            // 7. Checkered FINISH ARCHWAY at Z = 1150m
            BuildArchway("FinishArchway", 1150f, 34f, 12f, brightMetal, finishMat, cyanGlowMat, true, "FinishGate");

            // 8. Ambient Falling Snow Particle System
            BuildAmbientSnow();
        }

        private void BuildSnowBerms(Material snowMat)
        {
            CreateBermObject("LeftSnowBerm", BuildBermMesh(-1), snowMat);
            CreateBermObject("RightSnowBerm", BuildBermMesh(1), snowMat);
        }

        private void CreateBermObject(string name, Mesh mesh, Material snowMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.isStatic = true;
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = snowMat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        private Mesh BuildBermMesh(int side)
        {
            float half = slopeWidth * 0.5f;
            float z0 = -30f;
            float z1 = slopeLength + 50f;
            const int zSteps = 90;
            const int xSteps = 7;
            float[] xOff = { -0.35f, 0.45f, 1.25f, 2.15f, 3.05f, 4.05f, 5.35f };
            float[] yBase = { 0.02f, 0.35f, 0.95f, 1.65f, 2.15f, 1.05f, 0.04f };

            int vertCount = (zSteps + 1) * xSteps;
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[zSteps * (xSteps - 1) * 6];

            for (int z = 0; z <= zSteps; z++)
            {
                float t = z / (float)zSteps;
                float pz = Mathf.Lerp(z0, z1, t);
                float wave = 0.5f + 0.5f * Mathf.Sin(pz * 0.031f + side * 1.4f);
                float crest = Mathf.Lerp(1.5f, 2.5f, wave);
                float crestScale = crest / 2.15f;

                for (int x = 0; x < xSteps; x++)
                {
                    float py = (x == 0 || x == xSteps - 1) ? yBase[x] : yBase[x] * crestScale;
                    float px = side * (half + xOff[x]);
                    int i = z * xSteps + x;
                    verts[i] = new Vector3(px, py, pz);
                    uvs[i] = new Vector2(x / (float)(xSteps - 1), t * 12f);
                }
            }

            int ti = 0;
            for (int z = 0; z < zSteps; z++)
            {
                for (int x = 0; x < xSteps - 1; x++)
                {
                    int i0 = z * xSteps + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + xSteps;
                    int i3 = i2 + 1;
                    tris[ti++] = i0;
                    tris[ti++] = i2;
                    tris[ti++] = i1;
                    tris[ti++] = i1;
                    tris[ti++] = i2;
                    tris[ti++] = i3;
                }
            }

            Mesh mesh = new Mesh { name = side < 0 ? "LeftSnowBerm" : "RightSnowBerm" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            Vector3[] normals = mesh.normals;
            float up = 0f;
            for (int i = 0; i < normals.Length; i++) up += normals[i].y;
            if (up < 0f)
            {
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int swap = tris[i];
                    tris[i] = tris[i + 1];
                    tris[i + 1] = swap;
                }

                mesh.triangles = tris;
                mesh.RecalculateNormals();
            }

            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildInvisibleGuardrails()
        {
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rail = new GameObject(side < 0 ? "LeftGuardrail" : "RightGuardrail");
                rail.transform.SetParent(transform, false);
                float x = side * (slopeWidth * 0.5f + 4.15f);
                rail.transform.position = new Vector3(x, 2.5f, slopeLength * 0.5f - 20f);
                BoxCollider box = rail.AddComponent<BoxCollider>();
                box.size = new Vector3(1.35f, 5.4f, slopeLength + 110f);
            }
        }

        private void BuildKicker(string objName, Vector3 pos, Material frameMat, Material glowMat, int size, float launchSpeed, float airtime)
        {
            GameObject root = new GameObject(objName);
            root.transform.SetParent(transform, false);
            root.transform.position = pos;

            float length = 12f + size * 3.2f;
            float height = 2.4f + size * 1.15f;
            float width = 12f + size * 1.4f;
            float pitch = 16f + size * 3f;

            GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "RampDeck";
            ramp.transform.SetParent(root.transform, false);
            ramp.transform.localPosition = new Vector3(0f, height * 0.42f, 0f);
            ramp.transform.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
            ramp.transform.localScale = new Vector3(width, 0.7f, length);
            Renderer deck = ramp.GetComponent<Renderer>();
            deck.sharedMaterial = frameMat;
            deck.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            deck.receiveShadows = true;
            // Trigger deck so the rider keeps speed instead of catching the ramp collider.
            ramp.GetComponent<Collider>().isTrigger = true;

            GameObject lipGlow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lipGlow.name = "LaunchLipGlow";
            lipGlow.transform.SetParent(root.transform, false);
            lipGlow.transform.localPosition = new Vector3(0f, height + 0.15f, length * 0.46f);
            lipGlow.transform.localScale = new Vector3(width + 0.4f, 0.45f, 0.9f);
            DestroyCollider(lipGlow);
            lipGlow.GetComponent<Renderer>().sharedMaterial = glowMat;

            for (int a = 0; a < 3; a++)
            {
                GameObject arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                arrow.name = "KickerArrow";
                arrow.transform.SetParent(root.transform, false);
                arrow.transform.localPosition = new Vector3(0f, 0.35f + a * 0.08f, -length * 0.15f + a * 1.6f);
                arrow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                arrow.transform.localScale = new Vector3(1.6f, 0.12f, 1.6f);
                DestroyCollider(arrow);
                arrow.GetComponent<Renderer>().sharedMaterial = glowMat;
            }

            GameObject trig = new GameObject("KickerTrigger");
            trig.tag = "Kicker";
            trig.transform.SetParent(root.transform, false);
            trig.transform.localPosition = new Vector3(0f, height * 0.7f, length * 0.28f);
            BoxCollider bc = trig.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(width + 0.6f, height + 1.6f, length * 0.7f);
            KickerLaunch launch = trig.AddComponent<KickerLaunch>();
            launch.launchSpeed = launchSpeed;
            launch.lipHeight = height + 0.35f;
            launch.sizeIndex = size;
            launch.targetAirtime = airtime;
        }

        private void BuildGrindRail(string objName, Vector3 pos, float length, Material railMat, Material glowMat)
        {
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = objName;
            rail.tag = "GrindRail";
            rail.transform.SetParent(transform, false);
            rail.transform.position = pos;
            rail.transform.localScale = new Vector3(0.45f, 0.28f, length);
            rail.GetComponent<Renderer>().sharedMaterial = railMat;

            // Thin glowing top edge strip
            GameObject topStrip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            topStrip.name = "RailGlowStrip";
            topStrip.transform.SetParent(rail.transform, false);
            topStrip.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            topStrip.transform.localScale = new Vector3(0.55f, 0.22f, 1.0f);
            DestroyCollider(topStrip);
            topStrip.GetComponent<Renderer>().sharedMaterial = glowMat;

            // Grounded dark-steel support stanchions
            Material supportMat = CreateLitMat("GrindSupportMat", new Color(0.14f, 0.18f, 0.24f), 0.42f, 0.65f);
            for (int p = -2; p <= 2; p++)
            {
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "SupportPost";
                post.transform.SetParent(rail.transform, false);
                post.transform.localPosition = new Vector3(0f, -3.2f, p * 0.22f);
                post.transform.localScale = new Vector3(0.45f, 6.4f, 0.012f);
                DestroyCollider(post);
                post.GetComponent<Renderer>().sharedMaterial = supportMat;
            }
        }

        private void BuildArchway(string objName, float zPos, float width, float height, Material metalMat, Material glowMat, Material accentMat, bool addTrigger, string triggerTag)
        {
            GameObject root = new GameObject(objName);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(0f, 0f, zPos);

            for (int s = -1; s <= 1; s += 2)
            {
                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = "MetalSleeve";
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.localPosition = new Vector3(s * width * 0.5f, height * 0.5f, 0f);
                pillar.transform.localScale = new Vector3(0.78f, height, 0.78f);
                DestroyCollider(pillar);
                pillar.GetComponent<Renderer>().sharedMaterial = metalMat;

                GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "NeonPillar";
                strip.transform.SetParent(root.transform, false);
                strip.transform.localPosition = new Vector3(s * (width * 0.5f - 0.42f), height * 0.5f, -0.18f);
                strip.transform.localScale = new Vector3(0.18f, height * 0.96f, 0.24f);
                DestroyCollider(strip);
                strip.GetComponent<Renderer>().sharedMaterial = glowMat;
            }

            GameObject crossbar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crossbar.name = "NeonHeader";
            crossbar.transform.SetParent(root.transform, false);
            crossbar.transform.localPosition = new Vector3(0f, height, 0f);
            crossbar.transform.localScale = new Vector3(width + 2.2f, 0.85f, 0.78f);
            DestroyCollider(crossbar);
            crossbar.GetComponent<Renderer>().sharedMaterial = metalMat;

            GameObject accent = GameObject.CreatePrimitive(PrimitiveType.Cube);
            accent.name = "AccentHeader";
            accent.transform.SetParent(root.transform, false);
            accent.transform.localPosition = new Vector3(0f, height + 0.7f, 0f);
            accent.transform.localScale = new Vector3(width + 0.8f, 0.22f, 0.22f);
            DestroyCollider(accent);
            accent.GetComponent<Renderer>().sharedMaterial = accentMat;

            if (addTrigger && !string.IsNullOrEmpty(triggerTag))
            {
                GameObject trig = new GameObject(triggerTag + "Trigger");
                trig.tag = triggerTag;
                trig.transform.SetParent(root.transform, false);
                trig.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
                BoxCollider bc = trig.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(width, height, 3f);
            }
        }

        private void BuildAmbientSnow()
        {
            GameObject fxObj = new GameObject("AmbientSnowFX");
            fxObj.transform.SetParent(transform, false);
            fxObj.transform.position = new Vector3(0f, 18f, 300f);

            ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 6f;
            main.startLifetime = 6f;
            main.startSpeed = 3.5f;
            main.startSize = 0.22f;
            main.startColor = new Color(0.92f, 0.97f, 1f, 0.85f);
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 28f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(60f, 2f, 600f);

            ApplyUrpParticleMaterial(fxObj.GetComponent<ParticleSystemRenderer>(), new Color(0.92f, 0.97f, 1f, 0.8f));
            ps.Play(true);
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        private Material CreateSnowMat(string name, Color color, float detail, bool courseMarkings)
        {
            Shader snowShader = Shader.Find("TrickyLines/TrickySnowURP");
            if (snowShader == null)
            {
                return CreateLitMat(name, color, 0.55f, 0.0f);
            }

            Material mat = new Material(snowShader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", new Color(0.40f, 0.56f, 0.78f, 1f));
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.72f, 0.90f, 1f, 1f));
            if (mat.HasProperty("_SparkleIntensity")) mat.SetFloat("_SparkleIntensity", courseMarkings ? 1.35f : 0.95f);
            if (mat.HasProperty("_DetailStrength")) mat.SetFloat("_DetailStrength", detail);
            if (mat.HasProperty("_CorduroyStrength")) mat.SetFloat("_CorduroyStrength", courseMarkings ? 0.52f : 0.08f);
            if (mat.HasProperty("_Markings")) mat.SetFloat("_Markings", courseMarkings ? 1f : 0f);
            if (mat.HasProperty("_CourseHalfWidth")) mat.SetFloat("_CourseHalfWidth", slopeWidth * 0.5f);
            if (mat.HasProperty("_LineColorA")) mat.SetColor("_LineColorA", AlpineDaylight.LineCyan);
            if (mat.HasProperty("_LineColorB")) mat.SetColor("_LineColorB", AlpineDaylight.LineOrange);
            if (mat.HasProperty("_KickerX"))
            {
                mat.SetVector("_KickerX", new Vector4(
                    AlpineDaylight.KickerX[0], AlpineDaylight.KickerX[1], AlpineDaylight.KickerX[2], AlpineDaylight.KickerX[3]));
            }
            if (mat.HasProperty("_KickerZ"))
            {
                mat.SetVector("_KickerZ", new Vector4(
                    AlpineDaylight.KickerZ[0], AlpineDaylight.KickerZ[1], AlpineDaylight.KickerZ[2], AlpineDaylight.KickerZ[3]));
            }
            if (mat.HasProperty("_KickerX5")) mat.SetFloat("_KickerX5", AlpineDaylight.KickerX[4]);
            if (mat.HasProperty("_KickerZ5")) mat.SetFloat("_KickerZ5", AlpineDaylight.KickerZ[4]);
            return mat;
        }

        public static void ApplyUrpParticleMaterial(ParticleSystemRenderer renderer, Color color)
        {
            if (renderer == null) return;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Material mat = new Material(RiderCrashFx.SharedGlowMaterial()) { name = "TrickyParticleURP" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            renderer.sharedMaterial = mat;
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
            Material mat = CreateLitMat(name, color, 0.2f, 0.1f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * intensity);
            return mat;
        }
    }
}
