using UnityEngine;

namespace TennisArcade.Capture
{
    /// <summary>
    /// Swings the real racket for preview captures (no headset). It only moves the controller transform;
    /// hit detection, ball response, scoring and feedback are the normal game code.
    /// </summary>
    [DefaultExecutionOrder(-100)] // pose must be set before Racket.FixedUpdate samples it
    public class DemoAutoPlayer : MonoBehaviour
    {
        public Transform Controller;
        public Transform Head;
        public Racket Racket;
        public Vector3 HeadPosition = new(0f, 1.6f, -12.6f);
        public float SwingSpeed = 3.5f;
        public float FaceTiltDegrees = -10f; // negative = strings open toward the sky
        public float AimAssist = 0.9f;

        private TennisBall _target;
        private Vector3 _strikePoint;
        private float _strikeTime;
        private Vector3 _headLocal;

        private void Start()
        {
            _headLocal = Controller.InverseTransformPoint(Racket.HeadPosition);
            // Demo only: aim every shot at a random live floor disc so the preview shows targets popping.
            System.Func<Vector3, Vector3?> fallback = Racket.AssistPointProvider;
            Racket.AssistPointProvider = landing => RandomFloorTarget(landing.y) ?? fallback?.Invoke(landing);
        }

        private static Vector3? RandomFloorTarget(float groundY)
        {
            var live = new System.Collections.Generic.List<Target>();
            foreach (Target t in FindObjectsByType<Target>(FindObjectsSortMode.None))
                if (!t.IsFloating && t.IsAlive) live.Add(t);
            if (live.Count == 0) return null;
            Vector3 p = live[Random.Range(0, live.Count)].transform.position;
            return new Vector3(p.x, groundY, p.z);
        }

        private void FixedUpdate()
        {
            Racket.AimAssist = AimAssist;
            float now = Time.fixedTime;
            if (!_target || !_target.CanBeHit || now > _strikeTime + 0.6f) PickTarget(now);

            Vector3 headCenter;
            Vector3 handleDir;
            if (_target)
            {
                float s = Mathf.Clamp(now - _strikeTime, -0.22f, 0.2f);
                headCenter = _strikePoint + new Vector3(0f, s * 1.5f, s * SwingSpeed);
                handleDir = _strikePoint.x >= HeadPosition.x ? Vector3.right : Vector3.left;
            }
            else
            {
                headCenter = HeadPosition + new Vector3(0.55f, -0.6f, -0.2f);
                handleDir = Vector3.right;
            }

            // Handle sideways, strings facing the net side the ball comes from, tilted up a little for lift.
            Quaternion rotation = Quaternion.AngleAxis(FaceTiltDegrees, Vector3.right) * Quaternion.LookRotation(handleDir, Vector3.up);
            Controller.SetPositionAndRotation(headCenter - rotation * _headLocal, rotation);
        }

        private void LateUpdate()
        {
            Head.SetPositionAndRotation(HeadPosition, Quaternion.identity);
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
