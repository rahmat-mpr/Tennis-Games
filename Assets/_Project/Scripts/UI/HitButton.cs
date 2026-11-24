using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace TennisArcade
{
    /// <summary>Diegetic menu button: swing the racket through the block to press it. Doubles as a swing tutorial.</summary>
    public class HitButton : MonoBehaviour
    {
        [SerializeField] private Racket racket;
        [SerializeField] private FeedbackHub feedback;
        [SerializeField] private Transform body;
        [SerializeField] private TMP_Text label;
        [SerializeField] private float minSwingSpeed = 0.8f;
        [SerializeField] private float padding = 0.1f;
        [SerializeField] private float cooldown = 0.6f;

        public UnityEvent onPressed = new();

        private Vector3 _bodyScale;
        private float _readyAt;
        private float _punch;

        public void SetLabel(string text)
        {
            if (label) label.text = text;
        }

        private void Awake() => _bodyScale = body.localScale;

        private void OnEnable()
        {
            _readyAt = Time.time + 0.4f; // ignore the swing that opened this menu
            _punch = 0f;
            body.localScale = _bodyScale;
        }

        private void Update()
        {
            _punch = Mathf.MoveTowards(_punch, 0f, 4f * Time.deltaTime);
            body.localScale = _bodyScale * (1f + 0.25f * _punch);

            if (Time.time < _readyAt || !racket || racket.HeadSpeed < minSwingSpeed) return;

            // Body is a unit cube: inside means |local| <= 0.5 on every axis, padded in world metres.
            Vector3 local = body.InverseTransformPoint(racket.HeadPosition);
            Vector3 scale = body.lossyScale;
            if (Mathf.Abs(local.x) <= 0.5f + padding / scale.x &&
                Mathf.Abs(local.y) <= 0.5f + padding / scale.y &&
                Mathf.Abs(local.z) <= 0.5f + padding / scale.z)
                Press();
        }

        public void Press()
        {
            _readyAt = Time.time + cooldown;
            _punch = 1f;
            if (feedback) feedback.Button(body.position);
            if (racket) XRInput.Haptic(racket.HandNode, 0.6f, 0.08f);
            onPressed.Invoke();
        }
    }
}
