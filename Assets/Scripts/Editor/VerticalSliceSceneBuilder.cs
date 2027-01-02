#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AlpineShred.Editor
{
    /// <summary>
    /// One-click Unity Editor builder:
    /// Menu -> Alpine Shred / Build Gate 1 Vertical Slice
    /// Also aliased as Alpine Shred / Build Vertical Slice Scene.
    /// Auto-configures Jett v2 as Humanoid, builds the 1,200m alpine slope, spawns Jett + 5 rigged rivals,
    /// wires bluebird daylight, sparkling snow, course dressing, Animator, camera juice, and the touch HUD.
    /// </summary>
    public static class VerticalSliceSceneBuilder
    {
        private const string BoardFbxPath = "Assets/Characters/Jett/jett_board.fbx";
        private const float RiderRootY = 0.02f;
        private const string ScenePath = "Assets/Scenes/Gate1_VerticalSlice.unity";
        private const string VolumeProfilePath = "Assets/Settings/TrickyStadiumVolume.asset";
        private const string SkyboxMatPath = "Assets/Settings/TrickyAlpineSkybox.mat";
        private const string SkyboxShaderName = "TrickyLines/TrickyAlpineSkyboxURP";
        private const string UrpRendererPath = "Assets/Settings/TrickyLines_URPRenderer.asset";
        private const string UrpAssetPath = "Assets/Settings/TrickyLines_URPAsset.asset";
        private const string UrpPackagePath = "Packages/com.unity.render-pipelines.universal";
        private const float JettTargetHeight = 1.8f;
        private static readonly Vector3 ChaseOffset = new Vector3(0f, 2.45f, -5.8f);
        private static readonly Vector3 ChaseLookAhead = new Vector3(0f, 1.2f, 8.5f);

        [MenuItem("Alpine Shred/Build Gate 1 Vertical Slice")]
        public static void BuildGate1VerticalSlice()
        {
            BuildVerticalSliceInternal(true);
        }

        public static void BuildGate1Silent()
        {
            BuildVerticalSliceInternal(false);
        }

        [MenuItem("Alpine Shred/Build Vertical Slice Scene")]
        public static void BuildVerticalSliceScene()
        {
            BuildVerticalSliceInternal(true);
        }

        private static void BuildVerticalSliceInternal(bool showDialog = true)
        {
            // URP must be active before any URP Lit / snow / skybox material is created,
            // otherwise Shader.Find falls back to Built-in and every material imports magenta.
            EnsureUniversalRenderPipeline();

            // 1. Configure Jett v2 FBX, URP materials, and Animator Controller
            JettUrpAssetSetup.EnsureAll();
            AnimatorControllerAsset controllerAsset = new AnimatorControllerAsset
            {
                controller = JettAnimatorControllerBuilder.EnsureController()
            };

            // 2. Create fresh scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 3. Bluebird daylight, ice-blue fog, and URP post-processing
            Volume volume = SetupNeonStadiumLighting();

            // 4. Build the 1,200m groomed run, snow berms, and alpine dressing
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
            RaiseAlpineShadowDistance();

            // 5. Spawn Jett (Player Rider) + snowboard + snow spray FX + Animator
            GameObject playerObj = CreatePlayerRider(controllerAsset.controller);
            SnowboardController controller = playerObj.GetComponent<SnowboardController>();
            UberTrickSystem uber = playerObj.GetComponent<UberTrickSystem>();

            TrickyPostFxPulse pulse = volume.gameObject.AddComponent<TrickyPostFxPulse>();
            pulse.volume = volume;
            pulse.controller = controller;
            pulse.uberSystem = uber;

            // 6. Spawn 5 Competitive Pack Rivals at the Start Gate
            SpawnPackRivals(playerObj.transform, controllerAsset.controller);

            // 7. Setup Chase + Uber Swing-Around Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 66f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 2600f;
            cam.backgroundColor = AlpineDaylight.Horizon;
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.allowHDR = AlpineGraphicsQuality.UsePhotoreal;
            cam.allowMSAA = true;
            camObj.AddComponent<AudioListener>();

            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = AlpineGraphicsQuality.UsePhotoreal;
            camData.renderShadows = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camData.antialiasingQuality = AntialiasingQuality.Medium;

            camObj.AddComponent<PlayModeFrameCapture>();

            UberCameraRig camRig = camObj.AddComponent<UberCameraRig>();

            // 7b. Avalanche Escape Chase Director & HUD
            GameObject avalancheObj = new GameObject("AvalancheChaseDirector");
            avalancheObj.AddComponent<AvalancheChaseDirector>();
            avalancheObj.AddComponent<AvalancheHUD>();

            // 7c. SSX-Style Arcade Audio & Soundtrack Director
            GameObject audioObj = new GameObject("AlpineAudioDirector");
            audioObj.AddComponent<AlpineAudioDirector>();
            camRig.target = playerObj.transform;
            camRig.normalOffset = ChaseOffset;
            camRig.lookAheadOffset = ChaseLookAhead;
            camRig.SnapToChase();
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
                EventSystem eventSystem = es.AddComponent<EventSystem>();
                eventSystem.sendNavigationEvents = false;
                es.AddComponent<StandaloneInputModule>();
            }

            // 9. Drop any missing behaviours the imported rider or a stale combine may have left behind.
            int stripped = StripMissingScriptsInOpenScene();
            if (stripped > 0)
            {
                Debug.LogWarning("[Alpine Shred] Removed " + stripped + " missing script(s) while building Gate 1.");
            }

            // 10. Save Scene & add to Build Settings
            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            AlpinePhotorealOverhaul.ApplyToScene(volume, cam);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            Selection.activeGameObject = playerObj;
            FrameStartGateInSceneView(playerObj.transform);
            Debug.Log("[Alpine Shred] Gate 1 Vertical Slice built cleanly! Press Play to test or File > Build Settings > iOS to run on iPhone.");
            if (showDialog) EditorUtility.DisplayDialog(
                "Alpine Shred — Gate 1 Ready!",
                "Gate 1 Vertical Slice built cleanly at Assets/Scenes/Gate1_VerticalSlice.unity.\n\n" +
                "• Bluebird alpine daylight, ice-blue fog, and a sunlit sky\n" +
                "• Low snow berms, invisible guardrails, pines, peaks, slalom nets\n" +
                "• Groomed sparkling snow with cyan/orange lines and kicker chevrons\n" +
                "• Jett v2 + 5 rigged team-color snowboarders on JettAnimator\n" +
                "• Neon gates, arches, and banners against the white run\n" +
                "• F9 or Alpine Shred → Capture Play Mode Frame saves a PNG\n\n" +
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
            RenderSettings.ambientSkyColor = AlpineDaylight.AmbientSky;
            RenderSettings.ambientEquatorColor = AlpineDaylight.AmbientEquator;
            RenderSettings.ambientGroundColor = AlpineDaylight.AmbientGround;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = AlpineDaylight.FogColor;
            RenderSettings.fogStartDistance = AlpineDaylight.FogStart;
            RenderSettings.fogEndDistance = AlpineDaylight.FogEnd;
            ApplyAlpineSkybox();

            GameObject sunObj = new GameObject("AlpineSunLight");
            Light sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = AlpineDaylight.SunIntensity;
            sun.color = AlpineDaylight.SunColor;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sunObj.transform.rotation = Quaternion.Euler(AlpineDaylight.SunEuler);

            // Soft sky fill so Lit pines and riders pick up ice-blue bounce. Kept well under the sun
            // so GetMainLight stays the warm afternoon key.
            GameObject fillObj = new GameObject("AlpineSkyFill");
            Light fill = fillObj.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.44f;
            fill.color = AlpineDaylight.AmbientSky;
            fill.shadows = LightShadows.None;
            fillObj.transform.rotation = Quaternion.Euler(18f, -20f, 0f);

            return CreatePostProcessVolume();
        }

        private static void RaiseAlpineShadowDistance()
        {
            QualitySettings.shadowDistance = 75f;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            QualitySettings.antiAliasing = 2;
            UniversalRenderPipelineAsset urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urp == null) return;
            urp.shadowDistance = 75f;
            urp.supportsHDR = true;
            urp.renderScale = 1f;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            urp.shadowCascadeCount = 2;
            urp.msaaSampleCount = 2;
            EditorUtility.SetDirty(urp);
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
                Debug.LogWarning("[Alpine Shred] TrickyAlpineSkyboxURP shader not found. Camera will keep a solid horizon clear color.");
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

            Vector3 toSun = AlpineDaylight.ToSun;
            if (skyMat.HasProperty("_ZenithColor")) skyMat.SetColor("_ZenithColor", AlpineDaylight.Zenith);
            if (skyMat.HasProperty("_MidColor")) skyMat.SetColor("_MidColor", AlpineDaylight.SkyCyan);
            if (skyMat.HasProperty("_HorizonColor")) skyMat.SetColor("_HorizonColor", AlpineDaylight.Horizon);
            if (skyMat.HasProperty("_SunColor")) skyMat.SetColor("_SunColor", AlpineDaylight.SunGlow);
            if (skyMat.HasProperty("_CloudColor")) skyMat.SetColor("_CloudColor", AlpineDaylight.CloudColor);
            if (skyMat.HasProperty("_SunDirection")) skyMat.SetVector("_SunDirection", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            if (skyMat.HasProperty("_CloudCoverage")) skyMat.SetFloat("_CloudCoverage", 0.62f);
            if (skyMat.HasProperty("_CloudIntensity")) skyMat.SetFloat("_CloudIntensity", 0.85f);
            if (skyMat.HasProperty("_SunDiscPower")) skyMat.SetFloat("_SunDiscPower", 900f);
            if (skyMat.HasProperty("_SunGlow")) skyMat.SetFloat("_SunGlow", 1.15f);
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.08f);

            EditorUtility.SetDirty(skyMat);
            AssetDatabase.SaveAssets();
            RenderSettings.skybox = skyMat;
            DynamicGI.UpdateEnvironment();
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

            RemoveDestroyedVolumeComponents(profile);

            Tonemapping tone = GetOrAdd<Tonemapping>(profile);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            Bloom bloom = GetOrAdd<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.28f);
            bloom.scatter.Override(0.62f);
            bloom.tint.Override(new Color(1f, 0.98f, 0.94f));

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.active = true;
            vignette.intensity.Override(0.10f);
            vignette.smoothness.Override(0.40f);
            vignette.color.Override(new Color(0.55f, 0.72f, 0.90f));

            ChromaticAberration chroma = GetOrAdd<ChromaticAberration>(profile);
            chroma.active = false;
            chroma.intensity.Override(0f);

            ColorAdjustments grading = GetOrAdd<ColorAdjustments>(profile);
            grading.active = true;
            grading.postExposure.Override(0.0f);
            grading.contrast.Override(10f);
            grading.saturation.Override(14f);
            grading.colorFilter.Override(Color.white);

            DestroyOrphanVolumeComponents(profile);
            EditorUtility.SetDirty(profile);
            EditorUtility.SetDirty(tone);
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(vignette);
            EditorUtility.SetDirty(chroma);
            AssetDatabase.SaveAssets();

            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);

            GameObject volObj = new GameObject("TrickyStadiumVolume");
            Volume volume = volObj.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
            return volume;
        }

        private static void RemoveDestroyedVolumeComponents(VolumeProfile profile)
        {
            List<VolumeComponent> live = profile.components;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (live[i] == null)
                {
                    live.RemoveAt(i);
                }
            }

            SerializedObject so = new SerializedObject(profile);
            SerializedProperty list = so.FindProperty("components");
            if (list != null && list.isArray)
            {
                for (int i = list.arraySize - 1; i >= 0; i--)
                {
                    SerializedProperty element = list.GetArrayElementAtIndex(i);
                    if (element.propertyType != SerializedPropertyType.ObjectReference || element.objectReferenceValue != null)
                    {
                        continue;
                    }

                    int sizeBefore = list.arraySize;
                    list.DeleteArrayElementAtIndex(i);
                    if (list.arraySize == sizeBefore)
                    {
                        list.DeleteArrayElementAtIndex(i);
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(profile);
        }

        private static void DestroyOrphanVolumeComponents(VolumeProfile profile)
        {
            string path = AssetDatabase.GetAssetPath(profile);
            if (string.IsNullOrEmpty(path)) return;

            HashSet<VolumeComponent> live = new HashSet<VolumeComponent>();
            List<VolumeComponent> components = profile.components;
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i] != null) live.Add(components[i]);
            }

            Object[] subs = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < subs.Length; i++)
            {
                VolumeComponent component = subs[i] as VolumeComponent;
                if (component == null || live.Contains(component)) continue;
                Object.DestroyImmediate(component, true);
            }
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = null;
            List<VolumeComponent> components = profile.components;
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i] is T typed && typed != null)
                {
                    component = typed;
                    break;
                }
            }

            if (component == null)
            {
                component = profile.Add<T>(true);
            }

            if (component != null && !AssetDatabase.Contains(component))
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            if (component != null) EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);
            return component;
        }

        private static void EnsureUniversalRenderPipeline()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
            {
                AssetDatabase.CreateFolder("Assets", "Settings");
            }

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.name = "TrickyLines_URPRenderer";
                AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
            }

#if !UNITY_6000_0_OR_NEWER
            if (rendererData.shaders == null)
            {
                rendererData.shaders = new UniversalRendererData.ShaderResources();
            }
#endif

            PostProcessData postProcessData = LoadDefaultPostProcessData();
            if (postProcessData != null)
            {
                rendererData.postProcessData = postProcessData;
            }

            rendererData.renderingMode = RenderingMode.Forward;
            ResourceReloader.TryReloadAllNullIn(rendererData, UrpPackagePath);
            if (rendererData.postProcessData != null)
            {
                ResourceReloader.TryReloadAllNullIn(rendererData.postProcessData, UrpPackagePath);
            }
#if !UNITY_6000_0_OR_NEWER
            if (rendererData.shaders == null || rendererData.shaders.blitPS == null)
            {
                Debug.LogWarning("[Alpine Shred] URP renderer shaders did not reload. Confirm com.unity.render-pipelines.universal 14.0.11 is imported.");
            }
#endif
            if (rendererData.postProcessData == null)
            {
                Debug.LogWarning("[Alpine Shred] URP PostProcessData was not found. Tonemapping and bloom will not run until it is assigned.");
            }
            EditorUtility.SetDirty(rendererData);

            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                urpAsset.name = "TrickyLines_URPAsset";
                AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
            }

            SerializedObject pipelineSO = new SerializedObject(urpAsset);
            SerializedProperty rendererList = pipelineSO.FindProperty("m_RendererDataList");
            if (rendererList != null)
            {
                if (!rendererList.isArray || rendererList.arraySize < 1)
                {
                    rendererList.arraySize = 1;
                }
                rendererList.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            }
            SerializedProperty defaultRenderer = pipelineSO.FindProperty("m_DefaultRendererIndex");
            if (defaultRenderer != null) defaultRenderer.intValue = 0;
            pipelineSO.ApplyModifiedPropertiesWithoutUndo();

            urpAsset.supportsHDR = false;
            urpAsset.msaaSampleCount = 2;
            urpAsset.colorGradingMode = ColorGradingMode.HighDynamicRange;
            urpAsset.shadowDistance = 40f;
            urpAsset.shadowCascadeCount = 2;
            SetPipelineFlag(urpAsset, "m_MainLightShadowsSupported", true);
            SetPipelineFlag(urpAsset, "m_AnyShadowsSupported", true);
            SetPipelineFlag(urpAsset, "m_SoftShadowsSupported", false);
            SetPipelineFlag(urpAsset, "m_RequireDepthTexture", false);
            SetPipelineFlag(urpAsset, "m_RequireOpaqueTexture", false);

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;
            // Every quality level's customRenderPipeline is written on the serialized
            // QualitySettings asset. QualitySettings has no per-index setter in 2022.3.
            AssignPipelineInProjectSettings(urpAsset);

            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(urpAsset);
            AssetDatabase.SaveAssets();
            ApplyMidQualityLevel();
            Debug.Log("[Alpine Shred] URP pipeline assigned (HDR, 2x MSAA, 2 shadow cascades, mid quality).");
        }

        private static void SetPipelineFlag(UniversalRenderPipelineAsset urpAsset, string propertyName, bool value)
        {
            SerializedObject so = new SerializedObject(urpAsset);
            SerializedProperty property = so.FindProperty(propertyName);
            if (property != null && property.propertyType == SerializedPropertyType.Boolean)
            {
                property.boolValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static PostProcessData LoadDefaultPostProcessData()
        {
            const string packaged = UrpPackagePath + "/Runtime/Data/PostProcessData.asset";
            PostProcessData data = AssetDatabase.LoadAssetAtPath<PostProcessData>(packaged);
            if (data != null) return data;

            string[] guids = AssetDatabase.FindAssets("t:PostProcessData");
            for (int i = 0; i < guids.Length; i++)
            {
                data = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (data != null) return data;
            }
            return null;
        }

        private static void AssignPipelineInProjectSettings(UniversalRenderPipelineAsset urpAsset)
        {
            Object[] graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphicsAssets != null && graphicsAssets.Length > 0 && graphicsAssets[0] != null)
            {
                SerializedObject graphics = new SerializedObject(graphicsAssets[0]);
                SerializedProperty pipeline = graphics.FindProperty("m_CustomRenderPipeline");
                if (pipeline != null)
                {
                    pipeline.objectReferenceValue = urpAsset;
                    graphics.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            Object[] qualityAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qualityAssets == null || qualityAssets.Length == 0 || qualityAssets[0] == null) return;

            SerializedObject quality = new SerializedObject(qualityAssets[0]);
            SerializedProperty levels = quality.FindProperty("m_QualitySettings");
            if (levels != null && levels.isArray)
            {
                for (int i = 0; i < levels.arraySize; i++)
                {
                    SerializedProperty custom = levels.GetArrayElementAtIndex(i).FindPropertyRelative("customRenderPipeline");
                    if (custom != null) custom.objectReferenceValue = urpAsset;
                }
            }
            quality.ApplyModifiedPropertiesWithoutUndo();
            ApplyMidQualityLevel();
        }

        private static void ApplyMidQualityLevel()
        {
            string[] names = QualitySettings.names;
            if (names == null || names.Length == 0) return;

            int chosen = Mathf.Clamp(names.Length / 2, 0, names.Length - 1);
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], "Medium", System.StringComparison.OrdinalIgnoreCase))
                {
                    chosen = i;
                    break;
                }
            }

            QualitySettings.SetQualityLevel(chosen, true);
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = UnityEngine.ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Medium;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowDistance = 40f;
            QualitySettings.antiAliasing = 2;
        }

        private static void FrameStartGateInSceneView(Transform rider)
        {
            SceneView sceneView = SceneView.lastActiveSceneView;
            if (sceneView == null || rider == null) return;

            Vector3 pivot = rider.position + new Vector3(0f, 1.15f, 7f);
            sceneView.LookAt(pivot, Quaternion.Euler(16f, 0f, 0f), 8.5f);
            sceneView.Repaint();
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
            // Feet on the snow, just uphill of the start gate at z = 8 so the arch, pines, and run are ahead.
            player.transform.position = new Vector3(0f, MountainCourse.SampleHeight(0f, 3f) + RiderRootY, 3f);
            player.transform.rotation = Quaternion.identity;

            CapsuleCollider col = player.AddComponent<CapsuleCollider>();
            col.height = 1.85f;
            col.radius = 0.42f;
            col.center = new Vector3(0f, 0.925f, 0f);

            Rigidbody rb = player.AddComponent<Rigidbody>();
            rb.mass = 75f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            SnowboardController ctrl = player.AddComponent<SnowboardController>();
            UberTrickSystem uber = player.AddComponent<UberTrickSystem>();
            RagdollShoveHandler shove = player.AddComponent<RagdollShoveHandler>();

            GameObject visRoot = new GameObject("RiderVisualRoot");
            visRoot.transform.SetParent(player.transform, false);
            ctrl.riderVisualRoot = visRoot.transform;
            shove.visualRoot = visRoot.transform;

            string jettPath = JettUrpAssetSetup.ResolveJettFbxPath();
            bool usingV2 = jettPath.EndsWith("jett_rigged_v2.fbx");
            GameObject jettInst = AttachRiderModel(visRoot.transform, animatorController, -1, ctrl, uber, shove);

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

        /// <summary>
        /// Jett v2's bind pose is already about 1.78m and faces +Z, but the imported board
        /// mesh is a vertical sheet (length along X, thin along Z) and the old -72° yaw
        /// turned that sheet into a diagonal silhouette. Measure the live renderers so a
        /// centimeters-scale import is corrected, then lay the board flat along downhill.
        /// </summary>
        private static void FitJettForDownhillStart(GameObject jettInst)
        {
            Transform model = jettInst.transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one;

            Transform board = FindNamedChild(model, "board");
            Bounds body = CalculateRendererBounds(model, board);
            if (body.size.y > 0.01f && (body.size.y < 1.75f || body.size.y > 1.85f))
            {
                float uniform = JettTargetHeight / body.size.y;
                model.localScale = new Vector3(uniform, uniform, uniform);
            }

            if (board != null)
            {
                LayBoardAlongForward(board);
            }

            PlantFeet(model, board);
            if (board != null)
            {
                PlantBoardOnSnow(board, model);
            }

            FacePosedRiderDownhill(model);

            Bounds fitted = CalculateRendererBounds(model, board);
            Debug.Log($"[Alpine Shred] Rider fitted to {fitted.size.y:0.00}m and planted on the snow.");
        }

        private static void FacePosedRiderDownhill(Transform model)
        {
            if (model == null) return;
            Animator animator = model.GetComponent<Animator>();
            JettAnimatorBridge.ApplySnowboardStance(animator, model, Vector3.forward);
        }

        private static void LayBoardAlongForward(Transform board)
        {
            if (board.parent == null) return;

            Mesh mesh = null;
            MeshFilter meshFilter = board.GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = board.GetComponentInChildren<MeshFilter>(true);
            if (meshFilter != null) mesh = meshFilter.sharedMesh;
            if (mesh == null)
            {
                SkinnedMeshRenderer skinned = board.GetComponent<SkinnedMeshRenderer>();
                if (skinned == null) skinned = board.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (skinned != null) mesh = skinned.sharedMesh;
            }
            if (mesh == null) return;

            Vector3 size = mesh.bounds.size;
            int lengthAxis = 0;
            int thinAxis = 0;
            float longest = -1f;
            float thinnest = float.MaxValue;
            float[] components = { Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z) };
            for (int i = 0; i < 3; i++)
            {
                if (components[i] > longest)
                {
                    longest = components[i];
                    lengthAxis = i;
                }
                if (components[i] < thinnest)
                {
                    thinnest = components[i];
                    thinAxis = i;
                }
            }
            if (lengthAxis == thinAxis || longest < 0.05f) return;

            Vector3 lengthLocal = AxisVector(lengthAxis);
            Vector3 thinLocal = AxisVector(thinAxis);
            Quaternion lengthAndThinToForwardUp = Quaternion.Inverse(Quaternion.LookRotation(lengthLocal, thinLocal));
            board.localRotation = Quaternion.LookRotation(Vector3.forward, Vector3.up) * lengthAndThinToForwardUp;

            if (Vector3.Dot(board.TransformDirection(thinLocal), board.parent.up) < 0f)
            {
                board.Rotate(board.forward, 180f, Space.World);
            }
        }

        private static Vector3 AxisVector(int axis)
        {
            if (axis == 0) return Vector3.right;
            if (axis == 1) return Vector3.up;
            return Vector3.forward;
        }

        private static void PlantFeet(Transform model, Transform board)
        {
            Transform anchor = model.parent != null ? model.parent : model;
            Bounds body = CalculateRendererBounds(model, board);
            if (body.size.y < 0.01f) return;

            Vector3 pos = model.position;
            pos.y += anchor.position.y - body.min.y;
            pos.x += anchor.position.x - body.center.x;
            pos.z += anchor.position.z - body.center.z;
            model.position = pos;
        }

        private static void PlantBoardOnSnow(Transform board, Transform model)
        {
            Renderer[] renderers = board.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

            Vector3 pos = board.position;
            pos.x += model.position.x - bounds.center.x;
            pos.z += model.position.z - bounds.center.z;
            pos.y += model.position.y - bounds.min.y;
            board.position = pos;
        }

        private static Bounds CalculateRendererBounds(Transform root, Transform excludeSubtree, Transform excludeAlso = null)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = new Bounds(root.position, Vector3.zero);
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Transform candidate = renderers[i].transform;
                if (excludeSubtree != null && (candidate == excludeSubtree || candidate.IsChildOf(excludeSubtree)))
                {
                    continue;
                }
                if (excludeAlso != null && (candidate == excludeAlso || candidate.IsChildOf(excludeAlso)))
                {
                    continue;
                }

                if (!any)
                {
                    bounds = renderers[i].bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }
            return bounds;
        }

        private static Transform FindNamedChild(Transform root, string token)
        {
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] == root) continue;
                string childName = children[i].name;
                if (!string.IsNullOrEmpty(childName) && childName.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return children[i];
                }
            }
            return null;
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
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.duration = boostTrail ? 0.42f : 0.62f;
            main.startLifetime = boostTrail ? 0.42f : 0.62f;
            main.startSpeed = boostTrail ? 2.4f : 5.2f;
            main.startSize = boostTrail ? 0.22f : 0.30f;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = boostTrail ? 90 : 70;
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

        private static void SpawnPackRivals(Transform playerTransform, RuntimeAnimatorController animator)
        {
            RivalTeamMaterialBuilder.EnsureKits();

            float[] startX = { -7.5f, -3.5f, 3.5f, 7.5f, 0f };
            float[] startZ = { 2.5f, 4.0f, 3.0f, 5.0f, 6.0f };
            int count = Mathf.Min(RivalTeamMaterialBuilder.Pack.Length, startX.Length);

            GameObject rivalsParent = new GameObject("PackRivals");
            for (int i = 0; i < count; i++)
            {
                string name = RivalTeamMaterialBuilder.Pack[i].Name;
                GameObject rival = new GameObject($"Rival_{name}");
                rival.tag = "Rival";
                rival.transform.SetParent(rivalsParent.transform, false);
                rival.transform.position = new Vector3(startX[i], MountainCourse.SampleHeight(startX[i], startZ[i]) + RiderRootY, startZ[i]);
                rival.transform.rotation = Quaternion.identity;

                CapsuleCollider col = rival.AddComponent<CapsuleCollider>();
                col.height = 1.85f;
                col.radius = 0.42f;
                col.center = new Vector3(0f, 0.925f, 0f);

                Rigidbody rb = rival.AddComponent<Rigidbody>();
                rb.mass = 75f;

                RagdollShoveHandler shove = rival.AddComponent<RagdollShoveHandler>();
                PackRivalAI ai = rival.AddComponent<PackRivalAI>();
                ai.rivalName = name;
                ai.playerTarget = playerTransform;

                GameObject vis = new GameObject("VisualRoot");
                vis.transform.SetParent(rival.transform, false);
                ai.visualRoot = vis.transform;
                shove.visualRoot = vis.transform;

                AttachRiderModel(vis.transform, animator, i, null, null, shove);
            }
        }

        /// <summary>
        /// Instances Jett v2, plants the board on the snow at exactly 1.80m, and faces the rider downhill.
        /// teamIndex &lt; 0 keeps Jett's hero materials. Zero and up applies that rival's team kit.
        /// </summary>
        private static GameObject AttachRiderModel(
            Transform visualRoot,
            RuntimeAnimatorController animatorController,
            int teamIndex,
            SnowboardController ctrl,
            UberTrickSystem uber,
            RagdollShoveHandler shove)
        {
            string jettPath = JettUrpAssetSetup.ResolveJettFbxPath();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(jettPath);
            if (prefab == null)
            {
                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                cap.transform.SetParent(visualRoot, false);
                cap.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                cap.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                return null;
            }

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, visualRoot);
            model.name = teamIndex < 0 ? "Jett_Model" : "Rival_Model";
            SanitizeImportedRider(model);
            FitJettForDownhillStart(model);

            if (teamIndex < 0)
            {
                JettUrpMaterialBinder binder = model.AddComponent<JettUrpMaterialBinder>();
                binder.bodyDiffuse = JettUrpAssetSetup.LoadDiffuse();
                binder.boardBase = JettUrpAssetSetup.LoadBoardBase();
                ApplyEditorUrpMaterials(model);
            }
            else
            {
                RivalTeamMaterialBuilder.Apply(model, teamIndex);
            }

            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // Humanoid clips can flip the posed rider after the bind-pose fit.
            animator.Update(0f);
            JettAnimatorBridge.ApplySnowboardStance(animator, model.transform, Vector3.forward);

            JettAnimatorBridge bridge = model.AddComponent<JettAnimatorBridge>();
            bridge.animator = animator;
            bridge.controller = ctrl;
            bridge.uberSystem = uber;
            bridge.shoveHandler = shove;
            bridge.rival = visualRoot.GetComponentInParent<PackRivalAI>();
            return model;
        }

        private static void SanitizeImportedRider(GameObject model)
        {
            Camera[] cameras = model.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] == null) continue;
                if (cameras[i].gameObject == model) Object.DestroyImmediate(cameras[i]);
                else Object.DestroyImmediate(cameras[i].gameObject);
            }

            Light[] lights = model.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                if (lights[i].gameObject == model) Object.DestroyImmediate(lights[i]);
                else Object.DestroyImmediate(lights[i].gameObject);
            }

            AudioListener[] listeners = model.GetComponentsInChildren<AudioListener>(true);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null) Object.DestroyImmediate(listeners[i]);
            }

            StripMissingScripts(model);
        }

        private static int StripMissingScriptsInOpenScene()
        {
            int removed = 0;
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                removed += StripMissingScripts(roots[i]);
            }

            return removed;
        }

        private static int StripMissingScripts(GameObject root)
        {
            if (root == null) return 0;
            int removed = 0;
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(transforms[i].gameObject);
            }

            return removed;
        }
    }
}
#endif
