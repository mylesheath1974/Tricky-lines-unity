using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Runtime safety net: remaps Jett v2 renderer slots onto URP Lit materials
    /// so the rider never shows pink/missing shaders on device.
    /// </summary>
    public class JettUrpMaterialBinder : MonoBehaviour
    {
        public Texture bodyDiffuse;
        public Texture boardBase;

        private void Awake()
        {
            Apply(gameObject, bodyDiffuse, boardBase);
        }

        public static void Apply(GameObject root, Texture bodyDiffuse, Texture boardBase)
        {
            if (root == null) return;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit == null) return;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                Material[] shared = renderer.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                Material[] next = new Material[shared.Length];
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material src = shared[i];
                    string key = BuildKey(renderer.name, src != null ? src.name : string.Empty);
                    if (src != null && src.shader != null && src.shader.name.Contains("Universal Render Pipeline"))
                    {
                        next[i] = src;
                        continue;
                    }

                    next[i] = CreateLitForSlot(lit, key, bodyDiffuse, boardBase);
                    changed = true;
                }

                if (changed) renderer.sharedMaterials = next;
            }
        }

        private static string BuildKey(string rendererName, string materialName)
        {
            return ((rendererName ?? string.Empty) + " " + (materialName ?? string.Empty)).ToLowerInvariant();
        }

        private static Material CreateLitForSlot(Shader lit, string key, Texture bodyDiffuse, Texture boardBase)
        {
            Material mat = new Material(lit);

            if (key.Contains("goggle") && (key.Contains("mirror") || key.Contains("lens")))
            {
                SetColor(mat, new Color(0.12f, 0.82f, 0.95f, 1f));
                SetFloat(mat, "_Metallic", 1f);
                SetFloat(mat, "_Smoothness", 0.96f);
                EnableEmission(mat, new Color(0.08f, 0.55f, 0.75f) * 1.4f);
                mat.name = "Jett_Goggles_MirrorLens_URP";
            }
            else if (key.Contains("goggle") && key.Contains("strap"))
            {
                SetColor(mat, new Color(0.08f, 0.09f, 0.11f, 1f));
                SetFloat(mat, "_Smoothness", 0.28f);
                mat.name = "Jett_Goggles_Strap_URP";
            }
            else if (key.Contains("goggle"))
            {
                SetColor(mat, new Color(0.12f, 0.13f, 0.16f, 1f));
                SetFloat(mat, "_Metallic", 0.35f);
                SetFloat(mat, "_Smoothness", 0.62f);
                mat.name = "Jett_Goggles_Frame_URP";
            }
            else if (key.Contains("board") && (key.Contains("base") || key.Contains("underside")))
            {
                SetColor(mat, Color.white);
                SetTexture(mat, boardBase);
                SetFloat(mat, "_Smoothness", 0.55f);
                mat.name = "Jett_Board_Base_URP";
            }
            else if (key.Contains("board") && key.Contains("bind"))
            {
                SetColor(mat, new Color(0.12f, 0.13f, 0.15f, 1f));
                SetFloat(mat, "_Smoothness", 0.35f);
                mat.name = "Jett_Board_Bindings_URP";
            }
            else if (key.Contains("board") && (key.Contains("cyan") || key.Contains("accent")))
            {
                SetColor(mat, new Color(0.08f, 0.86f, 1f, 1f));
                SetFloat(mat, "_Smoothness", 0.7f);
                EnableEmission(mat, new Color(0.05f, 0.7f, 0.9f) * 1.1f);
                mat.name = "Jett_Board_CyanAccent_URP";
            }
            else if (key.Contains("board") || key.Contains("topsheet"))
            {
                SetColor(mat, new Color(0.10f, 0.12f, 0.16f, 1f));
                SetFloat(mat, "_Smoothness", 0.48f);
                mat.name = "Jett_Board_Topsheet_URP";
            }
            else
            {
                SetColor(mat, Color.white);
                SetTexture(mat, bodyDiffuse);
                SetFloat(mat, "_Smoothness", 0.38f);
                mat.name = "Jett_Body_URP";
            }

            return mat;
        }

        private static void SetColor(Material mat, Color color)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
        }

        private static void SetFloat(Material mat, string prop, float value)
        {
            if (mat.HasProperty(prop)) mat.SetFloat(prop, value);
        }

        private static void SetTexture(Material mat, Texture tex)
        {
            if (tex == null) return;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }

        private static void EnableEmission(Material mat, Color emission)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
        }
    }
}
