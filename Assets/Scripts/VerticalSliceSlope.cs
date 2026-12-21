using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Builds the Gate 1 vertical slice SSX-inspired alpine/stadium slope:
    /// 1,200m wide carved snow run, Start Gate, 4 metal-truss Big Air Kickers,
    /// 3 elevated Grind Rails, 5 glowing Checkpoint Arches, alpine pines,
    /// banked stadium side walls, and Checkered Finish Archway.
    /// </summary>
    public class VerticalSliceSlope : MonoBehaviour
    {
        [Header("Slope Dimensions")]
        public float slopeLength = 1200f;
        public float slopeWidth = 48f;
        public float slopeDropAngleDeg = 14f;

        public void BuildSlopeGeometry()
        {
            // Clear existing children if rebuilt
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                if (Application.isPlaying) Destroy(transform.GetChild(i).gameObject);
                else DestroyImmediate(transform.GetChild(i).gameObject);
            }

            Material snowMat = CreateSnowMat();
            Material wallMat = CreateSnowMat("BankWallSnowMat", new Color(0.80f, 0.88f, 0.98f), 0.18f);
            Material trussMat = CreateLitMat("MetalTrussMat", new Color(0.14f, 0.16f, 0.21f), 0.40f, 0.75f);
            Material cyanGlowMat = CreateEmissiveMat("CyanNeonMat", new Color(0.05f, 0.90f, 1.0f), 2.4f);
            Material orangeGlowMat = CreateEmissiveMat("OrangeAccentMat", new Color(1.0f, 0.45f, 0.08f), 2.0f);
            Material railMat = CreateLitMat("GrindRailMat", new Color(0.85f, 0.92f, 1.0f), 0.20f, 0.90f);
            Material pineMat = CreateLitMat("AlpinePineMat", new Color(0.09f, 0.26f, 0.18f), 0.88f, 0.0f);
            Material finishMat = CreateEmissiveMat("FinishBannerMat", new Color(0.98f, 0.98f, 1.0f), 1.4f);

            // 1. Main wide snow run (flat in physics space; downhill speed driven cleanly by arcade controller)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "SnowSlopeFloor";
            ground.tag = "SnowGround";
            ground.transform.SetParent(transform, false);
            ground.transform.position = new Vector3(0f, -0.5f, slopeLength * 0.5f - 20f);
            ground.transform.localScale = new Vector3(slopeWidth, 1f, slopeLength + 80f);
            ground.GetComponent<Renderer>().sharedMaterial = snowMat;

            // 2. Banked stadium side walls + glowing cyan edge strips
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = side < 0 ? "LeftBankWall" : "RightBankWall";
                wall.transform.SetParent(transform, false);
                wall.transform.position = new Vector3(side * (slopeWidth * 0.5f + 2f), 3.5f, slopeLength * 0.5f - 20f);
                wall.transform.rotation = Quaternion.Euler(0f, 0f, side * 22f);
                wall.transform.localScale = new Vector3(4f, 10f, slopeLength + 80f);
                wall.GetComponent<Renderer>().sharedMaterial = wallMat;

                GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = side < 0 ? "LeftNeonEdge" : "RightNeonEdge";
                strip.transform.SetParent(transform, false);
                strip.transform.position = new Vector3(side * (slopeWidth * 0.5f - 0.8f), 0.15f, slopeLength * 0.5f - 20f);
                strip.transform.localScale = new Vector3(0.45f, 0.3f, slopeLength + 40f);
                DestroyCollider(strip);
                strip.GetComponent<Renderer>().sharedMaterial = cyanGlowMat;
            }

            // 3. Illuminated START GATE at Z = 8m
            BuildArchway("StartGate", 8f, slopeWidth * 0.65f, 10f, trussMat, orangeGlowMat, false, null);

            // 4. Four Metal-Truss Big Air Kickers
            float[] kickerZ = { 160f, 410f, 700f, 960f };
            float[] kickerX = { 0f, -8f, 7f, 0f };
            for (int i = 0; i < kickerZ.Length; i++)
            {
                BuildKicker($"BigAirKicker_{i + 1}", new Vector3(kickerX[i], 0f, kickerZ[i]), trussMat, cyanGlowMat);
            }

            // 5. Three Elevated Grind Rails
            BuildGrindRail("GrindRail_1", new Vector3(8.5f, 1.3f, 270f), 42f, railMat, cyanGlowMat);
            BuildGrindRail("GrindRail_2", new Vector3(-7.5f, 1.5f, 560f), 50f, railMat, orangeGlowMat);
            BuildGrindRail("GrindRail_3", new Vector3(0f, 1.6f, 840f), 56f, railMat, cyanGlowMat);

            // 6. Five Glowing Checkpoint Arches
            for (int c = 1; c <= 5; c++)
            {
                float cz = c * 200f;
                BuildArchway($"CheckpointArch_{c}", cz, 26f, 9.5f, trussMat, cyanGlowMat, true, "Checkpoint");
            }

            // 7. Checkered FINISH ARCHWAY at Z = 1150m
            BuildArchway("FinishArchway", 1150f, 34f, 12f, trussMat, finishMat, true, "FinishGate");

            // 8. Stylized Alpine Pines flanking both sides of the stadium run
            for (float z = 25f; z < slopeLength; z += 36f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = side * (slopeWidth * 0.5f + 5.5f + ((z * 0.37f) % 5f));
                    BuildStylizedPine(new Vector3(px, 1.5f, z), pineMat);
                }
            }

            // 9. Ambient Falling Snow Particle System
            BuildAmbientSnow();
        }

        private void BuildKicker(string objName, Vector3 pos, Material frameMat, Material glowMat)
        {
            GameObject root = new GameObject(objName);
            root.transform.SetParent(transform, false);
            root.transform.position = pos;

            GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "RampDeck";
            ramp.transform.SetParent(root.transform, false);
            ramp.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            ramp.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            ramp.transform.localScale = new Vector3(11f, 0.7f, 14f);
            ramp.GetComponent<Renderer>().sharedMaterial = frameMat;

            GameObject lipGlow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lipGlow.name = "LaunchLipGlow";
            lipGlow.transform.SetParent(root.transform, false);
            lipGlow.transform.localPosition = new Vector3(0f, 3.65f, 6.4f);
            lipGlow.transform.localScale = new Vector3(11.2f, 0.45f, 0.8f);
            DestroyCollider(lipGlow);
            lipGlow.GetComponent<Renderer>().sharedMaterial = glowMat;

            // Launch trigger box at the lip
            GameObject trig = new GameObject("KickerTrigger");
            trig.tag = "Kicker";
            trig.transform.SetParent(root.transform, false);
            trig.transform.localPosition = new Vector3(0f, 3.6f, 5.5f);
            BoxCollider bc = trig.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(11.5f, 3.5f, 4.0f);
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

            // Support posts
            for (int p = -1; p <= 1; p++)
            {
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "SupportPost";
                post.transform.SetParent(rail.transform, false);
                post.transform.localPosition = new Vector3(0f, -2.5f, p * 0.42f);
                post.transform.localScale = new Vector3(0.55f, 2.5f, 0.015f);
                DestroyCollider(post);
                post.GetComponent<Renderer>().sharedMaterial = glowMat;
            }
        }

        private void BuildArchway(string objName, float zPos, float width, float height, Material trussMat, Material glowMat, bool addTrigger, string triggerTag)
        {
            GameObject root = new GameObject(objName);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(0f, 0f, zPos);

            for (int s = -1; s <= 1; s += 2)
            {
                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.localPosition = new Vector3(s * width * 0.5f, height * 0.5f, 0f);
                pillar.transform.localScale = new Vector3(1.4f, height, 1.4f);
                DestroyCollider(pillar);
                pillar.GetComponent<Renderer>().sharedMaterial = trussMat;
            }

            GameObject crossbar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crossbar.transform.SetParent(root.transform, false);
            crossbar.transform.localPosition = new Vector3(0f, height, 0f);
            crossbar.transform.localScale = new Vector3(width + 2f, 1.6f, 1.6f);
            DestroyCollider(crossbar);
            crossbar.GetComponent<Renderer>().sharedMaterial = glowMat;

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

        private void BuildStylizedPine(Vector3 pos, Material pineMat)
        {
            GameObject tree = new GameObject("AlpinePine");
            tree.transform.SetParent(transform, false);
            tree.transform.position = pos;

            for (int tier = 0; tier < 3; tier++)
            {
                GameObject tierObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tierObj.transform.SetParent(tree.transform, false);
                tierObj.transform.localPosition = new Vector3(0f, 3.0f + tier * 2.4f, 0f);
                tierObj.transform.localRotation = Quaternion.Euler(0f, 45f * tier, 0f);
                float w = 4.6f - tier * 1.3f;
                tierObj.transform.localScale = new Vector3(w, 2.5f, w);
                DestroyCollider(tierObj);
                tierObj.GetComponent<Renderer>().sharedMaterial = pineMat;
            }
        }

        private void BuildAmbientSnow()
        {
            GameObject fxObj = new GameObject("AmbientSnowFX");
            fxObj.transform.SetParent(transform, false);
            fxObj.transform.position = new Vector3(0f, 18f, 300f);

            ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 6f;
            main.startSpeed = 3.5f;
            main.startSize = 0.22f;
            main.startColor = new Color(0.92f, 0.97f, 1f, 0.85f);
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 75f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(60f, 2f, 600f);

            ApplyUrpParticleMaterial(fxObj.GetComponent<ParticleSystemRenderer>(), new Color(0.92f, 0.97f, 1f, 0.8f));
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        private static Material CreateSnowMat(string name = "SnowRunMat", Color? color = null, float detail = 0.28f)
        {
            Shader snowShader = Shader.Find("TrickyLines/TrickySnowURP");
            if (snowShader == null)
            {
                return CreateLitMat(name, color ?? new Color(0.92f, 0.96f, 1.0f), 0.72f, 0.0f);
            }

            Material mat = new Material(snowShader) { name = name };
            Color snowColor = color ?? new Color(0.93f, 0.97f, 1.0f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", snowColor);
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", new Color(0.42f, 0.62f, 0.92f, 1f));
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.55f, 0.88f, 1.0f, 1f));
            if (mat.HasProperty("_SparkleIntensity")) mat.SetFloat("_SparkleIntensity", 1.35f);
            if (mat.HasProperty("_DetailStrength")) mat.SetFloat("_DetailStrength", detail);
            return mat;
        }

        public static void ApplyUrpParticleMaterial(ParticleSystemRenderer renderer, Color color)
        {
            if (renderer == null) return;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Universal Render Pipeline/Particles/Simple Lit")
                            ?? Shader.Find("Particles/Standard Unlit")
                            ?? Shader.Find("Sprites/Default");
            if (shader == null) return;

            Material mat = new Material(shader) { name = "TrickyParticleURP" };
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
