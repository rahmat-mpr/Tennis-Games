using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// "BallBot": slides along its baseline, telegraphs with its eyes, then fires a ball that bounces once on the
    /// player's side and arrives at a strike point beside the player's head. Some serves (per difficulty) go wide
    /// instead: a fixed spot 1.2-2.8 m to one side (per difficulty), shown early with orange eyes, a glowing floor lane and a beep from
    /// that side, so the player snap-steps over to it (<see cref="SnapStep"/>).
    /// </summary>
    public class BallMachine : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TennisBall ballTemplate;
        [SerializeField] private Transform muzzle;
        [SerializeField] private Transform barrel;
        [SerializeField] private Renderer[] eyes;
        [SerializeField] private Transform playerHead;
        [SerializeField] private Racket racket;
        [SerializeField] private TargetManager targets;
        [SerializeField] private FeedbackHub feedback;

        [Header("Strike zone (relative to the head)")]
        [SerializeField] private float strikeSide = 0.6f;
        [SerializeField] private float strikeForward = 0.35f;
        [SerializeField] private Vector2 strikeHeight = new(0.85f, 1.15f);
        [SerializeField] private float missBehind = 1.8f;

        [Header("Behaviour")]
        [SerializeField] private int poolSize = 6;
        [SerializeField] private float telegraphTime = 0.45f;
        [SerializeField] private float slideSpeed = 2.5f;
        [SerializeField] private Color eyeIdle = new(0.2f, 0.9f, 1f);
        [SerializeField] private Color eyeTelegraph = new(1f, 0.85f, 0.1f);
        [SerializeField] private Color eyeHurt = new(1f, 0.25f, 0.25f);
        [SerializeField] private Color eyeHappy = new(0.4f, 1f, 0.4f);

        [Header("Wide serves")]
        [SerializeField] private Transform wideMarker;          // floor disc at the spot, lane toward the net
        [SerializeField] private float wideTelegraphTime = 0.8f; // longer warning: time to step
        [SerializeField] private float wideMaxX = 3.4f;          // snap steps reach ±3 m, the racket ~0.4 m beyond
        [SerializeField] private Color eyeWide = new(1f, 0.45f, 0.1f);

        /// <summary>Where the announced wide serve will arrive, until it is hit or decided; null otherwise.</summary>
        public Vector3? WideStrike { get; private set; }

        private TennisBall _wideBall;
        private Vector3 _markerScale = Vector3.one;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private readonly List<TennisBall> _pool = new();
        private MaterialPropertyBlock _block;
        private DifficultySettings _difficulty;
        private Coroutine _loop;
        private Vector3 _home;
        private float _slideTargetX;
        private Vector3 _lookTarget;
        private float _recoil;
        private Vector3 _barrelScale = Vector3.one;
        private const float ReactDuration = 0.6f;
        private float _reactUntil;
        private bool _reactHop;
        private float _x;
        private Quaternion _look;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _home = transform.position;
            _x = _home.x;
            _look = transform.rotation;
            if (barrel) _barrelScale = barrel.localScale;
            if (wideMarker)
            {
                _markerScale = wideMarker.localScale;
                wideMarker.gameObject.SetActive(false);
            }
            _slideTargetX = _home.x;
            _lookTarget = playerHead ? playerHead.position : transform.position + Vector3.back;
            for (int i = 0; i < poolSize; i++)
            {
                TennisBall ball = Instantiate(ballTemplate, transform.parent);
                ball.name = $"Ball {i}";
                ball.gameObject.SetActive(false);
                _pool.Add(ball);
            }
            SetEyes(eyeIdle);
        }

        public void Begin(DifficultySettings difficulty)
        {
            _difficulty = difficulty;
            if (_loop != null) StopCoroutine(_loop);
            _loop = StartCoroutine(ServeLoop());
        }

        /// <summary>Applies a court's bounce to every pooled ball; the serve solver reads it from the ball.</summary>
        public void SetSurface(CourtSurface surface)
        {
            foreach (TennisBall ball in _pool) ball.SetBounce(surface.restitution, surface.friction);
        }

        /// <summary>No new serves; balls already in the air play out.</summary>
        public void StopServing()
        {
            if (_loop != null) StopCoroutine(_loop);
            _loop = null;
            _slideTargetX = _home.x;
            SetEyes(eyeIdle);
            ClearWide();
        }

        /// <summary>True while any served or returned ball is still undecided.</summary>
        public bool AnyBallInPlay()
        {
            foreach (TennisBall ball in _pool)
                if (ball.gameObject.activeSelf && ball.State != TennisBall.Phase.Resolved) return true;
            return false;
        }

        public void End()
        {
            StopServing();
            foreach (TennisBall ball in _pool) ball.Despawn();
            _slideTargetX = _home.x;
            SetEyes(eyeIdle);
        }

        private IEnumerator ServeLoop()
        {
            yield return new WaitForSeconds(0.8f);
            while (true)
            {
                _slideTargetX = _home.x + Random.Range(-_difficulty.robotSlideRange, _difficulty.robotSlideRange);
                bool wide = Random.value < _difficulty.wideChance;
                float telegraph = wide ? wideTelegraphTime : telegraphTime;
                yield return new WaitForSeconds(Mathf.Max(0.1f, _difficulty.serveInterval - telegraph));
                if (wide) AnnounceWide(WidePoint());
                SetEyes(wide ? eyeWide : eyeTelegraph);
                yield return new WaitForSeconds(telegraph);
                Fire();
                SetEyes(eyeIdle);
            }
        }

        /// <summary>A spot well to one side of the player (the difficulty's wide distance), toward the side that stays within reach of a snap step.</summary>
        private Vector3 WidePoint()
        {
            Vector3 head = playerHead.position;
            float distance = Random.Range(_difficulty.wideDistance.x, _difficulty.wideDistance.y);
            float sign = Random.value < 0.5f ? -1f : 1f;
            if (Mathf.Abs(head.x + sign * distance) > wideMaxX) sign = -sign;
            return new Vector3(head.x + sign * distance, Random.Range(strikeHeight.x, strikeHeight.y), head.z + strikeForward);
        }

        private void AnnounceWide(Vector3 strike)
        {
            WideStrike = strike;
            _lookTarget = strike; // BallBot turns to the spot while its eyes glow orange
            if (wideMarker)
            {
                wideMarker.position = new Vector3(strike.x, 0f, strike.z);
                wideMarker.gameObject.SetActive(GameOptions.StepHelp); // Settings can switch the lane off; the eyes and beep stay
            }
            if (feedback) feedback.WideWarning(strike);
        }

        private void ClearWide()
        {
            WideStrike = null;
            _wideBall = null;
            if (wideMarker) wideMarker.gameObject.SetActive(false);
        }

        private void Fire()
        {
            TennisBall ball = GetFreeBall();
            if (!ball)
            {
                ClearWide();
                return;
            }

            Vector3 head = playerHead.position;
            float side = racket.LeftHanded ? -1f : 1f;
            if (Random.value < _difficulty.backhandChance) side = -side;
            Vector3 strike = WideStrike ?? new Vector3(
                head.x + side * (strikeSide + Random.Range(-_difficulty.sideJitter, _difficulty.sideJitter)),
                Random.Range(strikeHeight.x, strikeHeight.y),
                head.z + strikeForward);
            if (WideStrike.HasValue) _wideBall = ball;

            var serve = new Ballistics.ServeParams
            {
                Launch = muzzle.position,
                Strike = strike,
                PreBounceTime = Random.Range(_difficulty.preBounceTime.x, _difficulty.preBounceTime.y),
                GroundY = ball.Radius,
                Restitution = ball.Restitution,
                Friction = ball.BounceFriction,
                Gravity = -Physics.gravity.y,
                NetClearance = Court.NetHeightCenter + 0.15f,
            };
            if (!Ballistics.SolveBounceServeWithRetry(serve, out Vector3 velocity, out _, out _))
                velocity = Ballistics.LaunchVelocity(serve.Launch, strike, serve.PreBounceTime * 1.3f, serve.Gravity); // volley fallback

            ball.Launch(muzzle.position, velocity, targets, feedback, strike.z - missBehind);
            _lookTarget = strike;
            _recoil = 1f;
            if (feedback) feedback.Serve(muzzle.position);
        }

        /// <summary>Body language: wobble when the player scores on it, a happy hop when the player misses.</summary>
        public void React(bool playerScored)
        {
            _reactUntil = Time.time + ReactDuration;
            _reactHop = !playerScored;
            SetEyes(playerScored ? eyeHurt : eyeHappy);
        }

        private void Update()
        {
            if (_wideBall && (_wideBall.State != TennisBall.Phase.Served || !_wideBall.gameObject.activeSelf)) ClearWide(); // hit or gone
            if (WideStrike.HasValue && wideMarker)
                wideMarker.localScale = _markerScale * (1f + 0.12f * Mathf.Sin(Time.time * 14f)); // pulse
            _x = Mathf.MoveTowards(_x, _slideTargetX, slideSpeed * Time.deltaTime);
            float reactLeft = Mathf.Max(0f, _reactUntil - Time.time);
            float k = reactLeft / ReactDuration; // 1 → 0
            float hop = _reactHop ? Mathf.Sin(k * Mathf.PI) * 0.35f : 0f;
            float wobble = !_reactHop ? Mathf.Sin(k * Mathf.PI * 6f) * 18f * k : 0f;
            float idleBob = Mathf.Sin(Time.time * 2.2f) * 0.03f;
            transform.position = new Vector3(_x, _home.y + idleBob + hop, _home.z);
            if (reactLeft <= 0f && _reactUntil > 0f)
            {
                _reactUntil = 0f;
                SetEyes(eyeIdle);
            }

            Vector3 look = _lookTarget - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                _look = Quaternion.Slerp(_look, Quaternion.LookRotation(look), 6f * Time.deltaTime);
            transform.rotation = _look * Quaternion.Euler(0f, 0f, wobble);

            if (barrel)
            {
                _recoil = Mathf.MoveTowards(_recoil, 0f, 5f * Time.deltaTime);
                barrel.localScale = Vector3.Scale(_barrelScale, new Vector3(1f + 0.25f * _recoil, 1f - 0.2f * _recoil, 1f + 0.25f * _recoil));
            }
        }

        private TennisBall GetFreeBall()
        {
            foreach (TennisBall ball in _pool)
                if (!ball.gameObject.activeSelf) return ball;
            return null;
        }

        private void SetEyes(Color color)
        {
            if (eyes == null) return;
            _block.SetColor(BaseColorId, color);
            foreach (Renderer eye in eyes)
                if (eye) eye.SetPropertyBlock(_block);
        }
    }
}
