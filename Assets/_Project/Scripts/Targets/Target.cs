using TMPro;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>A scoring target: a disc on the opponent court (scored on bounce) or a floating orb (scored on touch).</summary>
    public class Target : MonoBehaviour
    {
        [SerializeField] private bool floating;
        [SerializeField] private bool golden;
        [SerializeField] private int points = 10;
        [SerializeField] private float radius = 0.5f;
        [SerializeField] private Color color = Color.white;
        [SerializeField] private float moveAmplitude = 1.5f;
        [SerializeField] private float moveSpeed = 1.2f;
        [SerializeField] private Transform pulse; // floor targets: glow band that breathes so it catches the eye
        [SerializeField] private TMP_Text pointsLabel; // floor targets: the standing number

        public bool IsFloating => floating;
        public bool IsGolden => golden;
        public int Points => points;
        public float Radius => radius;
        public Color Color => color;
        public bool IsAlive { get; private set; }

        private Vector3 _basePosition;
        private bool _moving;
        private float _phase;
        private Vector3 _pulseScale;

        private void Awake()
        {
            if (pulse) _pulseScale = pulse.localScale;
        }

        /// <summary>Set by <see cref="TargetManager"/> from the <see cref="ScoringRules"/> asset.</summary>
        public void SetPoints(int value)
        {
            points = value;
            if (pointsLabel) pointsLabel.text = value.ToString();
        }

        public void Place(Vector3 position, bool moving)
        {
            _basePosition = position;
            _moving = moving;
            _phase = Random.value * Mathf.PI * 2f;
            transform.position = position;
            IsAlive = true;
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            IsAlive = false;
            gameObject.SetActive(false);
        }

        public bool ContainsLanding(Vector3 p)
        {
            if (!IsAlive || floating) return false;
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        private void Update()
        {
            if (!floating)
            {
                if (pulse) pulse.localScale = Vector3.Scale(_pulseScale, new Vector3(1f, 1f + 0.3f * Mathf.Sin(Time.time * 3f + _phase), 1f));
                return;
            }
            float time = Time.time * moveSpeed + _phase;
            Vector3 offset = Vector3.up * (Mathf.Sin(time * 1.7f) * 0.12f);
            if (_moving) offset += Vector3.right * (Mathf.Sin(time) * moveAmplitude);
            transform.position = _basePosition + offset;
            transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
        }
    }
}
