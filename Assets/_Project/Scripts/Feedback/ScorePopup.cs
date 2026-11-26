using System;
using TMPro;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Floating "+50" text. Without a fly target it rises and fades in place. With one it pops up, then
    /// accelerates into the target (the scoreboard) and reports its arrival so the score can tick there.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class ScorePopup : MonoBehaviour
    {
        [SerializeField] private float lifetime = 0.9f;
        [SerializeField] private float riseSpeed = 0.7f;
        [SerializeField] private float popTime = 0.35f;
        [SerializeField] private float flyTime = 0.5f;

        private TMP_Text _text;
        private Transform _viewer;
        private Transform _flyTo;
        private Action _onArrive;
        private Vector3 _flyFrom;
        private float _age;
        private Color _color;
        private Vector3 _baseScale;
        private float _scale;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
            _baseScale = transform.localScale;
        }

        public void Show(Vector3 position, string text, Color color, Transform viewer, float scale = 1f,
            Transform flyTo = null, Action onArrive = null)
        {
            gameObject.SetActive(true); // pooled clones start inactive: activate first so Awake has run
            _viewer = viewer;
            _flyTo = flyTo;
            _onArrive = onArrive;
            _age = 0f;
            _color = color;
            _scale = scale;
            _text.text = text;
            _text.color = color;
            transform.position = position;
            transform.localScale = _baseScale * scale;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_flyTo) UpdateFlying();
            else UpdateFading();
            if (_viewer && gameObject.activeSelf) transform.rotation = Quaternion.LookRotation(transform.position - _viewer.position);
        }

        private void UpdateFading()
        {
            if (_age >= lifetime)
            {
                gameObject.SetActive(false);
                return;
            }
            transform.position += Vector3.up * (riseSpeed * Time.deltaTime);
            float k = _age / lifetime;
            _text.color = new Color(_color.r, _color.g, _color.b, 1f - k * k);
        }

        private void UpdateFlying()
        {
            if (_age < popTime)
            {
                // Pop: rise and overshoot in size so the player registers the number first.
                transform.position += Vector3.up * (riseSpeed * Time.deltaTime);
                float pop = 1f + 0.35f * Mathf.Sin(Mathf.PI * _age / popTime);
                transform.localScale = _baseScale * (_scale * pop);
                _flyFrom = transform.position;
                return;
            }

            float k = Mathf.Clamp01((_age - popTime) / flyTime);
            float eased = k * k * k; // slow start, fast finish into the board
            transform.position = Vector3.Lerp(_flyFrom, _flyTo.position, eased);
            transform.localScale = _baseScale * (_scale * Mathf.Lerp(1f, 0.6f, eased));
            if (k < 1f) return;

            _onArrive?.Invoke();
            gameObject.SetActive(false);
        }
    }
}
