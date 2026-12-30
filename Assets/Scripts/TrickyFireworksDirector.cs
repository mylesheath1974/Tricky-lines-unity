using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Celebratory mobile-safe firework bursts for Uber tricks and the finish line.
    /// Particle systems are prebuilt so runtime playback allocates nothing extra.
    /// </summary>
    public class TrickyFireworksDirector : MonoBehaviour
    {
        public Vector3 finishPoint = new Vector3(0f, 14f, 1150f);
        public Transform followTarget;

        private ParticleSystem _uberBurst;
        private ParticleSystem _finishBurstA;
        private ParticleSystem _finishBurstB;
        private ParticleSystem _finishBurstC;
        private SnowboardController _boundController;
        private UberTrickSystem _boundUber;
        private bool _bound;

        private void Start()
        {
            CacheEmitters();
            AutoBind();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void BuildEmitters()
        {
            _uberBurst = CreateBurst("UberFireworkBurst", new Color(0.08f, 0.95f, 1f), new Color(1f, 0.22f, 0.78f));
            _finishBurstA = CreateBurst("FinishFireworkCyan", new Color(0.12f, 0.92f, 1f), Color.white);
            _finishBurstB = CreateBurst("FinishFireworkMagenta", new Color(0.95f, 0.28f, 0.82f), new Color(1f, 0.85f, 0.2f));
            _finishBurstC = CreateBurst("FinishFireworkGold", new Color(1f, 0.82f, 0.18f), new Color(1f, 0.45f, 0.12f));
        }

        public void Bind(SnowboardController controller, UberTrickSystem uber)
        {
            Unbind();
            _boundController = controller;
            _boundUber = uber;

            if (_boundController != null)
            {
                followTarget = _boundController.transform;
                _boundController.OnRaceFinished += HandleRaceFinished;
            }

            if (_boundUber != null)
            {
                _boundUber.OnUberStarted += HandleUberStarted;
                _boundUber.OnUberCompleted += HandleUberCompleted;
            }

            _bound = _boundController != null || _boundUber != null;
        }

        private void AutoBind()
        {
            if (_bound) return;
            SnowboardController controller = FindObjectOfType<SnowboardController>();
            UberTrickSystem uber = controller != null
                ? controller.GetComponent<UberTrickSystem>()
                : FindObjectOfType<UberTrickSystem>();
            Bind(controller, uber);
        }

        private void Unbind()
        {
            if (_boundController != null)
            {
                _boundController.OnRaceFinished -= HandleRaceFinished;
            }

            if (_boundUber != null)
            {
                _boundUber.OnUberStarted -= HandleUberStarted;
                _boundUber.OnUberCompleted -= HandleUberCompleted;
            }

            _boundController = null;
            _boundUber = null;
            _bound = false;
        }

        private void HandleRaceFinished(float _)
        {
            PlayFinishCelebration();
        }

        private void HandleUberStarted(string _)
        {
            PlayUberBurst();
        }

        private void HandleUberCompleted(string _, int __)
        {
            PlayUberBurst();
        }

        private void CacheEmitters()
        {
            if (_uberBurst == null) _uberBurst = FindBurst("UberFireworkBurst");
            if (_finishBurstA == null) _finishBurstA = FindBurst("FinishFireworkCyan");
            if (_finishBurstB == null) _finishBurstB = FindBurst("FinishFireworkMagenta");
            if (_finishBurstC == null) _finishBurstC = FindBurst("FinishFireworkGold");
            if (_uberBurst == null) BuildEmitters();
        }

        private ParticleSystem FindBurst(string childName)
        {
            Transform child = transform.Find(childName);
            return child != null ? child.GetComponent<ParticleSystem>() : null;
        }

        public void PlayUberBurst()
        {
            Vector3 pos = followTarget != null
                ? followTarget.position + new Vector3(0f, 4.2f, 14f)
                : transform.position + Vector3.up * 8f;
            PlayAt(_uberBurst, pos);
        }

        public void PlayFinishCelebration()
        {
            PlayAt(_finishBurstA, finishPoint + new Vector3(-8f, 0f, 0f));
            PlayAt(_finishBurstB, finishPoint + new Vector3(8f, 1.5f, 2f));
            PlayAt(_finishBurstC, finishPoint + new Vector3(0f, 3f, -3f));
        }

        private static void PlayAt(ParticleSystem ps, Vector3 pos)
        {
            if (ps == null) return;
            ps.transform.position = pos;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }

        private ParticleSystem CreateBurst(string name, Color a, Color b)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.4f;
            main.startLifetime = 1.15f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(7.5f, 13.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startColor = a;
            main.maxParticles = 40;
            main.gravityModifier = 0.55f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 42) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(a, 0f),
                    new GradientColorKey(b, 0.55f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = gradient;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));

            VerticalSliceSlope.ApplyUrpParticleMaterial(go.GetComponent<ParticleSystemRenderer>(), Color.white);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }
    }
}
