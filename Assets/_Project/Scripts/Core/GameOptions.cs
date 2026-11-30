using System;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// The player's settings: music and effects volume, how far the thumbstick must be pushed for a snap step, and
    /// whether the step help (lane, arrows, hint) shows before a wide serve. Saved in PlayerPrefs. Systems read them
    /// live, so a change applies at once. Changed by <see cref="SettingsPanel"/>.
    /// </summary>
    public static class GameOptions
    {
        public const int VolumeSteps = 5; // 0..5 = 0..100 % in 20 % steps
        public static readonly string[] SensitivityNames = { "LOW", "MEDIUM", "HIGH" };
        private static readonly float[] StickPresses = { 0.9f, 0.75f, 0.55f }; // stick deflection that triggers a step

        private const string MusicKey = "music_volume", EffectsKey = "effects_volume", SensitivityKey = "stick_sensitivity", StepHelpKey = "step_help";

        private static bool _loaded;
        private static int _music, _effects, _sensitivity;
        private static bool _stepHelp;

        /// <summary>Raised after any setting changes.</summary>
        public static event Action Changed;

        public static int MusicLevel
        {
            get { Load(); return _music; }
            set { Load(); _music = Mathf.Clamp(value, 0, VolumeSteps); Save(MusicKey, _music); }
        }

        public static int EffectsLevel
        {
            get { Load(); return _effects; }
            set { Load(); _effects = Mathf.Clamp(value, 0, VolumeSteps); Save(EffectsKey, _effects); }
        }

        /// <summary>0 LOW, 1 MEDIUM (default), 2 HIGH: higher needs a smaller push.</summary>
        public static int Sensitivity
        {
            get { Load(); return _sensitivity; }
            set { Load(); _sensitivity = Mathf.Clamp(value, 0, StickPresses.Length - 1); Save(SensitivityKey, _sensitivity); }
        }

        public static bool StepHelp
        {
            get { Load(); return _stepHelp; }
            set { Load(); _stepHelp = value; Save(StepHelpKey, value ? 1 : 0); }
        }

        public static float MusicVolume => MusicLevel / (float)VolumeSteps;
        public static float EffectsVolume => EffectsLevel / (float)VolumeSteps;
        public static float StickPress => StickPresses[Sensitivity];

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp(PlayerPrefs.GetInt(MusicKey, VolumeSteps), 0, VolumeSteps);
            _effects = Mathf.Clamp(PlayerPrefs.GetInt(EffectsKey, VolumeSteps), 0, VolumeSteps);
            _sensitivity = Mathf.Clamp(PlayerPrefs.GetInt(SensitivityKey, 1), 0, StickPresses.Length - 1);
            _stepHelp = PlayerPrefs.GetInt(StepHelpKey, 1) == 1;
        }

        /// <summary>Stores a value that is already in its field, then tells listeners (they read the new value).</summary>
        private static void Save(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        // Static state outlives Play mode when Domain Reload is off: read the saved values again on every Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            Changed = null;
        }
    }
}
