using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Pooled snow bursts and a slide plume. No per-frame allocations after startup.
    /// </summary>
    public class RiderCrashFx : MonoBehaviour
    {
        private const int BurstCount = 6;
        private readonly ParticleSystem[] _bursts = new ParticleSystem[BurstCount];
        private ParticleSystem _plume;
        private int _nextBurst;
        private Transform _follow;
        private bool _sliding;

        public static RiderCrashFx Ensure()
        {
            RiderCrashFx fx = FindObjectOfType<RiderCrashFx>();
            if (fx != null) return fx;
            GameObject go = new GameObject("RiderCrashFx");
            DontDestroyOnLoad(go);
            return go.AddComponent<RiderCrashFx>();
        }

        private void Awake()
        {
            for (int i = 0; i < BurstCount; i++)
            {
                _bursts[i] = CreateSystem("CrashBurst_" + i, 28, 0.45f, 3.2f);
            }
            _plume = CreateSystem("CrashPlume", 48, 0.7f, 1.4f);
            ParticleSystem.EmissionModule emission = _plume.emission;
            emission.rateOverTime = 0f;
        }

        public void Burst(Vector3 point, float impulse)
        {
            ParticleSystem ps = _bursts[_nextBurst];
            _nextBurst = (_nextBurst + 1) % BurstCount;
            if (ps == null) return;
            ps.transform.position = point;
            int count = Mathf.Clamp(Mathf.RoundToInt(6f + impulse * 1.6f), 6, 28);
            ps.Emit(count);
        }

        public void SetSlide(Transform follow, bool sliding)
        {
            _follow = follow;
            _sliding = sliding;
            if (_plume == null) return;
            ParticleSystem.EmissionModule emission = _plume.emission;
            emission.rateOverTime = sliding ? 36f : 0f;
        }

        private void LateUpdate()
        {
            if (!_sliding || _follow == null || _plume == null) return;
            _plume.transform.position = _follow.position + Vector3.up * 0.08f;
        }

        private static ParticleSystem CreateSystem(string name, int max, float life, float speed)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(null, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = 0.28f;
            main.startColor = new Color(0.94f, 0.97f, 1f, 0.85f);
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.6f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.25f;
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                Material mat = new Material(shader);
                mat.mainTexture = SoftDisc();
                renderer.sharedMaterial = mat;
            }
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play(true);
            return ps;
        }

        private static Texture2D _softDisc;

        private static Texture2D SoftDisc()
        {
            if (_softDisc != null) return _softDisc;
            const int size = 32;
            _softDisc = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _softDisc.wrapMode = TextureWrapMode.Clamp;
            float mid = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - mid) / mid;
                    float dy = (y - mid) / mid;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a *= a;
                    _softDisc.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _softDisc.Apply(false, true);
            return _softDisc;
        }
    }
}
