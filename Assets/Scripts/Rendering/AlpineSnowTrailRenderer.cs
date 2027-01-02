using UnityEngine;

namespace AlpineShred.Rendering
{
    /// <summary>
    /// Real-time world-space snowboard carve trail & denser volumetric carve spray plume.
    /// Stamps Jett's board path into a lightweight 256x256 sliding-window Texture2D bound to
    /// TrickySnowURP (_SnowTrailTex, _SnowTrailCenter, _SnowTrailSize). Works on macOS, iOS & Android.
    /// </summary>
    public class AlpineSnowTrailRenderer : MonoBehaviour
    {
        private const int TexSize = 256;
        private const float WorldSpan = 48f; // 48m x 48m around rider (~18.7cm/texel)

        private static readonly int TrailTexId = Shader.PropertyToID("_SnowTrailTex");
        private static readonly int TrailCenterId = Shader.PropertyToID("_SnowTrailCenter");
        private static readonly int TrailSizeId = Shader.PropertyToID("_SnowTrailSize");

        private SnowboardController _rider;
        private Texture2D _trailTex;
        private Color32[] _pixels;
        private Vector2 _centerXZ;
        private Vector3 _lastStampPos;
        private Vector3 _prevFramePos;
        private bool _hasLastPos;
        private float _fadeAccum;
        private ParticleSystem _carveSpray;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttach()
        {
            if (FindAnyObjectByType<AlpineSnowTrailRenderer>() != null) return;
            SnowboardController sc = FindAnyObjectByType<SnowboardController>();
            if (sc == null) return;
            GameObject go = new GameObject("AlpineSnowTrailRenderer");
            go.AddComponent<AlpineSnowTrailRenderer>();
        }

        private void Awake()
        {
            _rider = FindAnyObjectByType<SnowboardController>();
            _trailTex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, true);
            _trailTex.wrapMode = TextureWrapMode.Clamp;
            _trailTex.filterMode = FilterMode.Bilinear;
            _pixels = new Color32[TexSize * TexSize];
            ClearPixels();
            _trailTex.SetPixels32(_pixels);
            _trailTex.Apply(false, false);

            if (_rider != null)
            {
                _centerXZ = new Vector2(_rider.transform.position.x, _rider.transform.position.z);
                BuildCarveSpray(_rider.transform);
            }
            PushGlobals();
        }

        private void OnDestroy()
        {
            Shader.SetGlobalTexture(TrailTexId, Texture2D.blackTexture);
            if (_trailTex != null) Destroy(_trailTex);
        }

        private void ClearPixels()
        {
            Color32 zero = new Color32(0, 0, 0, 0);
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = zero;
        }

        private void BuildCarveSpray(Transform riderRoot)
        {
            GameObject psGo = new GameObject("PhotorealCarveSpray");
            psGo.transform.SetParent(riderRoot, false);
            psGo.transform.localPosition = new Vector3(0f, 0.15f, -0.35f);
            _carveSpray = psGo.AddComponent<ParticleSystem>();

            var main = _carveSpray.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.97f, 1.0f, 0.62f),
                new Color(0.78f, 0.87f, 0.96f, 0.48f));
            main.gravityModifier = 0.55f;

            var em = _carveSpray.emission;
            em.enabled = true;
            em.rateOverTime = 0f;

            var shape = _carveSpray.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.35f;

            var col = _carveSpray.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.84f, 0.91f, 0.98f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.82f, 0.16f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var size = _carveSpray.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.85f));

            var psr = _carveSpray.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = RiderCrashFx.SharedSprayMaterial();
        }

        private void LateUpdate()
        {
            if (_rider == null)
            {
                _rider = FindAnyObjectByType<SnowboardController>();
                if (_rider == null) return;
                _centerXZ = new Vector2(_rider.transform.position.x, _rider.transform.position.z);
                BuildCarveSpray(_rider.transform);
            }

            Vector3 pos = _rider.transform.position;
            float speed = _hasLastPos ? Vector3.Distance(pos, _prevFramePos) / Mathf.Max(0.001f, Time.deltaTime) : 0f;
            _prevFramePos = pos;
            bool grounded = _rider.IsGrounded;

            // Shift sliding window when rider moves > 10m from center (keeps track behind rider!)
            Vector2 desiredCenter = new Vector2(pos.x, pos.z - 6f);
            Vector2 delta = desiredCenter - _centerXZ;
            float texelWorld = WorldSpan / TexSize;
            int shiftX = Mathf.RoundToInt(delta.x / texelWorld);
            int shiftZ = Mathf.RoundToInt(delta.y / texelWorld);
            bool dirty = false;

            if (Mathf.Abs(shiftX) >= 16 || Mathf.Abs(shiftZ) >= 16)
            {
                ShiftPixels(shiftX, shiftZ);
                _centerXZ.x += shiftX * texelWorld;
                _centerXZ.y += shiftZ * texelWorld;
                dirty = true;
            }

            // Gentle decay so tracks soften naturally over time
            _fadeAccum += Time.deltaTime;
            if (_fadeAccum >= 0.35f)
            {
                _fadeAccum = 0f;
                for (int i = 0; i < _pixels.Length; i++)
                {
                    if (_pixels[i].r > 0) _pixels[i].r = (byte)Mathf.Max(0, _pixels[i].r - 2);
                    if (_pixels[i].g > 0) _pixels[i].g = (byte)Mathf.Max(0, _pixels[i].g - 2);
                }
                dirty = true;
            }

            // Stamp board carve trench along path when grounded
            if (grounded && speed > 1.2f)
            {
                if (!_hasLastPos || Vector3.Distance(_lastStampPos, pos) > 12f)
                {
                    _lastStampPos = pos;
                    _hasLastPos = true;
                }

                float dist = Vector3.Distance(_lastStampPos, pos);
                int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 0.22f), 1, 14);
                float carveStrength = Mathf.Clamp01(0.45f + speed * 0.025f);
                for (int s = 1; s <= steps; s++)
                {
                    Vector3 p = Vector3.Lerp(_lastStampPos, pos, s / (float)steps);
                    StampPoint(p.x, p.z, carveStrength);
                }
                _lastStampPos = pos;
                dirty = true;
            }
            else
            {
                _hasLastPos = false;
            }

            if (dirty)
            {
                _trailTex.SetPixels32(_pixels);
                _trailTex.Apply(false, false);
                PushGlobals();
            }

            // Denser volumetric snow spray plume on fast riding & carving
            if (_carveSpray != null)
            {
                var em = _carveSpray.emission;
                if (grounded && speed > 5.5f)
                {
                    float lateral = Mathf.Abs(Input.GetAxisRaw("Horizontal"));
                    float rate = Mathf.Lerp(14f, 62f, Mathf.Clamp01((speed - 5f) / 26f)) * (1f + lateral * 0.95f);
                    em.rateOverTime = rate;
                }
                else
                {
                    em.rateOverTime = 0f;
                }
            }
        }

        private void ShiftPixels(int shiftX, int shiftZ)
        {
            Color32[] next = new Color32[TexSize * TexSize];
            for (int y = 0; y < TexSize; y++)
            {
                int sy = y + shiftZ;
                if (sy < 0 || sy >= TexSize) continue;
                int dstRow = y * TexSize;
                int srcRow = sy * TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    int sx = x + shiftX;
                    if (sx < 0 || sx >= TexSize) continue;
                    next[dstRow + x] = _pixels[srcRow + sx];
                }
            }
            _pixels = next;
        }

        private void StampPoint(float wx, float wz, float strength)
        {
            float u = (wx - _centerXZ.x) / WorldSpan + 0.5f;
            float v = (wz - _centerXZ.y) / WorldSpan + 0.5f;
            int cx = Mathf.RoundToInt(u * (TexSize - 1));
            int cy = Mathf.RoundToInt(v * (TexSize - 1));
            const int radius = 4;
            for (int dy = -radius; dy <= radius; dy++)
            {
                int py = cy + dy;
                if (py < 1 || py >= TexSize - 1) continue;
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int px = cx + dx;
                    if (px < 1 || px >= TexSize - 1) continue;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > radius) continue;
                    int idx = py * TexSize + px;
                    // Inner trench (R) + outer raised snow berm (G)
                    float trench = Mathf.Clamp01(1f - r / 2.6f) * strength;
                    float berm = Mathf.Clamp01(1f - Mathf.Abs(r - 2.9f) / 1.4f) * strength * 0.85f;
                    byte nr = (byte)Mathf.Clamp(Mathf.RoundToInt(trench * 255f), 0, 255);
                    byte ng = (byte)Mathf.Clamp(Mathf.RoundToInt(berm * 255f), 0, 255);
                    if (nr > _pixels[idx].r) _pixels[idx].r = nr;
                    if (ng > _pixels[idx].g) _pixels[idx].g = ng;
                    _pixels[idx].a = 255;
                }
            }
        }

        private void PushGlobals()
        {
            Shader.SetGlobalTexture(TrailTexId, _trailTex);
            Shader.SetGlobalVector(TrailCenterId, new Vector4(_centerXZ.x, _centerXZ.y, 0f, 0f));
            Shader.SetGlobalFloat(TrailSizeId, WorldSpan);
        }
    }
}
