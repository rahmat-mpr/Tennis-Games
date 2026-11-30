using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Adaptive music by vertical layering: four synced stems whose volumes follow the game's mood.
    /// All stems start on the same DSP time and have identical length, so they never drift.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        public enum Mood { Menu, Countdown, Playing, Hype, Finale, Results }

        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.35f;
        [SerializeField] private float fadeSpeed = 0.8f;
        [SerializeField, Range(0f, 1f)] private float duckLevel = 0.45f;

        //                                     pad   bass  drums lead
        private static readonly float[][] Mix =
        {
            new[] { 0.8f, 0.45f, 0.0f, 0.0f },  // Menu
            new[] { 0.6f, 0.6f, 0.45f, 0.0f },  // Countdown
            new[] { 0.45f, 0.8f, 0.85f, 0.0f }, // Playing
            new[] { 0.45f, 0.85f, 1.0f, 0.8f }, // Hype (combo going)
            new[] { 0.6f, 1.0f, 1.0f, 1.0f },   // Finale (last 10 s)
            new[] { 0.8f, 0.35f, 0.0f, 0.0f },  // Results
        };

        private AudioSource[] _stems;
        private float[] _mix = Mix[0];
        private float _duckUntil;

        public Mood Current { get; private set; }

        private void Awake()
        {
            AudioClip[] clips = { ProceduralMusic.Pad(), ProceduralMusic.Bass(), ProceduralMusic.Drums(), ProceduralMusic.Lead() };
            _stems = new AudioSource[clips.Length];
            double start = AudioSettings.dspTime + 0.2;
            for (int i = 0; i < clips.Length; i++)
            {
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.clip = clips[i];
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 0f;
                source.PlayScheduled(start);
                _stems[i] = source;
            }
        }

        public void SetMood(Mood mood)
        {
            Current = mood;
            _mix = Mix[(int)mood];
        }

        /// <summary>Dip the music briefly so a stinger or big cheer reads clearly.</summary>
        public void Duck(float seconds) => _duckUntil = Mathf.Max(_duckUntil, Time.time + seconds);

        private void Update()
        {
            float duck = Time.time < _duckUntil ? duckLevel : 1f;
            for (int i = 0; i < _stems.Length; i++)
                _stems[i].volume = Mathf.MoveTowards(_stems[i].volume, _mix[i] * masterVolume * duck * GameOptions.MusicVolume, fadeSpeed * Time.deltaTime);
        }
    }
}
