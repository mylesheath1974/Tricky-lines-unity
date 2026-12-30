#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace AlpineShred.Editor
{
    /// <summary>
    /// Keeps Jett v2 FBX/textures import-clean: Humanoid avatar, looping locomotion clips,
    /// and URP material remaps so the rider never imports with pink Built-in shaders.
    /// </summary>
    public class JettAssetPostprocessor : AssetPostprocessor
    {
        public override uint GetVersion() { return 2; }

        [InitializeOnLoadMethod]
        private static void EnsureReadable()
        {
            EditorApplication.delayCall += () =>
            {
                ModelImporter importer = AssetImporter.GetAtPath("Assets/Characters/Jett/jett_rigged_v2.fbx") as ModelImporter;
                if (importer == null || importer.isReadable) return;
                importer.isReadable = true;
                importer.SaveAndReimport();
            };
        }

        private bool IsJettV2Model => assetPath.Replace("\\", "/").EndsWith("Characters/Jett/jett_rigged_v2.fbx");

        private bool IsJettModel
        {
            get
            {
                string path = assetPath.Replace("\\", "/");
                return path.EndsWith("Characters/Jett/jett_rigged_v2.fbx")
                       || path.EndsWith("Characters/Jett/jett_rigged.fbx")
                       || path.EndsWith("Characters/Jett/jett_board.fbx");
            }
        }
        private bool IsJettTexture =>
            assetPath.Replace("\\", "/").EndsWith("Characters/Jett/jett_diffuse_v2.png") ||
            assetPath.Replace("\\", "/").EndsWith("Characters/Jett/jett_board_base_v2.png");

        private void OnPreprocessModel()
        {
            if (!IsJettModel) return;

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            if (!IsJettV2Model && !assetPath.Replace("\\", "/").EndsWith("Characters/Jett/jett_rigged.fbx"))
            {
                return;
            }

            // RiderPoser samples the visible body mesh for sole and grip contact.
            if (IsJettV2Model) importer.isReadable = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!IsJettModel || root == null) return;

            Camera[] cameras = root.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] == null) continue;
                if (cameras[i].gameObject == root) Object.DestroyImmediate(cameras[i]);
                else Object.DestroyImmediate(cameras[i].gameObject);
            }

            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                if (lights[i].gameObject == root) Object.DestroyImmediate(lights[i]);
                else Object.DestroyImmediate(lights[i].gameObject);
            }

            int removed = 0;
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(transforms[i].gameObject);
            }

            if (removed > 0)
            {
                Debug.Log("[Alpine Shred] Removed " + removed + " missing script(s) from " + assetPath + ".");
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!IsJettV2Model) return;
            JettUrpAssetSetup.ApplyClipLoopSettings((ModelImporter)assetImporter);
        }

        private void OnPreprocessTexture()
        {
            if (!IsJettTexture) return;
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.Compressed;
        }

        private Material OnAssignMaterialModel(Material material, Renderer renderer)
        {
            if (!IsJettV2Model || material == null) return null;

            string key = ((renderer != null ? renderer.name : string.Empty) + " " + material.name).ToLowerInvariant();
            string asset = "Jett_Body_URP";
            if (key.Contains("mirror") || key.Contains("lens")) asset = "Jett_Goggles_MirrorLens_URP";
            else if (key.Contains("strap")) asset = "Jett_Goggles_Strap_URP";
            else if (key.Contains("goggle") || key.Contains("frame")) asset = "Jett_Goggles_Frame_URP";
            else if (key.Contains("base")) asset = "Jett_Board_Base_URP";
            else if (key.Contains("bind")) asset = "Jett_Board_Bindings_URP";
            else if (key.Contains("cyan") || key.Contains("accent")) asset = "Jett_Board_CyanAccent_URP";
            else if (key.Contains("board") || key.Contains("topsheet")) asset = "Jett_Board_Topsheet_URP";

            return JettUrpAssetSetup.LoadMaterial(asset);
        }
    }
}
#endif
