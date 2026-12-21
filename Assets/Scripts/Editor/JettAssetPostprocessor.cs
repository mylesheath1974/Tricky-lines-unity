#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace TrickyLines.Editor
{
    /// <summary>
    /// Keeps Jett v2 FBX/textures import-clean: Humanoid avatar, looping locomotion clips,
    /// and URP material remaps so the rider never imports with pink Built-in shaders.
    /// </summary>
    public class JettAssetPostprocessor : AssetPostprocessor
    {
        private bool IsJettV2Model => assetPath.Replace("\\", "/").EndsWith("Characters/Jett/jett_rigged_v2.fbx");
        private bool IsJettTexture =>
            assetPath.Replace("\\", "/").EndsWith("Characters/Jett/jett_diffuse_v2.png") ||
            assetPath.Replace("\\", "/").EndsWith("Characters/Jett/jett_board_base_v2.png");

        private void OnPreprocessModel()
        {
            if (!IsJettV2Model) return;

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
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
