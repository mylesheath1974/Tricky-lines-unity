using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AlpineShred
{
    public enum AvalancheState
    {
        Off = 0,
        Countdown = 1,
        Chasing = 2,
        Engulfed = 3,
        Escaped = 4
    }

    /// <summary>
    /// SSX-inspired Avalanche Escape race mode:
    /// A towering, churning 3D snow-wall avalanche with soft-disc powder plumes and tumbling
    /// snowballs/ice boulders chases Jett and the rival pack down the full 2,050m downhill mountain.
    /// Automatically isolates itself whenever AutopilotTrickDemo (T) or RagdollDemo (Y) runs.
    /// </summary>
    public class AvalancheChaseDirector : MonoBehaviour
    {
        public static AvalancheChaseDirector Instance { get; private set; }

        [Header("Pacing & Tuning")]
        public float startLeadBehindPlayer = 55f;
        public float countdownSeconds = 2.0f;
        public float baseChaseSpeed = 29.0f;
        public float maxChaseSpeed = 34.0f;
        public float minChaseSpeed = 26.5f;
        public float engulfOffset = 2.5f;

        [Header("Visual Scale")]
        public float wallWidth = 74f;
        public float wallHeight = 26f;

        public AvalancheState State { get; private set; } = AvalancheState.Off;
        public float AvalancheZ { get; private set; } = -60f;
        public float DistanceBehindPlayer { get; private set; } = 55f;
        public float ClosestMargin { get; private set; } = 999f;
        public float RunElapsed { get; private set; }
        public float DistanceCovered { get; private set; }
        public float CountdownRemaining { get; private set; }
        public int RivalsSwallowed { get; private set; }
        public bool IsActiveMode => State != AvalancheState.Off;

        private SnowboardController _player;
        private UberCameraRig _camRig;
        private CourseArtDressing _artDressing;
        private GameObject _waveRoot;
        private Transform[] _rollingLobes;
        private float[] _lobeBaseY;
        private float[] _lobePhase;
        private float[] _lobeSpinSpeed;
        private ParticleSystem _crestPlumes;
        private ParticleSystem _baseSpray;

        private struct RollingBoulder
        {
            public Transform tr;
            public Vector3 pos;
            public Vector3 vel;
            public Vector3 spinAxis;
            public float radius;
            public float life;
            public bool active;
        }
        private RollingBoulder[] _boulders;
        private float _nextBoulderTime;
        private float _playerBoulderCooldown;
        private readonly HashSet<PackRivalAI> _swallowedRivals = new HashSet<PackRivalAI>();

        // Saved scene fog state so exiting Avalanche Mode restores exact daylight look
        private bool _savedFog;
        private bool _origFogEnabled;
        private Color _origFogColor;
        private float _origFogDensity;
        private float _origFogStart;
        private float _origFogEnd;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureExists()
        {
            if (FindAnyObjectByType<AvalancheChaseDirector>() != null) return;
            GameObject go = new GameObject("AvalancheChaseDirector");
            go.AddComponent<AvalancheChaseDirector>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RestoreAtmosphereAndCamera();
        }

        private void Start()
        {
            CaptureOriginalFog();
            EnsureVisualsBuilt();
            SetVisualsActive(false);
            if (FindAnyObjectByType<AvalancheHUD>() == null)
            {
                gameObject.AddComponent<AvalancheHUD>();
            }
        }

        private void CaptureOriginalFog()
        {
            if (_savedFog) return;
            _savedFog = true;
            _origFogEnabled = RenderSettings.fog;
            _origFogColor = RenderSettings.fogColor;
            _origFogDensity = RenderSettings.fogDensity;
            _origFogStart = RenderSettings.fogStartDistance;
            _origFogEnd = RenderSettings.fogEndDistance;
        }

        private void ResolveRefs()
        {
            if (_player == null) _player = FindAnyObjectByType<SnowboardController>();
            if (_camRig == null) _camRig = FindAnyObjectByType<UberCameraRig>();
            if (_artDressing == null) _artDressing = FindAnyObjectByType<CourseArtDressing>();
        }

        public void ToggleAvalancheMode()
        {
            if (State == AvalancheState.Off || State == AvalancheState.Engulfed || State == AvalancheState.Escaped)
            {
                StartAvalancheRun();
            }
            else
            {
                StopAvalancheMode();
            }
        }

        public void StartAvalancheRun()
        {
            if (IsDemoRunning()) return;
            ResolveRefs();
            CaptureOriginalFog();
            EnsureVisualsBuilt();

            _swallowedRivals.Clear();
            RivalsSwallowed = 0;
            ClosestMargin = 999f;
            RunElapsed = 0f;
            DistanceCovered = 0f;
            _playerBoulderCooldown = 0f;
            _nextBoulderTime = Time.time + 1.4f;
            ClearBoulders();

            if (_player != null)
            {
                _player.ResetForAvalancheStart();
            }
            ResetRivalsToSummit();

            float playerZ = _player != null ? _player.transform.position.z : 3f;
            AvalancheZ = playerZ - startLeadBehindPlayer;
            DistanceBehindPlayer = playerZ - AvalancheZ;
            CountdownRemaining = countdownSeconds;
            State = AvalancheState.Countdown;

            SetVisualsActive(true);
            PositionWaveAt(AvalancheZ);
            if (_crestPlumes != null) { _crestPlumes.Clear(); _crestPlumes.Play(); }
            if (_baseSpray != null) { _baseSpray.Clear(); _baseSpray.Play(); }

            if (_camRig != null)
            {
                _camRig.SetAvalancheShake(Vector3.zero, 0f);
                _camRig.SnapToChase();
            }
        }

        public void StopAvalancheMode()
        {
            State = AvalancheState.Off;
            ClearBoulders();
            SetVisualsActive(false);
            RestoreAtmosphereAndCamera();
        }

        private void ResetRivalsToSummit()
        {
            float[] startX = { -7.5f, -3.6f, 3.6f, 7.5f, 0f };
            float[] startZ = { 7f, 10f, 10f, 7f, 14f };
            for (int i = 0; i < PackRivalAI.ActiveRivals.Count; i++)
            {
                PackRivalAI rival = PackRivalAI.ActiveRivals[i];
                if (rival == null) continue;
                float rx = startX[i % startX.Length];
                float rz = startZ[i % startZ.Length];
                float ry = MountainCourse.SampleHeight(rx, rz) + 0.04f;
                Vector3 rp = new Vector3(rx, ry, rz);
                RiderRagdoll rr = rival.GetComponent<RiderRagdoll>();
                if (rr != null) rr.CancelAndReset();
                rival.transform.SetPositionAndRotation(rp, Quaternion.identity);
                Rigidbody rb = rival.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.position = rp;
                    rb.rotation = Quaternion.identity;
                    if (!rb.isKinematic)
                    {
                        MountainCourse.SampleSlopeDerivatives(rx, rz, out _, out float dydz);
                        RiderPhysics.SetVelocity(rb, new Vector3(0f, dydz * 16f, 16f));
                    }
                }
            }
        }

        private void Update()
        {
            // Strict isolation: never interfere with AutopilotTrickDemo (T) or RagdollDemo (Y)
            if (IsDemoRunning())
            {
                if (State != AvalancheState.Off) StopAvalancheMode();
                return;
            }

            if (WasKeyPressed(KeyCode.V))
            {
                ToggleAvalancheMode();
                return;
            }
            if (State != AvalancheState.Off && WasKeyPressed(KeyCode.Backspace))
            {
                StartAvalancheRun();
                return;
            }

            if (State == AvalancheState.Off) return;
            ResolveRefs();
            if (_player == null) return;

            float dt = Time.deltaTime;
            float playerZ = _player.transform.position.z;
            DistanceCovered = Mathf.Clamp(playerZ, 0f, MountainCourse.FinishZ);

            if (State == AvalancheState.Countdown)
            {
                CountdownRemaining -= dt;
                // Wave rumbles forward slowly during the 2s warning beat
                AvalancheZ += 12f * dt;
                DistanceBehindPlayer = playerZ - AvalancheZ;
                PositionWaveAt(AvalancheZ);
                AnimateWaveLobes(dt, 1.0f);
                ApplySensoryEscalation(DistanceBehindPlayer, 0.45f);
                if (CountdownRemaining <= 0f)
                {
                    CountdownRemaining = 0f;
                    State = AvalancheState.Chasing;
                }
                return;
            }

            if (State == AvalancheState.Chasing)
            {
                RunElapsed += dt;
                float gap = playerZ - AvalancheZ;

                // Thrilling, fair rubber-banding:
                // - Far ahead (>85m): surges up to maxChaseSpeed to keep tension high
                // - Mid range (30..85m): rides at lively ~32..35 m/s so carving + kickers/boost builds lead
                // - Close (<22m): eases slightly to ~29.5 m/s so a clutch boost can pull Jett out of danger,
                //   while stalling or crashing lets the wall roar right over him!
                float targetSpeed;
                if (gap > 85f) targetSpeed = maxChaseSpeed;
                else if (gap > 32f) targetSpeed = Mathf.Lerp(baseChaseSpeed, maxChaseSpeed, (gap - 32f) / 53f);
                else if (gap > 16f) targetSpeed = Mathf.Lerp(minChaseSpeed, baseChaseSpeed, (gap - 16f) / 16f);
                else targetSpeed = minChaseSpeed + 1.2f;

                AvalancheZ += targetSpeed * dt;
                DistanceBehindPlayer = playerZ - AvalancheZ;
                if (DistanceBehindPlayer < ClosestMargin) ClosestMargin = Mathf.Max(0f, DistanceBehindPlayer);

                PositionWaveAt(AvalancheZ);
                AnimateWaveLobes(dt, 1.35f);
                UpdateBoulders(dt, playerZ);
                CheckRivalsSwallowed();
                ApplySensoryEscalation(DistanceBehindPlayer, 1.0f);

                // Check Escaped victory (Finish Plaza at z = 2000m)
                if (playerZ >= MountainCourse.FinishZ)
                {
                    State = AvalancheState.Escaped;
                    RestoreAtmosphereAndCamera();
                    if (_artDressing != null && _artDressing.Fireworks != null)
                    {
                        _artDressing.Fireworks.PlayFinishCelebration();
                    }
                    return;
                }

                // Check Engulfed / Buried defeat
                if (AvalancheZ >= playerZ - engulfOffset)
                {
                    TriggerPlayerEngulfed();
                }
                return;
            }

            if (State == AvalancheState.Engulfed)
            {
                // Let the avalanche roll dramatically past the buried rider and settle
                AvalancheZ += 16f * dt;
                DistanceBehindPlayer = playerZ - AvalancheZ;
                PositionWaveAt(AvalancheZ);
                AnimateWaveLobes(dt, 0.85f);
                UpdateBoulders(dt, playerZ);
                ApplySensoryEscalation(4f, 0.35f);
                return;
            }

            if (State == AvalancheState.Escaped)
            {
                // Slow the wave to a halt just short of the finish plaza celebration
                if (AvalancheZ < MountainCourse.FinishZ - 35f)
                {
                    AvalancheZ += 14f * dt;
                    PositionWaveAt(AvalancheZ);
                }
                AnimateWaveLobes(dt, 0.4f);
            }
        }

        private void TriggerPlayerEngulfed()
        {
            State = AvalancheState.Engulfed;
            DistanceBehindPlayer = 0f;
            ClosestMargin = 0f;
            if (_player != null)
            {
                Vector3 impulse = new Vector3(Random.Range(-3.5f, 3.5f), 4.5f, 18f);
                _player.StartRagdoll(RiderCrashType.ObstacleHit, impulse, 28f);
                RiderCrashFx fx = RiderCrashFx.Ensure();
                if (fx != null) fx.Burst(_player.transform.position + Vector3.up * 0.6f, Vector3.forward * 14f, 28f);
            }
        }

        private void CheckRivalsSwallowed()
        {
            for (int i = 0; i < PackRivalAI.ActiveRivals.Count; i++)
            {
                PackRivalAI rival = PackRivalAI.ActiveRivals[i];
                if (rival == null || _swallowedRivals.Contains(rival)) continue;
                if (rival.transform.position.z <= AvalancheZ + 2.5f)
                {
                    _swallowedRivals.Add(rival);
                    RivalsSwallowed++;
                    RiderRagdoll rr = RiderRagdoll.Ensure(rival.gameObject);
                    if (rr != null && !rr.IsActive)
                    {
                        rr.BeginCrash(RiderCrashType.ObstacleHit, new Vector3(Random.Range(-3f, 3f), 3.5f, 15f), 24f);
                    }
                    RiderCrashFx fx = RiderCrashFx.Ensure();
                    if (fx != null) fx.Burst(rival.transform.position + Vector3.up * 0.5f, Vector3.forward * 12f, 18f);
                }
            }
        }

        private void ApplySensoryEscalation(float distance, float intensityMul)
        {
            // Proximity 0 at >= 68m, 1 at <= 10m
            float prox = Mathf.Clamp01(1f - (distance - 10f) / 58f) * intensityMul;

            if (_camRig != null)
            {
                if (prox > 0.01f)
                {
                    float t = Time.unscaledTime;
                    float amp = prox * prox * 0.28f;
                    float sx = (Mathf.PerlinNoise(t * 24f, 1.3f) - 0.5f) * 2f * amp;
                    float sy = (Mathf.PerlinNoise(2.7f, t * 28f) - 0.5f) * 2f * amp * 0.85f;
                    float roll = (Mathf.PerlinNoise(t * 19f, 9.1f) - 0.5f) * 2f * prox * prox * 2.2f;
                    _camRig.SetAvalancheShake(new Vector3(sx, sy, 0f), roll);
                }
                else
                {
                    _camRig.SetAvalancheShake(Vector3.zero, 0f);
                }
            }

            // Subtle cool white-blue snow mist tightening when wave is < 38m behind Jett
            float mist = Mathf.Clamp01(1f - (distance - 8f) / 30f) * intensityMul;
            if (mist > 0.01f)
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = Color.Lerp(_origFogColor, new Color(0.84f, 0.92f, 0.99f, 1f), mist * 0.65f);
                RenderSettings.fogDensity = Mathf.Lerp(_origFogDensity, Mathf.Max(_origFogDensity, 0.0068f), mist);
                RenderSettings.fogStartDistance = Mathf.Lerp(_origFogStart, 22f, mist);
                RenderSettings.fogEndDistance = Mathf.Lerp(_origFogEnd, 145f, mist);
            }
            else if (_savedFog)
            {
                RenderSettings.fog = _origFogEnabled;
                RenderSettings.fogColor = _origFogColor;
                RenderSettings.fogDensity = _origFogDensity;
                RenderSettings.fogStartDistance = _origFogStart;
                RenderSettings.fogEndDistance = _origFogEnd;
            }
        }

        private void RestoreAtmosphereAndCamera()
        {
            if (_camRig != null) _camRig.SetAvalancheShake(Vector3.zero, 0f);
            if (_savedFog)
            {
                RenderSettings.fog = _origFogEnabled;
                RenderSettings.fogColor = _origFogColor;
                RenderSettings.fogDensity = _origFogDensity;
                RenderSettings.fogStartDistance = _origFogStart;
                RenderSettings.fogEndDistance = _origFogEnd;
            }
        }

        // ============================================================ 3D ROLLING SNOW-WALL VISUALS
        private void EnsureVisualsBuilt()
        {
            if (_waveRoot != null) return;

            _waveRoot = new GameObject("AvalancheWaveFront");
            _waveRoot.transform.SetParent(transform, false);

            Material brightSnow = CreateAvalancheMat("AvalancheBrightSnowMat", new Color(0.96f, 0.98f, 1.0f), new Color(0.14f, 0.22f, 0.30f), 0.28f);
            Material shadowSnow = CreateAvalancheMat("AvalancheShadowSnowMat", new Color(0.76f, 0.88f, 0.98f), new Color(0.08f, 0.16f, 0.26f), 0.32f);
            Material glacialIce = CreateAvalancheMat("AvalancheBoulderIceMat", new Color(0.36f, 0.78f, 0.98f), new Color(0.06f, 0.22f, 0.36f), 0.65f);

            Mesh lobeMeshA = BuildOrganicSnowLobeMesh(18, 12, 137);
            Mesh lobeMeshB = BuildOrganicSnowLobeMesh(16, 10, 293);

            // Layered volumetric snow-cloud billboards (replaces faceted icosphere front!)
            Material cloudBright = CreateVolumetricCloudMat("AvalancheCloudBrightMat", new Color(0.95f, 0.97f, 1.0f, 0.92f));
            Material cloudShadow = CreateVolumetricCloudMat("AvalancheCloudShadowMat", new Color(0.66f, 0.78f, 0.91f, 0.94f));
            Material cloudDeep   = CreateVolumetricCloudMat("AvalancheCloudDeepMat",   new Color(0.48f, 0.61f, 0.79f, 0.96f));
            Mesh cloudQuad = BuildVolumetricCloudBillboardMesh();

            var lobes = new List<Transform>();
            var baseYs = new List<float>();
            var phases = new List<float>();
            var spins = new List<float>();

            for (int i = 0; i < 8; i++)
            {
                float u = (i / 7f) * 2f - 1f;
                float lx = u * (wallWidth * 0.48f);
                float sz = Mathf.Lerp(23f, 29f, 1f - Mathf.Abs(u) * 0.3f);
                float ly = Mathf.Lerp(10f, 14.5f, 1f - Mathf.Abs(u) * 0.3f);
                Transform tr = CreateCloudBillow($"CloudBack_{i}", cloudQuad, cloudDeep,
                    new Vector3(lx, ly, -6.5f - Mathf.Abs(u) * 3.5f), new Vector3(sz * 1.28f, sz, 1f));
                lobes.Add(tr); baseYs.Add(ly); phases.Add(i * 0.9f); spins.Add((i % 2 == 0 ? 1f : -1f) * 12f);
            }
            for (int i = 0; i < 10; i++)
            {
                float u = (i / 9f) * 2f - 1f;
                float lx = u * (wallWidth * 0.47f);
                float sz = Mathf.Lerp(14f, 19.5f, 1f - Mathf.Abs(u) * 0.35f);
                float ly = sz * 0.36f;
                Transform tr = CreateCloudBillow($"CloudBase_{i}", cloudQuad, (i % 2 == 0) ? cloudShadow : cloudBright,
                    new Vector3(lx, ly, 4.2f - Mathf.Abs(u) * 4.5f), new Vector3(sz * 1.2f, sz * 0.95f, 1f));
                lobes.Add(tr); baseYs.Add(ly); phases.Add(i * 1.3f); spins.Add((i % 2 == 0 ? 1f : -1f) * 26f);
            }
            for (int i = 0; i < 10; i++)
            {
                float u = (i / 9f) * 2f - 1f;
                float lx = u * (wallWidth * 0.44f);
                float sz = Mathf.Lerp(15.5f, 22.5f, 1f - Mathf.Abs(u) * 0.3f);
                float ly = Mathf.Lerp(10.5f, 15.8f, 1f - Mathf.Abs(u) * 0.3f);
                Transform tr = CreateCloudBillow($"CloudCrest_{i}", cloudQuad, cloudBright,
                    new Vector3(lx, ly, 1.4f - Mathf.Abs(u) * 4.0f), new Vector3(sz * 1.15f, sz, 1f));
                lobes.Add(tr); baseYs.Add(ly); phases.Add(i * 1.7f + 0.6f); spins.Add((i % 2 == 0 ? 1f : -1f) * 20f);
            }
            for (int i = 0; i < 8; i++)
            {
                float u = (i / 7f) * 2f - 1f;
                float lx = u * (wallWidth * 0.36f);
                float sz = Mathf.Lerp(16.5f, 23.5f, 1f - Mathf.Abs(u) * 0.3f);
                float ly = Mathf.Lerp(17.5f, 23.5f, 1f - Mathf.Abs(u) * 0.35f);
                Transform tr = CreateCloudBillow($"CloudSummit_{i}", cloudQuad, (i % 3 == 0) ? cloudShadow : cloudBright,
                    new Vector3(lx, ly, -2.5f - Mathf.Abs(u) * 3.5f), new Vector3(sz * 1.2f, sz, 1f));
                lobes.Add(tr); baseYs.Add(ly); phases.Add(i * 2.1f + 1.1f); spins.Add((i % 2 == 0 ? 1f : -1f) * 15f);
            }

            _rollingLobes = lobes.ToArray();
            _lobeBaseY = baseYs.ToArray();
            _lobePhase = phases.ToArray();
            _lobeSpinSpeed = spins.ToArray();

            // Soft-disc snow powder plumes (reusing RiderCrashFx.SharedSprayMaterial -> zero opaque squares!)
            _crestPlumes = CreateAvalancheParticles("AvalancheCrestPlumes",
                new Vector3(0f, wallHeight * 0.62f, 4.0f),
                new Vector3(wallWidth * 0.92f, 10.0f, 11f),
                rateOverTime: 165f,
                maxParticles: 280,
                minSize: 7.5f,
                maxSize: 14.5f,
                minLifetime: 1.25f,
                maxLifetime: 2.1f,
                minSpeed: 6.5f,
                maxSpeed: 14.0f,
                alpha: 0.78f);

            _baseSpray = CreateAvalancheParticles("AvalancheBaseSpray",
                new Vector3(0f, 3.8f, 9.5f),
                new Vector3(wallWidth * 0.95f, 4.5f, 7.5f),
                rateOverTime: 85f,
                maxParticles: 140,
                minSize: 3.8f,
                maxSize: 8.2f,
                minLifetime: 0.75f,
                maxLifetime: 1.45f,
                minSpeed: 9.5f,
                maxSpeed: 18.5f,
                alpha: 0.82f);

            // Pool of 10 rolling snowballs & glacial ice boulders
            _boulders = new RollingBoulder[10];
            GameObject boulderParent = new GameObject("AvalancheBoulders");
            boulderParent.transform.SetParent(transform, false);
            for (int i = 0; i < _boulders.Length; i++)
            {
                bool ice = (i % 3 == 0);
                GameObject b = new GameObject(ice ? $"IceBoulder_{i}" : $"RollingSnowball_{i}");
                b.transform.SetParent(boulderParent.transform, false);
                MeshFilter mf = b.AddComponent<MeshFilter>();
                mf.sharedMesh = ice ? lobeMeshB : lobeMeshA;
                MeshRenderer mr = b.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ice ? glacialIce : brightSnow;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                b.SetActive(false);
                _boulders[i] = new RollingBoulder { tr = b.transform, active = false };
            }
        }

        private Material CreateVolumetricCloudMat(string name, Color tint)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            Material mat = new Material(sh) { name = name };
            Texture2D puff = Resources.Load<Texture2D>("VolumetricSnowPuff");
            if (puff != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", puff);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", puff);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        private Mesh BuildVolumetricCloudBillboardMesh()
        {
            Mesh m = new Mesh { name = "AvalancheCloudQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private Transform CreateCloudBillow(string name, Mesh quad, Material mat, Vector3 localPos, Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_waveRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            go.transform.localScale = localScale;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quad;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        private Transform CreateLobe(string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_waveRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go.transform;
        }

        private ParticleSystem CreateAvalancheParticles(
            string name, Vector3 localPos, Vector3 boxSize,
            float rateOverTime, int maxParticles, float minSize, float maxSize,
            float minLifetime, float maxLifetime, float minSpeed, float maxSpeed, float alpha)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_waveRoot.transform, false);
            go.transform.localPosition = localPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLifetime, maxLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.98f, 1.0f, alpha),
                new Color(0.80f, 0.91f, 0.99f, alpha * 0.85f));
            main.gravityModifier = 0.25f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rateOverTime;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.86f, 0.94f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.75f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.55f));

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = RiderCrashFx.SharedSprayMaterial();

            return ps;
        }

        private void PositionWaveAt(float z)
        {
            if (_waveRoot == null) return;
            float cx = MountainCourse.GetMainCenterX(z);
            float cy = MountainCourse.SampleHeight(cx, z);
            MountainCourse.SampleSlopeDerivatives(cx, z, out _, out float dydz);
            float slopePitch = -Mathf.Atan(dydz) * Mathf.Rad2Deg;
            _waveRoot.transform.position = new Vector3(cx, cy - 1.2f, z);
            _waveRoot.transform.rotation = Quaternion.Euler(slopePitch * 0.75f, 0f, 0f);
        }

        private void AnimateWaveLobes(float dt, float speedMul)
        {
            if (_rollingLobes == null) return;
            float t = Time.time;
            for (int i = 0; i < _rollingLobes.Length; i++)
            {
                Transform tr = _rollingLobes[i];
                if (tr == null) continue;
                tr.Rotate(Vector3.forward, _lobeSpinSpeed[i] * speedMul * dt, Space.Self);
                Vector3 lp = tr.localPosition;
                lp.y = _lobeBaseY[i] + Mathf.Sin(t * 3.8f + _lobePhase[i]) * 1.15f;
                tr.localPosition = lp;
            }
        }

        private void UpdateBoulders(float dt, float playerZ)
        {
            if (_boulders == null) return;
            if (_playerBoulderCooldown > 0f) _playerBoulderCooldown -= dt;

            if (Time.time >= _nextBoulderTime && State == AvalancheState.Chasing)
            {
                _nextBoulderTime = Time.time + Random.Range(0.55f, 1.05f);
                SpawnBoulder();
            }

            Vector3 playerPos = _player != null ? _player.transform.position : Vector3.zero;
            for (int i = 0; i < _boulders.Length; i++)
            {
                if (!_boulders[i].active) continue;
                RollingBoulder b = _boulders[i];
                b.life -= dt;
                b.vel.y -= 26f * dt;
                b.pos += b.vel * dt;

                float surfY = MountainCourse.SampleHeight(b.pos.x, b.pos.z);
                if (b.pos.y < surfY + b.radius * 0.75f)
                {
                    b.pos.y = surfY + b.radius * 0.75f;
                    b.vel.y = Mathf.Clamp(Mathf.Abs(b.vel.y) * 0.52f + 2.5f, 2.5f, 9.5f);
                }

                b.tr.position = b.pos;
                b.tr.Rotate(b.spinAxis, 340f * dt, Space.Self);

                // Direct hit check against Jett (fair radius, generous cooldown)
                if (_player != null && _playerBoulderCooldown <= 0f && State == AvalancheState.Chasing)
                {
                    float hitDist = b.radius + 0.75f;
                    if ((b.pos - (playerPos + Vector3.up * 0.9f)).sqrMagnitude < hitDist * hitDist)
                    {
                        _playerBoulderCooldown = 4.0f;
                        if (DistanceBehindPlayer > 28f)
                        {
                            _player.StartRagdoll(RiderCrashType.ObstacleHit, b.vel * 0.30f + Vector3.up * 2.5f, 15f);
                        }
                        else
                        {
                            RiderCrashFx fx = RiderCrashFx.Ensure();
                            if (fx != null) fx.Burst(playerPos + Vector3.up * 0.8f, Vector3.forward * 8f, 14f);
                        }
                        b.active = false;
                        b.tr.gameObject.SetActive(false);
                        _boulders[i] = b;
                        continue;
                    }
                }

                if (b.life <= 0f || b.pos.z > MountainCourse.CourseLength + 20f || b.pos.z < AvalancheZ - 15f)
                {
                    b.active = false;
                    b.tr.gameObject.SetActive(false);
                }
                _boulders[i] = b;
            }
        }

        private void SpawnBoulder()
        {
            for (int i = 0; i < _boulders.Length; i++)
            {
                if (_boulders[i].active) continue;
                float spawnZ = AvalancheZ + Random.Range(7f, 16f);
                float cx = MountainCourse.GetMainCenterX(spawnZ);
                float hw = MountainCourse.GetMainHalfWidth(spawnZ);
                float spawnX = cx + Random.Range(-hw * 0.85f, hw * 0.85f);
                float spawnY = MountainCourse.SampleHeight(spawnX, spawnZ) + Random.Range(2.5f, 7.5f);
                float radius = Random.Range(1.05f, 2.05f);

                RollingBoulder b = _boulders[i];
                b.active = true;
                b.radius = radius;
                b.life = Random.Range(4.2f, 6.5f);
                b.pos = new Vector3(spawnX, spawnY, spawnZ);
                b.vel = new Vector3(Random.Range(-3.5f, 3.5f), Random.Range(3f, 8f), Random.Range(42f, 54f));
                b.spinAxis = Random.onUnitSphere;
                b.tr.position = b.pos;
                b.tr.localScale = Vector3.one * (radius * 1.9f);
                b.tr.gameObject.SetActive(true);
                _boulders[i] = b;
                return;
            }
        }

        private void ClearBoulders()
        {
            if (_boulders == null) return;
            for (int i = 0; i < _boulders.Length; i++)
            {
                _boulders[i].active = false;
                if (_boulders[i].tr != null) _boulders[i].tr.gameObject.SetActive(false);
            }
        }

        private void SetVisualsActive(bool active)
        {
            if (_waveRoot != null) _waveRoot.SetActive(active);
        }

        private static Material CreateAvalancheMat(string name, Color baseColor, Color emission, float smoothness)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            Material m = new Material(s) { name = name };
            m.color = baseColor;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }

        private static Mesh BuildOrganicSnowLobeMesh(int segLon, int segLat, int seed)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            var ringGrid = new Vector3[segLat + 1, segLon + 1];

            for (int lat = 0; lat <= segLat; lat++)
            {
                float v = lat / (float)segLat;
                float phi = v * Mathf.PI;
                for (int lon = 0; lon <= segLon; lon++)
                {
                    float u = lon / (float)segLon;
                    float theta = u * Mathf.PI * 2f;
                    float nx = Mathf.Sin(phi) * Mathf.Cos(theta);
                    float ny = Mathf.Cos(phi);
                    float nz = Mathf.Sin(phi) * Mathf.Sin(theta);
                    float n1 = Mathf.Sin(theta * 3f + seed) * Mathf.Cos(phi * 2f + seed * 0.3f) * 0.14f;
                    float n2 = Mathf.Cos(theta * 5f - phi * 4f + seed * 0.7f) * 0.08f;
                    float r = 0.5f * (1f + n1 + n2);
                    ringGrid[lat, lon] = new Vector3(nx * r, ny * r, nz * r);
                }
            }

            for (int lat = 0; lat < segLat; lat++)
            {
                for (int lon = 0; lon < segLon; lon++)
                {
                    Vector3 a = ringGrid[lat, lon];
                    Vector3 b = ringGrid[lat + 1, lon];
                    Vector3 c = ringGrid[lat + 1, lon + 1];
                    Vector3 d = ringGrid[lat, lon + 1];
                    AddTri(verts, norms, tris, a, c, b);
                    AddTri(verts, norms, tris, a, d, c);
                }
            }

            Mesh m = new Mesh { name = "AvalancheSnowLobe" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void AddTri(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 norm = Vector3.Cross(b - a, c - a);
            if (norm.sqrMagnitude < 1e-8f) return;
            norm.Normalize();
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(norm); n.Add(norm); n.Add(norm);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        private static bool IsDemoRunning()
        {
            return TrickHelpOverlay.DemoRunning || RagdollDemo.IsRunning;
        }

        private static bool WasKeyPressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (key == KeyCode.V && Keyboard.current.vKey.wasPressedThisFrame) return true;
                if (key == KeyCode.Backspace && Keyboard.current.backspaceKey.wasPressedThisFrame) return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(key)) return true;
#endif
            return false;
        }
    }
}
