using UnityEngine;

namespace TennisArcade.Capture
{
    /// <summary>
    /// Plays like a person for preview captures (no headset): winds up and swings the real racket at incoming
    /// balls, chops menu buttons, and turns the head to follow the ball. It only moves the controller and head
    /// transforms; hit detection, ball response, scoring and feedback are the normal game code.
    /// </summary>
    [DefaultExecutionOrder(-100)] // pose must be set before Racket.FixedUpdate samples it
    public class DemoAutoPlayer : MonoBehaviour
    {
        public Transform Controller;
        public Transform Head;
        public Racket Racket;
        public GameManager Game; // optional: without it the player behaves as if a round is always running
        public Vector3 HeadPosition = new(0f, 1.6f, -12.6f);
        public float SwingSpeed = 6.5f;
        public float FaceTiltDegrees = -10f; // negative = strings open toward the sky
        public float AimAssist = 0.97f; // close to the aim point, with a little human miss left in

        private const float WindUp = 0.22f;        // seconds from rest at the backswing to contact
        private const float FollowThrough = 0.2f;  // seconds from contact to rest
        private const float ChopSpeed = 3f;        // m/s down through a menu button (HitButton needs 0.8)
        private const float CalmSpeed = 0.5f;      // m/s cap in the menus, so moving the racket never presses a button by accident

        private static readonly Vector3 ReadyOffset = new(0.25f, -0.3f, 0.45f); // racket head from the eyes: low right, clear of the buttons
        private static readonly Quaternion ReadyRotation = Quaternion.LookRotation(new Vector3(-0.2f, 0.8f, 0.55f), Vector3.left);
        private static readonly Vector3 MenuFocus = new(0f, 1.35f, -10.6f);
        private static readonly Vector3 ResultsFocus = new(0f, 1.85f, -9.9f);
        private static readonly Vector3 BallBotFocus = new(0f, 1.0f, 10f);

        private TennisBall _target;
        private Vector3 _strikePoint;
        private float _strikeTime = float.NegativeInfinity;
        private float _side = 1f; // +1 forehand (right), -1 backhand
        private Vector3 _headLocal;
        private Vector3 _racketHead;
        private Vector3 _racketVelocity;
        private Quaternion _racketRotation;
        private Transform _chop;
        private float _chopStart;
        private Quaternion _look;
        private float _lean;

        /// <summary>True while a menu chop is still pending.</summary>
        public bool Busy => _chop;

        /// <summary>Raise the racket above <paramref name="button"/>, then chop down through it.</summary>
        public void Chop(Transform button)
        {
            _chop = button;
            _chopStart = -1f;
        }

        private void Start()
        {
            _headLocal = Controller.InverseTransformPoint(Racket.HeadPosition);
            _racketHead = HeadPosition + ReadyOffset;
            _racketRotation = ReadyRotation;
            _look = Quaternion.LookRotation(MenuFocus - HeadPosition);
            // Demo only: aim every shot at a live target so the preview shows targets popping.
            System.Func<Vector3, Vector3?> fallback = Racket.AssistPointProvider;
            Racket.AssistPointProvider = landing => PickAimPoint(landing.y) ?? fallback?.Invoke(landing);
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
            Vector3 p = live[Random.Range(0, live.Count)].transform.position;
            return new Vector3(p.x, groundY, p.z);
        }

        private GameManager.State State => Game ? Game.Current : GameManager.State.Playing;

        private void FixedUpdate()
        {
            Racket.AimAssist = AimAssist;
            float now = Time.fixedTime, dt = Time.fixedDeltaTime;
            bool swinging = InSwing(now);
            if (!swinging && (!_target || !_target.CanBeHit || now > _strikeTime)) PickTarget(now);
            swinging = InSwing(now);

            Vector3 goal = HeadPosition + ReadyOffset;
            Quaternion goalRotation = ReadyRotation;
            bool exact = false; // follow the goal exactly (a swing) instead of easing towards it
            Quaternion stroke = Quaternion.AngleAxis(FaceTiltDegrees, Vector3.right) * Quaternion.LookRotation(_side > 0f ? Vector3.right : Vector3.left, Vector3.up);
            if (swinging)
            {
                goal = SwingPoint(now - _strikeTime);
                goalRotation = stroke;
                exact = true;
            }
            else if (_target)
            {
                goal = SwingPoint(-WindUp); // take the racket back and wait for the ball
                goalRotation = stroke;
            }
            else if (_chop)
            {
                Vector3 top = _chop.position + new Vector3(0f, 0.45f, -0.1f), bottom = _chop.position + new Vector3(0f, -0.4f, 0.05f);
                goal = top;
                if (_chopStart < 0f && (_racketHead - top).sqrMagnitude < 0.03f * 0.03f) _chopStart = now;
                if (_chopStart >= 0f)
                {
                    float k = (now - _chopStart) * ChopSpeed / Vector3.Distance(top, bottom);
                    goal = Vector3.Lerp(top, bottom, k);
                    exact = true;
                    if (k >= 1f) _chop = null;
                }
            }

            if (exact)
            {
                _racketVelocity = (goal - _racketHead) / dt;
                _racketHead = goal;
                _racketRotation = goalRotation;
            }
            else
            {
                bool inMenus = State is GameManager.State.Menu or GameManager.State.Results;
                _racketHead = Vector3.SmoothDamp(_racketHead, goal, ref _racketVelocity, 0.12f, inMenus ? CalmSpeed : Mathf.Infinity, dt);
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

        private void LateUpdate()
        {
            float t = Time.time, dt = Time.deltaTime;
            _lean = Mathf.Lerp(_lean, _target ? 0.06f * _side : 0f, 1f - Mathf.Exp(-4f * dt));
            Vector3 eye = HeadPosition + new Vector3(_lean + 0.012f * Mathf.Sin(0.8f * t), 0.006f * Mathf.Sin(1.7f * t), 0f);
            Vector3 euler = Quaternion.LookRotation(LookPoint() - eye).eulerAngles;
            Quaternion want = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x), -25f, 35f), Mathf.Clamp(Mathf.DeltaAngle(0f, euler.y), -60f, 60f), 0f);
            _look = Quaternion.Slerp(_look, want, 1f - Mathf.Exp(-6f * dt)); // a neck, not a gimbal: the view trails a little
            Head.SetPositionAndRotation(eye, _look);
        }

        private Vector3 LookPoint()
        {
            if (_chop) return Vector3.Lerp(_chop.position, MenuFocus, 0.45f); // glance at the button, not a full head turn
            if (State == GameManager.State.Menu) return MenuFocus;
            if (State == GameManager.State.Results) return ResultsFocus;
            if (_target && _target.CanBeHit)
            {
                // Watch the ball in, but past 2.5 m keep the eyes on the bounce instead of turning to the contact point.
                Vector3 p = _target.Body.position;
                float nearest = HeadPosition.z + 2.5f;
                return p.z < nearest ? new Vector3(p.x * 0.5f, p.y, nearest) : p;
            }
            foreach (TennisBall ball in TennisBall.Active)
                if (ball.Body.linearVelocity.z > 0.5f) return ball.Body.position; // the shot just hit, on its way to a target
            return BallBotFocus;
        }

        private void PickTarget(float now)
        {
            _target = null;
            float strikeZ = HeadPosition.z + 0.35f;
            foreach (TennisBall ball in TennisBall.Active)
            {
                if (!ball.CanBeHit || ball.Body.linearVelocity.z >= 0f) continue;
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
    }
}
