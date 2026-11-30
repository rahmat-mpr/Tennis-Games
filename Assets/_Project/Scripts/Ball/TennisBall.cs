using System;
using System.Collections.Generic;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// One pooled ball. Gravity and net/target contacts come from PhysX; the ground bounce is done by hand
    /// so the flight matches <see cref="Ballistics"/> exactly and the referee logic sees every bounce.
    /// Round balls go Served → Returned → Resolved. Menu balls (from the pedestal) are Held, on the stand or
    /// in a hand, or Free once thrown, dropped or hit; they never score and only count against menu targets.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TennisBall : MonoBehaviour
    {
        public enum Phase { Served, Returned, Resolved, Held, Free }

        /// <summary>Raised once per ball when the point is decided.</summary>
        public static event Action<TennisBall, ShotOutcome> Resolved;

        /// <summary>Balls currently in play, read by the racket each physics step.</summary>
        public static readonly List<TennisBall> Active = new();

        // Static state outlives Play mode when Domain Reload is off: start every session clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active.Clear();
            Resolved = null;
        }

        [SerializeField] private float radius = 0.045f;
        [SerializeField, Range(0f, 1f)] private float restitution = 0.75f;
        [SerializeField, Range(0f, 1f)] private float bounceFriction = 0.85f;
        [SerializeField] private float despawnDelay = 1.5f;
        [SerializeField] private Transform blobShadow;
        [SerializeField] private float shadowSize = 0.14f;
        [SerializeField] private TrailRenderer trail;

        public Rigidbody Body { get; private set; }
        public Phase State { get; private set; }
        public float Radius => radius;
        public float Restitution => restitution;
        public float BounceFriction => bounceFriction;

        /// <summary>Position at the previous physics step; the racket sweeps between this and the current one.</summary>
        public Vector3 PreviousPosition { get; private set; }

        private TargetManager _targets;
        private FeedbackHub _feedback;
        private float _missZ;
        private int _bouncesWhileServed;
        private float _resolvedAt;
        private Transform _holder;
        private bool _inHand;
        private float _freeUntil;

        private void Awake() => Body = GetComponent<Rigidbody>();

        private void OnEnable() => Active.Add(this);

        private void OnDisable() => Active.Remove(this);

        public void Launch(Vector3 position, Vector3 velocity, TargetManager targets, FeedbackHub feedback, float missZ)
        {
            _targets = targets;
            _feedback = feedback;
            _missZ = missZ;
            _bouncesWhileServed = 0;
            Claimed = false;
            State = Phase.Served;

            transform.position = position;
            gameObject.SetActive(true);
            Body.isKinematic = false;
            Body.position = position;
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.zero;
            PreviousPosition = position;
            SetTrailColor(NormalTrail);
            if (trail) trail.Clear();
        }

        public static readonly Color NormalTrail = new(0.85f, 1f, 0.35f);
        private const float RollingDrag = 1.5f;
        private const float ClaimedTimeout = 6f;
        private const float FreeLifetime = 5f; // a loose menu ball vanishes this long after it was last thrown or hit

        /// <summary>A served ball, a loose menu ball, or one sitting on the stand (hit it off like a tee).</summary>
        public bool CanBeHit => State is Phase.Served or Phase.Free || (State == Phase.Held && !_inHand);

        /// <summary>Menu balls on the stand or loose (catching counts) can be picked up.</summary>
        public bool CanBeGrabbed => State == Phase.Free || (State == Phase.Held && !_inHand);

        public bool InHand => State == Phase.Held && _inHand;

        /// <summary>Velocity for hit tests: a held ball has no physics velocity of its own.</summary>
        public Vector3 Velocity => Body.isKinematic ? Vector3.zero : Body.linearVelocity;

        /// <summary>Menu ball: rest on <paramref name="holder"/> (the stand or a palm) until thrown or hit.</summary>
        public void Hold(Transform holder, bool inHand, FeedbackHub feedback)
        {
            gameObject.SetActive(true);
            if (feedback) _feedback = feedback;
            _targets = null;
            Claimed = false;
            State = Phase.Held;
            _holder = holder;
            _inHand = inHand;
            Body.isKinematic = true;
            FollowHolder();
            PreviousPosition = Body.position;
            if (trail)
            {
                trail.emitting = false;
                trail.Clear();
            }
        }

        /// <summary>Let go of a held menu ball with <paramref name="velocity"/>.</summary>
        public void Throw(Vector3 velocity)
        {
            Release();
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.zero;
        }

        private void Release()
        {
            State = Phase.Free;
            _holder = null;
            _inHand = false;
            _freeUntil = Time.time + FreeLifetime;
            Body.isKinematic = false;
            if (trail) trail.emitting = true;
        }

        private void FollowHolder()
        {
            Body.position = _holder.position;
            transform.position = _holder.position;
        }

        /// <summary>Called by the racket on contact.</summary>
        public void Hit(Vector3 position, Vector3 velocity)
        {
            if (State == Phase.Served) State = Phase.Returned;
            else Release(); // a menu ball off the stand or out of the air stays a menu ball
            Body.position = position;
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.Cross(Vector3.up, velocity) * 2f; // ponytail: cosmetic spin only, no Magnus
            PreviousPosition = position;
        }

        public void Despawn()
        {
            Claimed = false;
            _holder = null;
            _inHand = false;
            if (State is Phase.Held or Phase.Free) State = Phase.Resolved; // so a grabber or stand lets go of it
            gameObject.SetActive(false);
        }

        /// <summary>A ball kid is on the way: stay on court (up to a timeout) so it can be picked up.</summary>
        public bool Claimed { get; set; }

        public void SetBounce(float newRestitution, float newFriction)
        {
            restitution = newRestitution;
            bounceFriction = newFriction;
        }

        /// <summary>Tints the trail (needs a vertex-colour material); used to show a hot streak.</summary>
        public void SetTrailColor(Color color)
        {
            if (!trail) return;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
        }

        private void FixedUpdate()
        {
            if (State == Phase.Held)
            {
                if (_holder) FollowHolder();
                PreviousPosition = Body.position;
                return;
            }

            Vector3 pos = Body.position;
            Vector3 vel = Body.linearVelocity;

            if (pos.y <= radius && vel.y < 0f)
            {
                pos.y = radius;
                Body.position = pos;
                Body.linearVelocity = Ballistics.Bounce(vel, restitution, bounceFriction);
                OnBounce(pos, -vel.y);
            }

            // Rolling on the ground: bleed off horizontal speed so dead balls come to rest for the ball kids.
            if (pos.y <= radius + 0.002f && Mathf.Abs(Body.linearVelocity.y) < 0.6f)
            {
                Vector3 v = Body.linearVelocity;
                float keep = Mathf.Clamp01(1f - RollingDrag * Time.fixedDeltaTime);
                Body.linearVelocity = new Vector3(v.x * keep, 0f, v.z * keep);
            }

            if (State == Phase.Served && pos.z < _missZ)
                Resolve(ShotKind.Missed, 0, null, pos);

            float stayFor = Claimed ? ClaimedTimeout : despawnDelay;
            if (State == Phase.Resolved && Time.time > _resolvedAt + stayFor)
                Despawn();
            else if (State == Phase.Free && Time.time > _freeUntil)
                Despawn();
            else if (pos.y < -2f || Mathf.Abs(pos.z) > 40f || Mathf.Abs(pos.x) > 40f)
            {
                if (State is Phase.Served or Phase.Returned) Resolve(State == Phase.Served ? ShotKind.Missed : ShotKind.Out, 0, null, pos);
                Despawn();
            }

            PreviousPosition = Body.position;
        }

        private void LateUpdate()
        {
            if (State == Phase.Held && _holder) transform.position = _holder.position; // no lag behind the hand on screen
            if (!blobShadow) return;
            // A held ball (on the stand, where it pops in from zero size, or in a hand) needs no ground shadow. Hiding it
            // also keeps the size compensation below away from a near-zero ball scale, where it would blow up.
            bool show = State != Phase.Held;
            if (blobShadow.gameObject.activeSelf != show) blobShadow.gameObject.SetActive(show);
            if (!show) return;
            Vector3 p = transform.position;
            float heightFade = Mathf.Clamp01(1f - p.y / 4f);
            blobShadow.SetPositionAndRotation(new Vector3(p.x, 0.004f, p.z), Quaternion.identity);
            float scale = shadowSize * (0.5f + 0.5f * heightFade) / Mathf.Max(transform.lossyScale.x, 1e-4f);
            blobShadow.localScale = new Vector3(scale, 0.001f, scale);
        }

        private void OnBounce(Vector3 pos, float impactSpeed)
        {
            if (_feedback && impactSpeed > 0.8f) _feedback.Bounce(pos, impactSpeed);

            switch (State)
            {
                case Phase.Served:
                    if (++_bouncesWhileServed >= 2) Resolve(ShotKind.Missed, 0, null, pos);
                    break;
                case Phase.Returned:
                    if (Court.InOpponentCourt(pos, radius))
                    {
                        Target target = _targets ? _targets.FindLandingTarget(pos) : null;
                        Resolve(ShotKind.In, target ? target.Points : _targets ? _targets.CourtPoints : 0, target, pos);
                    }
                    else
                    {
                        Resolve(ShotKind.Out, 0, null, pos);
                    }
                    break;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            // Menu ball: a thrown or hit ball that flies into a menu target presses it and is used up.
            if (State == Phase.Free && Body.linearVelocity.sqrMagnitude > 4f && other.TryGetComponent(out MenuTarget menuTarget)
                && menuTarget.Hit(Body.position))
            {
                Despawn();
                return;
            }
            if (State != Phase.Returned) return;
            if (other.TryGetComponent(out Target target) && target.IsFloating && target.IsAlive)
                Resolve(ShotKind.In, target.Points, target, Body.position);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_feedback && collision.relativeVelocity.sqrMagnitude > 1f)
                _feedback.Net(collision.GetContact(0).point);
        }

        private void Resolve(ShotKind kind, int points, Target target, Vector3 pos)
        {
            State = Phase.Resolved;
            _resolvedAt = Time.time;
            Resolved?.Invoke(this, new ShotOutcome(kind, points, target, pos));
        }
    }
}
