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

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _block;
        private Vector3 _faceScale;
        private float _readyAt;
        private float _punch;
        private float _phase;

        public void SetLabel(string text)
        {
            if (label) label.text = text;
        }

        /// <summary>True when dark lettering reads better than white on this fill colour.</summary>
        public static bool IsBright(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b > 0.6f;

        /// <summary>Lettering colour for a face of this fill colour.</summary>
        public static Color LabelColorFor(Color fill) => IsBright(fill) ? new Color(0.06f, 0.08f, 0.2f) : Color.white;

        /// <summary>Recolours the face at runtime (the rim glows brighter, as built), e.g. a toggle that is switched off.</summary>
        public void SetColor(Color c)
        {
            color = c;
            _block ??= new MaterialPropertyBlock();
            Tint(face.Find("Fill"), c);
            Tint(face.Find("Rim"), c * 1.8f);
            if (label) label.color = LabelColorFor(c);
        }

        private void Tint(Transform part, Color c)
        {
            if (!part || !part.TryGetComponent(out Renderer renderer)) return;
            _block.SetColor(BaseColorId, c);
            renderer.SetPropertyBlock(_block);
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
        /// Aim assist: the live target the ball is heading for, or null when it is heading at none. For each target it
        /// finds where the ball will be once it has travelled that far and measures the miss as an angle from the start,
        /// so height counts too: targets stacked in a column (the Settings rows) are told apart. Only targets within
        /// <paramref name="maxDegrees"/> of the shot's direction, sideways and overall, can be picked.
        /// </summary>
        public static Vector3? AssistPoint(BallLaunch shot, float maxDegrees = 22f)
        {
            var flatVelocity = new Vector3(shot.Velocity.x, 0f, shot.Velocity.z);
            float speed = flatVelocity.magnitude;
            if (speed < 0.5f) return null;
            float gravity = -Physics.gravity.y;
            MenuTarget best = null;
            float bestMiss = maxDegrees;
            foreach (MenuTarget target in Live)
            {
                Vector3 to = target.transform.position - shot.Start;
                var flatTo = new Vector3(to.x, 0f, to.z);
                if (Vector3.Angle(flatVelocity, flatTo) > maxDegrees) continue;
                Vector3 there = Ballistics.PositionAt(shot.Start, shot.Velocity, flatTo.magnitude / speed, gravity);
                float miss = Vector3.Angle(there - shot.Start, to);
                if (miss < bestMiss)
                {
                    bestMiss = miss;
                    best = target;
                }
            }
            return best ? best.transform.position : null;
        }
    }
}
