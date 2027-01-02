#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace AlpineShred.Editor
{
    /// <summary>
    /// Automatically configures all photoreal PBR textures, OpenGL normal maps,
    /// HDRI panoramic skies, and lightweight scanned rock meshes under Assets/AlpinePhotoreal/.
    /// </summary>
    public class AlpinePhotorealImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/AlpinePhotoreal/"))
                return;

            TextureImporter ti = (TextureImporter)assetImporter;
            string lower = assetPath.ToLowerInvariant();

            if (lower.Contains("/hdri/") && lower.EndsWith(".hdr"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.sRGBTexture = false;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }

            if (lower.Contains("/particles/"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 512;
                return;
            }

            if (lower.Contains("_normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.convertToNormalmap = false;
                ti.sRGBTexture = false;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 1024;
                return;
            }

            if (lower.Contains("_rough") || lower.Contains("_ao") || lower.Contains("_mask"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 1024;
                return;
            }

            // Albedo & RGBA foliage cards
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.wrapMode = (lower.Contains("firbough") || lower.Contains("firtreecard")) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.alphaIsTransparency = (lower.Contains("firbough") || lower.Contains("firtreecard"));
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 8;
            ti.maxTextureSize = 1024;
        }

        private void OnPreprocessModel()
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/AlpinePhotoreal/Models/"))
                return;
            ModelImporter mi = (ModelImporter)assetImporter;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.importAnimation = false;
        }
    }
}
#endif
