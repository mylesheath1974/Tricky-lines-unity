#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TrickyLines.Editor
{
    /// <summary>
    /// Builds five URP Lit team kits from Jett v2's suit atlas.
    /// Dark suit texels take the team color, bright panels take the second color, and skin stays skin
    /// so the pack reads as riders instead of flat tinted mannequins.
    /// </summary>
    public static class RivalTeamMaterialBuilder
    {
        public struct TeamKit
        {
            public string Name;
            public Color Suit;
            public Color Panel;
            public Color Board;
            public Color Accent;
        }

        public static readonly TeamKit[] Pack =
        {
            Kit("Kira", 0xC8102E, 0xF4F7FB, 0xF7FBFF, 0xFF3B5C),
            Kit("Blaze", 0xC6F542, 0x141414, 0x121212, 0xE4FF6A),
            Kit("Vex", 0xFFC233, 0x14224A, 0x101A3A, 0xFFE08A),
            Kit("Nova", 0xFF2E97, 0xF7F7F7, 0xFFF7FB, 0xFF8AC8),
            Kit("Torque", 0x2F6BFF, 0xFF7A18, 0xFF8A2A, 0x8EB6FF)
        };

        private const string Folder = "Assets/Characters/Jett/Materials/Rivals";

        public static void EnsureKits()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Characters/Jett/Materials"))
            {
                JettUrpAssetSetup.EnsureAll();
            }

            if (!AssetDatabase.IsValidFolder(Folder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Characters")) AssetDatabase.CreateFolder("Assets", "Characters");
                if (!AssetDatabase.IsValidFolder("Assets/Characters/Jett")) AssetDatabase.CreateFolder("Assets/Characters", "Jett");
                if (!AssetDatabase.IsValidFolder("Assets/Characters/Jett/Materials")) AssetDatabase.CreateFolder("Assets/Characters/Jett", "Materials");
                AssetDatabase.CreateFolder("Assets/Characters/Jett/Materials", "Rivals");
            }

            Texture2D diffuse = JettUrpAssetSetup.LoadDiffuse();
            Texture2D boardBase = JettUrpAssetSetup.LoadBoardBase();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit == null)
            {
                Debug.LogWarning("[Tricky Lines] URP Lit shader missing. Rival kits will be created on the next domain reload.");
                return;
            }

            for (int i = 0; i < Pack.Length; i++)
            {
                BuildKit(Pack[i], diffuse, boardBase, lit);
            }

            AssetDatabase.SaveAssets();
        }

        public static void Apply(GameObject model, int teamIndex)
        {
            if (model == null || teamIndex < 0 || teamIndex >= Pack.Length) return;
            TeamKit kit = Pack[teamIndex];

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Material[] shared = renderers[r].sharedMaterials;
                Material[] next = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    string key = ((renderers[r].name ?? string.Empty) + " " + (shared[i] != null ? shared[i].name : string.Empty)).ToLowerInvariant();
                    next[i] = LoadSlot(kit.Name, key) ?? shared[i];
                }

                renderers[r].sharedMaterials = next;
            }
        }

        private static void BuildKit(TeamKit kit, Texture2D diffuse, Texture2D boardBase, Shader lit)
        {
            Texture2D suitTex = BuildSuitAlbedo(kit, diffuse);
            Color strap = kit.Panel.maxColorComponent < 0.35f ? kit.Panel : new Color(0.07f, 0.08f, 0.10f, 1f);
            Color frame = Color.Lerp(kit.Suit, new Color(0.08f, 0.09f, 0.11f), 0.72f);

            UpsertLit(kit.Name + "_Suit", lit, Color.white, 0.04f, 0.42f, suitTex, Color.black);
            UpsertLit(kit.Name + "_BoardTopsheet", lit, kit.Board, 0.18f, 0.64f, null, Color.black);
            UpsertLit(kit.Name + "_BoardBase", lit, kit.Board, 0.06f, 0.55f, boardBase, Color.black);
            UpsertLit(kit.Name + "_BoardBindings", lit, strap, 0.16f, 0.32f, null, Color.black);
            UpsertLit(kit.Name + "_BoardAccent", lit, kit.Accent, 0.22f, 0.72f, null, kit.Accent * 1.35f);
            UpsertLit(kit.Name + "_GogglesFrame", lit, frame, 0.35f, 0.6f, null, Color.black);
            UpsertLit(kit.Name + "_GogglesLens", lit, kit.Accent, 0.95f, 0.94f, null, kit.Accent * 1.25f);
            UpsertLit(kit.Name + "_GogglesStrap", lit, strap, 0.04f, 0.24f, null, Color.black);
        }

        private static Material LoadSlot(string kitName, string key)
        {
            string asset = kitName + "_Suit";
            if (key.Contains("mirror") || key.Contains("lens")) asset = kitName + "_GogglesLens";
            else if (key.Contains("strap")) asset = kitName + "_GogglesStrap";
            else if (key.Contains("goggle") || key.Contains("frame")) asset = kitName + "_GogglesFrame";
            else if (key.Contains("base")) asset = kitName + "_BoardBase";
            else if (key.Contains("bind")) asset = kitName + "_BoardBindings";
            else if (key.Contains("cyan") || key.Contains("accent")) asset = kitName + "_BoardAccent";
            else if (key.Contains("board") || key.Contains("topsheet")) asset = kitName + "_BoardTopsheet";
            return AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/{asset}.mat");
        }

        private static Texture2D BuildSuitAlbedo(TeamKit kit, Texture2D source)
        {
            string path = $"{Folder}/{kit.Name}_SuitAlbedo.png";
            Color[] gamma = RecolorSuit(source, kit.Suit, kit.Panel);
            int width = gamma == null ? 4 : Mathf.Max(4, source.width);
            int height = gamma == null ? 4 : Mathf.Max(4, source.height);
            if (gamma == null)
            {
                gamma = new Color[width * height];
                for (int i = 0; i < gamma.Length; i++) gamma[i] = kit.Suit;
            }

            // linear=true stores the gamma bytes we already computed, so the PNG import (sRGB) round-trips cleanly
            // in both Linear and Gamma player settings.
            Texture2D encoded = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            encoded.SetPixels(gamma);
            encoded.Apply(false, false);
            byte[] png = encoded.EncodeToPNG();
            Object.DestroyImmediate(encoded);

            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Color[] RecolorSuit(Texture2D source, Color suit, Color panel)
        {
            if (source == null) return null;

            int width = source.width;
            int height = source.height;
            Color[] working = ReadWorkingPixels(source, out bool linear);
            if (working == null || working.Length != width * height) return null;

            Color[] gammaOut = new Color[working.Length];
            for (int i = 0; i < working.Length; i++)
            {
                Color sample = working[i];
                Color gamma = linear ? ToGamma(sample) : sample;
                Color painted = PaintTexel(gamma, suit, panel);
                gammaOut[i] = painted;
            }

            return gammaOut;
        }

        private static Color[] ReadWorkingPixels(Texture2D source, out bool linear)
        {
            linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            RenderTextureReadWrite rw = linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB;
            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, rw);
            Graphics.Blit(source, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, linear);
            copy.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
            copy.Apply(false, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color[] pixels = copy.GetPixels();
            Object.DestroyImmediate(copy);
            return pixels;
        }

        private static Color PaintTexel(Color gamma, Color suit, Color panel)
        {
            float r = gamma.r;
            float g = gamma.g;
            float b = gamma.b;
            float lum = r * 0.299f + g * 0.587f + b * 0.114f;
            float max = Mathf.Max(r, Mathf.Max(g, b));
            float min = Mathf.Min(r, Mathf.Min(g, b));
            float sat = max - min;

            bool skin = r > g + 0.035f && g > b + 0.01f && lum > 0.28f && lum < 0.93f && sat > 0.045f && sat < 0.52f && r > 0.30f;
            if (skin) return new Color(r, g, b, 1f);

            if (lum > 0.70f && sat < 0.16f)
            {
                float shade = Mathf.Lerp(0.84f, 1f, lum);
                return new Color(panel.r * shade, panel.g * shade, panel.b * shade, 1f);
            }

            float cloth = Mathf.Lerp(0.32f, 1.06f, Mathf.InverseLerp(0.02f, 0.62f, lum));
            return new Color(suit.r * cloth, suit.g * cloth, suit.b * cloth, 1f);
        }

        private static Color ToGamma(Color linear)
        {
            return new Color(
                Mathf.LinearToGammaSpace(linear.r),
                Mathf.LinearToGammaSpace(linear.g),
                Mathf.LinearToGammaSpace(linear.b),
                linear.a);
        }

        private static void UpsertLit(string name, Shader shader, Color color, float metallic, float smoothness, Texture albedo, Color emission)
        {
            string path = $"{Folder}/{name}.mat";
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
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            else
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
            }

            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
        }

        private static TeamKit Kit(string name, int suit, int panel, int board, int accent)
        {
            return new TeamKit
            {
                Name = name,
                Suit = AlpineDaylight.Hex(suit),
                Panel = AlpineDaylight.Hex(panel),
                Board = AlpineDaylight.Hex(board),
                Accent = AlpineDaylight.Hex(accent)
            };
        }
    }
}
#endif
