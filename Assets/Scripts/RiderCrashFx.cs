using UnityEngine;
using UnityEngine.Rendering;

namespace AlpineShred
{
    /// <summary>Soft, transparent snow spray shared by every crashing rider.</summary>
    public class RiderCrashFx : MonoBehaviour
    {
        ParticleSystem _ps;
        static RiderCrashFx _instance;
        static Material _sprayMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void SoftenSceneSpray()
        {
            ParticleSystem[] systems = FindObjectsOfType<ParticleSystem>();
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null) continue;
                bool ambient = ps.gameObject.name == "AmbientSnowFX";
                if (!ambient && ps.gameObject.name.IndexOf("SnowSpray", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
                if (renderer == null) continue;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial = SharedSprayMaterial();
                if (ambient) continue;
                // Soft puffs need more size and a cooler tint to read against white snow.
                var main = ps.main;
                main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
                main.startColor = new Color(0.66f, 0.79f, 0.96f, 1f);
                main.maxParticles = 90;
                main.startLifetime = 0.45f;
                main.startSpeed = 2.5f;
                main.gravityModifier = 0.3f;
                ps.transform.localPosition += Vector3.up * 0.15f;
                var inherit = ps.inheritVelocity;
                inherit.enabled = true;
                inherit.mode = ParticleSystemInheritVelocityMode.Initial;
                inherit.curveMultiplier = 0.75f;
                Gradient g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) });
                var col = ps.colorOverLifetime;
                col.enabled = true;
                col.color = g;
            }
        }

        public static RiderCrashFx Ensure()
        {
            if (_instance != null) return _instance;
            _instance = FindObjectOfType<RiderCrashFx>();
            if (_instance != null) return _instance;
            GameObject go = new GameObject("RiderCrashFx");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<RiderCrashFx>();
            return _instance;
        }

        void Awake()
        {
            _ps = gameObject.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.35f;
            main.startSpeed = 0f;
            var em = _ps.emission; em.enabled = false;
            var sh = _ps.shape; sh.enabled = false;
            var col = _ps.colorOverLifetime; col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = _ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));
            var lim = _ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 1.5f; lim.dampen = 0.06f;

            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = SharedSprayMaterial();
            _ps.Play();
        }

        public void Burst(Vector3 point, Vector3 velocity, float strength)
        {
            Emit(point, velocity, Mathf.Clamp(Mathf.RoundToInt(strength), 6, 30), 3.2f);
        }

        public void Spray(Vector3 point, Vector3 velocity, int count) { Emit(point, velocity, count, 1.6f); }

        void Emit(Vector3 point, Vector3 velocity, int count, float spread)
        {
            if (_ps == null) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 o = Random.insideUnitSphere;
                e.position = point + new Vector3(o.x * 0.4f, 0.1f + Mathf.Abs(o.y) * 0.15f, o.z * 0.4f);
                e.velocity = velocity * 0.45f + new Vector3(o.x, Mathf.Abs(o.y) + 0.4f, o.z) * spread;
                e.startSize = Random.Range(0.25f, 0.55f);
                e.startLifetime = Random.Range(0.4f, 0.8f);
                e.startColor = new Color(0.86f, 0.92f, 1f, Random.Range(0.25f, 0.45f));
                _ps.Emit(e, 1);
            }
        }

        static Material SharedSprayMaterial()
        {
            if (_sprayMaterial == null) _sprayMaterial = MakeMaterial();
            return _sprayMaterial;
        }

        static Material MakeMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            bool urp = shader != null;
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            Material m = new Material(shader) { name = "CrashSpray" };
            Texture2D tex = SoftDisc();
            m.mainTexture = tex;
            if (urp)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            return m;
        }

        static Texture2D SoftDisc()
        {
            const int n = 64;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            t.Apply(false, true);
            return t;
        }
    }
}
