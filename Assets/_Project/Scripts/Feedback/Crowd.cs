using UnityEngine;

namespace TennisArcade
{
    /// <summary>Stadium crowd: a murmur bed, cheers and groans, and spectators that bounce with the excitement.</summary>
    public class Crowd : MonoBehaviour
    {
        [SerializeField] private Transform[] spectators;
        [SerializeField] private Transform[] leftArms;  // shoulder pivots, same order as spectators
        [SerializeField] private Transform[] rightArms;
        [SerializeField] private float idleSway = 0.02f;
        [SerializeField] private float cheerBounce = 0.3f;
        [SerializeField] private float excitementDecay = 0.55f;
        [SerializeField, Range(0f, 1f)] private float murmurVolume = 0.2f;
        [SerializeField, Range(0f, 1f)] private float reactionVolume = 0.75f;

        private AudioSource _murmur;
        private AudioSource _reactions;
        private AudioClip _cheer, _aww, _applause;
        private Vector3[] _basePositions;
        private float[] _phases;
        private float _excitement;
        private float _murmurTarget;

        private void Awake()
        {
            _cheer = ProceduralSfx.Cheer();
            _aww = ProceduralSfx.Aww();
            _applause = ProceduralSfx.Applause();

            _murmur = gameObject.AddComponent<AudioSource>();
            _murmur.clip = ProceduralSfx.CrowdMurmur();
            _murmur.loop = true;
            _murmur.spatialBlend = 0f;
            _murmur.volume = 0f;
            _murmur.Play();
            _murmurTarget = murmurVolume;

            _reactions = gameObject.AddComponent<AudioSource>();
            _reactions.spatialBlend = 0f;
            _reactions.playOnAwake = false;

            _basePositions = new Vector3[spectators.Length];
            _phases = new float[spectators.Length];
            for (int i = 0; i < spectators.Length; i++)
            {
                _basePositions[i] = spectators[i].localPosition;
                _phases[i] = Random.value * Mathf.PI * 2f;
            }
        }

        public void Cheer(float intensity) => React(_cheer, intensity, intensity);

        public void Applaud(float intensity) => React(_applause, intensity, intensity * 0.4f);

        public void Groan(float intensity) => React(_aww, intensity, 0f);

        /// <summary>Murmur level relative to its base volume (1 = normal, louder during a hot streak).</summary>
        public void SetBuzz(float level) => _murmurTarget = murmurVolume * level;

        private void React(AudioClip clip, float intensity, float excitement)
        {
            intensity = Mathf.Clamp01(intensity);
            _reactions.pitch = Random.Range(0.95f, 1.05f);
            _reactions.PlayOneShot(clip, reactionVolume * Mathf.Lerp(0.4f, 1f, intensity) * GameOptions.EffectsVolume);
            _excitement = Mathf.Max(_excitement, excitement);
        }

        private void Update()
        {
            _murmur.volume = Mathf.MoveTowards(_murmur.volume, _murmurTarget * GameOptions.EffectsVolume, 0.3f * Time.deltaTime);
            _excitement = Mathf.MoveTowards(_excitement, 0f, excitementDecay * Time.deltaTime);

            float t = Time.time;
            bool arms = leftArms != null && leftArms.Length == spectators.Length && rightArms != null && rightArms.Length == spectators.Length;
            for (int i = 0; i < spectators.Length; i++)
            {
                float phase = _phases[i];
                float sway = Mathf.Sin(t * 1.4f + phase) * idleSway;
                float bounce = Mathf.Abs(Mathf.Sin(t * (8f + phase) + phase)) * cheerBounce * _excitement;
                spectators[i].localPosition = _basePositions[i] + Vector3.up * (sway + bounce);
                if (!arms) continue;

                // Arms rest at the sides, rise and wave as excitement builds; the phase staggers who reacts first.
                float raise = Mathf.Clamp01(_excitement * 1.8f - phase * 0.05f);
                float wave = Mathf.Sin(t * 9f + phase * 3f) * 20f;
                float angle = Mathf.Lerp(8f + sway * 100f, 150f + wave, raise);
                leftArms[i].localRotation = Quaternion.Euler(0f, 0f, -angle);
                rightArms[i].localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }
}
