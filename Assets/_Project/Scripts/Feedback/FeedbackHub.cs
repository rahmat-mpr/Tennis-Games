using UnityEngine;

namespace TennisArcade
{
    /// <summary>One place for game juice: positional sounds, particle bursts and score popups (all pooled).</summary>
    public class FeedbackHub : MonoBehaviour
    {
        [SerializeField] private int voices = 10;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private ScorePopup popupTemplate;
        [SerializeField] private int popupCount = 8;
        [SerializeField] private Transform viewer;

        private AudioSource[] _sources;
        private int _nextSource;
        private ScorePopup[] _popups;
        private int _nextPopup;

        private AudioClip _hit, _sweetHit, _bounce, _serve, _net, _target, _golden, _miss, _beep, _go, _button, _fanfare;

        public Transform Viewer => viewer;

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
        }

        public void Hit(Vector3 p, float swingSpeed, bool sweet)
        {
            Play(sweet ? _sweetHit : _hit, p, Mathf.Lerp(0.5f, 1f, swingSpeed / 10f), Random.Range(0.95f, 1.08f));
            Emit(sparks, p, sweet ? new Color(1f, 0.9f, 0.3f) : Color.white, sweet ? 18 : 8);
            if (sweet) Popup(p + Vector3.up * 0.2f, "SWEET!", new Color(1f, 0.9f, 0.3f), 0.6f);
        }

        public void Bounce(Vector3 p, float impactSpeed) => Play(_bounce, p, Mathf.Clamp01(impactSpeed / 8f) * 0.7f, Random.Range(0.9f, 1.1f));

        public void Serve(Vector3 p) => Play(_serve, p, 0.9f, Random.Range(0.95f, 1.05f));

        public void Net(Vector3 p) => Play(_net, p, 0.8f, 1f);

        public void Score(Vector3 p, int points, Color color, bool target, bool golden)
        {
            Play(golden ? _golden : target ? _target : _bounce, p, 1f, 1f);
            if (target) Emit(burst, p + Vector3.up * 0.1f, color, golden ? 60 : 35);
            Popup(p + Vector3.up * 0.4f, $"+{points}", color, target ? 1.4f : 1f);
        }

        public void Miss(Vector3 p, string label)
        {
            Play(_miss, viewer ? viewer.position + viewer.forward : p, 0.6f, 1f);
            Popup(p + Vector3.up * 0.4f, label, new Color(1f, 0.35f, 0.3f), 1f);
        }

        public void Button(Vector3 p) => Play(_button, p, 0.9f, 1f);

        public void Countdown(bool go) => Play(go ? _go : _beep, viewer ? viewer.position + viewer.forward : Vector3.zero, 0.8f, 1f);

        /// <summary>Clock tick for the last seconds; higher and louder for the final three.</summary>
        public void Tick(bool urgent) => Play(_beep, NearViewer, urgent ? 0.8f : 0.45f, urgent ? 1.5f : 1.2f);

        /// <summary>Short rising jingle for combo milestones.</summary>
        public void Stinger() => Play(_golden, NearViewer, 0.8f, 1.12f);

        private Vector3 NearViewer => viewer ? viewer.position + viewer.forward : Vector3.zero;

        public void Fanfare() => Play(_fanfare, viewer ? viewer.position + viewer.forward : Vector3.zero, 0.9f, 1f);

        public void Popup(Vector3 p, string text, Color color, float scale = 1f)
        {
            ScorePopup popup = _popups[_nextPopup];
            _nextPopup = (_nextPopup + 1) % _popups.Length;
            popup.Show(p, text, color, viewer, scale);
        }

        private void Play(AudioClip clip, Vector3 p, float volume, float pitch)
        {
            AudioSource source = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Length;
            source.transform.position = p;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
        }

        private static void Emit(ParticleSystem system, Vector3 p, Color color, int count)
        {
            if (!system) return;
            var args = new ParticleSystem.EmitParams { position = p, startColor = color, applyShapeToPosition = true };
            system.Emit(args, count);
        }
    }
}
