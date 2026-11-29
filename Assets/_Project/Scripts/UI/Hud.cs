using TMPro;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>Score on the stadium's big screen plus a message line and results near the player. No canvas, no UI raycasts.</summary>
    public class Hud : MonoBehaviour
    {
        [SerializeField] private GameObject scoreboard;
        [SerializeField] private GameObject idleScreen;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text comboText;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private TMP_Text resultsText;
        [SerializeField] private TMP_Text highScoreText;
        [SerializeField] private Renderer[] stars;
        [SerializeField] private GameObject resultsPanel;

        private static readonly Color Gold = new(1f, 0.82f, 0.2f);
        private static readonly Color StarOff = new(0.4f, 0.43f, 0.52f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock _block;
        private float _messageHideAt;
        private float _messagePunch;
        private float _scorePunch;
        private float[] _starPunch;
        private Vector3 _starScale;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _starPunch = new float[stars.Length];
            if (stars.Length > 0) _starScale = stars[0].transform.localScale;
            ShowStars(false);
        }

        /// <summary>The big screen shows the live score during a round and the title otherwise.</summary>
        public void ShowScoreboard(bool visible)
        {
            scoreboard.SetActive(visible);
            idleScreen.SetActive(!visible);
        }

        public void SetScore(int score) => scoreText.text = score.ToString("N0");

        /// <summary>Called when a flying "+N" lands on the board.</summary>
        public void PulseScore() => _scorePunch = 1f;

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
            bool visible = !string.IsNullOrEmpty(text);
            resultsText.gameObject.SetActive(visible);
            if (resultsPanel) resultsPanel.SetActive(visible);
        }

        public void SetHighScores(string text) => highScoreText.text = text;

        public void ShowStars(bool visible)
        {
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].gameObject.SetActive(visible);
                SetStarColor(i, StarOff);
            }
        }

        /// <summary>Lights star <paramref name="index"/> with a pop.</summary>
        public void LightStar(int index)
        {
            if (index < 0 || index >= stars.Length) return;
            SetStarColor(index, Gold);
            _starPunch[index] = 1f;
        }

        private void SetStarColor(int index, Color color)
        {
            _block.SetColor(BaseColorId, color);
            stars[index].SetPropertyBlock(_block);
        }

        private void Update()
        {
            _scorePunch = Mathf.MoveTowards(_scorePunch, 0f, 4f * Time.deltaTime);
            scoreText.transform.localScale = Vector3.one * (1f + 0.25f * _scorePunch);

            for (int i = 0; i < stars.Length; i++)
            {
                _starPunch[i] = Mathf.MoveTowards(_starPunch[i], 0f, 3f * Time.deltaTime);
                stars[i].transform.localScale = _starScale * (1f + 0.6f * _starPunch[i]);
                stars[i].transform.Rotate(0f, 0f, 60f * Time.deltaTime);
            }

            if (!messageText.gameObject.activeSelf) return;
            _messagePunch = Mathf.MoveTowards(_messagePunch, 0f, 5f * Time.deltaTime);
            messageText.transform.localScale = Vector3.one * (1f + 0.3f * _messagePunch);
            if (Time.time >= _messageHideAt) messageText.gameObject.SetActive(false);
        }
    }
}
