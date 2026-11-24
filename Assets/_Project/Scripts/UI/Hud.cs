using TMPro;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>World-space scoreboard over the net plus a message line near the player. No canvas, no UI raycasts.</summary>
    public class Hud : MonoBehaviour
    {
        [SerializeField] private GameObject scoreboard;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text comboText;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private TMP_Text resultsText;
        [SerializeField] private TMP_Text highScoreText;

        private static readonly Color Gold = new(1f, 0.82f, 0.2f);
        private float _messageHideAt;
        private float _messagePunch;

        public void ShowScoreboard(bool visible) => scoreboard.SetActive(visible);

        public void SetScore(int score) => scoreText.text = score.ToString("N0");

        public void SetTime(float seconds)
        {
            int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            timeText.text = $"{s / 60}:{s % 60:00}";
            timeText.color = s <= 10 ? new Color(1f, 0.4f, 0.35f) : Color.white;
        }

        public void SetCombo(int combo, int multiplier, bool golden)
        {
            string text = combo >= 2 ? $"COMBO {combo}  x{multiplier}" : "";
            if (golden) text += text.Length > 0 ? "   GOLD x2" : "GOLD x2";
            comboText.text = text;
            comboText.color = golden ? Gold : new Color(0.55f, 0.95f, 1f);
        }

        public void Flash(string text, Color color, float duration)
        {
            messageText.text = text;
            messageText.color = color;
            messageText.gameObject.SetActive(true);
            _messageHideAt = Time.time + duration;
            _messagePunch = 1f;
        }

        public void ShowResults(string text)
        {
            resultsText.text = text;
            resultsText.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void SetHighScores(string text) => highScoreText.text = text;

        private void Update()
        {
            if (!messageText.gameObject.activeSelf) return;
            _messagePunch = Mathf.MoveTowards(_messagePunch, 0f, 5f * Time.deltaTime);
            messageText.transform.localScale = Vector3.one * (1f + 0.3f * _messagePunch);
            if (Time.time >= _messageHideAt) messageText.gameObject.SetActive(false);
        }
    }
}
