using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace TennisArcade
{
    /// <summary>
    /// Floating menu target: hit a menu ball into it with the racket, or throw one at it, to press it.
    /// The ball reports the hit from its trigger contact (<see cref="TennisBall"/>).
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class MenuTarget : MonoBehaviour
    {
        /// <summary>Targets on screen now, for the aim assist.</summary>
        public static readonly List<MenuTarget> Live = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Live.Clear(); // static state outlives Play mode when Domain Reload is off

        [SerializeField] private Transform face;
        [SerializeField] private TMP_Text label;
        [SerializeField] private FeedbackHub feedback;
        [SerializeField] private Color color = Color.white;
        [SerializeField] private float cooldown = 0.8f;

        public UnityEvent onHit = new();

        private Vector3 _faceScale;
        private float _readyAt;
        private float _punch;
        private float _phase;

        public void SetLabel(string text)
        {
            if (label) label.text = text;
        }

        private void Awake()
        {
            _faceScale = face.localScale;
            _phase = transform.position.x;
        }

        private void OnEnable()
        {
            Live.Add(this);
            _readyAt = Time.time + 0.5f; // ignore a ball still flying from the previous screen
            _punch = 0f;
        }

        private void OnDisable() => Live.Remove(this);

        /// <summary>A ball flew in at <paramref name="at"/>. Returns false while cooling down (the ball flies on).</summary>
        public bool Hit(Vector3 at)
        {
            if (Time.time < _readyAt) return false;
            _readyAt = Time.time + cooldown;
            _punch = 1f;
            if (feedback) feedback.TargetPop(at, color);
            onHit.Invoke();
            return true;
        }

        private void Update()
        {
            _punch = Mathf.MoveTowards(_punch, 0f, 3f * Time.deltaTime);
            face.localScale = _faceScale * (1f + 0.35f * _punch);
            face.localPosition = new Vector3(0f, 0.05f * Mathf.Sin(1.6f * Time.time + _phase), 0f); // gentle hover
        }

        /// <summary>
        /// Aim assist: the live target whose direction from <paramref name="from"/> is closest to the shot's natural
        /// landing direction, within <paramref name="maxDegrees"/>; null when the shot is not heading at any.
        /// </summary>
        public static Vector3? AssistPoint(Vector3 from, Vector3 landing, float maxDegrees = 22f)
        {
            Vector3 shot = landing - from;
            shot.y = 0f;
            MenuTarget best = null;
            float bestAngle = maxDegrees;
            foreach (MenuTarget target in Live)
            {
                Vector3 to = target.transform.position - from;
                to.y = 0f;
                float angle = Vector3.Angle(shot, to);
                if (angle < bestAngle)
                {
                    bestAngle = angle;
                    best = target;
                }
            }
            return best ? best.transform.position : null;
        }
    }
}
