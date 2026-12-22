#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TrickyLines.Editor
{
    /// <summary>
    /// Creates/updates Jett v2 URP Lit materials, texture import settings, and Humanoid clip setup.
    /// </summary>
    public static class JettUrpAssetSetup
    {
        public const string JettFbxV2Path = "Assets/Characters/Jett/jett_rigged_v2.fbx";
        public const string JettFbxV1Path = "Assets/Characters/Jett/jett_rigged.fbx";
        public const string DiffusePath = "Assets/Characters/Jett/jett_diffuse_v2.png";
        public const string BoardBasePath = "Assets/Characters/Jett/jett_board_base_v2.png";
        public const string MaterialsFolder = "Assets/Characters/Jett/Materials";

        public static readonly string[] LoopingClips =
        {
            "Idle_Lounge",
            "Carve_Flow",
            "Rail_Grind_Balance",
            "Idle_Lounge_Board",
            "Carve_Flow_Board",
            "Rail_Grind_Balance_Board"
        };

        public static void EnsureAll()
        {
            EnsureFolder("Assets/Characters");
            EnsureFolder("Assets/Characters/Jett");
            EnsureFolder(MaterialsFolder);
            EnsureFolder("Assets/Settings");
            EnsureFolder("Assets/Shaders");

            ConfigureTexture(DiffusePath);
            ConfigureTexture(BoardBasePath);
            CreateOrUpdateMaterials();
            ConfigureJettHumanoidImport(JettFbxV2Path);
            ConfigureJettHumanoidImport(JettFbxV1Path);
        }

        public static string ResolveJettFbxPath()
        {
            if (File.Exists(JettFbxV2Path)) return JettFbxV2Path;
            return JettFbxV1Path;
        }

        public static Material LoadMaterial(string assetName)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{assetName}.mat");
        }

        public static Texture2D LoadDiffuse()
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(DiffusePath);
        }

        public static Texture2D LoadBoardBase()
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(BoardBasePath);
        }

        public static void ConfigureJettHumanoidImport(string fbxPath)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                changed = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                changed = true;
            }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                changed = true;
            }
            if (importer.materialLocation != ModelImporterMaterialLocation.InPrefab)
            {
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                changed = true;
            }
            if (importer.importCameras)
            {
                importer.importCameras = false;
                changed = true;
            }
            if (importer.importLights)
            {
                importer.importLights = false;
                changed = true;
            }

            changed |= ApplyClipLoopSettings(importer);
            changed |= ApplyMaterialRemaps(importer);

            if (changed)
            {
                importer.SaveAndReimport();
                Debug.Log($"[Tricky Lines] Configured {fbxPath} as Humanoid with URP material remaps.");
            }
        }

        public static bool ApplyClipLoopSettings(ModelImporter importer)
        {
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }
            if (clips == null || clips.Length == 0) return false;

            bool changed = importer.clipAnimations == null || importer.clipAnimations.Length == 0;
            for (int i = 0; i < clips.Length; i++)
            {
                bool shouldLoop = IsLoopingClip(clips[i].name) || IsLoopingClip(clips[i].takeName);
                if (clips[i].loopTime != shouldLoop)
                {
                    clips[i].loopTime = shouldLoop;
                    changed = true;
                }
                if (clips[i].loopPose != shouldLoop)
                {
                    clips[i].loopPose = shouldLoop;
                    changed = true;
                }
                if (clips[i].lockRootRotation != true)
                {
                    clips[i].lockRootRotation = true;
                    changed = true;
                }
                if (clips[i].lockRootHeightY != true)
                {
                    clips[i].lockRootHeightY = true;
                    changed = true;
                }
                if (clips[i].lockRootPositionXZ != true)
                {
                    clips[i].lockRootPositionXZ = true;
                    changed = true;
                }
                if (clips[i].keepOriginalOrientation != true)
                {
                    clips[i].keepOriginalOrientation = true;
                    changed = true;
                }
                if (clips[i].keepOriginalPositionY != true)
                {
                    clips[i].keepOriginalPositionY = true;
                    changed = true;
                }
                if (clips[i].keepOriginalPositionXZ != true)
                {
                    clips[i].keepOriginalPositionXZ = true;
                    changed = true;
                }
            }

            if (changed)
            {
                importer.clipAnimations = clips;
            }
            return changed;
        }

        public static bool IsLoopingClip(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < LoopingClips.Length; i++)
            {
                if (name.IndexOf(LoopingClips[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ApplyMaterialRemaps(ModelImporter importer)
        {
            bool changed = false;
            changed |= Remap(importer, "Material_0", "Jett_Body_URP");
            changed |= Remap(importer, "Board_Topsheet", "Jett_Board_Topsheet_URP");
            changed |= Remap(importer, "Board_Base", "Jett_Board_Base_URP");
            changed |= Remap(importer, "Board_Bindings", "Jett_Board_Bindings_URP");
            changed |= Remap(importer, "Board_CyanAccent", "Jett_Board_CyanAccent_URP");
            changed |= Remap(importer, "Goggles_Frame", "Jett_Goggles_Frame_URP");
            changed |= Remap(importer, "Goggles_MirrorLens", "Jett_Goggles_MirrorLens_URP");
            changed |= Remap(importer, "Goggles_Strap", "Jett_Goggles_Strap_URP");
            return changed;
        }

        private static bool Remap(ModelImporter importer, string sourceName, string materialAsset)
        {
            Material mat = LoadMaterial(materialAsset);
            if (mat == null) return false;

            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceName);
            var existing = importer.GetExternalObjectMap();
            if (existing.TryGetValue(id, out Object current) && current == mat)
            {
                return false;
            }

            importer.AddRemap(id, mat);
            return true;
        }

        private static void ConfigureTexture(string path)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.sRGBTexture != true) { importer.sRGBTexture = true; changed = true; }
            if (importer.mipmapEnabled != true) { importer.mipmapEnabled = true; changed = true; }
            if (importer.maxTextureSize != 1024) { importer.maxTextureSize = 1024; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Compressed)
            {
                importer.textureCompression = TextureImporterCompression.Compressed;
                changed = true;
            }
            if (importer.anisoLevel < 4) { importer.anisoLevel = 4; changed = true; }

            if (changed) importer.SaveAndReimport();
        }

        private static void CreateOrUpdateMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit == null)
            {
                Debug.LogWarning("[Tricky Lines] URP Lit shader not found yet. Materials will be created on the next domain reload.");
                return;
            }

            Texture2D diffuse = LoadDiffuse();
            Texture2D boardBase = LoadBoardBase();

            UpsertLit("Jett_Body_URP", lit, Color.white, 0.05f, 0.38f, diffuse, Color.black);
            UpsertLit("Jett_Board_Topsheet_URP", lit, new Color(0.10f, 0.12f, 0.16f), 0.12f, 0.50f, null, Color.black);
            UpsertLit("Jett_Board_Base_URP", lit, Color.white, 0.08f, 0.58f, boardBase, Color.black);
            UpsertLit("Jett_Board_Bindings_URP", lit, new Color(0.11f, 0.12f, 0.14f), 0.20f, 0.34f, null, Color.black);
            UpsertLit("Jett_Board_CyanAccent_URP", lit, new Color(0.08f, 0.86f, 1f), 0.25f, 0.72f, null, new Color(0.05f, 0.65f, 0.85f) * 1.15f);
            UpsertLit("Jett_Goggles_Frame_URP", lit, new Color(0.10f, 0.11f, 0.14f), 0.40f, 0.64f, null, Color.black);
            UpsertLit("Jett_Goggles_MirrorLens_URP", lit, new Color(0.10f, 0.84f, 0.96f), 1.0f, 0.96f, null, new Color(0.08f, 0.55f, 0.78f) * 1.6f);
            UpsertLit("Jett_Goggles_Strap_URP", lit, new Color(0.07f, 0.08f, 0.10f), 0.05f, 0.26f, null, Color.black);
        }

        private static void UpsertLit(string name, Shader shader, Color color, float metallic, float smoothness, Texture albedo, Color emission)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            }

            EditorUtility.SetDirty(mat);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            if (!string.IsNullOrEmpty(parent))
            {
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }
    }
}
#endif
