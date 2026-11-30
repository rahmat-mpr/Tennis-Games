using System;
using UnityEngine;
using UnityEngine.XR;

namespace TennisArcade
{
    /// <summary>
    /// One hand. Squeeze grip (or trigger) near the racket handle to take the racket (it then stays in that hand), or
    /// near a menu ball to hold it; let go to throw. A thrown ball heading roughly at a menu target is bent toward it.
    /// ponytail: own grab instead of XRI interactables: the racket must sit exactly on the controller for the swept
    /// hit test, and the capture bot drives <see cref="Gripping"/> without an input device.
    /// </summary>
    [DefaultExecutionOrder(-60)] // grabs and throws land before the racket and the balls step
    public class Grabber : MonoBehaviour
    {
        [SerializeField] private bool left;
        [SerializeField] private Racket racket;
        [SerializeField] private Transform palm;
        [SerializeField] private float racketReach = 0.13f;
        [SerializeField] private float ballReach = 0.15f;
        [Tooltip("Hand speed at release is a little short of what players feel they threw.")]
        [SerializeField] private float throwScale = 1.1f;
        [SerializeField, Range(0f, 1f)] private float throwAssist = 0.6f;
        [Tooltip("Slower than this (a toss for the racket) is never steered.")]
        [SerializeField] private float assistMinSpeed = 3f;

        private const int Samples = 6; // ~0.07-0.1 s of palm positions for the release velocity

        /// <summary>Grab state; the capture bot replaces it. Defaults to the controller's grip or trigger, whichever the player reaches for.</summary>
        public Func<bool> Gripping;

        /// <summary>Given a throw (start, velocity, landing), a point to steer toward, or null for no help.</summary>
        public Func<BallLaunch, Vector3?> AssistPointProvider { get; set; }

        public bool IsLeft => left;
        public Transform Palm => palm;
        public float ThrowScale => throwScale;
        public TennisBall Held { get; private set; }

        public XRNode Node => left ? XRNode.LeftHand : XRNode.RightHand;
        public bool HoldsRacket => racket.IsHeld && racket.LeftHanded == left;

        private readonly Vector3[] _positions = new Vector3[Samples];
        private readonly float[] _times = new float[Samples];
        private int _sample;
        private bool _wasGripping;
        private bool _wasNear;

        /// <summary>Forget the palm's recent positions, e.g. after the rig jumps, so a throw right after it is not flung.</summary>
        public void ResetMotion() => _sample = 0;

        private void Awake() => Gripping ??= () => XRInput.IsPressed(Node, CommonUsages.gripButton) || XRInput.IsPressed(Node, CommonUsages.triggerButton);

        private void FixedUpdate()
        {
            _positions[_sample % Samples] = palm.position;
            _times[_sample % Samples] = Time.fixedTime;
            _sample++;

            if (Held && !Held.InHand) Held = null; // despawned with the menu, or knocked out of the hand
            bool gripping = Gripping();
            if (gripping && !_wasGripping && !Held) TryGrab();
            else if (!gripping && _wasGripping && Held) Throw();
            _wasGripping = gripping;

            // A light tick when an empty hand comes within reach of something it can take.
            bool near = !Held && FindNearest(out _, out _);
            if (near && !_wasNear) XRInput.Haptic(Node, 0.15f, 0.02f);
            _wasNear = near;
        }

        private void TryGrab()
        {
            if (!FindNearest(out TennisBall ball, out bool takeRacket)) return;
            if (takeRacket) racket.TakeInHand(left);
            else
            {
                Held = ball;
                ball.Hold(palm, true, null);
            }
            XRInput.Haptic(Node, 0.5f, 0.05f);
        }

        /// <summary>The closest thing this hand can take: the racket handle (unless it already holds it) or a menu ball.</summary>
        private bool FindNearest(out TennisBall ball, out bool takeRacket)
        {
            ball = null;
            takeRacket = false;
            if (HoldsRacket) return false; // the racket hand is busy
            Vector3 p = palm.position;
            float best = float.MaxValue;
            float racketSqr = (racket.GripPoint - p).sqrMagnitude;
            if (racketSqr < racketReach * racketReach)
            {
                best = racketSqr;
                takeRacket = true;
            }
            foreach (TennisBall b in TennisBall.Active)
            {
                if (!b.CanBeGrabbed) continue;
                float d = (b.Body.position - p).sqrMagnitude;
                if (d < ballReach * ballReach && d < best)
                {
                    best = d;
                    ball = b;
                    takeRacket = false;
                }
            }
            return takeRacket || ball;
        }

        private void Throw()
        {
            Vector3 velocity = ReleaseVelocity() * throwScale;
            Vector3 start = Held.Body.position;
            float gravity = -Physics.gravity.y;
            if (new Vector2(velocity.x, velocity.z).magnitude > assistMinSpeed)
            {
                Vector3? aim = AssistPointProvider?.Invoke(new BallLaunch(start, velocity, HitResponse.PredictLanding(start, velocity, gravity, Held.Radius)));
                if (aim.HasValue) velocity = HitResponse.Assist(start, velocity, aim.Value, throwAssist, gravity);
            }
            Held.Throw(velocity);
            Held = null;
        }

        /// <summary>Palm velocity over the last few physics steps: steadier than one step, still current enough.</summary>
        private Vector3 ReleaseVelocity()
        {
            int count = Mathf.Min(_sample, Samples);
            if (count < 2) return Vector3.zero;
            int newest = (_sample - 1) % Samples, oldest = (_sample - count) % Samples;
            float dt = _times[newest] - _times[oldest];
            return dt > 1e-4f ? (_positions[newest] - _positions[oldest]) / dt : Vector3.zero;
        }
    }
}
