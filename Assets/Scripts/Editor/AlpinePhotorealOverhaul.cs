#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AlpineShred.Editor
{
    /// <summary>
    /// Full Photoreal Pass 2 Overhaul:
    /// 1. Replaces low-poly pyramid peaks with high-res ridged-fBm eroded Alpine mountain ranges
    ///    (rock on steep faces, snow on ridges/gullies, aerial perspective haze).
    /// 2. Replaces stylized blue glacier cones with scanned granite cliffs & translucent ice seracs.
    /// 3. Calibrated Linear HDR exposure (no blown-out white snow!) with rich snow normal relief,
    ///    groomed corduroy, wind-drift ripples & cool alpine blue shadows.
    /// 4. Deep cobalt-blue alpine HDRI sky (lago_disola_2k.hdr) aligned with golden directional sun.
    /// 5. Luminous translucent glacier Ice Cave (AlpineGlacierIceURP shader + interior bounce lights).
    /// 6. Replaces all neon stadium materials with realistic World-Cup race course dressing.
    /// 7. Upgrades Jett's materials with woven Ripstop technical-fabric normal map, matte pants,
    ///    glossy snowboard topsheet, reflective chrome goggles & subtle camera motion blur.
    /// </summary>
    public static class AlpinePhotorealOverhaul
    {
        private const string RootDir = "Assets/AlpinePhotoreal";
        private const string MatDir = RootDir + "/Materials";
        private const string TexDir = RootDir + "/Textures";
        private const string HdriPath = RootDir + "/HDRI/lago_disola_2k.hdr";

        public static void ApplyToScene(Volume volume, Camera mainCam)
        {
            if (!AlpineGraphicsQuality.UsePhotoreal) return;
            EnsureFolder(MatDir);

            Material snowMat = BuildPhotorealSnowMat("PhotorealSnow.mat", forceRock: 0f, showMarkings: 1f);
            Material rockMat = BuildPhotorealSnowMat("PhotorealAlpineRock.mat", forceRock: 1f, showMarkings: 0f);
            Material caveIceMat = BuildGlacierIceShaderMat("PhotorealCaveIce.mat", new Color(0.76f, 0.93f, 1.0f, 1f), new Color(0.32f, 0.78f, 0.96f, 1f), 1.05f);
            Material seracIceMat = BuildGlacierIceShaderMat("PhotorealSeracIce.mat", new Color(0.84f, 0.93f, 0.98f, 1f), new Color(0.38f, 0.68f, 0.88f, 1f), 0.35f);
            Material chaletMat = BuildChaletWoodMat();
            Material chaletWinMat = BuildChaletWindowMat();
            Material firFoliageMat = BuildFirFoliageMat();
            Material firBarkMat = BuildFirBarkMat();
            Material skyMat = BuildPhotorealSkyboxMat();

            ApplyLightingAndAtmosphere(skyMat);
            ConfigurePostProcessing(volume);
            AlpineGraphicsQuality.Apply(mainCam);

            UpgradeSceneMaterialsAndRemoveStylizedProps(snowMat, rockMat, seracIceMat, caveIceMat, chaletMat, chaletWinMat, firBarkMat);
            DestroyOldRoot("PhotorealMountainRanges");
            DestroyOldRoot("PhotorealFirForest");
            DestroyOldRoot("IceCaveGlacialLights");
            DestroyOldRoot("PhotorealRockOutcrops");
            DestroyOldRoot("PhotorealVillageDetails");
            DestroyOldRoot("PhotorealEdgeSnowBanks");

            Material contactAoMat = BuildContactAoMat();
            BuildRidgedFbmMountainRanges(rockMat);
            BuildPhotorealFirForest(firFoliageMat, firBarkMat, contactAoMat);
            IlluminateIceCave();
            PlaceScannedRockOutcrops(rockMat, seracIceMat);
            UpgradeAlpineSkiVillage(snowMat, chaletMat, firBarkMat, contactAoMat);
            BuildRunEdgeSnowBanks(snowMat);
            NaturalizeGrindRails();
            StripRemainingNeonEmission();
            UpgradeRiderMaterials();

            AssetDatabase.SaveAssets();
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace("\\", "/");
                string leaf = Path.GetFileName(path);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        private static T LoadOrCreate<T>(string path, System.Func<T> factory) where T : Object
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T created = factory();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static Texture2D LoadTex(string file) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + file);

        private static Material BuildPhotorealSnowMat(string fileName, float forceRock, float showMarkings)
        {
            Shader sh = Shader.Find("TrickyLines/TrickySnowURP");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreate(MatDir + "/" + fileName, () => new Material(sh));
            m.shader = sh;
            m.enableInstancing = true;
            m.SetColor("_BaseColor", new Color(0.92f, 0.95f, 1.0f, 1f));
            m.SetTexture("_SnowPackedAlbedo", LoadTex("SnowPacked_Albedo.jpg"));
            m.SetTexture("_SnowPackedNormal", LoadTex("SnowPacked_Normal.png"));
            m.SetTexture("_SnowPowderAlbedo", LoadTex("SnowPowder_Albedo.jpg"));
            m.SetTexture("_SnowPowderNormal", LoadTex("SnowPowder_Normal.png"));
            m.SetTexture("_IceAlbedo", LoadTex("GlacierIce_Albedo.jpg"));
            m.SetTexture("_IceNormal", LoadTex("GlacierIce_Normal.png"));
            m.SetTexture("_RockAlbedo", LoadTex("AlpineRock_Albedo.jpg"));
            m.SetTexture("_RockNormal", LoadTex("AlpineRock_Normal.png"));
            m.SetColor("_ScatterColor", new Color(0.36f, 0.60f, 0.92f, 1f));
            m.SetFloat("_ScatterStrength", 0.28f);
            m.SetFloat("_SparkleIntensity", 0.72f);
            m.SetFloat("_PackedSmoothness", 0.36f);
            m.SetFloat("_PowderSmoothness", 0.18f);
            m.SetFloat("_IceSmoothness", 0.76f);
            m.SetFloat("_RockSmoothness", 0.22f);
            m.SetFloat("_RockSlopeStart", 34f);
            m.SetFloat("_RockSlopeEnd", 48f);
            m.SetFloat("_ForceRock", forceRock);
            m.SetFloat("_SnowOnRock", 0.85f);
            m.SetFloat("_ShowCourseMarkings", showMarkings);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material BuildGlacierIceShaderMat(string fileName, Color tint, Color scatter, float scatterIntensity)
        {
            Shader sh = Shader.Find("AlpineShred/AlpineGlacierIceURP");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreate(MatDir + "/" + fileName, () => new Material(sh));
            m.shader = sh;
            m.enableInstancing = true;
            m.SetTexture("_BaseMap", LoadTex("GlacierIce_Albedo.jpg"));
            m.SetTexture("_BumpMap", LoadTex("GlacierIce_Normal.png"));
            m.SetColor("_BaseColor", tint);
            m.SetColor("_ScatterColor", scatter);
            m.SetFloat("_ScatterIntensity", scatterIntensity);
            m.SetFloat("_Smoothness", 0.82f);
            m.SetFloat("_BumpScale", 1.15f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material BuildChaletWoodMat()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreate(MatDir + "/PhotorealChaletWood.mat", () => new Material(sh));
            m.shader = sh;
            m.enableInstancing = true;
            m.SetColor("_BaseColor", new Color(0.95f, 0.86f, 0.74f, 1f));
            m.SetTexture("_BaseMap", LoadTex("ChaletPlanks_Albedo.jpg"));
            Texture2D norm = LoadTex("ChaletPlanks_Normal.png");
            if (norm != null) { m.SetTexture("_BumpMap", norm); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1.15f); }
            Texture2D ao = LoadTex("ChaletPlanks_AO.jpg");
            if (ao != null) { m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 0.70f); }
            m.SetFloat("_Metallic", 0.0f);
            m.SetFloat("_Smoothness", 0.24f);
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            m.SetTextureScale("_BaseMap", new Vector2(2.4f, 2.4f));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material BuildChaletWindowMat()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreate(MatDir + "/PhotorealChaletWindow.mat", () => new Material(sh));
            m.shader = sh;
            m.enableInstancing = true;
            m.SetColor("_BaseColor", new Color(1.0f, 0.82f, 0.46f, 1f));
            m.SetFloat("_Smoothness", 0.88f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1.0f, 0.70f, 0.28f) * 2.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material BuildFirFoliageMat()
        {
            Shader sh = Shader.Find("AlpineShred/AlpineFirFoliageURP");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreate(MatDir + "/PhotorealFirFoliage.mat", () => new Material(sh));
            m.shader = sh;
            m.enableInstancing = true;
            m.SetTexture("_BaseMap", LoadTex("FirTreeCard_RGBA.png"));
            m.SetTexture("_BumpMap", LoadTex("FirBough_Normal.png"));
            m.SetColor("_BaseColor", new Color(0.82f, 0.90f, 0.83f, 1f));
            m.SetColor("_SnowColor", new Color(0.88f, 0.92f, 0.98f, 1f));
            m.SetFloat("_SnowAmount", 0.26f);
            m.SetFloat("_Cutoff", 0.42f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material BuildFirBarkMat()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreate(MatDir + "/PhotorealFirBark.mat", () => new Material(sh));
            m.shader = sh;
            m.enableInstancing = true;
            m.SetColor("_BaseColor", new Color(0.76f, 0.68f, 0.60f, 1f));
            m.SetTexture("_BaseMap", LoadTex("FirBark_Albedo.jpg"));
            Texture2D norm = LoadTex("FirBark_Normal.png");
            if (norm != null) { m.SetTexture("_BumpMap", norm); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1.0f); }
            m.SetFloat("_Smoothness", 0.14f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material BuildPhotorealSkyboxMat()
        {
            Shader sh = Shader.Find("Skybox/Panoramic");
            Material m = LoadOrCreate(MatDir + "/PhotorealSkybox.mat", () => new Material(sh));
            m.shader = sh;
            Texture2D hdri = AssetDatabase.LoadAssetAtPath<Texture2D>(HdriPath);
            if (hdri != null) m.SetTexture("_MainTex", hdri);
            // Deep cobalt alpine zenith & bright golden sun from lago_disola_2k.hdr
            m.SetColor("_Tint", new Color(0.54f, 0.60f, 0.70f, 1f));
            m.SetFloat("_Exposure", 1.24f);
            m.SetFloat("_Rotation", 112f);
            m.SetFloat("_Mapping", 1f);
            m.SetFloat("_ImageType", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void ApplyLightingAndAtmosphere(Material skyMat)
        {
            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.38f;
            RenderSettings.reflectionIntensity = 1.0f;

            // Crisp alpine aerial-perspective haze (pulls distant ridged mountain ranges into natural depth!)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.72f, 0.83f, 0.95f, 1f);
            RenderSettings.fogDensity = 0.00125f;

            GameObject sunGo = GameObject.Find("AlpineSunLight");
            if (sunGo != null)
            {
                Light sun = sunGo.GetComponent<Light>();
                if (sun != null)
                {
                    // Grazing afternoon alpine sun (22 deg elevation!) carves dramatic shadows & corduroy relief across the snow!
                    sun.color = new Color(1.0f, 0.94f, 0.84f, 1f);
                    sun.intensity = 2.18f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.72f;
                    sun.shadowBias = 0.035f;
                    sun.shadowNormalBias = 0.30f;
                    RenderSettings.sun = sun;
                }
                sunGo.transform.rotation = Quaternion.Euler(30f, 148f, 0f);
            }

            GameObject fillGo = GameObject.Find("AlpineSkyFill");
            if (fillGo != null)
            {
                Light fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = new Color(0.46f, 0.68f, 0.96f, 1f);
                    fill.intensity = 0.62f;
                }
            }

            DynamicGI.UpdateEnvironment();
        }

        private static void ConfigurePostProcessing(Volume volume)
        {
            if (volume == null || volume.sharedProfile == null) return;
            VolumeProfile prof = volume.sharedProfile;

            if (!prof.TryGet(out Tonemapping tm)) tm = prof.Add<Tonemapping>(true);
            tm.active = true;
            tm.mode.Override(TonemappingMode.ACES);

            if (!prof.TryGet(out Bloom bloom)) bloom = prof.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.32f);
            bloom.scatter.Override(0.65f);

            if (!prof.TryGet(out Vignette vig)) vig = prof.Add<Vignette>(true);
            vig.active = true;
            vig.intensity.Override(0.16f);
            vig.smoothness.Override(0.44f);

            if (!prof.TryGet(out ChromaticAberration ca)) ca = prof.Add<ChromaticAberration>(true);
            ca.active = true;
            ca.intensity.Override(0.025f);

            if (!prof.TryGet(out MotionBlur mb)) mb = prof.Add<MotionBlur>(true);
            mb.active = true;
            mb.quality.Override(MotionBlurQuality.Low);
            mb.intensity.Override(0.14f);

            // Calibrated negative post-exposure keeps snow in photographic light grey-white with full micro-normal detail!
            if (!prof.TryGet(out ColorAdjustments adj)) adj = prof.Add<ColorAdjustments>(true);
            adj.active = true;
            adj.postExposure.Override(0.02f);
            adj.contrast.Override(11f);
            adj.saturation.Override(4f);

            EditorUtility.SetDirty(prof);
        }

        private static void UpgradeSceneMaterialsAndRemoveStylizedProps(
            Material snowMat, Material rockMat, Material seracIceMat, Material caveIceMat,
            Material chaletMat, Material chaletWinMat, Material firBarkMat)
        {
            // Real outdoor race-course materials replacing arcade neon glow
            Material raceMetal = MakeRealMat("PhotorealRaceMetal.mat", new Color(0.28f, 0.30f, 0.34f), 0.72f, 0.45f);
            Material raceBannerBlue = MakeRealMat("PhotorealBannerBlue.mat", new Color(0.14f, 0.30f, 0.48f), 0.0f, 0.18f);
            Material raceBannerOrange = MakeRealMat("PhotorealBannerOrange.mat", new Color(0.76f, 0.32f, 0.10f), 0.0f, 0.18f);
            Material raceBannerWhite = MakeRealMat("PhotorealBannerWhite.mat", new Color(0.78f, 0.80f, 0.83f), 0.0f, 0.20f);

            // Use the existing orange safety net for both sides of the course,
            // preserving the transparent mesh while removing the bright cyan netting.
            Material mutedSafetyNet = null;
            foreach (var net in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (net.name == "SafetyNetOrange" && net.sharedMaterial != null)
                {
                    mutedSafetyNet = net.sharedMaterial;
                    break;
                }
            }
            if (mutedSafetyNet != null)
            {
                foreach (var net in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (net.name == "SafetyNetCyan")
                    {
                        net.sharedMaterial = mutedSafetyNet;
                        EditorUtility.SetDirty(net);
                    }
                }
            }

            MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;
                string n = mr.gameObject.name;
                string pName = mr.transform.parent != null ? mr.transform.parent.name : "";
                string matName = mr.sharedMaterial != null ? mr.sharedMaterial.name : "";

                // 1. Hide old low-poly cone pine chunks (replaced by photoreal spruce cards)
                if (n.StartsWith("PineChunk_") || pName.StartsWith("PineChunk_"))
                {
                    if (matName.Contains("AlpinePine")) { mr.enabled = false; continue; }
                    if (matName.Contains("AlpineTrunk")) { mr.sharedMaterial = firBarkMat; continue; }
                }

                // 2. Hide ALL legacy low-poly pyramid peaks & dark faceted cliff chunks (replaced by eroded ridged-fBm Alpine ranges + scanned rock faces!)
                if (n == "AlpineMountainRockDark" || n == "AlpineMountainRockLight" || n == "AlpineMountainSnow" ||
                    n == "AlpineEdgeRocksDark" || n == "AlpineEdgeRocksLight" ||
                    (matName.Contains("AlpinePeakRock") && (n.Contains("Peak") || n.Contains("Mountain") || pName.Contains("Mountain") || mr.bounds.size.y > 28f)))
                {
                    mr.enabled = false;
                    continue;
                }

                // 3. Ice Cave Shortcut -> Luminous translucent glacier ice shader on EVERY cave wall & icicle!
                if (n.Contains("IceCave") || pName.Contains("IceCave") || matName.Contains("IceCaveInteriorGlow"))
                {
                    if (!n.Contains("Floor") && !n.Contains("Rail"))
                    {
                        mr.sharedMaterial = caveIceMat;
                        continue;
                    }
                }

                // 4. Hide stylized bright-blue cone glacier spikes on Glacier Summit (replaced by scanned granite cliffs & pale seracs!)
                if (matName.Contains("GlacierBlueIce") || matName.Contains("GlacierDeepIce"))
                {
                    mr.enabled = false;
                    continue;
                }

                // 5. Tone down ALL neon stadium glow into real World-Cup alpine race course materials!
                if (matName.StartsWith("CyanNeonMat"))
                {
                    mr.sharedMaterial = raceBannerBlue;
                    continue;
                }
                if (matName.StartsWith("OrangeAccentMat"))
                {
                    mr.sharedMaterial = raceBannerOrange;
                    continue;
                }
                if (matName.StartsWith("MagentaAccentMat"))
                {
                    mr.sharedMaterial = raceBannerWhite;
                    continue;
                }
                if (matName.Contains("DressingCyanNeon") || matName.Contains("SlalomFlagCyan"))
                {
                    mr.sharedMaterial = raceBannerBlue;
                    continue;
                }
                if (matName.Contains("DressingOrangeNeon") || matName.Contains("SlalomFlagOrange"))
                {
                    mr.sharedMaterial = raceBannerOrange;
                    continue;
                }
                if (matName.Contains("DressingMagentaNeon") || matName.Contains("DressingGoldNeon"))
                {
                    mr.sharedMaterial = raceBannerWhite;
                    continue;
                }
                if (matName.Contains("AlpineGateMetal") || matName.Contains("BannerFrame"))
                {
                    mr.sharedMaterial = raceMetal;
                    continue;
                }

                // 6. Snow terrain, kickers, halfpipe, chalets & remaining rocks
                if (n.Contains("SlopeSurface") || n.Contains("SnowBank") || n.Contains("KickerMesh") || n.Contains("BigAirKicker") || n.Contains("HalfpipeWall") || matName.Contains("SnowCap"))
                {
                    mr.sharedMaterial = snowMat;
                }
                else if (matName.Contains("AlpinePeakRock"))
                {
                    mr.sharedMaterial = rockMat;
                }
                else if (matName.Contains("ChaletWood"))
                {
                    mr.sharedMaterial = chaletMat;
                }
                else if (matName.Contains("ChaletRoof"))
                {
                    mr.sharedMaterial = snowMat;
                }
                else if (matName.Contains("ChaletWarmWindow"))
                {
                    mr.sharedMaterial = chaletWinMat;
                }
            }
        }

        private static Material MakeRealMat(string fileName, Color col, float metallic, float smoothness)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = LoadOrCreate(MatDir + "/" + fileName, () => new Material(sh));
            m.shader = sh;
            m.enableInstancing = true;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Generates high-resolution, eroded, ridged-multifractal fBm Alpine mountain ranges
        /// flanking the left valley, right valley, and distant horizon — ZERO low-poly pyramids!
        /// </summary>
        private static void BuildRidgedFbmMountainRanges(Material rockMat)
        {
            GameObject root = new GameObject("PhotorealAlpineMountainRanges");

            // Left & Right majestic alpine valley walls (z = -250 .. 2450m)
            for (int side = -1; side <= 1; side += 2)
            {
                Mesh m = GenerateRidgedRangeMesh(
                    cols: 110, rows: 34,
                    zMin: -250f, zMax: 2450f,
                    innerOffset: 145f, outerOffset: 820f,
                    side: side,
                    maxHeight: 310f,
                    seed: side < 0 ? 11.3f : 47.9f);
                string assetName = side < 0 ? "AlpineRange_Left.asset" : "AlpineRange_Right.asset";
                AssetDatabase.CreateAsset(m, MatDir + "/" + assetName);

                GameObject go = new GameObject(side < 0 ? "AlpineMountainRange_Left" : "AlpineMountainRange_Right");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = rockMat;
                mr.shadowCastingMode = ShadowCastingMode.Off; // keeps 60 fps while distant ranges catch crisp sun & haze!
            }

            // Distant towering Alpine Horizon Massif across the valley floor behind Ski Village (z = 2280..2950m)
            Mesh horizon = GenerateHorizonMassifMesh(cols: 96, rows: 28, xMin: -1200f, xMax: 1200f, zMin: 2280f, zMax: 2950f, baseY: -35f, maxHeight: 380f);
            AssetDatabase.CreateAsset(horizon, MatDir + "/AlpineRange_Horizon.asset");
            GameObject hGo = new GameObject("AlpineMountainRange_Horizon");
            hGo.transform.SetParent(root.transform, false);
            hGo.AddComponent<MeshFilter>().sharedMesh = horizon;
            MeshRenderer hmr = hGo.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = rockMat;
            hmr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static float RidgedFbm(float x, float z, float seed)
        {
            float sum = 0f, amp = 0.56f, freq = 1f, weight = 1f;
            for (int o = 0; o < 5; o++)
            {
                float n = Mathf.PerlinNoise(x * freq + seed + o * 19.7f, z * freq - seed * 0.7f + o * 31.3f);
                float ridge = 1f - Mathf.Abs(n * 2f - 1f);
                ridge = ridge * ridge * weight;
                weight = Mathf.Clamp01(ridge * 1.85f);
                sum += ridge * amp;
                freq *= 2.08f;
                amp *= 0.48f;
            }
            return sum;
        }

        private static Mesh GenerateRidgedRangeMesh(int cols, int rows, float zMin, float zMax, float innerOffset, float outerOffset, int side, float maxHeight, float seed)
        {
            var verts = new Vector3[(cols + 1) * (rows + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[cols * rows * 6];

            for (int c = 0; c <= cols; c++)
            {
                float u = c / (float)cols;
                float z = Mathf.Lerp(zMin, zMax, u);
                float cz = Mathf.Clamp(z, 0f, MountainCourse.CourseLength);
                float centerX = MountainCourse.GetMainCenterX(cz);
                float baseY = MountainCourse.SampleHeight(centerX, cz) - 18f;

                for (int r = 0; r <= rows; r++)
                {
                    float v = r / (float)rows; // 0 = valley foot, 1 = far alpine crest
                    float dist = Mathf.Lerp(innerOffset, outerOffset, v * v * 0.45f + v * 0.55f);
                    float x = centerX + side * dist;

                    float ridgeProfile = Mathf.Sin(Mathf.Pow(v, 0.72f) * Mathf.PI * 0.88f);
                    float fbm = RidgedFbm(x * 0.0026f, z * 0.0022f, seed);
                    float secondary = RidgedFbm(x * 0.0068f, z * 0.0062f, seed + 100f) * 0.24f;
                    float h = (fbm + secondary) * maxHeight * ridgeProfile;

                    // Keep inner skirt tucked cleanly beneath snow edge
                    float skirt = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v * 5.5f));
                    int idx = c * (rows + 1) + r;
                    verts[idx] = new Vector3(x, baseY + h * skirt, z);
                    uvs[idx] = new Vector2(u * 20f, v * 8f);
                }
            }

            int ti = 0;
            for (int c = 0; c < cols; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    int a = c * (rows + 1) + r;
                    int b = (c + 1) * (rows + 1) + r;
                    int d = c * (rows + 1) + (r + 1);
                    int e = (c + 1) * (rows + 1) + (r + 1);
                    if (side > 0)
                    {
                        tris[ti++] = a; tris[ti++] = b; tris[ti++] = e;
                        tris[ti++] = a; tris[ti++] = e; tris[ti++] = d;
                    }
                    else
                    {
                        tris[ti++] = a; tris[ti++] = e; tris[ti++] = b;
                        tris[ti++] = a; tris[ti++] = d; tris[ti++] = e;
                    }
                }
            }

            Mesh m = new Mesh { name = "RidgedAlpineRange", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh GenerateHorizonMassifMesh(int cols, int rows, float xMin, float xMax, float zMin, float zMax, float baseY, float maxHeight)
        {
            var verts = new Vector3[(cols + 1) * (rows + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[cols * rows * 6];

            for (int c = 0; c <= cols; c++)
            {
                float u = c / (float)cols;
                float x = Mathf.Lerp(xMin, xMax, u);
                for (int r = 0; r <= rows; r++)
                {
                    float v = r / (float)rows;
                    float z = Mathf.Lerp(zMin, zMax, v);
                    float env = Mathf.Sin(v * Mathf.PI) * (0.45f + 0.55f * Mathf.Sin(u * Mathf.PI));
                    float h = RidgedFbm(x * 0.0022f, z * 0.0024f, 83.4f) * maxHeight * env;
                    int idx = c * (rows + 1) + r;
                    verts[idx] = new Vector3(x, baseY + h, z);
                    uvs[idx] = new Vector2(u * 14f, v * 6f);
                }
            }

            int ti = 0;
            for (int c = 0; c < cols; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    int a = c * (rows + 1) + r;
                    int b = (c + 1) * (rows + 1) + r;
                    int d = c * (rows + 1) + (r + 1);
                    int e = (c + 1) * (rows + 1) + (r + 1);
                    tris[ti++] = a; tris[ti++] = e; tris[ti++] = b;
                    tris[ti++] = a; tris[ti++] = d; tris[ti++] = e;
                }
            }

            Mesh m = new Mesh { name = "AlpineHorizonMassif", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static void DestroyOldRoot(string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null) Object.DestroyImmediate(existing);
        }

        private static Material BuildContactAoMat()
        {
            return LoadOrCreate(MatDir + "/PhotorealContactAO.mat", () =>
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                Material mat = new Material(sh) { name = "PhotorealContactAO" };
                Texture2D puff = Resources.Load<Texture2D>("VolumetricSnowPuff");
                if (puff != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", puff);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", puff);
                }
                Color aoCol = new Color(0.16f, 0.24f, 0.38f, 0.42f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", aoCol);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", aoCol);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 2950;
                return mat;
            });
        }

        private static Mesh BuildContactAoDiscMesh()
        {
            Mesh m = new Mesh { name = "ContactAoDisc" };
            m.vertices = new[]
            {
                new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f),
                new Vector3( 1f, 0f,  1f), new Vector3(-1f, 0f, 1f)
            };
            m.uv = new[] { new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildOrganicConiferVariant(string assetName, int seed, int whorls, float height, float baseRadius, float droopDeg, float irregularity)
        {
            var rng = new System.Random(seed);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int w = 0; w < whorls; w++)
            {
                float t = (float)w / (whorls - 1); // 0 = bottom, 1 = spire tip
                float yBase = Mathf.Lerp(0.35f, height * 0.94f, Mathf.Pow(t, 0.92f));
                float rProfile = baseRadius * Mathf.Pow(1f - t * 0.88f, 0.78f);
                int branches = (t > 0.78f) ? 4 : (t < 0.25f ? 6 : 5);
                float whorlOffset = (float)(rng.NextDouble() * Mathf.PI * 2.0);

                for (int b = 0; b < branches; b++)
                {
                    float ang = whorlOffset + (b + (float)(rng.NextDouble() * 0.45 - 0.225)) * (Mathf.PI * 2f / branches);
                    float len = rProfile * (0.72f + (float)rng.NextDouble() * irregularity);
                    float width = len * (0.82f + (float)rng.NextDouble() * 0.34f);
                    float droop = (droopDeg + (float)(rng.NextDouble() * 14.0 - 7.0)) * Mathf.Deg2Rad * (1f - t * 0.55f);
                    float twist = (float)(rng.NextDouble() * 24.0 - 12.0) * Mathf.Deg2Rad;

                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                    Vector3 upTilt = Vector3.up * Mathf.Cos(twist) + side * Mathf.Sin(twist);
                    Vector3 right = Vector3.Cross(upTilt, dir).normalized;

                    Vector3 pRoot = dir * 0.08f + Vector3.up * (yBase + (float)(rng.NextDouble() * 0.25 - 0.12));
                    Vector3 pMid = pRoot + dir * (len * 0.55f) + Vector3.down * (Mathf.Sin(droop) * len * 0.35f);
                    Vector3 pTip = pRoot + dir * len + Vector3.down * (Mathf.Sin(droop) * len * 0.85f);

                    int vi = verts.Count;
                    // 2-segment arched drooping bough card (organic curve instead of flat triangle!)
                    verts.Add(pRoot - right * (width * 0.35f));
                    verts.Add(pRoot + right * (width * 0.35f));
                    verts.Add(pMid  - right * (width * 0.55f) + upTilt * 0.12f);
                    verts.Add(pMid  + right * (width * 0.55f) + upTilt * 0.12f);
                    verts.Add(pTip  - right * (width * 0.18f));
                    verts.Add(pTip  + right * (width * 0.18f));

                    Vector3 nUp = (Vector3.up * 0.82f + dir * 0.55f).normalized;
                    for (int k = 0; k < 6; k++) norms.Add(nUp);

                    uvs.Add(new Vector2(0f, 0.05f)); uvs.Add(new Vector2(1f, 0.05f));
                    uvs.Add(new Vector2(0f, 0.52f)); uvs.Add(new Vector2(1f, 0.52f));
                    uvs.Add(new Vector2(0.15f, 0.98f)); uvs.Add(new Vector2(0.85f, 0.98f));

                    tris.Add(vi); tris.Add(vi + 2); tris.Add(vi + 1);
                    tris.Add(vi + 1); tris.Add(vi + 2); tris.Add(vi + 3);
                    tris.Add(vi + 2); tris.Add(vi + 4); tris.Add(vi + 3);
                    tris.Add(vi + 3); tris.Add(vi + 4); tris.Add(vi + 5);
                }
            }

            // Crown leader spire
            for (int c = 0; c < 3; c++)
            {
                float a = c * (Mathf.PI / 3f);
                Vector3 r = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (baseRadius * 0.24f);
                int vi = verts.Count;
                verts.Add(new Vector3(0f, height * 0.84f, 0f) - r);
                verts.Add(new Vector3(0f, height * 0.84f, 0f) + r);
                verts.Add(new Vector3(0f, height * 1.04f, 0f) + r * 0.15f);
                verts.Add(new Vector3(0f, height * 1.04f, 0f) - r * 0.15f);
                for (int k = 0; k < 4; k++) norms.Add(Vector3.up);
                uvs.Add(new Vector2(0f, 0.1f)); uvs.Add(new Vector2(1f, 0.1f));
                uvs.Add(new Vector2(1f, 0.98f)); uvs.Add(new Vector2(0f, 0.98f));
                tris.Add(vi); tris.Add(vi + 2); tris.Add(vi + 1);
                tris.Add(vi); tris.Add(vi + 3); tris.Add(vi + 2);
            }

            Mesh mesh = new Mesh { name = assetName };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildConiferLod1Mesh(float height, float radius)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int p = 0; p < 3; p++)
            {
                float a = p * (Mathf.PI / 3f);
                Vector3 r = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                int vi = verts.Count;
                verts.Add(-r + Vector3.up * 0.2f);
                verts.Add( r + Vector3.up * 0.2f);
                verts.Add( r * 0.12f + Vector3.up * height);
                verts.Add(-r * 0.12f + Vector3.up * height);
                for (int k = 0; k < 4; k++) norms.Add(Vector3.up);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                tris.Add(vi); tris.Add(vi + 2); tris.Add(vi + 1);
                tris.Add(vi); tris.Add(vi + 3); tris.Add(vi + 2);
            }
            Mesh m = new Mesh { name = "PhotorealConiferLOD1" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildBuriedTrunkMesh()
        {
            // Extends down to y = -1.4m so trunk bottoms are firmly buried in sloped snow!
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 7;
            float rBot = 0.28f, rTop = 0.05f, yBot = -1.4f, yTop = 5.4f;
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts.Add(new Vector3(ca * rBot, yBot, sa * rBot));
                verts.Add(new Vector3(ca * rTop, yTop, sa * rTop));
                Vector3 n = new Vector3(ca, 0f, sa);
                norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(i / (float)segs, 0f));
                uvs.Add(new Vector2(i / (float)segs, 3f));
            }
            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 2); tris.Add(b + 1); tris.Add(b + 3);
            }
            Mesh m = new Mesh { name = "PhotorealBuriedTrunk" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void BuildPhotorealFirForest(Material foliageMat, Material barkMat, Material contactAoMat)
        {
            Mesh[] species =
            {
                BuildOrganicConiferVariant("PhotorealSpruce_Tall", 301, 16, 7.6f, 2.15f, 30f, 0.50f),
                BuildOrganicConiferVariant("PhotorealFir_Snowy",   509, 15, 6.4f, 2.55f, 26f, 0.58f),
                BuildOrganicConiferVariant("PhotorealPine_Full",   719, 14, 5.8f, 2.75f, 22f, 0.62f),
            };
            for (int i = 0; i < species.Length; i++)
                AssetDatabase.CreateAsset(species[i], $"{MatDir}/{species[i].name}.asset");

            Mesh lod1Mesh = BuildConiferLod1Mesh(6.6f, 2.2f);
            AssetDatabase.CreateAsset(lod1Mesh, MatDir + "/PhotorealConiferLOD1.asset");

            Mesh trunkMesh = BuildBuriedTrunkMesh();
            AssetDatabase.CreateAsset(trunkMesh, MatDir + "/PhotorealFirTrunk.asset");

            Mesh aoDisc = BuildContactAoDiscMesh();
            AssetDatabase.CreateAsset(aoDisc, MatDir + "/PhotorealContactAoDisc.asset");

            GameObject root = new GameObject("PhotorealFirForest");
            var rng = new System.Random(2027);

            for (float z = 35f; z < 1965f; z += 13.5f)
            {
                MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                for (int side = -1; side <= 1; side += 2)
                {
                    int perRow = (z > 420f && z < 960f) ? 3 : 2;
                    for (int k = 0; k < perRow; k++)
                    {
                        float baseOff = (z >= 1560f) ? 19.0f : 5.2f;
                        float offset = baseOff + k * 7.8f + (float)rng.NextDouble() * 5.2f;
                        float x = (side < 0) ? (minX - offset) : (maxX + offset);
                        float tz = z + (float)(rng.NextDouble() * 9.5 - 4.75);

                        if (tz >= MountainCourse.CaveEntryZ - 42f && tz <= MountainCourse.CaveExitZ + 45f &&
                            Mathf.Abs(x - MountainCourse.CaveCenterX) < MountainCourse.CaveHalfWidth + 16f)
                            continue;

                        float y = MountainCourse.SampleHeight(x, tz);
                        int sp = rng.Next(species.Length);
                        float scaleH = 1.65f + (float)rng.NextDouble() * 1.45f;
                        float scaleW = scaleH * (0.86f + (float)rng.NextDouble() * 0.28f);
                        float yaw = (float)(rng.NextDouble() * 360.0);
                        float tiltX = (float)(rng.NextDouble() * 4.0 - 2.0);
                        float tiltZ = (float)(rng.NextDouble() * 4.0 - 2.0);

                        GameObject tree = new GameObject($"Conifer_{Mathf.RoundToInt(tz)}_{(side < 0 ? "L" : "R")}_{k}");
                        tree.transform.SetParent(root.transform, false);
                        tree.transform.position = new Vector3(x, y - 0.15f, tz);
                        tree.transform.rotation = Quaternion.Euler(tiltX, yaw, tiltZ);
                        tree.transform.localScale = new Vector3(scaleW, scaleH, scaleW);

                        GameObject lod0 = new GameObject("Canopy_LOD0");
                        lod0.transform.SetParent(tree.transform, false);
                        lod0.AddComponent<MeshFilter>().sharedMesh = species[sp];
                        MeshRenderer r0 = lod0.AddComponent<MeshRenderer>();
                        r0.sharedMaterial = foliageMat;
                        r0.shadowCastingMode = ShadowCastingMode.On;

                        GameObject lod1 = new GameObject("Canopy_LOD1");
                        lod1.transform.SetParent(tree.transform, false);
                        lod1.AddComponent<MeshFilter>().sharedMesh = lod1Mesh;
                        MeshRenderer r1 = lod1.AddComponent<MeshRenderer>();
                        r1.sharedMaterial = foliageMat;
                        r1.shadowCastingMode = ShadowCastingMode.Off;

                        GameObject trunk = new GameObject("Trunk");
                        trunk.transform.SetParent(tree.transform, false);
                        trunk.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
                        MeshRenderer tmr = trunk.AddComponent<MeshRenderer>();
                        tmr.sharedMaterial = barkMat;
                        tmr.shadowCastingMode = ShadowCastingMode.Off;

                        // Soft contact-AO shadow disc sitting flush on the snow beneath the tree
                        GameObject ao = new GameObject("ContactAO");
                        ao.transform.SetParent(tree.transform, false);
                        ao.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                        ao.transform.localScale = new Vector3(2.4f, 1f, 2.4f);
                        ao.AddComponent<MeshFilter>().sharedMesh = aoDisc;
                        MeshRenderer amr = ao.AddComponent<MeshRenderer>();
                        amr.sharedMaterial = contactAoMat;
                        amr.shadowCastingMode = ShadowCastingMode.Off;
                        amr.receiveShadows = false;

                        LODGroup lg = tree.AddComponent<LODGroup>();
                        lg.SetLODs(new[]
                        {
                            new LOD(0.11f, new Renderer[] { r0, tmr, amr }),
                            new LOD(0.02f, new Renderer[] { r1 }),
                        });
                        lg.RecalculateBounds();
                    }
                }
            }
        }

        private static float VillageHash01(int n)
        {
            uint x = (uint)n * 747796405u + 2891336453u;
            x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
            return ((x >> 22) ^ x) / (float)uint.MaxValue;
        }

        private static void UpgradeAlpineSkiVillage(Material snowMat, Material timberMat, Material barkMat, Material contactAoMat)
        {
            GameObject root = new GameObject("PhotorealVillageDetails");
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (cube == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = tmp.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(tmp);
            }
            Mesh aoDisc = AssetDatabase.LoadAssetAtPath<Mesh>(MatDir + "/PhotorealContactAoDisc.asset") ?? BuildContactAoDiscMesh();
            Material darkTimber = MakeRealMat("PhotorealDarkTimber.mat", new Color(0.18f, 0.13f, 0.09f), 0f, 0.18f);

            int seed = 82001;
            for (int i = 0; i < 8; i++)
            {
                float z = 1668f + i * 50f;
                MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                for (int side = -1; side <= 1; side += 2)
                {
                    float r1 = VillageHash01(seed++);
                    float r2 = VillageHash01(seed++);
                    float r3 = VillageHash01(seed++);

                    float w = Mathf.Lerp(9.5f, 14.0f, r1);
                    float d = Mathf.Lerp(11.0f, 16.5f, r2);
                    float h = Mathf.Lerp(6.2f, 9.5f, r3);
                    float x = (side < 0 ? minX - w * 0.5f - 6.5f : maxX + w * 0.5f + 6.5f) + side * (r2 * 4.5f);
                    float y = MountainCourse.SampleHeight(x, z);
                    float yaw = (side < 0 ? 12f : -12f) + (r1 - 0.5f) * 14f;
                    Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                    Vector3 basePos = new Vector3(x, y, z);

                    // 1. Thick snow roof eaves overhang + fascia ridge beam
                    SpawnBox(root.transform, $"SnowEaveL_{i}_{side}", cube, snowMat,
                        basePos + rot * new Vector3(-w * 0.54f, h + 1.05f, 0f), rot * Quaternion.Euler(0f, 0f, 26f),
                        new Vector3(1.55f, 0.65f, d + 2.8f), true);
                    SpawnBox(root.transform, $"SnowEaveR_{i}_{side}", cube, snowMat,
                        basePos + rot * new Vector3(w * 0.54f, h + 1.05f, 0f), rot * Quaternion.Euler(0f, 0f, -26f),
                        new Vector3(1.55f, 0.65f, d + 2.8f), true);

                    // 2. Dark timber window frames on the run-facing facade
                    float faceX = -side * (w * 0.505f);
                    for (int wy = 0; wy < 2; wy++)
                    {
                        for (int wz = -1; wz <= 1; wz++)
                        {
                            float locY = 2.5f + wy * 2.65f;
                            float locZ = wz * (d * 0.25f);
                            SpawnBox(root.transform, $"WinFrame_{i}_{side}_{wy}_{wz}", cube, darkTimber,
                                basePos + rot * new Vector3(faceX, locY, locZ), rot,
                                new Vector3(0.28f, 1.55f, 1.38f), false);
                        }
                    }

                    // 3. Soft contact AO pad beneath chalet footprint
                    var ao = new GameObject($"ChaletAO_{i}_{side}");
                    ao.transform.SetParent(root.transform, false);
                    ao.transform.position = basePos + new Vector3(0f, 0.08f, 0f);
                    ao.transform.rotation = rot;
                    ao.transform.localScale = new Vector3(w * 0.68f, 1f, d * 0.68f);
                    ao.AddComponent<MeshFilter>().sharedMesh = aoDisc;
                    var aoMr = ao.AddComponent<MeshRenderer>();
                    aoMr.sharedMaterial = contactAoMat;
                    aoMr.shadowCastingMode = ShadowCastingMode.Off;

                    // 4. Stacked firewood pile beside the chalet
                    SpawnBox(root.transform, $"Firewood_{i}_{side}", cube, darkTimber,
                        basePos + rot * new Vector3(-side * (w * 0.54f), 0.55f, d * 0.34f), rot,
                        new Vector3(0.85f, 1.05f, 2.3f), true);

                    // 5. Split-rail wooden fence along the village run edge
                    float fx = side < 0 ? minX - 2.4f : maxX + 2.4f;
                    float fy = MountainCourse.SampleHeight(fx, z);
                    for (int p = -1; p <= 1; p++)
                    {
                        float pz = z + p * 6.5f;
                        float py = MountainCourse.SampleHeight(fx, pz);
                        SpawnBox(root.transform, $"FencePost_{i}_{side}_{p}", cube, darkTimber,
                            new Vector3(fx, py + 0.65f, pz), Quaternion.identity,
                            new Vector3(0.22f, 1.5f, 0.22f), true);
                    }
                    SpawnBox(root.transform, $"FenceRailHi_{i}_{side}", cube, darkTimber,
                        new Vector3(fx, fy + 1.05f, z), Quaternion.identity,
                        new Vector3(0.14f, 0.16f, 13.4f), false);
                    SpawnBox(root.transform, $"FenceRailLo_{i}_{side}", cube, darkTimber,
                        new Vector3(fx, fy + 0.58f, z), Quaternion.identity,
                        new Vector3(0.14f, 0.16f, 13.4f), false);
                }
            }
        }

        private static void SpawnBox(Transform parent, string name, Mesh mesh, Material mat,
            Vector3 pos, Quaternion rot, Vector3 scale, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        

        private static void IlluminateIceCave()
        {
            GameObject caveLights = new GameObject("IceCaveGlacialLights");
            for (float z = MountainCourse.CaveEntryZ + 8f; z <= MountainCourse.CaveExitZ - 8f; z += 34f)
            {
                float x = MountainCourse.CaveCenterX;
                float y = MountainCourse.SampleHeight(x, z) + 8.0f;
                GameObject lg = new GameObject($"CaveLight_{Mathf.RoundToInt(z)}");
                lg.transform.SetParent(caveLights.transform, false);
                lg.transform.position = new Vector3(x, y, z);
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.58f, 0.90f, 1.0f);
                l.intensity = 45f;
                l.range = 48f;
                l.shadows = LightShadows.None;
            }
        }

        private static void PlaceScannedRockOutcrops(Material rockMat, Material seracIceMat)
        {
            GameObject rf1 = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/rock_face_01.fbx");
            GameObject rf2 = AssetDatabase.LoadAssetAtPath<GameObject>(RootDir + "/Models/rock_face_02.fbx");
            if (rf1 == null && rf2 == null) return;

            GameObject root = new GameObject("PhotorealRockOutcrops");
            float[] zs = { 35f, 88f, 150f, 220f, 295f, 380f, 470f, 560f, 690f, 840f, 1020f, 1280f, 1540f, 1710f };
            for (int i = 0; i < zs.Length; i++)
            {
                float z = zs[i];
                MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject prefab = ((i + (side > 0 ? 1 : 0)) % 2 == 0) ? (rf1 ?? rf2) : (rf2 ?? rf1);
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    inst.name = $"ScannedCliff_{i}_{(side < 0 ? "L" : "R")}";
                    inst.transform.SetParent(root.transform, false);
                    float x = (side < 0) ? (minX - 15f - (i % 3) * 4f) : (maxX + 15f + ((i + 1) % 3) * 4f);
                    float y = MountainCourse.SampleHeight(x, z) - 3.0f;
                    inst.transform.position = new Vector3(x, y, z);
                    inst.transform.rotation = Quaternion.Euler(0f, side < 0 ? 75f + i * 17f : -75f - i * 13f, 0f);
                    float sc = (z < 400f) ? (9.5f + (i % 3) * 2.5f) : (7.5f + (i % 3) * 2.0f);
                    inst.transform.localScale = new Vector3(sc, sc * 1.25f, sc);
                    // On Glacier Summit (z < 360), alternate pale glacier seracs & rugged snow-dusted granite!
                    Material chosen = (z < 340f && (i + (side > 0 ? 1 : 0)) % 3 == 0) ? seracIceMat : rockMat;
                    foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>())
                    {
                        mr.sharedMaterial = chosen;
                    }
                }
            }
        }


        private static void BuildRunEdgeSnowBanks(Material snowMat)
        {
            DestroyOldRoot("PhotorealEdgeSnowBanks");
            var root = new GameObject("PhotorealEdgeSnowBanks");
            for (int side = -1; side <= 1; side += 2)
            {
                const int rows = 140;
                const int cols = 6;
                var verts = new List<Vector3>((rows + 1) * cols);
                var uvs = new List<Vector2>((rows + 1) * cols);
                var tris = new List<int>(rows * (cols - 1) * 6);
                for (int r = 0; r <= rows; r++)
                {
                    float t = (float)r / rows;
                    float z = Mathf.Lerp(15f, MountainCourse.CourseLength - 40f, t);
                    MountainCourse.GetRideableBounds(z, out float minX, out float maxX);
                    float edgeX = side < 0 ? minX : maxX;
                    for (int c = 0; c < cols; c++)
                    {
                        float ct = (float)c / (cols - 1);
                        float offset = Mathf.Lerp(0.6f, 18.0f, ct);
                        float x = edgeX + side * offset;
                        float baseY = MountainCourse.SampleHeight(x, z);
                        float arch = Mathf.Sin(ct * Mathf.PI);
                        float undul = 0.72f + 0.35f * Mathf.Sin(z * 0.045f + side * 1.3f) + 0.22f * Mathf.Cos(z * 0.11f);
                        float hump = arch * 2.4f * undul;
                        if (z >= MountainCourse.CaveEntryZ - 35f && z <= MountainCourse.CaveExitZ + 35f && side > 0)
                            hump = -4.5f;
                        verts.Add(new Vector3(x, baseY + hump - (c == 0 ? 0.35f : 0f), z));
                        uvs.Add(new Vector2(x * 0.04f, z * 0.04f));
                    }
                }
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols - 1; c++)
                    {
                        int i0 = r * cols + c;
                        int i1 = i0 + 1;
                        int i2 = (r + 1) * cols + c;
                        int i3 = i2 + 1;
                        if (side > 0) { tris.Add(i0); tris.Add(i2); tris.Add(i1); tris.Add(i1); tris.Add(i2); tris.Add(i3); }
                        else { tris.Add(i0); tris.Add(i1); tris.Add(i2); tris.Add(i1); tris.Add(i3); tris.Add(i2); }
                    }
                }
                var mesh = new Mesh { name = side < 0 ? "SnowBankLeft" : "SnowBankRight" };
                mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                string meshPath = $"{MatDir}/{mesh.name}.asset";
                AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(mesh, meshPath);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = snowMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        private static void NaturalizeGrindRails()
        {
            Material body = MakeRealMat("PhotorealGrindRailBody.mat", new Color(0.25f, 0.27f, 0.29f), 0.35f, 0.32f);
            Material top = MakeRealMat("PhotorealGrindRailTop.mat", new Color(0.53f, 0.55f, 0.56f), 0.45f, 0.48f);
            // Rails are generated at runtime in some scenes; include inactive objects as well.
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mr == null) continue;
                string n = mr.gameObject.name;
                string parent = mr.transform.parent != null ? mr.transform.parent.name : "";
                if (n == "RailGlowStrip" && parent.StartsWith("GrindRail_"))
                    mr.sharedMaterial = top;
                else if (n.StartsWith("GrindRail_"))
                    mr.sharedMaterial = body;
                else
                    continue;
                EditorUtility.SetDirty(mr);
            }
        }

        private static void StripRemainingNeonEmission()
        {
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                string rn = r.name;
                if (rn.IndexOf("Window", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rn.IndexOf("IceCave", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rn.IndexOf("Icicle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rn.IndexOf("Goggle", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                var sm = r.sharedMaterials;
                if (sm == null) continue;
                for (int i = 0; i < sm.Length; i++)
                {
                    var m = sm[i];
                    if (m == null) continue;
                    string mn = m.name;
                    if (mn.IndexOf("Window", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Glacier", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Ice", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Goggle", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (m.HasProperty("_EmissionColor"))
                    {
                        Color ec = m.GetColor("_EmissionColor");
                        if (ec.maxColorComponent > 0.05f)
                        {
                            m.DisableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", Color.black);
                            EditorUtility.SetDirty(m);
                        }
                    }
                }
            }
        }

        private static void UpgradeRiderMaterials()
        {
            Texture2D fabricNorm = LoadTex("JettFabric_Normal.png");
            string[] matPaths =
            {
                "Assets/Characters/Jett/Materials/Jett_Body_URP.mat",
                "Assets/Characters/Jett/Materials/Jett_Board_Topsheet_URP.mat",
                "Assets/Characters/Jett/Materials/Jett_Board_Bindings_URP.mat",
                "Assets/Characters/Jett/Materials/Jett_Goggles_MirrorLens_URP.mat",
                "Assets/Characters/Jett/Materials/Jett_Goggles_Frame_URP.mat"
            };
            foreach (string path in matPaths)
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) continue;
                if (path.Contains("Body"))
                {
                    // Realistic matte technical Gore-Tex fabric with woven Ripstop normal detail!
                    m.SetFloat("_Smoothness", 0.15f);
                    m.SetFloat("_Metallic", 0.02f);
                    if (fabricNorm != null)
                    {
                        m.SetTexture("_BumpMap", fabricNorm);
                        m.EnableKeyword("_NORMALMAP");
                        m.SetFloat("_BumpScale", 0.55f);
                        m.SetTextureScale("_BaseMap", Vector2.one);
                        m.SetTextureScale("_BumpMap", new Vector2(18f, 18f));
                    }
                }
                else if (path.Contains("Topsheet"))
                {
                    m.SetFloat("_Smoothness", 0.88f);
                    m.SetFloat("_Metallic", 0.18f);
                }
                else if (path.Contains("Bindings"))
                {
                    m.SetFloat("_Smoothness", 0.34f);
                    m.SetFloat("_Metallic", 0.15f);
                }
                else if (path.Contains("MirrorLens"))
                {
                    m.SetFloat("_Metallic", 0.96f);
                    m.SetFloat("_Smoothness", 0.98f);
                    m.SetColor("_BaseColor", new Color(0.26f, 0.56f, 0.88f, 1f));
                }
                else if (path.Contains("Frame"))
                {
                    m.SetFloat("_Smoothness", 0.42f);
                    m.SetFloat("_Metallic", 0.08f);
                }
                EditorUtility.SetDirty(m);
            }
        }

    }
}
#endif
