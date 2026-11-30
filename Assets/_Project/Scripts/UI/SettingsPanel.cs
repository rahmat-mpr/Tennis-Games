using TMPro;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// The settings screen. Its − / + and toggle targets call these methods (persistent UnityEvents set by the scene
    /// builder); the value labels follow <see cref="GameOptions"/>.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text musicValue;
        [SerializeField] private TMP_Text effectsValue;
        [SerializeField] private TMP_Text sensitivityValue;
        [SerializeField] private MenuTarget stepHelpToggle; // its label shows ON or OFF
        [SerializeField] private Color onColor = new(0.4f, 0.95f, 0.45f);
        [SerializeField] private Color offColor = new(0.42f, 0.45f, 0.52f);

        public void ChangeMusic(int delta) => GameOptions.MusicLevel += delta;
        public void ChangeEffects(int delta) => GameOptions.EffectsLevel += delta;
        public void ChangeSensitivity(int delta) => GameOptions.Sensitivity += delta;
        public void ToggleStepHelp() => GameOptions.StepHelp = !GameOptions.StepHelp;

        private void OnEnable()
        {
            GameOptions.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => GameOptions.Changed -= Refresh;

        private void Refresh()
        {
            musicValue.text = Percent(GameOptions.MusicLevel);
            effectsValue.text = Percent(GameOptions.EffectsLevel);
            sensitivityValue.text = GameOptions.SensitivityNames[GameOptions.Sensitivity];
            stepHelpToggle.SetLabel(GameOptions.StepHelp ? "ON" : "OFF");
            stepHelpToggle.SetColor(GameOptions.StepHelp ? onColor : offColor);
        }

        private static string Percent(int level) => $"{level * 100 / GameOptions.VolumeSteps}%";
    }
}
