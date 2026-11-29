using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TennisArcade
{
    /// <summary>
    /// The menu stand: rises out of the floor in front of the player carrying the racket (until it is taken) and a
    /// ball, and sinks away when a round starts. A new ball appears on the stand whenever the last one leaves it.
    /// </summary>
    public class Pedestal : MonoBehaviour
    {
        [SerializeField] private Transform lift;
        [SerializeField] private Transform floorGlow;
        [SerializeField] private Transform ballSlot;
        [SerializeField] private Transform racketSlot;
        [SerializeField] private Racket racket;
        [SerializeField] private TennisBall ballTemplate;
        [SerializeField] private FeedbackHub feedback;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private float depth = 1.3f;
        [SerializeField] private float riseTime = 1.1f;
        [SerializeField] private float respawnDelay = 0.6f;

        private const float PopTime = 0.25f;

        private readonly List<TennisBall> _balls = new();
        private TennisBall _onStand;
        private float _raised;
        private float _respawnAt;
        private float _popAt;
        private bool _up;
        private Vector3 _ballScale;
        private Vector3 _racketSlotHome;

        /// <summary>The ball sitting on the stand right now, if any.</summary>
        public TennisBall BallOnStand => _onStand;

        private void Awake()
        {
            _ballScale = ballTemplate.transform.localScale;
            _racketSlotHome = racketSlot.localPosition;
        }

        public void Raise()
        {
            _up = true;
            lift.gameObject.SetActive(true);
            if (!racket.IsHeld) racket.Rest(racketSlot);
            _respawnAt = 0f; // first ball as soon as the stand is up
        }

        /// <summary>Sink into the floor and clear away every menu ball, including one still in a hand.</summary>
        public void Lower()
        {
            _up = false;
            foreach (TennisBall ball in _balls)
                if (ball.gameObject.activeSelf) ball.Despawn();
            _onStand = null;
        }

        private void Update()
        {
            _raised = Mathf.MoveTowards(_raised, _up ? 1f : 0f, Time.deltaTime / riseTime);
            float k = Mathf.SmoothStep(0f, 1f, _raised);
            lift.localPosition = new Vector3(0f, -depth * (1f - k), 0f);
            floorGlow.localScale = Vector3.one * k;
            if (!_up)
            {
                if (_raised <= 0f) lift.gameObject.SetActive(false);
                return;
            }

            if (hint) hint.text = racket.IsHeld ? "THROW THE BALL AT A TARGET\nOR HIT IT WITH THE RACKET" : "GRAB THE RACKET";
            if (!racket.IsHeld) racketSlot.localPosition = _racketSlotHome + Vector3.up * (0.015f * Mathf.Sin(2f * Time.time)); // hover
            if (_raised < 1f) return;

            if (_onStand && !(_onStand.State == TennisBall.Phase.Held && !_onStand.InHand))
            {
                _onStand.transform.localScale = _ballScale; // taken mid-pop
                _onStand = null;
                _respawnAt = Time.time + respawnDelay;
            }
            if (!_onStand && Time.time >= _respawnAt) Spawn();
            if (_onStand) _onStand.transform.localScale = _ballScale * Mathf.SmoothStep(0f, 1f, (Time.time - _popAt) / PopTime);
        }

        private void Spawn()
        {
            TennisBall ball = _balls.Find(b => !b.gameObject.activeSelf);
            if (!ball)
            {
                ball = Instantiate(ballTemplate, transform);
                ball.name = "Menu Ball";
                _balls.Add(ball);
            }
            ball.Hold(ballSlot, false, feedback);
            _onStand = ball;
            _popAt = Time.time;
            if (feedback) feedback.Button(ballSlot.position);
        }
    }
}
