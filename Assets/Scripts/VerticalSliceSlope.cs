using System.Collections.Generic;
using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Procedurally constructs the continuous 2,050m 3D Alpine Shred downhill mountain:
    /// sculpted terrain mesh & MeshCollider (Glacier Summit, Forest + Ice Cave Shortcut,
    /// carved U-shaped Halfpipe Canyon, Ski Village Finish), sloped kickers, grind rails,
    /// checkpoint arches, start/finish gates, and ambient falling snow.
    /// </summary>
    public class VerticalSliceSlope : MonoBehaviour
    {
        public float slopeLength = MountainCourse.CourseLength;
        public float slopeWidth = 48f;

        private void Start()
        {
            if (transform.Find("SnowSlopeFloor") == null || CountKickers() < AlpineDaylight.KickerZ.Length)
            {
                BuildSlopeGeometry();
            }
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
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(transform.GetChild(i).gameObject);
            }

            slopeLength = MountainCourse.CourseLength;

            Material snowMat = CreateSnowMat("SnowRunMat", AlpineDaylight.SnowWhite, 0.46f, true);
            Material bermMat = CreateSnowMat("BermSnowMat", new Color(0.90f, 0.94f, 0.99f, 1f), 0.44f, false);
            Material brightMetal = CreateLitMat("AlpineMetalMat", new Color(0.14f, 0.18f, 0.26f), 0.34f, 0.68f);
            Material cyanGlowMat = CreateEmissiveMat("CyanNeonMat", AlpineDaylight.LineCyan, 1.9f);
            Material orangeGlowMat = CreateEmissiveMat("OrangeAccentMat", AlpineDaylight.LineOrange, 1.85f);
            Material magentaGlowMat = CreateEmissiveMat("MagentaAccentMat", new Color(0.98f, 0.24f, 0.66f), 1.8f);
            Material railMat = CreateLitMat("GrindRailMat", new Color(0.86f, 0.91f, 0.97f), 0.16f, 0.88f);
            Material finishMat = CreateEmissiveMat("FinishBannerMat", new Color(1f, 0.82f, 0.22f), 1.7f);

            // 1. Continuous sculpted 3D downhill mountain mesh (Glacier -> Forest/Cave -> Halfpipe -> Ski Village)
            GameObject ground = new GameObject("SnowSlopeFloor");
            ground.tag = "SnowGround";
            ground.transform.SetParent(transform, false);
            Mesh mountainMesh = BuildMountainTerrainMesh();
            MeshFilter mf = ground.AddComponent<MeshFilter>();
            mf.sharedMesh = mountainMesh;
            MeshRenderer groundRenderer = ground.AddComponent<MeshRenderer>();
            groundRenderer.sharedMaterial = snowMat;
            groundRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            groundRenderer.receiveShadows = true;
            MeshCollider mc = ground.AddComponent<MeshCollider>();
            mc.sharedMesh = mountainMesh;

            // 2. Illuminated START GATE at Glacier Summit (Z = 8m)
            BuildArchway("StartGate", 8f, 34f, 10.5f, brightMetal, orangeGlowMat, magentaGlowMat, false, null);

            // 3. Five main-run SSX kickers seated on the real 3D mountain surface
            for (int i = 0; i < AlpineDaylight.KickerZ.Length; i++)
            {
                Material lip = (i % 2 == 0) ? orangeGlowMat : cyanGlowMat;
                int size = AlpineDaylight.KickerSize[i];
                float kx = AlpineDaylight.KickerX[i];
                float kz = AlpineDaylight.KickerZ[i];
                float ky = MountainCourse.SampleHeight(kx, kz);
                BuildKicker(
                    $"BigAirKicker_{i + 1}",
                    new Vector3(kx, ky, kz),
                    bermMat,
                    lip,
                    size,
                    AlpineDaylight.KickerLaunchSpeed[i],
                    AlpineDaylight.KickerAirtime[i]);
            }

            // 3b. Ice Cave Shortcut Exit Kicker (launches riders back out of the glowing ice tunnel!)
            float caveExitZ = MountainCourse.CaveExitZ + 6f;
            float caveExitX = MountainCourse.CaveCenterX;
            BuildKicker(
                "IceCaveExitKicker",
                new Vector3(caveExitX, MountainCourse.SampleHeight(caveExitX, caveExitZ), caveExitZ),
                bermMat,
                cyanGlowMat,
                1,
                22.0f,
                2.0f);

            // 4. Four Elevated Grind Rails following the local downhill slope
            BuildSlopedGrindRail("GrindRail_Glacier", MountainCourse.GetMainCenterX(310f) + 6f, 310f, 40f, railMat, cyanGlowMat);
            BuildSlopedGrindRail("GrindRail_Forest", MountainCourse.GetMainCenterX(860f) - 5f, 860f, 46f, railMat, orangeGlowMat);
            BuildSlopedGrindRail("GrindRail_Halfpipe", 0f, 1180f, 52f, railMat, cyanGlowMat);
            BuildSlopedGrindRail("GrindRail_Village", MountainCourse.GetMainCenterX(1620f) - 6f, 1620f, 44f, railMat, orangeGlowMat);

            // 5. Five Checkpoint Arches across the 2,000m descent
            float[] cpZ = { 420f, 920f, 1460f, 1680f };
            for (int c = 0; c < cpZ.Length; c++)
            {
                Material glow = (c % 2 == 0) ? cyanGlowMat : magentaGlowMat;
                BuildArchway($"CheckpointArch_{c + 1}", cpZ[c], 28f, 10f, brightMetal, glow, orangeGlowMat, true, "Checkpoint");
            }

            // 6. Grand FINISH ARCHWAY at Alpine Ski Village Plaza (Z = 2000m)
            BuildArchway("FinishArchway", MountainCourse.FinishZ, 38f, 12.5f, brightMetal, finishMat, cyanGlowMat, true, "FinishGate");

            // 7. Ambient Falling Snow Particle System
            BuildAmbientSnow();
        }

        private Mesh BuildMountainTerrainMesh()
        {
            const float zStart = -30f;
            const float zEnd = MountainCourse.CourseLength + 60f;
            const float zStep = 3f;
            const int xSteps = 68; // 69 vertices across width -> silky-smooth halfpipe U-walls & berms

            int zCount = Mathf.CeilToInt((zEnd - zStart) / zStep) + 1;
            int xCount = xSteps + 1;
            int vertCount = zCount * xCount;

            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[(zCount - 1) * xSteps * 6];

            for (int iz = 0; iz < zCount; iz++)
            {
                float z = zStart + iz * zStep;
                MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                float leftX = minX - 20f;
                float rightX = maxX + 20f;

                for (int ix = 0; ix < xCount; ix++)
                {
                    float u = ix / (float)xSteps;
                    float x = Mathf.Lerp(leftX, rightX, u);
                    float y = MountainCourse.SampleHeight(x, z);
                    int idx = iz * xCount + ix;
                    verts[idx] = new Vector3(x, y, z);
                    norms[idx] = MountainCourse.SampleNormal(x, z);
                    uvs[idx] = new Vector2(
                        MountainCourse.SampleLaneNormalizedX(x, z),
                        MountainCourse.SampleGlacierTint(x, z));
                }
            }

            int ti = 0;
            for (int iz = 0; iz < zCount - 1; iz++)
            {
                for (int ix = 0; ix < xSteps; ix++)
                {
                    int i0 = iz * xCount + ix;
                    int i1 = i0 + 1;
                    int i2 = i0 + xCount;
                    int i3 = i2 + 1;

                    tris[ti++] = i0;
                    tris[ti++] = i2;
                    tris[ti++] = i1;
                    tris[ti++] = i1;
                    tris[ti++] = i2;
                    tris[ti++] = i3;
                }
            }

            Mesh mesh = new Mesh { name = "AlpineMountainTerrainMesh" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildKicker(string objName, Vector3 pos, Material frameMat, Material glowMat, int size, float launchSpeed, float airtime)
        {
            GameObject root = new GameObject(objName);
            root.transform.SetParent(transform, false);
            root.transform.position = pos;

            MountainCourse.SampleSlopeDerivatives(pos.x, pos.z, out _, out float dydz);
            float slopePitchDeg = -Mathf.Atan(dydz) * Mathf.Rad2Deg; // positive = downhill tilt

            float length = 12f + size * 3.2f;
            float height = 2.4f + size * 1.15f;
            float width = 12f + size * 1.4f;
            float pitch = (16f + size * 3f) - slopePitchDeg * 0.45f;

            GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "RampDeck";
            ramp.transform.SetParent(root.transform, false);
            ramp.transform.localPosition = new Vector3(0f, height * 0.35f, 0f);
            ramp.transform.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
            ramp.transform.localScale = new Vector3(width, 1.4f, length);
            Renderer deck = ramp.GetComponent<Renderer>();
            deck.sharedMaterial = frameMat;
            deck.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            deck.receiveShadows = true;
            ramp.GetComponent<Collider>().isTrigger = true;

            float lipZ = length * 0.46f;
            float lipY = MountainCourse.SampleHeight(pos.x, pos.z + lipZ) - pos.y + height * 0.85f;
            GameObject lipGlow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lipGlow.name = "LaunchLipGlow";
            lipGlow.transform.SetParent(root.transform, false);
            lipGlow.transform.localPosition = new Vector3(0f, lipY, lipZ);
            lipGlow.transform.localScale = new Vector3(width + 0.4f, 0.45f, 0.9f);
            DestroyCollider(lipGlow);
            lipGlow.GetComponent<Renderer>().sharedMaterial = glowMat;

            GameObject trig = new GameObject("KickerTrigger");
            trig.tag = "Kicker";
            trig.transform.SetParent(root.transform, false);
            trig.transform.localPosition = new Vector3(0f, height * 0.55f, length * 0.25f);
            BoxCollider bc = trig.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(width + 0.8f, height + 2.2f, length * 0.78f);
            KickerLaunch launch = trig.AddComponent<KickerLaunch>();
            launch.launchSpeed = launchSpeed;
            launch.lipHeight = MountainCourse.SampleHeight(pos.x, pos.z + lipZ) + height * 0.85f + 0.35f;
            launch.sizeIndex = size;
            launch.targetAirtime = airtime;
        }

        private void BuildSlopedGrindRail(string objName, float x, float zCenter, float length, Material railMat, Material glowMat)
        {
            float yStart = MountainCourse.SampleHeight(x, zCenter - length * 0.5f) + 1.35f;
            float yEnd = MountainCourse.SampleHeight(x, zCenter + length * 0.5f) + 1.35f;
            float yMid = (yStart + yEnd) * 0.5f;
            float pitchDeg = -Mathf.Atan2(yEnd - yStart, length) * Mathf.Rad2Deg;

            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = objName;
            rail.tag = "GrindRail";
            rail.transform.SetParent(transform, false);
            rail.transform.position = new Vector3(x, yMid, zCenter);
            rail.transform.rotation = Quaternion.Euler(pitchDeg, 0f, 0f);
            rail.transform.localScale = new Vector3(0.45f, 0.28f, length);
            rail.GetComponent<Renderer>().sharedMaterial = railMat;

            GameObject topStrip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            topStrip.name = "RailGlowStrip";
            topStrip.transform.SetParent(rail.transform, false);
            topStrip.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            topStrip.transform.localScale = new Vector3(0.55f, 0.22f, 1.0f);
            DestroyCollider(topStrip);
            topStrip.GetComponent<Renderer>().sharedMaterial = glowMat;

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
            float cx = MountainCourse.GetMainCenterX(zPos);
            float cy = MountainCourse.SampleHeight(cx, zPos);

            GameObject root = new GameObject(objName);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(cx, cy, zPos);

            for (int s = -1; s <= 1; s += 2)
            {
                float px = cx + s * width * 0.5f;
                float py = MountainCourse.SampleHeight(px, zPos);
                float pillarH = height + Mathf.Max(0f, cy - py) + 1.5f;

                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = "MetalSleeve";
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.localPosition = new Vector3(s * width * 0.5f, (py - cy) + pillarH * 0.5f - 1.0f, 0f);
                pillar.transform.localScale = new Vector3(0.78f, pillarH, 0.78f);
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
