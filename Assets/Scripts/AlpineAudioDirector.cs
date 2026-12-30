using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AlpineShred
{
    /// <summary>
    /// SSX-style arcade audio & dynamic soundtrack director.
    /// Drives continuous snow carving, alpine wind, metallic rail grind, seismic avalanche rumble,
    /// high-energy 132 BPM soundtrack, and punchy one-shot SFX for tricks, boosts, crashes, and finishes.
    /// Hotkeys: M = toggle master mute, N = toggle music-only mute.
    /// </summary>
    public class AlpineAudioDirector : MonoBehaviour
    {
        public static AlpineAudioDirector Instance { get; private set; }

        [Header("Master Levels")]
        [Range(0f, 1f)] public float masterSfxVolume = 0.85f;
        [Range(0f, 1f)] public float baseMusicVolume = 0.36f;

        public bool IsMuted { get; private set; }
        public bool IsMusicMuted { get; private set; }
        public float SynthBuildMs { get; private set; }

        // Exposed live telemetry for verification & debugging
        public float SnowCarveVolume => _carveSrc != null ? _carveSrc.volume : 0f;
        public float WindRushVolume => _windSrc != null ? _windSrc.volume : 0f;
        public float RailGrindVolume => _grindSrc != null ? _grindSrc.volume : 0f;
        public float AvalancheRumbleVolume => _avalancheSrc != null ? _avalancheSrc.volume : 0f;
        public float MusicVolume => _musicSrc != null ? _musicSrc.volume : 0f;

        public readonly Dictionary<string, int> TriggerCounts = new Dictionary<string, int>();
        public readonly List<AudioClip> AllClips = new List<AudioClip>();

        // Clips
        public AudioClip SoundtrackClip { get; private set; }
        private AudioClip _snowCarveClip;
        private AudioClip _windRushClip;
        private AudioClip _railGrindClip;
        private AudioClip _avalancheRumbleClip;
        private AudioClip _olliePopClip;
        private AudioClip _bigAirWhooshClip;
        private AudioClip _landingThumpClip;
        private AudioClip _trickChimeClip;
        private AudioClip _grabLockClip;
        private AudioClip _boostIgniteClip;
        private AudioClip _uberFanfareClip;
        private AudioClip _crashImpactClip;
        private AudioClip _shoveHitClip;
        private AudioClip _finishFanfareClip;

        // Sources
        private AudioSource _musicSrc;
        private AudioSource _carveSrc;
        private AudioSource _windSrc;
        private AudioSource _grindSrc;
        private AudioSource _avalancheSrc;
        private AudioSource[] _sfxPool;
        private int _sfxPoolIndex;

        // Gameplay refs
        private SnowboardController _player;
        private UberTrickSystem _uber;
        private AvalancheChaseDirector _avalanche;
        private bool _wasAirborne;
        private float _lastPlayerX;
        private int _comboPitchStep;
        private AvalancheState _lastAvalancheState = AvalancheState.Off;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureExists()
        {
            if (FindAnyObjectByType<AlpineAudioDirector>() != null) return;
            GameObject go = new GameObject("AlpineAudioDirector");
            go.AddComponent<AlpineAudioDirector>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildSoundBankAndSources();
        }

        private void Start()
        {
            BindGameplayEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UnbindGameplayEvents();
            AudioListener.volume = 1f;
        }

        private void BuildSoundBankAndSources()
        {
            float t0 = Time.realtimeSinceStartup;

            _snowCarveClip = RegisterClip(AlpineSoundSynth.CreateSnowCarveLoop());
            _windRushClip = RegisterClip(AlpineSoundSynth.CreateWindRushLoop());
            _railGrindClip = RegisterClip(AlpineSoundSynth.CreateRailGrindLoop());
            _avalancheRumbleClip = RegisterClip(AlpineSoundSynth.CreateAvalancheRumbleLoop());
            SoundtrackClip = RegisterClip(AlpineSoundSynth.CreateSoundtrackLoop());

            _olliePopClip = RegisterClip(AlpineSoundSynth.CreateOlliePop());
            _bigAirWhooshClip = RegisterClip(AlpineSoundSynth.CreateBigAirWhoosh());
            _landingThumpClip = RegisterClip(AlpineSoundSynth.CreateLandingThump());
            _trickChimeClip = RegisterClip(AlpineSoundSynth.CreateTrickChime());
            _grabLockClip = RegisterClip(AlpineSoundSynth.CreateGrabLock());
            _boostIgniteClip = RegisterClip(AlpineSoundSynth.CreateBoostIgnite());
            _uberFanfareClip = RegisterClip(AlpineSoundSynth.CreateUberFanfare());
            _crashImpactClip = RegisterClip(AlpineSoundSynth.CreateCrashImpact());
            _shoveHitClip = RegisterClip(AlpineSoundSynth.CreateShoveHit());
            _finishFanfareClip = RegisterClip(AlpineSoundSynth.CreateFinishFanfare());

            SynthBuildMs = (Time.realtimeSinceStartup - t0) * 1000f;

            _musicSrc = CreateLoopSource("MusicSource", SoundtrackClip, baseMusicVolume);
            _carveSrc = CreateLoopSource("SnowCarveSource", _snowCarveClip, 0f);
            _windSrc = CreateLoopSource("WindRushSource", _windRushClip, 0f);
            _grindSrc = CreateLoopSource("RailGrindSource", _railGrindClip, 0f);
            _avalancheSrc = CreateLoopSource("AvalancheRumbleSource", _avalancheRumbleClip, 0f);

            _sfxPool = new AudioSource[8];
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                _sfxPool[i] = src;
            }
        }

        private AudioClip RegisterClip(AudioClip clip)
        {
            if (clip != null) AllClips.Add(clip);
            return clip;
        }

        private AudioSource CreateLoopSource(string name, AudioClip clip, float startVol)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = startVol;
            src.Play();
            return src;
        }

        private void BindGameplayEvents()
        {
            _player = FindAnyObjectByType<SnowboardController>();
            _uber = FindAnyObjectByType<UberTrickSystem>();
            _avalanche = FindAnyObjectByType<AvalancheChaseDirector>();

            if (_player != null)
            {
                _lastPlayerX = _player.transform.position.x;
                _player.OnTrickLanded += HandleTrickLanded;
                _player.OnWipeout += HandleWipeout;
                _player.OnRaceFinished += HandleRaceFinished;
                _player.OnShoveHit += HandleShoveHit;
                _player.OnLanded += HandleLanded;
                _player.OnGrabStarted += HandleGrabStarted;
                _player.OnGrindStarted += HandleGrindStarted;
            }
            if (_uber != null)
            {
                _uber.OnBoostStarted += HandleBoostStarted;
                _uber.OnUberStarted += HandleUberStarted;
                _uber.OnUberCompleted += HandleUberCompleted;
            }
        }

        private void UnbindGameplayEvents()
        {
            if (_player != null)
            {
                _player.OnTrickLanded -= HandleTrickLanded;
                _player.OnWipeout -= HandleWipeout;
                _player.OnRaceFinished -= HandleRaceFinished;
                _player.OnShoveHit -= HandleShoveHit;
                _player.OnLanded -= HandleLanded;
                _player.OnGrabStarted -= HandleGrabStarted;
                _player.OnGrindStarted -= HandleGrindStarted;
            }
            if (_uber != null)
            {
                _uber.OnBoostStarted -= HandleBoostStarted;
                _uber.OnUberStarted -= HandleUberStarted;
                _uber.OnUberCompleted -= HandleUberCompleted;
            }
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            AudioListener.volume = IsMuted ? 0f : 1f;
        }

        public void ToggleMusicMute()
        {
            IsMusicMuted = !IsMusicMuted;
        }

        public void CycleAudioMode()
        {
            if (!IsMuted && !IsMusicMuted)
            {
                IsMusicMuted = true; // SFX ONLY
            }
            else if (!IsMuted && IsMusicMuted)
            {
                IsMuted = true; // MUTED
                AudioListener.volume = 0f;
            }
            else
            {
                IsMuted = false;
                IsMusicMuted = false;
                AudioListener.volume = 1f;
            }
        }

        public string AudioModeLabel()
        {
            if (IsMuted) return "AUDIO: MUTED [M]";
            if (IsMusicMuted) return "AUDIO: SFX ONLY [N]";
            return "AUDIO: ON [M]";
        }

        private void Update()
        {
            if (WasKeyPressed(KeyCode.M)) ToggleMute();
            if (WasKeyPressed(KeyCode.N)) ToggleMusicMute();

            if (_player == null) BindGameplayEvents();
            if (_avalanche == null) _avalanche = AvalancheChaseDirector.Instance;
            if (_player == null) return;

            float dt = Mathf.Max(0.001f, Time.unscaledDeltaTime);
            float speedNorm = Mathf.Clamp01(_player.CurrentSpeedMph / 75f);
            float latSpeed = Mathf.Abs((_player.transform.position.x - _lastPlayerX) / dt);
            _lastPlayerX = _player.transform.position.x;
            float carveIntensity = Mathf.Clamp01(latSpeed / 12f);

            // Detect takeoff -> OlliePop / BigAirWhoosh
            bool airborne = _player.IsAirborne;
            if (airborne && !_wasAirborne && !_player.IsWipingOut)
            {
                PlayOneShot("OlliePop", _olliePopClip, 0.72f, Random.Range(0.95f, 1.07f));
                if (_player.PredictedAirtime >= 0.85f)
                {
                    PlayOneShot("BigAirWhoosh", _bigAirWhooshClip, 0.65f, Random.Range(0.96f, 1.06f));
                }
            }
            _wasAirborne = airborne;

            // 1. Snow Carving Loop
            float targetCarveVol = (_player.IsGrounded && !_player.IsGrinding && !_player.IsWipingOut)
                ? (0.10f + 0.34f * speedNorm + 0.30f * carveIntensity) * masterSfxVolume
                : 0f;
            _carveSrc.volume = Mathf.MoveTowards(_carveSrc.volume, targetCarveVol, dt * 4.5f);
            _carveSrc.pitch = Mathf.Lerp(0.84f, 1.28f, Mathf.Clamp01(speedNorm * 0.65f + carveIntensity * 0.45f));

            // 2. Alpine Wind Rush Loop
            float airBoost = airborne ? Mathf.Clamp01(_player.AirTime * 0.8f) * 0.25f : 0f;
            float targetWindVol = (0.04f + 0.26f * speedNorm + airBoost) * masterSfxVolume;
            _windSrc.volume = Mathf.MoveTowards(_windSrc.volume, targetWindVol, dt * 3.0f);
            _windSrc.pitch = Mathf.Lerp(0.88f, 1.32f, Mathf.Clamp01(speedNorm + airBoost));

            // 3. Metallic Rail Grind Loop
            float targetGrindVol = _player.IsGrinding ? 0.56f * masterSfxVolume : 0f;
            _grindSrc.volume = Mathf.MoveTowards(_grindSrc.volume, targetGrindVol, dt * 8.0f);
            _grindSrc.pitch = Mathf.Lerp(0.95f, 1.18f, speedNorm);

            // 4. Seismic Avalanche Rumble Loop
            float targetAvVol = 0f;
            float targetAvPitch = 0.92f;
            if (_avalanche != null && _avalanche.IsActiveMode)
            {
                AvalancheState st = _avalanche.State;
                if (st == AvalancheState.Engulfed && _lastAvalancheState != AvalancheState.Engulfed)
                {
                    PlayOneShot("CrashImpact", _crashImpactClip, 0.95f, 0.72f);
                }
                else if (st == AvalancheState.Escaped && _lastAvalancheState != AvalancheState.Escaped)
                {
                    PlayOneShot("FinishFanfare", _finishFanfareClip, 0.90f, 1.0f);
                }
                _lastAvalancheState = st;

                if (st == AvalancheState.Countdown)
                {
                    targetAvVol = 0.42f * masterSfxVolume;
                    targetAvPitch = 0.88f;
                }
                else if (st == AvalancheState.Chasing)
                {
                    float prox = Mathf.Clamp01(1f - (_avalanche.DistanceBehindPlayer - 10f) / 75f);
                    targetAvVol = Mathf.Lerp(0.14f, 0.86f, prox * prox) * masterSfxVolume;
                    targetAvPitch = Mathf.Lerp(0.86f, 1.16f, prox);
                }
                else if (st == AvalancheState.Engulfed)
                {
                    targetAvVol = 0.55f * masterSfxVolume;
                    targetAvPitch = 0.76f;
                }
                else if (st == AvalancheState.Escaped)
                {
                    targetAvVol = 0.08f * masterSfxVolume;
                }
            }
            else
            {
                _lastAvalancheState = AvalancheState.Off;
            }
            _avalancheSrc.volume = Mathf.MoveTowards(_avalancheSrc.volume, targetAvVol, dt * 3.5f);
            _avalancheSrc.pitch = Mathf.Lerp(_avalancheSrc.pitch, targetAvPitch, dt * 4f);

            // 5. Dynamic Soundtrack Energy
            float targetMusicVol = 0f;
            float targetMusicPitch = 1.0f;
            if (!IsMusicMuted)
            {
                bool highEnergy = _player.IsBoosting
                    || (_uber != null && _uber.IsUberActive)
                    || (_avalanche != null && _avalanche.State == AvalancheState.Chasing && _avalanche.DistanceBehindPlayer < 32f);
                bool ducked = _player.IsWipingOut
                    || (_avalanche != null && _avalanche.State == AvalancheState.Engulfed);

                targetMusicVol = baseMusicVolume * (ducked ? 0.52f : (highEnergy ? 1.24f : 1.0f));
                targetMusicPitch = highEnergy ? 1.03f : (ducked ? 0.96f : 1.0f);
            }
            _musicSrc.volume = Mathf.MoveTowards(_musicSrc.volume, targetMusicVol, dt * 2.5f);
            _musicSrc.pitch = Mathf.Lerp(_musicSrc.pitch, targetMusicPitch, dt * 3.0f);
        }

        // ============================================================ EVENT HANDLERS
        private void HandleTrickLanded(string trickName, int points, float combo)
        {
            _comboPitchStep = Mathf.Clamp(Mathf.RoundToInt(combo) - 1, 0, 8);
            float pitch = 1.0f + _comboPitchStep * 0.055f;
            PlayOneShot("TrickChime", _trickChimeClip, 0.78f, pitch);
        }

        private void HandleLanded(float airtime)
        {
            float vol = Mathf.Lerp(0.38f, 0.85f, Mathf.Clamp01(airtime / 1.4f));
            PlayOneShot("LandingThump", _landingThumpClip, vol, Random.Range(0.92f, 1.05f));
        }

        private void HandleGrabStarted(string grabName)
        {
            PlayOneShot("GrabLock", _grabLockClip, 0.62f, Random.Range(0.96f, 1.10f));
        }

        private void HandleGrindStarted()
        {
            PlayOneShot("GrabLock", _grabLockClip, 0.58f, 1.18f);
        }

        private void HandleBoostStarted()
        {
            PlayOneShot("BoostIgnite", _boostIgniteClip, 0.76f, Random.Range(0.96f, 1.05f));
        }

        private void HandleUberStarted(string name)
        {
            PlayOneShot("UberFanfare", _uberFanfareClip, 0.86f, 1.0f);
        }

        private void HandleUberCompleted(string name, int letters)
        {
            PlayOneShot("TrickChime", _trickChimeClip, 0.88f, 1.15f + letters * 0.04f);
        }

        private void HandleWipeout(string reason)
        {
            _comboPitchStep = 0;
            PlayOneShot("CrashImpact", _crashImpactClip, 0.84f, Random.Range(0.90f, 1.06f));
        }

        private void HandleShoveHit()
        {
            PlayOneShot("ShoveHit", _shoveHitClip, 0.80f, Random.Range(0.94f, 1.08f));
        }

        private void HandleRaceFinished(float elapsed)
        {
            PlayOneShot("FinishFanfare", _finishFanfareClip, 0.88f, 1.0f);
        }

        public void PlayOneShot(string key, AudioClip clip, float volume, float pitch)
        {
            if (clip == null || _sfxPool == null) return;
            TriggerCounts[key] = TriggerCounts.TryGetValue(key, out int c) ? c + 1 : 1;
            AudioSource src = _sfxPool[_sfxPoolIndex];
            _sfxPoolIndex = (_sfxPoolIndex + 1) % _sfxPool.Length;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(volume * masterSfxVolume);
            src.PlayOneShot(clip, 1f);
        }

        private static bool WasKeyPressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (key == KeyCode.M && Keyboard.current.mKey.wasPressedThisFrame) return true;
                if (key == KeyCode.N && Keyboard.current.nKey.wasPressedThisFrame) return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(key)) return true;
#endif
            return false;
        }
    }
}
