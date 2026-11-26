using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// Ball kid crouching at the net post. When a point ends with the ball on its side of the court it runs out,
    /// stoops to pick the ball up, and jogs back. Pure ambience: no colliders, never touches live balls.
    /// </summary>
    public class BallKid : MonoBehaviour
    {
        private enum Mode { Waiting, Running, Picking, Returning }

        [SerializeField] private float side = 1f; // +1 right half (x > 0), -1 left half
        [SerializeField] private float runSpeed = 4f;
        [SerializeField] private float pickTime = 0.4f;
        [SerializeField] private Transform body;

        private Mode _mode;
        private TennisBall _ball;
        private Vector3 _home;
        private Quaternion _homeRotation;
        private float _pickUntil;
        private Vector3 _bodyBase;

        private void Awake()
        {
            _home = transform.position;
            _homeRotation = transform.rotation;
            _bodyBase = body.localPosition;
        }

        private void OnEnable() => TennisBall.Resolved += OnResolved;

        private void OnDisable() => TennisBall.Resolved -= OnResolved;

        private void OnResolved(TennisBall ball, ShotOutcome outcome)
        {
            if (_mode != Mode.Waiting) return;
            Vector3 p = outcome.Position;
            bool mySide = Mathf.Sign(p.x == 0f ? side : p.x) == side;
            bool reachable = Mathf.Abs(p.x) < 9f && Mathf.Abs(p.z) < 13.5f && p.y < 3f;
            if (!mySide || !reachable) return;
            _ball = ball;
            _ball.Claimed = true;
            _mode = Mode.Running;
        }

        private void Update()
        {
            switch (_mode)
            {
                case Mode.Running:
                    if (!_ball || !_ball.gameObject.activeSelf) { _mode = Mode.Returning; break; }
                    if (MoveTo(_ball.transform.position, 0.35f))
                    {
                        _mode = Mode.Picking;
                        _pickUntil = Time.time + pickTime;
                    }
                    break;
                case Mode.Picking:
                    Crouch(1f);
                    if (Time.time >= _pickUntil)
                    {
                        if (_ball) _ball.Despawn();
                        _ball = null;
                        _mode = Mode.Returning;
                    }
                    break;
                case Mode.Returning:
                    if (MoveTo(_home, 0.05f))
                    {
                        transform.rotation = _homeRotation;
                        _mode = Mode.Waiting;
                    }
                    break;
                default:
                    Crouch(0.5f); // ready stance at the post
                    break;
            }
        }

        /// <summary>Jogs toward <paramref name="target"/> on the ground; true once within <paramref name="reach"/>.</summary>
        private bool MoveTo(Vector3 target, float reach)
        {
            target.y = _home.y;
            Vector3 to = target - transform.position;
            if (to.magnitude <= reach) return true;
            transform.position = Vector3.MoveTowards(transform.position, target, runSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 10f * Time.deltaTime);
            // Running bob and forward lean.
            float bob = Mathf.Abs(Mathf.Sin(Time.time * 14f)) * 0.06f;
            body.localPosition = _bodyBase + Vector3.up * bob;
            body.localRotation = Quaternion.Euler(15f, 0f, 0f);
            return false;
        }

        private void Crouch(float amount)
        {
            body.localPosition = Vector3.Lerp(body.localPosition, _bodyBase + Vector3.down * (0.25f * amount), 10f * Time.deltaTime);
            body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(25f * amount, 0f, 0f), 10f * Time.deltaTime);
        }
    }
}
