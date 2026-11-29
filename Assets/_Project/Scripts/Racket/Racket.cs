using System;
using UnityEngine;
using UnityEngine.XR;

namespace TennisArcade
{
    /// <summary>
    /// Racket that rests on the pedestal until a hand takes it (<see cref="Grabber"/>), then stays glued to that
    /// controller: no physics follow, so the pose the hit test reads is exactly the hand's. Hit detection is a swept test in the racket's own frame: each physics step the
    /// ball's previous and current positions are expressed relative to the racket's previous and current poses, and a
    /// sign change across the string plane inside the head ellipse is a hit. This cannot tunnel, however fast the swing.
    /// The face normal is the racket's local X axis (palm direction for a forehand grip).
    /// </summary>
    [DefaultExecutionOrder(-50)] // run before TennisBall.FixedUpdate so PreviousPosition is still last step's
    public class Racket : MonoBehaviour
    {
        [Header("Rig")]
        [SerializeField] private Transform rightHandAnchor;
        [SerializeField] private Transform leftHandAnchor;
        [SerializeField] private Vector3 gripPosition = new(0f, 0f, -0.04f);
        [SerializeField] private Vector3 gripEuler = Vector3.zero;
        [SerializeField] private Transform head;

        [Header("Head shape (metres)")]
        [SerializeField] private float headHalfWidth = 0.15f;
        [SerializeField] private float headHalfLength = 0.18f;
        [SerializeField] private float sweetSpotRadius = 0.065f;

        [Header("Response")]
        [SerializeField, Range(0f, 1f)] private float restitution = 0.8f;
        [SerializeField, Range(0f, 1f)] private float tangentKeep = 0.7f;
        [SerializeField] private float sweetSpotBoost = 1.15f;
        [SerializeField] private float minReturnSpeed = 9f;
        [SerializeField] private float maxReturnSpeed = 32f;

        [Header("Swing feedback")]
        [SerializeField] private TrailRenderer swingTrail;
        [SerializeField] private float trailMinSpeed = 2.5f;
        [SerializeField] private float swingSoundSpeed = 4f;
        [SerializeField] private float swingSoundCooldown = 0.4f;

        /// <summary>Raised on every hit: ball, contact point, swing speed at contact, sweet spot.</summary>
        public event Action<TennisBall, Vector3, float, bool> BallHit;

        /// <summary>Raised once per fast swing (for the whoosh), with the head speed.</summary>
        public event Action<float> Swung;

        private float _swingReadyAt;
        private bool _wasFast;
        private readonly PoseVelocity _motion = new();

        /// <summary>Given the physics landing point, returns a point to steer toward, or null for no help.</summary>
        public Func<Vector3, Vector3?> AssistPointProvider { get; set; }
        public float AimAssist { get; set; }
        public bool LeftHanded { get; private set; }
        public bool IsHeld { get; private set; }
        public XRNode HandNode => LeftHanded ? XRNode.LeftHand : XRNode.RightHand;
        public Vector3 HeadPosition => head.position;
        public float HeadSpeed { get; private set; }

        /// <summary>Where the hand closes on the handle, in world space (the controller origin once held).</summary>
        public Vector3 GripPoint => transform.TransformPoint(Quaternion.Inverse(Quaternion.Euler(gripEuler)) * -gripPosition);

        private Pose _previousPose;
        private bool _hasPrevious;

        /// <summary>Glue the racket to a hand; it stays there (no need to keep squeezing grip) until another hand takes it.</summary>
        public void TakeInHand(bool left)
        {
            IsHeld = true;
            LeftHanded = left;
            transform.SetParent(left ? leftHandAnchor : rightHandAnchor, false);
            transform.SetLocalPositionAndRotation(gripPosition, Quaternion.Euler(gripEuler));
            ResetMotion();
        }

        /// <summary>Put the racket down on <paramref name="slot"/> (the pedestal cradle).</summary>
        public void Rest(Transform slot)
        {
            IsHeld = false;
            transform.SetParent(slot, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            ResetMotion();
        }

        /// <summary>Forget the previous pose and speed, e.g. after the rig jumps, so the jump is not read as a swing.</summary>
        public void ResetMotion()
        {
            _hasPrevious = false;
            _motion.Reset();
            HeadSpeed = 0f;
        }

        private void FixedUpdate()
        {
            if (!IsHeld) return; // lying on the pedestal: it swings at nothing
            var current = new Pose(head.position, head.rotation);
            _motion.Push(current, Time.fixedTime);
            if (!_hasPrevious)
            {
                _previousPose = current;
                _hasPrevious = true;
                return;
            }

            // Light smoothing so tracking jitter does not flicker the trail or retrigger the whoosh.
            HeadSpeed = Mathf.Lerp(HeadSpeed, _motion.PointVelocity(Vector3.zero).magnitude, 0.5f);
            UpdateSwingFeedback();

            for (int i = TennisBall.Active.Count - 1; i >= 0; i--)
                TryHit(TennisBall.Active[i], _previousPose, current);

            _previousPose = current;
        }

        private void TryHit(TennisBall ball, Pose previous, Pose current)
        {
            if (!ball.CanBeHit) return;

            Vector3 a = ToLocal(previous, ball.PreviousPosition);
            Vector3 b = ToLocal(current, ball.Body.position);
            float r = ball.Radius;

            bool crossed = (a.x > 0f) != (b.x > 0f) || Mathf.Abs(b.x) < r;
            if (!crossed) return;

            float t = Mathf.Abs(a.x - b.x) < 1e-6f ? 1f : Mathf.Clamp01(a.x / (a.x - b.x));
            Vector3 local = Vector3.Lerp(a, b, t);
            float ey = local.y / (headHalfWidth + r);
            float ez = local.z / (headHalfLength + r);
            if (ey * ey + ez * ez > 1f) return;

            float side = Mathf.Abs(a.x) > 1e-6f ? Mathf.Sign(a.x) : -Mathf.Sign(b.x);
            var facePoint = new Vector3(0f, local.y, local.z);
            Quaternion contactRotation = Quaternion.Slerp(previous.rotation, current.rotation, t);
            Vector3 contactPosition = Vector3.Lerp(previous.position, current.position, t) + contactRotation * facePoint;
            Vector3 normal = contactRotation * Vector3.right * side;

            // Velocity of the exact string point that met the ball, including the wrist rotation.
            Vector3 racketVelocity = _motion.PointVelocity(facePoint);
            Vector3 ballVelocity = ball.Velocity;
            if (Vector3.Dot(ballVelocity - racketVelocity, normal) >= 0f) return; // already separating

            Vector3 velocity = HitResponse.Reflect(ballVelocity, racketVelocity, normal, restitution, tangentKeep);
            bool sweet = new Vector2(local.y, local.z).magnitude <= sweetSpotRadius;
            if (sweet) velocity *= sweetSpotBoost;

            // Launch from just in front of where the strings are now, at the end of the step, not where they met the
            // ball: the racket keeps moving after contact, and a ball left behind the face gets hit again next step.
            Vector3 start = current.position + current.rotation * facePoint + normal * (r + 0.01f);
            float gravity = -Physics.gravity.y;
            if (velocity.z > 0f)
            {
                velocity = HitResponse.EnsureMinSpeed(velocity, minReturnSpeed);
                Vector3? aim = AssistPointProvider?.Invoke(HitResponse.PredictLanding(start, velocity, gravity, r));
                if (aim.HasValue) velocity = HitResponse.Assist(start, velocity, aim.Value, AimAssist, gravity);
            }
            velocity = Vector3.ClampMagnitude(velocity, maxReturnSpeed);

            ball.Hit(start, velocity);
            float swingSpeed = racketVelocity.magnitude;
            XRInput.Haptic(HandNode, Mathf.Lerp(0.35f, 1f, swingSpeed / 12f), sweet ? 0.09f : 0.06f);
            BallHit?.Invoke(ball, contactPosition, swingSpeed, sweet);
        }

        private void UpdateSwingFeedback()
        {
            // Hysteresis: switch on above the threshold, off only below 60 % of it.
            if (swingTrail) swingTrail.emitting = HeadSpeed > trailMinSpeed * (swingTrail.emitting ? 0.6f : 1f);
            bool fast = HeadSpeed > swingSoundSpeed * (_wasFast ? 0.6f : 1f);
            if (fast && !_wasFast && Time.time >= _swingReadyAt)
            {
                _swingReadyAt = Time.time + swingSoundCooldown;
                Swung?.Invoke(HeadSpeed);
            }
            _wasFast = fast;
        }

        private static Vector3 ToLocal(Pose pose, Vector3 world) => Quaternion.Inverse(pose.rotation) * (world - pose.position);
    }
}
