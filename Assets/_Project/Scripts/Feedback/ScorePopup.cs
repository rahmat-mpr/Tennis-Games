using TMPro;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>Floating "+50" text that rises, faces the player and fades.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class ScorePopup : MonoBehaviour
    {
        [SerializeField] private float lifetime = 0.9f;
        [SerializeField] private float riseSpeed = 0.7f;

        private TMP_Text _text;
        private Transform _viewer;
        private float _age;
        private Color _color;
        private Vector3 _baseScale;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
            _baseScale = transform.localScale;
        }

        public void Show(Vector3 position, string text, Color color, Transform viewer, float scale = 1f)
        {
            gameObject.SetActive(true); // pooled clones start inactive: activate first so Awake has run
            _viewer = viewer;
            _age = 0f;
            _color = color;
            _text.text = text;
            _text.color = color;
            transform.position = position;
            transform.localScale = _baseScale * scale;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= lifetime)
            {
                gameObject.SetActive(false);
                return;
            }

            transform.position += Vector3.up * (riseSpeed * Time.deltaTime);
            if (_viewer) transform.rotation = Quaternion.LookRotation(transform.position - _viewer.position);
            float k = _age / lifetime;
            _text.color = new Color(_color.r, _color.g, _color.b, 1f - k * k);
        }
    }
}
