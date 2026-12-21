#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TrickyLines.Editor
{
    /// <summary>
    /// One-click Unity Editor builder:
    /// Menu -> Tricky Lines / Build Gate 1 Vertical Slice
    /// Also aliased as Tricky Lines / Build Vertical Slice Scene.
    /// Auto-configures Jett v2 as Humanoid, builds the 1,200m alpine slope, spawns Jett + 5 pack rivals,
    /// wires URP neon stadium lighting, aurora skybox, course art dressing, snow FX, Animator,
    /// UberCameraRig, arcade camera juice, trick popups, and iPhone touch HUD.
    /// </summary>
    public static class VerticalSliceSceneBuilder
    {
        private const string BoardFbxPath = "Assets/Characters/Jett/jett_board.fbx";
        private const string ScenePath = "Assets/Scenes/Gate1_VerticalSlice.unity";
        private const string VolumeProfilePath = "Assets/Settings/TrickyStadiumVolume.asset";
        private const string SkyboxMatPath = "Assets/Settings/TrickyAlpineSkybox.mat";
        private const string SkyboxShaderName = "TrickyLines/TrickyAlpineSkyboxURP";

        [MenuItem("Tricky Lines/Build Gate 1 Vertical Slice")]
        public static void BuildGate1VerticalSlice()
        {
            BuildVerticalSliceInternal();
        }

        [MenuItem("Tricky Lines/Build Vertical Slice Scene")]
        public static void BuildVerticalSliceScene()
        {
            BuildVerticalSliceInternal();
        }

        private static void BuildVerticalSliceInternal()
        {
            // 1. Configure Jett v2 FBX, URP materials, and Animator Controller
            JettUrpAssetSetup.EnsureAll();
            AnimatorControllerAsset controllerAsset = new AnimatorControllerAsset
            {
                controller = JettAnimatorControllerBuilder.EnsureController()
            };

            // 2. Create fresh scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 3. Neon stadium lighting, fog, and URP post-processing
            Volume volume = SetupNeonStadiumLighting();

            // 4. Build the 1,200m SSX Vertical Slice Slope + alpine neon stadium dressing
            GameObject slopeObj = new GameObject("VerticalSliceSlope");
            VerticalSliceSlope slope = slopeObj.AddComponent<VerticalSliceSlope>();
            slope.BuildSlopeGeometry();

            GameObject dressingObj = new GameObject("CourseArtDressing");
            CourseArtDressing dressing = dressingObj.AddComponent<CourseArtDressing>();
            dressing.slopeLength = slope.slopeLength;
            dressing.slopeWidth = slope.slopeWidth;
            dressing.Build();
            PersistGeneratedCourseArt(dressingObj);
            PersistGeneratedCourseArt(slopeObj);
            StaticBatchingUtility.Combine(dressingObj);
            PersistGeneratedCourseArt(dressingObj);

            // 5. Spawn Jett (Player Rider) + snowboard + snow spray FX + Animator
            GameObject playerObj = CreatePlayerRider(controllerAsset.controller);
            SnowboardController controller = playerObj.GetComponent<SnowboardController>();
            UberTrickSystem uber = playerObj.GetComponent<UberTrickSystem>();

            TrickyPostFxPulse pulse = volume.gameObject.AddComponent<TrickyPostFxPulse>();
            pulse.volume = volume;
            pulse.controller = controller;
            pulse.uberSystem = uber;

            // 6. Spawn 5 Competitive Pack Rivals at the Start Gate
            SpawnPackRivals(playerObj.transform);

            // 7. Setup Chase + Uber Swing-Around Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 66f;
            cam.farClipPlane = 2200f;
            cam.backgroundColor = new Color(0.07f, 0.10f, 0.22f);
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.allowHDR = true;
            camObj.AddComponent<AudioListener>();

            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            UberCameraRig camRig = camObj.AddComponent<UberCameraRig>();
            camRig.target = playerObj.transform;
            uber.cameraRig = camRig;

            ArcadeCameraJuice juice = camObj.AddComponent<ArcadeCameraJuice>();
            juice.targetCamera = cam;
            juice.controller = controller;
            juice.uberSystem = uber;
            juice.cameraRig = camRig;
            juice.shoveHandler = playerObj.GetComponent<RagdollShoveHandler>();

            if (dressing.Fireworks != null)
            {
                dressing.Fireworks.Bind(controller, uber);
            }

            // 8. Build iPhone Mobile Touch HUD + arcade trick popups + EventSystem
            TrickPopupHUD.Create(controller, uber);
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
                "• Jett v2 Humanoid + 6 animation clips + URP Lit materials\n" +
                "• Aurora skybox, snow-capped pines, cliffs, neon stadium props, fireworks\n" +
                "• Arcade camera juice, speed lines, hit-stop, and SSX trick popups\n" +
                "• Sparkling snow shader, neon stadium lighting, ACES/Bloom post\n" +
                "• 5 Pack Rivals + 1,200m alpine slope + kickers + grind rails\n" +
                "• iPhone Touch HUD + Keyboard test controls (A/D, Space, Q/E, F)\n\n" +
                "Press Play to test right now, or File → Build Settings → iOS to deploy to your iPhone!",
                "Let's Ride!");
        }

        private struct AnimatorControllerAsset
        {
            public UnityEditor.Animations.AnimatorController controller;
        }

        private static Volume SetupNeonStadiumLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.34f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.16f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.10f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.16f, 0.22f, 0.42f);
            RenderSettings.fogDensity = 0.0024f;
            ApplyAlpineSkybox();

            GameObject sunObj = new GameObject("AlpineSunLight");
            Light sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(0.72f, 0.84f, 1.0f);
            sun.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(28f, -38f, 0f);

            GameObject rimObj = new GameObject("CyanRimLight");
            Light rim = rimObj.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.72f;
            rim.color = new Color(0.18f, 0.88f, 1.0f);
            rim.shadows = LightShadows.None;
            rimObj.transform.rotation = Quaternion.Euler(18f, 152f, 0f);

            GameObject purpleObj = new GameObject("PurpleAccentLight");
            Light purple = purpleObj.AddComponent<Light>();
            purple.type = LightType.Directional;
            purple.intensity = 0.48f;
            purple.color = new Color(0.72f, 0.28f, 1.0f);
            purple.shadows = LightShadows.None;
            purpleObj.transform.rotation = Quaternion.Euler(12f, 48f, 0f);

            CreateStadiumPointLight("CyanStadiumFill_L", new Vector3(-18f, 8f, 40f), new Color(0.15f, 0.85f, 1f), 3.2f, 28f);
            CreateStadiumPointLight("PurpleStadiumFill_R", new Vector3(18f, 8f, 80f), new Color(0.75f, 0.28f, 1f), 2.8f, 28f);
            CreateStadiumPointLight("CyanStadiumFill_Mid", new Vector3(0f, 10f, 420f), new Color(0.20f, 0.80f, 1f), 3.0f, 36f);

            return CreatePostProcessVolume();
        }

        private static void ApplyAlpineSkybox()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
            {
                AssetDatabase.CreateFolder("Assets", "Settings");
            }

            Shader skyShader = Shader.Find(SkyboxShaderName);
            if (skyShader == null)
            {
                Debug.LogWarning("[Tricky Lines] TrickyAlpineSkyboxURP shader not found. Camera will keep a solid twilight clear color.");
                RenderSettings.skybox = null;
                return;
            }

            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            if (skyMat == null)
            {
                skyMat = new Material(skyShader) { name = "TrickyAlpineSkybox" };
                AssetDatabase.CreateAsset(skyMat, SkyboxMatPath);
            }
            else if (skyMat.shader != skyShader)
            {
                skyMat.shader = skyShader;
            }

            if (skyMat.HasProperty("_ZenithColor")) skyMat.SetColor("_ZenithColor", new Color(0.03f, 0.04f, 0.14f, 1f));
            if (skyMat.HasProperty("_MidColor")) skyMat.SetColor("_MidColor", new Color(0.08f, 0.10f, 0.28f, 1f));
            if (skyMat.HasProperty("_HorizonColor")) skyMat.SetColor("_HorizonColor", RenderSettings.fogColor);
            if (skyMat.HasProperty("_HorizonGlow")) skyMat.SetColor("_HorizonGlow", new Color(0.55f, 0.82f, 1.0f, 1f));
            if (skyMat.HasProperty("_AuroraCyan")) skyMat.SetColor("_AuroraCyan", new Color(0.12f, 0.95f, 1.0f, 1f));
            if (skyMat.HasProperty("_AuroraMagenta")) skyMat.SetColor("_AuroraMagenta", new Color(0.95f, 0.22f, 0.78f, 1f));
            if (skyMat.HasProperty("_AuroraIntensity")) skyMat.SetFloat("_AuroraIntensity", 1.35f);
            if (skyMat.HasProperty("_StarIntensity")) skyMat.SetFloat("_StarIntensity", 1.15f);
            if (skyMat.HasProperty("_HorizonGlowStrength")) skyMat.SetFloat("_HorizonGlowStrength", 1.25f);

            EditorUtility.SetDirty(skyMat);
            AssetDatabase.SaveAssets();
            RenderSettings.skybox = skyMat;
            DynamicGI.UpdateEnvironment();
        }

        private static void CreateStadiumPointLight(string name, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static Volume CreatePostProcessVolume()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
            {
                AssetDatabase.CreateFolder("Assets", "Settings");
            }

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            Tonemapping tone = GetOrAdd<Tonemapping>(profile);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            Bloom bloom = GetOrAdd<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.Override(0.82f);
            bloom.intensity.Override(0.38f);
            bloom.scatter.Override(0.62f);
            bloom.tint.Override(new Color(0.85f, 0.95f, 1f));

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.active = true;
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.42f);
            vignette.color.Override(new Color(0.04f, 0.05f, 0.10f));

            ChromaticAberration chroma = GetOrAdd<ChromaticAberration>(profile);
            chroma.active = true;
            chroma.intensity.Override(0.04f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            GameObject volObj = new GameObject("TrickyStadiumVolume");
            Volume volume = volObj.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
            return volume;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component))
            {
                component = profile.Add<T>(true);
            }
            return component;
        }

        private static void PersistGeneratedCourseArt(GameObject root)
        {
            if (root == null) return;

            const string folder = "Assets/Settings/CourseArt";
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
            {
                AssetDatabase.CreateFolder("Assets", "Settings");
            }
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets/Settings", "CourseArt");
            }

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null || AssetDatabase.Contains(mesh)) continue;
                if (IsBuiltinPrimitiveMesh(mesh.name)) continue;

                string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{SanitizeAssetName(mesh.name)}.asset");
                AssetDatabase.CreateAsset(mesh, path);
                filters[i].sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] mats = renderers[i].sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;

                    Texture tex = null;
                    if (mat.HasProperty("_BaseMap")) tex = mat.GetTexture("_BaseMap");
                    if (tex == null && mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex");
                    if (tex != null && !AssetDatabase.Contains(tex))
                    {
                        string texPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{SanitizeAssetName(tex.name)}.asset");
                        AssetDatabase.CreateAsset(tex, texPath);
                        Texture savedTex = AssetDatabase.LoadAssetAtPath<Texture>(texPath);
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", savedTex);
                        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", savedTex);
                    }

                    if (!AssetDatabase.Contains(mat))
                    {
                        string matPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{SanitizeAssetName(mat.name)}.mat");
                        AssetDatabase.CreateAsset(mat, matPath);
                        mats[m] = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        changed = true;
                    }
                }

                if (changed) renderers[i].sharedMaterials = mats;
            }

            AssetDatabase.SaveAssets();
        }

        private static bool IsBuiltinPrimitiveMesh(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name == "Cube"
                   || name == "Sphere"
                   || name == "Capsule"
                   || name == "Cylinder"
                   || name == "Plane"
                   || name == "Quad";
        }

        private static string SanitizeAssetName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "CourseArtAsset";
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-')) chars[i] = '_';
            }
            return new string(chars);
        }

        private static GameObject CreatePlayerRider(RuntimeAnimatorController animatorController)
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

            GameObject visRoot = new GameObject("RiderVisualRoot");
            visRoot.transform.SetParent(player.transform, false);
            ctrl.riderVisualRoot = visRoot.transform;
            shove.visualRoot = visRoot.transform;

            string jettPath = JettUrpAssetSetup.ResolveJettFbxPath();
            bool usingV2 = jettPath.EndsWith("jett_rigged_v2.fbx");
            GameObject jettPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(jettPath);
            GameObject jettInst = null;
            if (jettPrefab != null)
            {
                jettInst = (GameObject)PrefabUtility.InstantiatePrefab(jettPrefab, visRoot.transform);
                jettInst.name = "Jett_Model";
                jettInst.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                jettInst.transform.localRotation = Quaternion.Euler(0f, -72f, 0f);

                Texture2D diffuse = JettUrpAssetSetup.LoadDiffuse();
                Texture2D boardBase = JettUrpAssetSetup.LoadBoardBase();
                JettUrpMaterialBinder binder = jettInst.AddComponent<JettUrpMaterialBinder>();
                binder.bodyDiffuse = diffuse;
                binder.boardBase = boardBase;
                ApplyEditorUrpMaterials(jettInst);

                Animator animator = jettInst.GetComponent<Animator>();
                if (animator == null) animator = jettInst.AddComponent<Animator>();
                animator.runtimeAnimatorController = animatorController;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                JettAnimatorBridge bridge = jettInst.AddComponent<JettAnimatorBridge>();
                bridge.animator = animator;
                bridge.controller = ctrl;
                bridge.uberSystem = uber;
                bridge.shoveHandler = shove;
            }
            else
            {
                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                cap.transform.SetParent(visRoot.transform, false);
                cap.transform.localPosition = new Vector3(0f, 1f, 0f);
                Object.DestroyImmediate(cap.GetComponent<Collider>());
            }

            // v2 already includes the twin-tip board. Keep the separate v1 board as a fallback.
            if (!usingV2 || jettInst == null || !HasEmbeddedBoard(jettInst.transform))
            {
                GameObject boardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoardFbxPath);
                if (boardPrefab != null)
                {
                    GameObject boardInst = (GameObject)PrefabUtility.InstantiatePrefab(boardPrefab, visRoot.transform);
                    boardInst.name = "Jett_Snowboard";
                    boardInst.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                    boardInst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                }
            }

            ctrl.snowSprayFX = CreateSprayEmitter(
                visRoot.transform,
                "SnowSprayFX",
                new Color(0.92f, 0.97f, 1f, 0.9f),
                new Vector3(0f, 0.1f, -0.6f),
                false);
            ctrl.boostTrailFX = CreateSprayEmitter(
                visRoot.transform,
                "BoostTrailFX",
                new Color(0.15f, 0.85f, 1f, 0.95f),
                new Vector3(0f, 0.55f, -0.85f),
                true);

            return player;
        }

        private static bool HasEmbeddedBoard(Transform root)
        {
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].name.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void ApplyEditorUrpMaterials(GameObject jettInst)
        {
            Renderer[] renderers = jettInst.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                Material[] shared = renderer.sharedMaterials;
                Material[] next = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    string key = ((renderer.name ?? string.Empty) + " " + (shared[i] != null ? shared[i].name : string.Empty)).ToLowerInvariant();
                    string asset = "Jett_Body_URP";
                    if (key.Contains("mirror") || key.Contains("lens")) asset = "Jett_Goggles_MirrorLens_URP";
                    else if (key.Contains("strap")) asset = "Jett_Goggles_Strap_URP";
                    else if (key.Contains("goggle") || key.Contains("frame")) asset = "Jett_Goggles_Frame_URP";
                    else if (key.Contains("base")) asset = "Jett_Board_Base_URP";
                    else if (key.Contains("bind")) asset = "Jett_Board_Bindings_URP";
                    else if (key.Contains("cyan") || key.Contains("accent")) asset = "Jett_Board_CyanAccent_URP";
                    else if (key.Contains("board") || key.Contains("topsheet")) asset = "Jett_Board_Topsheet_URP";

                    Material mapped = JettUrpAssetSetup.LoadMaterial(asset);
                    next[i] = mapped != null ? mapped : shared[i];
                }
                renderer.sharedMaterials = next;
            }
        }

        private static ParticleSystem CreateSprayEmitter(Transform parent, string name, Color color, Vector3 localPos, bool boostTrail)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.startLifetime = boostTrail ? 0.42f : 0.62f;
            main.startSpeed = boostTrail ? 2.4f : 5.2f;
            main.startSize = boostTrail ? 0.22f : 0.30f;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = boostTrail ? 180 : 240;
            main.gravityModifier = boostTrail ? 0.05f : 0.55f;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = boostTrail ? 12f : 28f;
            shape.radius = boostTrail ? 0.08f : 0.18f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.z = boostTrail ? -3.5f : -1.4f;
            vel.y = boostTrail ? 0.4f : 1.1f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, boostTrail ? 0.05f : 1.15f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient gradient = new Gradient();
            if (boostTrail)
            {
                gradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.15f, 0.95f, 1f), 0f),
                        new GradientColorKey(new Color(0.95f, 0.25f, 0.85f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.95f, 0f),
                        new GradientAlphaKey(0f, 1f)
                    });
            }
            else
            {
                gradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(new Color(0.78f, 0.90f, 1f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.9f, 0f),
                        new GradientAlphaKey(0f, 1f)
                    });
            }
            col.color = gradient;

            VerticalSliceSlope.ApplyUrpParticleMaterial(go.GetComponent<ParticleSystemRenderer>(), color);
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

                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(vis.transform, false);
                body.transform.localPosition = new Vector3(0f, 1.0f, 0f);
                Object.DestroyImmediate(body.GetComponent<Collider>());

                Material mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colors[i]);
                else mat.color = colors[i];
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", colors[i] * 0.35f);
                }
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
