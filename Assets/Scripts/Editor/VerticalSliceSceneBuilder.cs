#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace TrickyLines.Editor
{
    /// <summary>
    /// One-click Unity Editor builder:
    /// Menu -> Tricky Lines / Build Gate 1 Vertical Slice
    /// Auto-configures Jett as Humanoid, builds the 1,200m alpine slope, spawns Jett + snowboard + 5 pack rivals,
    /// wires URP lighting, snow FX, UberCameraRig, and iPhone touch HUD, and saves Gate1_VerticalSlice.unity.
    /// </summary>
    public static class VerticalSliceSceneBuilder
    {
        private const string JettFbxPath = "Assets/Characters/Jett/jett_rigged.fbx";
        private const string BoardFbxPath = "Assets/Characters/Jett/jett_board.fbx";
        private const string ScenePath = "Assets/Scenes/Gate1_VerticalSlice.unity";

        [MenuItem("Tricky Lines/Build Gate 1 Vertical Slice")]
        public static void BuildGate1VerticalSlice()
        {
            // 1. Configure Jett FBX as Unity Humanoid Avatar
            ConfigureJettHumanoidImport();

            // 2. Create fresh scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 3. Alpine Lighting & Atmosphere
            SetupAlpineLighting();

            // 4. Build the 1,200m SSX Vertical Slice Slope
            GameObject slopeObj = new GameObject("VerticalSliceSlope");
            VerticalSliceSlope slope = slopeObj.AddComponent<VerticalSliceSlope>();
            slope.BuildSlopeGeometry();

            // 5. Spawn Jett (Player Rider) + Snowboard + Snow Spray FX
            GameObject playerObj = CreatePlayerRider();
            SnowboardController controller = playerObj.GetComponent<SnowboardController>();
            UberTrickSystem uber = playerObj.GetComponent<UberTrickSystem>();

            // 6. Spawn 5 Competitive Pack Rivals at the Start Gate
            SpawnPackRivals(playerObj.transform);

            // 7. Setup Chase + Uber Swing-Around Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 68f;
            cam.farClipPlane = 1500f;
            cam.backgroundColor = new Color(0.14f, 0.28f, 0.48f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camObj.AddComponent<AudioListener>();

            UberCameraRig camRig = camObj.AddComponent<UberCameraRig>();
            camRig.target = playerObj.transform;
            uber.cameraRig = camRig;

            // 8. Build iPhone Mobile Touch HUD + EventSystem
            MobileTouchHUD.CreateDefaultHUD(controller, uber);
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            // 9. Save Scene & add to Build Settings
            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            Selection.activeGameObject = playerObj;
            Debug.Log("[Tricky Lines] Gate 1 Vertical Slice built cleanly! Press Play to test or File > Build Settings > iOS to run on iPhone.");
            EditorUtility.DisplayDialog(
                "Tricky Lines — Gate 1 Ready!",
                "Gate 1 Vertical Slice built cleanly at Assets/Scenes/Gate1_VerticalSlice.unity.\n\n" +
                "• Jett configured as Humanoid with his snowboard\n" +
                "• 5 Pack Rivals + 1,200m alpine slope + kickers + grind rails\n" +
                "• iPhone Touch HUD + Keyboard test controls (A/D, Space, Q/E, F)\n\n" +
                "Press Play to test right now, or File → Build Settings → iOS to deploy to your iPhone!",
                "Let's Ride!");
        }

        private static void ConfigureJettHumanoidImport()
        {
            ModelImporter importer = AssetImporter.GetAtPath(JettFbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[Tricky Lines] Could not find {JettFbxPath} yet — Unity may still be importing assets.");
                return;
            }

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                changed = true;
            }
            if (importer.materialLocation != ModelImporterMaterialLocation.InPrefab)
            {
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
                Debug.Log("[Tricky Lines] Configured Jett FBX as Unity Humanoid Avatar.");
            }
        }

        private static void SetupAlpineLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.74f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.46f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.28f, 0.36f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.68f, 0.82f, 0.95f);
            RenderSettings.fogDensity = 0.0018f;

            // Crisp alpine sun
            GameObject sunObj = new GameObject("AlpineSunLight");
            Light sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.45f;
            sun.color = new Color(1.0f, 0.96f, 0.90f);
            sun.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(42f, -32f, 0f);

            // Stylized cyan rim fill light
            GameObject rimObj = new GameObject("CyanRimLight");
            Light rim = rimObj.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.45f;
            rim.color = new Color(0.20f, 0.85f, 1.0f);
            rim.shadows = LightShadows.None;
            rimObj.transform.rotation = Quaternion.Euler(22f, 148f, 0f);
        }

        private static GameObject CreatePlayerRider()
        {
            GameObject player = new GameObject("Jett_Player");
            player.transform.position = new Vector3(0f, 1.1f, 0f);

            CapsuleCollider col = player.AddComponent<CapsuleCollider>();
            col.height = 1.85f;
            col.radius = 0.42f;
            col.center = new Vector3(0f, 0.95f, 0f);

            Rigidbody rb = player.AddComponent<Rigidbody>();
            rb.mass = 75f;

            SnowboardController ctrl = player.AddComponent<SnowboardController>();
            UberTrickSystem uber = player.AddComponent<UberTrickSystem>();
            RagdollShoveHandler shove = player.AddComponent<RagdollShoveHandler>();

            // Visual root for carving tilt, grabs, spins, and tumble
            GameObject visRoot = new GameObject("RiderVisualRoot");
            visRoot.transform.SetParent(player.transform, false);
            ctrl.riderVisualRoot = visRoot.transform;
            shove.visualRoot = visRoot.transform;

            // Instantiate Jett Humanoid FBX (rotated sideways for snowboard stance facing downhill +Z)
            GameObject jettPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(JettFbxPath);
            if (jettPrefab != null)
            {
                GameObject jettInst = (GameObject)PrefabUtility.InstantiatePrefab(jettPrefab, visRoot.transform);
                jettInst.name = "Jett_Model";
                jettInst.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                jettInst.transform.localRotation = Quaternion.Euler(0f, -72f, 0f);
            }
            else
            {
                // Clean fallback capsule if FBX hasn't finished importing
                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                cap.transform.SetParent(visRoot.transform, false);
                cap.transform.localPosition = new Vector3(0f, 1f, 0f);
                Object.DestroyImmediate(cap.GetComponent<Collider>());
            }

            // Instantiate Jett's Twin-Tip Snowboard under his boots
            GameObject boardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoardFbxPath);
            if (boardPrefab != null)
            {
                GameObject boardInst = (GameObject)PrefabUtility.InstantiatePrefab(boardPrefab, visRoot.transform);
                boardInst.name = "Jett_Snowboard";
                boardInst.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                boardInst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }

            // Snow spray & boost trail particle emitters
            ctrl.snowSprayFX = CreateSprayEmitter(visRoot.transform, "SnowSprayFX", Color.white, new Vector3(0f, 0.1f, -0.6f));
            ctrl.boostTrailFX = CreateSprayEmitter(visRoot.transform, "BoostTrailFX", new Color(0.05f, 0.90f, 1f), new Vector3(0f, 0.6f, -0.8f));

            return player;
        }

        private static ParticleSystem CreateSprayEmitter(Transform parent, string name, Color color, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.55f;
            main.startSpeed = 4.5f;
            main.startSize = 0.28f;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            return ps;
        }

        private static void SpawnPackRivals(Transform playerTransform)
        {
            string[] names = { "Kira", "Blaze", "Vex", "Nova", "Torque" };
            Color[] colors =
            {
                new Color(1.0f, 0.25f, 0.45f),
                new Color(1.0f, 0.55f, 0.08f),
                new Color(0.65f, 0.25f, 1.0f),
                new Color(0.15f, 0.95f, 0.55f),
                new Color(1.0f, 0.88f, 0.12f)
            };
            float[] startX = { -7.5f, -3.5f, 3.5f, 7.5f, 0f };
            float[] startZ = { 2.5f, 4.0f, 3.0f, 5.0f, 6.0f };

            GameObject rivalsParent = new GameObject("PackRivals");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            for (int i = 0; i < 5; i++)
            {
                GameObject rival = new GameObject($"Rival_{names[i]}");
                rival.tag = "Rival";
                rival.transform.SetParent(rivalsParent.transform, false);
                rival.transform.position = new Vector3(startX[i], 1.1f, startZ[i]);

                CapsuleCollider col = rival.AddComponent<CapsuleCollider>();
                col.height = 1.85f;
                col.radius = 0.42f;
                col.center = new Vector3(0f, 0.95f, 0f);

                Rigidbody rb = rival.AddComponent<Rigidbody>();
                rb.mass = 75f;

                RagdollShoveHandler shove = rival.AddComponent<RagdollShoveHandler>();
                PackRivalAI ai = rival.AddComponent<PackRivalAI>();
                ai.rivalName = names[i];
                ai.playerTarget = playerTransform;

                GameObject vis = new GameObject("VisualRoot");
                vis.transform.SetParent(rival.transform, false);
                ai.visualRoot = vis.transform;
                shove.visualRoot = vis.transform;

                // Distinct high-contrast rival silhouette + board
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(vis.transform, false);
                body.transform.localPosition = new Vector3(0f, 1.0f, 0f);
                Object.DestroyImmediate(body.GetComponent<Collider>());

                Material mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colors[i]);
                else mat.color = colors[i];
                body.GetComponent<Renderer>().sharedMaterial = mat;

                GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                board.transform.SetParent(vis.transform, false);
                board.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                board.transform.localScale = new Vector3(0.32f, 0.08f, 1.65f);
                Object.DestroyImmediate(board.GetComponent<Collider>());
                board.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }
    }
}
#endif
