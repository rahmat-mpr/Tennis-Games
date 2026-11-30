using System;
using System.Collections;
using UnityEngine;

namespace TennisArcade.Capture
{
    /// <summary>
    /// Plays like a person for preview captures (no headset). In the menu it takes the racket off the pedestal, throws
    /// balls at targets or tosses one up and hits it; in a round it winds up and swings at incoming balls; its head
    /// follows the ball. It only moves the controllers and the head and squeezes the grips; grabbing, hit detection,
    /// ball response, scoring and feedback are the normal game code.
    /// </summary>
    [DefaultExecutionOrder(-100)] // poses must be set before the grabbers and Racket.FixedUpdate sample them
    public class DemoAutoPlayer : MonoBehaviour
    {
        public Transform Controller;     // right hand: takes the racket
        public Transform LeftController; // left hand: fetches, throws and tosses balls
        public Transform Head;
        public Racket Racket;
        public GameManager Game; // optional: without it the player behaves as if a round is always running
        public Vector3 HeadPosition = new(0f, 1.6f, -12.6f);
        public float SwingSpeed = 6.5f;
        public float FaceTiltDegrees = -10f; // negative = strings open toward the sky
        public float AimAssist = 0.97f;      // close to the aim point, with a little human miss left in
        public Transform MenuAim;            // optional: the menu target a toss-and-hit goes for (else straight ahead, NORMAL)

        private const float WindUp = 0.22f;       // seconds from rest at the backswing to contact
        private const float FollowThrough = 0.2f; // seconds from contact to rest
        private const float StrikeHeight = 1.2f;  // where a tossed ball is hit on its way down

        private static readonly Vector3 ReadyOffset = new(0.25f, -0.3f, 0.45f); // racket head from the eyes: low right
        private static readonly Quaternion ReadyRotation = Quaternion.LookRotation(new Vector3(-0.2f, 0.8f, 0.55f), Vector3.left);
        private static readonly Vector3 MenuFocus = new(0f, 1.2f, -10f);
        private static readonly Vector3 ResultsFocus = new(0f, 1.75f, -9.9f);
        private static readonly Vector3 BallBotFocus = new(0f, 1.0f, 10f);

        /// <summary>One hand driven as a palm position (the racket hand switches to racket poses once it holds it).</summary>
        private sealed class Hand
        {
            public Transform Controller;
            public Grabber Grabber;
            public Vector3 IdleOffset;
            public Vector3 Palm;
            public Vector3 Velocity;
            public Func<Vector3> Goal; // null = rest by the side
            public bool Exact;         // follow Goal exactly (a throw) instead of easing toward it
            public bool Gripping;

            public void Step(Vector3 head, float dt)
            {
                Vector3 goal = Goal?.Invoke() ?? head + IdleOffset;
                Palm = Exact ? goal : Vector3.SmoothDamp(Palm, goal, ref Velocity, 0.12f, Mathf.Infinity, dt);
                Controller.position = Palm - Controller.rotation * Grabber.Palm.localPosition;
            }
        }

        private Hand _right, _left;
        private Pedestal _pedestal;
        private TennisBall _target;
        private Vector3 _strikePoint;
        private float _strikeTime = float.NegativeInfinity;
        private float _side = 1f; // +1 forehand (right), -1 backhand
        private bool _servePrepared; // racket back before the toss, out of the ball's way
        private bool _racketMode;
        private Vector3 _headLocal;
        private Vector3 _racketHead;
        private Vector3 _racketVelocity;
        private Quaternion _racketRotation;
        private Func<Vector3> _lookOverride;
        private Quaternion _look;
        private float _lean;
        private SnapStep _snap;
        private BallMachine _machine;
        private Transform _rig;
        private float _rigX;
        private float _stepAt = -1f; // when the bot may next snap-step toward an announced wide serve; -1 = not noticed yet

        /// <summary>True while a menu action (take the racket, throw, serve) is still playing out.</summary>
        public bool Busy { get; private set; }

        public void GrabRacket() => StartCoroutine(Act(GrabRacketRoutine()));
        public void Throw(Transform target) => StartCoroutine(Act(ThrowRoutine(target)));
        public void Serve() => StartCoroutine(Act(ServeRoutine()));

        /// <summary>Look over a panel spot by spot (offsets from <paramref name="panel"/>), the way a person reads it.</summary>
        public void Read(Transform panel, Vector3[] spots, float secondsEach) => StartCoroutine(Act(ReadRoutine(panel, spots, secondsEach)));

        private void Start()
        {
            _right = new Hand { Controller = Controller, IdleOffset = new Vector3(0.22f, -0.7f, 0.12f) };
            _left = new Hand { Controller = LeftController, IdleOffset = new Vector3(-0.22f, -0.7f, 0.12f) };
            foreach (Grabber grabber in FindObjectsByType<Grabber>(FindObjectsSortMode.None))
            {
                Hand hand = grabber.IsLeft ? _left : _right;
                hand.Grabber = grabber;
                grabber.Gripping = () => hand.Gripping;
            }
            foreach (Hand hand in new[] { _right, _left })
            {
                hand.Controller.rotation = Quaternion.Euler(15f, 0f, 0f);
                hand.Palm = HeadPosition + hand.IdleOffset;
            }
            _pedestal = FindAnyObjectByType<Pedestal>();
            _snap = FindAnyObjectByType<SnapStep>();
            _machine = FindAnyObjectByType<BallMachine>();
            _rig = Head.root;
            _rigX = _rig.position.x;
            _look = Quaternion.LookRotation(MenuFocus - HeadPosition);
            // Demo only: aim every shot at a live target so the preview shows targets popping.
            Func<BallLaunch, Vector3?> fallback = Racket.AssistPointProvider;
            Racket.AssistPointProvider = shot => (MenuAim && State == GameManager.State.Menu ? MenuAim.position : PickAimPoint(shot.Landing.y))
                ?? fallback?.Invoke(shot);
        }

        /// <summary>The golden orb whenever it is up (a person goes for the ×2), otherwise a random floor disc.</summary>
        private static Vector3? PickAimPoint(float groundY)
        {
            var live = new System.Collections.Generic.List<Target>();
            foreach (Target t in FindObjectsByType<Target>(FindObjectsSortMode.None))
            {
                if (!t.IsAlive) continue;
                if (t.IsGolden) return t.transform.position;
                if (!t.IsFloating) live.Add(t);
            }
            if (live.Count == 0) return null;
            Vector3 p = live[UnityEngine.Random.Range(0, live.Count)].transform.position;
            return new Vector3(p.x, groundY, p.z);
        }

        private GameManager.State State => Game ? Game.Current : GameManager.State.Playing;

        /// <summary>A snap step moved the whole rig: carry the bot's world-space poses along with it.</summary>
        private void FollowRig()
        {
            float dx = _rig.position.x - _rigX;
            if (dx == 0f) return;
            _rigX = _rig.position.x;
            var d = new Vector3(dx, 0f, 0f);
            HeadPosition += d;
            _racketHead += d;
            _right.Palm += d;
            _left.Palm += d;
        }

        private void FixedUpdate()
        {
            FollowRig();
            StepTowardWideServe(Time.fixedTime);
            Racket.AimAssist = AimAssist;
            float dt = Time.fixedDeltaTime;
            if (Racket.IsHeld && !Racket.LeftHanded) StepRacket(Time.fixedTime, dt);
            else
            {
                _racketMode = false;
                _right.Step(HeadPosition, dt);
            }
            _left.Step(HeadPosition, dt);
        }

        /// <summary>
        /// A wide serve is announced: like a person, finish the stroke first, notice the cue and look at the lane, then
        /// step over until the ball will arrive within reach, settling for a moment after each step.
        /// </summary>
        private void StepTowardWideServe(float now)
        {
            if (!_snap || !_machine || _machine.WideStrike is not Vector3 wide)
            {
                _stepAt = -1f;
                return;
            }
            if (_stepAt < 0f)
            {
                if (InSwing(now)) return; // still hitting the last ball
                _stepAt = now + UnityEngine.Random.Range(0.45f, 0.75f); // reaction: see the orange eyes and the lane, decide
            }
            if (now < _stepAt || _snap.Busy || Mathf.Abs(wide.x - HeadPosition.x) <= 0.9f) return;
            Debug.Log($"[Capture] snap step toward wide serve at x={wide.x:F2} (head x={HeadPosition.x:F2}) t={Time.time:F2}");
            _snap.Step(wide.x > HeadPosition.x ? 1 : -1);
            _stepAt = now + UnityEngine.Random.Range(0.3f, 0.45f); // land, look again, then maybe one more
        }

        // ---------------------------------------------------------------- racket hand

        private void StepRacket(float now, float dt)
        {
            if (!_racketMode)
            {
                // Just taken: carry on from wherever the racket is in the hand.
                _racketMode = true;
                _headLocal = Controller.InverseTransformPoint(Racket.HeadPosition);
                _racketHead = Racket.HeadPosition;
                _racketRotation = Controller.rotation;
                _racketVelocity = Vector3.zero;
            }

            bool swinging = InSwing(now);
            if (!swinging && (!_target || !_target.CanBeHit || now > _strikeTime)) PickTarget(now);
            swinging = InSwing(now);

            Vector3 goal = HeadPosition + ReadyOffset;
            Quaternion goalRotation = ReadyRotation;
            Quaternion stroke = Quaternion.AngleAxis(FaceTiltDegrees, Vector3.right) * Quaternion.LookRotation(_side > 0f ? Vector3.right : Vector3.left, Vector3.up);
            if (swinging)
            {
                goal = SwingPoint(now - _strikeTime);
                _racketVelocity = (goal - _racketHead) / dt;
                _racketHead = goal;
                _racketRotation = stroke;
            }
            else
            {
                if (_target || _servePrepared)
                {
                    goal = SwingPoint(-WindUp); // take the racket back and wait for the ball
                    goalRotation = stroke;
                }
                _racketHead = Vector3.SmoothDamp(_racketHead, goal, ref _racketVelocity, 0.12f, Mathf.Infinity, dt);
                _racketRotation = Quaternion.Slerp(_racketRotation, goalRotation, 1f - Mathf.Exp(-12f * dt));
            }
            Controller.SetPositionAndRotation(_racketHead - _racketRotation * _headLocal, _racketRotation);
        }

        private bool InSwing(float now) => _target && now >= _strikeTime - WindUp && now <= _strikeTime + FollowThrough;

        /// <summary>
        /// Racket head at <paramref name="u"/> seconds from contact: it accelerates from rest at the backswing to
        /// <see cref="SwingSpeed"/> at contact, then slows to rest, curving out on the way back and across the body after.
        /// </summary>
        private Vector3 SwingPoint(float u)
        {
            float f = u < 0f ? u + u * u / (2f * WindUp) : u - u * u / (2f * FollowThrough); // distance in "seconds at full speed"
            return _strikePoint + new Vector3(-_side * 12f * f * Mathf.Abs(f), 1.5f * f, SwingSpeed * f);
        }

        private void PickTarget(float now)
        {
            _target = null;
            float strikeZ = HeadPosition.z + 0.35f;
            foreach (TennisBall ball in TennisBall.Active)
            {
                if (ball.State != TennisBall.Phase.Served || ball.Body.linearVelocity.z >= 0f) continue;
                if (Predict(ball, strikeZ, out Vector3 point, out float time))
                {
                    _target = ball;
                    _strikePoint = point;
                    _strikeTime = now + time;
                    _side = point.x >= HeadPosition.x ? 1f : -1f;
                    return;
                }
            }
        }

        // Same flight rules as TennisBall: gravity plus the scripted ground bounce.
        private static bool Predict(TennisBall ball, float strikeZ, out Vector3 point, out float time)
        {
            Vector3 p = ball.Body.position;
            Vector3 v = ball.Body.linearVelocity;
            float g = -Physics.gravity.y;
            const float dt = 1f / 240f;
            for (time = 0f; time < 3f; time += dt)
            {
                v += g * dt * Vector3.down;
                p += v * dt;
                if (p.y <= ball.Radius && v.y < 0f)
                {
                    p.y = ball.Radius;
                    v = Ballistics.Bounce(v, ball.Restitution, ball.BounceFriction);
                }
                if (p.z <= strikeZ)
                {
                    point = p;
                    return true;
                }
            }
            point = p;
            return false;
        }

        // ---------------------------------------------------------------- menu actions

        private IEnumerator Act(IEnumerator routine)
        {
            Busy = true;
            yield return routine;
            _lookOverride = null;
            Busy = false;
        }

        private IEnumerator GrabRacketRoutine()
        {
            _lookOverride = () => Racket.GripPoint;
            yield return Reach(_right, () => Racket.GripPoint);
            yield return Squeeze(_right);
            _right.Gripping = false; // the racket stays in the hand
            _right.Goal = null;
        }

        /// <summary>Take the ball off the stand with the left hand.</summary>
        private IEnumerator FetchBall()
        {
            TennisBall ball;
            while (!(ball = _pedestal.BallOnStand)) yield return new WaitForFixedUpdate();
            _lookOverride = () => ball.transform.position;
            yield return Reach(_left, () => ball.Body.position);
            yield return Squeeze(_left);
        }

        private IEnumerator ThrowRoutine(Transform target)
        {
            yield return FetchBall();
            _lookOverride = () => target.position;
            Vector3 release = HeadPosition + new Vector3(-0.2f, -0.15f, 0.35f);
            // The flight a person would aim for; the grabber scales the hand speed up, so move the hand that much slower.
            Vector3 velocity = Ballistics.LaunchVelocity(release, target.position, 0.7f, -Physics.gravity.y) / _left.Grabber.ThrowScale;
            const float run = 0.1f; // steady hand speed for the grabber's release window
            Vector3 runStart = release - velocity * run;
            yield return Reach(_left, () => runStart);
            yield return Sweep(_left, runStart, velocity, run);
            _left.Gripping = false;
            yield return new WaitForFixedUpdate(); // the grabber lets go on its next step
            _left.Exact = false;
            _left.Goal = () => release + velocity.normalized * 0.15f + Vector3.down * 0.15f; // follow through
            yield return new WaitForSeconds(0.3f);
            _left.Goal = null;
            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>Toss the ball up in front of the racket side and hit it on the way down, at <see cref="MenuAim"/> or straight at NORMAL.</summary>
        private IEnumerator ServeRoutine()
        {
            yield return FetchBall();
            Vector3 tossFrom = HeadPosition + new Vector3(0.28f, -0.5f, 0.42f);
            _lookOverride = () => tossFrom + Vector3.up * 0.3f;
            // Racket back first: from the ready pose it would sit right where the ball goes up.
            _strikePoint = new Vector3(tossFrom.x, StrikeHeight, tossFrom.z);
            _side = 1f;
            _servePrepared = true;
            yield return Reach(_left, () => tossFrom);
            yield return new WaitForSeconds(0.3f);
            TennisBall ball = _left.Grabber.Held;
            yield return Sweep(_left, tossFrom, Vector3.up * (2.6f / _left.Grabber.ThrowScale), 0.1f);
            _left.Gripping = false;
            yield return new WaitForFixedUpdate(); // released and flying up
            _left.Exact = false;
            _left.Goal = null;
            if (!ball || ball.State != TennisBall.Phase.Free)
            {
                _servePrepared = false;
                yield break;
            }

            _lookOverride = () => ball.transform.position;
            float g = -Physics.gravity.y;
            float time = Ballistics.TimeToHeight(ball.Body.position, ball.Body.linearVelocity, StrikeHeight, g);
            _strikePoint = Ballistics.PositionAt(ball.Body.position, ball.Body.linearVelocity, time, g);
            _strikeTime = Time.fixedTime + time;
            _side = 1f;
            _target = ball;
            _servePrepared = false;
            while (ball.State == TennisBall.Phase.Free && ball.CanBeHit && Time.fixedTime < _strikeTime + FollowThrough + 0.2f)
            {
                if (ball.Body.linearVelocity.z > 2f) break; // hit: watch it go
                yield return new WaitForFixedUpdate();
            }
            yield return new WaitForSeconds(0.6f);
        }

        private IEnumerator ReadRoutine(Transform panel, Vector3[] spots, float secondsEach)
        {
            foreach (Vector3 spot in spots)
            {
                _lookOverride = () => panel.position + spot;
                yield return new WaitForSeconds(secondsEach);
            }
        }

        /// <summary>Move a hand's palm to <paramref name="goal"/> and wait until it is there.</summary>
        private static IEnumerator Reach(Hand hand, Func<Vector3> goal)
        {
            hand.Exact = false;
            hand.Goal = goal;
            for (float t = 0f; t < 2f && (hand.Palm - goal()).sqrMagnitude > 0.01f * 0.01f; t += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();
        }

        private static IEnumerator Squeeze(Hand hand)
        {
            hand.Gripping = true;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        /// <summary>Move a palm at a steady <paramref name="velocity"/> from <paramref name="from"/> for <paramref name="seconds"/> (a throw).</summary>
        private static IEnumerator Sweep(Hand hand, Vector3 from, Vector3 velocity, float seconds)
        {
            hand.Exact = true;
            float start = Time.fixedTime;
            hand.Goal = () => from + velocity * (Time.fixedTime - start);
            while (Time.fixedTime - start < seconds) yield return new WaitForFixedUpdate();
        }

        // ---------------------------------------------------------------- head

        private void LateUpdate()
        {
            FollowRig();
            float t = Time.time, dt = Time.deltaTime;
            _lean = Mathf.Lerp(_lean, _target ? 0.06f * _side : 0f, 1f - Mathf.Exp(-4f * dt));
            Vector3 eye = HeadPosition + new Vector3(_lean + 0.012f * Mathf.Sin(0.8f * t), 0.006f * Mathf.Sin(1.7f * t), 0f);
            Vector3 euler = Quaternion.LookRotation(LookPoint() - eye).eulerAngles;
            Quaternion want = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x), -25f, 55f), Mathf.Clamp(Mathf.DeltaAngle(0f, euler.y), -60f, 60f), 0f);
            _look = Quaternion.Slerp(_look, want, 1f - Mathf.Exp(-6f * dt)); // a neck, not a gimbal: the view trails a little
            Head.SetPositionAndRotation(eye, _look);
        }

        private Vector3 LookPoint()
        {
            if (_lookOverride != null) return Vector3.Lerp(_lookOverride(), MenuFocus, 0.25f); // glance, not a full head turn
            if (State == GameManager.State.Menu) return MenuFocus;
            if (State == GameManager.State.Results) return ResultsFocus;
            // A wide serve announced and no ball to watch yet: look down at the lane on that side while deciding.
            if (_machine && _machine.WideStrike is Vector3 wide && !(_target && _target.CanBeHit))
                return new Vector3(Mathf.Lerp(HeadPosition.x, wide.x, 0.6f), 0.4f, HeadPosition.z + 4f);
            if (_target && _target.CanBeHit)
            {
                // Watch the ball in, but past 2.5 m keep the eyes on the bounce instead of turning to the contact point.
                Vector3 p = _target.Body.position;
                float nearest = HeadPosition.z + 2.5f;
                return p.z < nearest ? new Vector3(p.x * 0.5f, p.y, nearest) : p;
            }
            foreach (TennisBall ball in TennisBall.Active)
                if (ball.State is TennisBall.Phase.Returned && ball.Body.linearVelocity.z > 0.5f) return ball.Body.position; // the shot on its way
            return BallBotFocus;
        }
    }
}
