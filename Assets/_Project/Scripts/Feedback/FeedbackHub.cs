using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace TennisArcade
{
    /// <summary>One place for game juice: positional sounds, particle bursts, impact flashes and score popups (all pooled).</summary>
    public class FeedbackHub : MonoBehaviour
    {
        [SerializeField] private int voices = 12;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private ScorePopup popupTemplate;
        [SerializeField] private int popupCount = 10;
        [SerializeField] private Renderer flashTemplate;
        [SerializeField] private int flashCount = 6;
        [SerializeField] private Transform viewer;
        [SerializeField] private Transform scoreTarget;
        [SerializeField] private float gruntSwingSpeed = 6f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private const float FlashTime = 0.14f;

        private AudioSource[] _sources;
        private int _nextSource;
        private ScorePopup[] _popups;
        private int _nextPopup;
        private Renderer[] _flashes;
        private float[] _flashAge;
        private float[] _flashSize;
        private int _nextFlash;
        private MaterialPropertyBlock _block;

        private AudioClip _hit, _sweetHit, _bounce, _serve, _net, _target, _golden, _miss, _beep, _go, _button, _fanfare, _whoosh, _whistle;
        private AudioClip[] _grunts;

        public Transform Viewer => viewer;

        /// <summary>Colour of dust kicked up on bounces (clay); alpha 0 = no dust.</summary>
        public Color DustColor { get; set; } = Color.clear;

        private void Awake()
        {
            _hit = ProceduralSfx.Hit();
            _sweetHit = ProceduralSfx.SweetHit();
            _bounce = ProceduralSfx.Bounce();
            _serve = ProceduralSfx.Serve();
            _net = ProceduralSfx.Net();
            _target = ProceduralSfx.Target();
            _golden = ProceduralSfx.Golden();
            _miss = ProceduralSfx.Miss();
            _beep = ProceduralSfx.Beep();
            _go = ProceduralSfx.Go();
            _button = ProceduralSfx.Button();
            _fanfare = ProceduralSfx.Fanfare();
            _whoosh = ProceduralSfx.Whoosh();
            _whistle = ProceduralSfx.Whistle();
            _grunts = new[] { ProceduralSfx.Grunt(1f, 1f), ProceduralSfx.Grunt(1.12f, 0.92f), ProceduralSfx.Grunt(0.92f, 1.08f) };

            _sources = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                var go = new GameObject($"Voice {i}");
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2f;
                source.maxDistance = 40f;
                source.dopplerLevel = 0f;
                _sources[i] = source;
            }

            _popups = new ScorePopup[popupCount];
            for (int i = 0; i < popupCount; i++)
            {
                _popups[i] = Instantiate(popupTemplate, transform);
                _popups[i].gameObject.SetActive(false);
            }

            _block = new MaterialPropertyBlock();
            _flashes = new Renderer[flashCount];
            _flashAge = new float[flashCount];
            _flashSize = new float[flashCount];
            for (int i = 0; i < flashCount; i++)
            {
                _flashes[i] = Instantiate(flashTemplate, transform);
                _flashes[i].gameObject.SetActive(false);
            }
        }

        // ---- Player ----

        public void Swing(Vector3 racketHead, float speed) =>
            Play(_whoosh, racketHead, Mathf.Clamp01(speed / 9f) * 0.7f, Random.Range(0.9f, 1.15f));

        public void Hit(Vector3 p, float swingSpeed, bool sweet)
        {
            Play(sweet ? _sweetHit : _hit, p, Mathf.Lerp(0.5f, 1f, swingSpeed / 10f), Random.Range(0.95f, 1.08f));
            Color c = sweet ? new Color(1f, 0.9f, 0.3f) : Color.white;
            Emit(sparks, p, c, sweet ? 30 : 12);
            Flash(p, c, sweet ? 0.45f : 0.3f);
            if (sweet) Popup(p + Vector3.up * 0.2f, "SWEET!", new Color(1f, 0.9f, 0.3f), 0.6f);
            if (swingSpeed >= gruntSwingSpeed && viewer) // the player's own effort grunt, at their mouth
                Play(_grunts[Random.Range(0, _grunts.Length)], viewer.position + Vector3.down * 0.15f, 0.8f, Random.Range(0.97f, 1.04f));
        }

        // ---- Ball ----

        public void Bounce(Vector3 p, float impactSpeed)
        {
            Play(_bounce, p, Mathf.Clamp01(impactSpeed / 8f) * 0.7f, Random.Range(0.9f, 1.1f));
            if (DustColor.a > 0f) Emit(dust, p, DustColor, Mathf.Clamp((int)(impactSpeed * 3f), 4, 24));
        }

        public void Serve(Vector3 p) => Play(_serve, p, 0.9f, Random.Range(0.95f, 1.05f));

        public void Net(Vector3 p) => Play(_net, p, 0.8f, 1f);

        /// <summary>A low beep from where a wide serve will arrive, so the player hears which way to step.</summary>
        public void WideWarning(Vector3 p) => Play(_beep, p, 1f, 0.75f);

        /// <summary>Points earned: burst and flash at the spot, then the "+N" flies into the scoreboard.</summary>
        public void Score(Vector3 p, int points, Color color, bool target, bool golden, Action onArrive)
        {
            Play(golden ? _golden : target ? _target : _bounce, p, 1f, 1f);
            if (target)
            {
                Emit(burst, p + Vector3.up * 0.1f, color, golden ? 90 : 55);
                Flash(p + Vector3.up * 0.2f, color, golden ? 2.2f : 1.5f);
            }
            ScorePopup popup = NextPopup();
            popup.Show(p + Vector3.up * 0.4f, $"+{points}", color, viewer, target ? 1.4f : 1f, scoreTarget, onArrive);
        }

        public void Miss(Vector3 p, string label)
        {
            Play(_miss, NearViewer, 0.6f, 1f);
            Popup(p + Vector3.up * 0.4f, label, new Color(1f, 0.35f, 0.3f), 1f);
        }

        // ---- Flow ----

        public void Button(Vector3 p) => Play(_button, p, 0.9f, 1f);

        /// <summary>A menu target taken out by a ball: the target sound with a burst in its colour.</summary>
        public void TargetPop(Vector3 p, Color color)
        {
            Play(_target, p, 1f, 1f);
            Emit(burst, p, color, 55);
            Flash(p, color, 1.5f);
        }

        public void Countdown(bool go) => Play(go ? _go : _beep, NearViewer, 0.8f, 1f);

        /// <summary>Clock tick for the last seconds; higher and louder for the final three.</summary>
        public void Tick(bool urgent) => Play(_beep, NearViewer, urgent ? 0.8f : 0.45f, urgent ? 1.5f : 1.2f);

        /// <summary>Short rising jingle for combo milestones; pitch steps let it count up stars too.</summary>
        public void Stinger(float pitch = 1.12f) => Play(_golden, NearViewer, 0.8f, pitch);

        public void Whistle() => Play(_whistle, NearViewer, 0.9f, 1f);

        public void Fanfare() => Play(_fanfare, NearViewer, 0.9f, 1f);

        public void Popup(Vector3 p, string text, Color color, float scale = 1f) => NextPopup().Show(p, text, color, viewer, scale);

        private Vector3 NearViewer => viewer ? viewer.position + viewer.forward : Vector3.zero;

        private ScorePopup NextPopup()
        {
            ScorePopup popup = _popups[_nextPopup];
            _nextPopup = (_nextPopup + 1) % _popups.Length;
            return popup;
        }

        private void Flash(Vector3 p, Color color, float size)
        {
            int i = _nextFlash;
            _nextFlash = (_nextFlash + 1) % _flashes.Length;
            _flashAge[i] = 0f;
            _flashSize[i] = size;
            _block.SetColor(BaseColorId, color);
            _flashes[i].SetPropertyBlock(_block);
            _flashes[i].transform.position = p;
            _flashes[i].gameObject.SetActive(true);
        }

        private void Update()
        {
            for (int i = 0; i < _flashes.Length; i++)
            {
                if (!_flashes[i].gameObject.activeSelf) continue;
                _flashAge[i] += Time.deltaTime;
                float k = _flashAge[i] / FlashTime;
                if (k >= 1f)
                {
                    _flashes[i].gameObject.SetActive(false);
                    continue;
                }
                // Quick expand then collapse: reads as a bright pop without needing transparency.
                _flashes[i].transform.localScale = Vector3.one * (_flashSize[i] * Mathf.Sin(Mathf.PI * Mathf.Sqrt(k)));
            }
        }

        private void Play(AudioClip clip, Vector3 p, float volume, float pitch)
        {
            AudioSource source = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Length;
            source.transform.position = p;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * GameOptions.EffectsVolume);
        }

        private static void Emit(ParticleSystem system, Vector3 p, Color color, int count)
        {
            if (!system) return;
            var args = new ParticleSystem.EmitParams { position = p, startColor = color, applyShapeToPosition = true };
            system.Emit(args, count);
        }
    }
}
