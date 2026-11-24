using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace TennisArcade
{
    /// <summary>Round flow: Menu → Countdown → Playing → Results. Owns the score and reacts to ball outcomes.</summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { Menu, Countdown, Playing, Results }

        [SerializeField] private DifficultySettings[] difficulties;
        [SerializeField] private BallMachine machine;
        [SerializeField] private TargetManager targets;
        [SerializeField] private Racket racket;
        [SerializeField] private FeedbackHub feedback;
        [SerializeField] private Hud hud;
        [SerializeField] private GameObject menuRoot;
        [SerializeField] private GameObject resultsRoot;
        [SerializeField] private HitButton handButton;
        [SerializeField] private float goldenDuration = 8f;

        public State Current { get; private set; }

        private readonly ScoreKeeper _score = new();
        private DifficultySettings _difficulty;
        private int _difficultyIndex;
        private float _roundEndsAt;
        private float _goldenUntil;
        private bool _restartHeld;
        private float _syncedRefreshRate;
        private readonly List<XRDisplaySubsystem> _displays = new();

        private bool GoldenActive => Time.time < _goldenUntil;

        private void OnEnable()
        {
            TennisBall.Resolved += OnBallResolved;
            racket.BallHit += OnBallHit;
        }

        private void OnDisable()
        {
            TennisBall.Resolved -= OnBallResolved;
            racket.BallHit -= OnBallHit;
        }

        private void Start()
        {
            racket.AssistPointProvider = targets.GetAssistPoint;
            racket.SetLeftHanded(PlayerPrefs.GetInt("lefty", 0) == 1);
            RefreshHandLabel();
            GoToMenu();
        }

        // ---- Menu button targets (wired as persistent UnityEvents by the scene builder) ----

        public void StartGame(int difficultyIndex)
        {
            _difficultyIndex = Mathf.Clamp(difficultyIndex, 0, difficulties.Length - 1);
            _difficulty = difficulties[_difficultyIndex];
            StopAllCoroutines();
            StartCoroutine(CountdownThenPlay());
        }

        public void Retry() => StartGame(_difficultyIndex);

        public void GoToMenu()
        {
            StopAllCoroutines();
            machine.End();
            targets.End();
            Current = State.Menu;
            menuRoot.SetActive(true);
            resultsRoot.SetActive(false);
            hud.ShowScoreboard(false);
            hud.ShowResults("");
            hud.SetHighScores(HighScoreSummary());
        }

        public void ToggleHand()
        {
            racket.SetLeftHanded(!racket.LeftHanded);
            PlayerPrefs.SetInt("lefty", racket.LeftHanded ? 1 : 0);
            RefreshHandLabel();
        }

        // ---- Flow ----

        private IEnumerator CountdownThenPlay()
        {
            Current = State.Countdown;
            menuRoot.SetActive(false);
            resultsRoot.SetActive(false);
            hud.ShowResults("");
            _score.Reset();
            _goldenUntil = 0f;
            hud.ShowScoreboard(true);
            hud.SetScore(0);
            hud.SetCombo(0, 1, false);
            hud.SetTime(_difficulty.roundSeconds);
            targets.Begin(_difficulty);
            racket.AimAssist = _difficulty.aimAssist;

            for (int i = 3; i > 0; i--)
            {
                hud.Flash(i.ToString(), Color.white, 0.9f);
                feedback.Countdown(false);
                yield return new WaitForSeconds(1f);
            }
            hud.Flash("GO!", _difficulty.color, 0.8f);
            feedback.Countdown(true);

            Current = State.Playing;
            _roundEndsAt = Time.time + _difficulty.roundSeconds;
            machine.Begin(_difficulty);
        }

        private void EndRound()
        {
            Current = State.Results;
            machine.End();
            targets.End();
            feedback.Fanfare();

            string key = HighScoreKey(_difficultyIndex);
            int best = PlayerPrefs.GetInt(key, 0);
            bool record = _score.Score > best;
            if (record) PlayerPrefs.SetInt(key, _score.Score);

            hud.ShowResults(
                $"{_difficulty.displayName.ToUpperInvariant()}\n" +
                $"<size=150%>{_score.Score:N0}</size>\n" +
                (record ? "<color=#FFD233>NEW BEST!</color>\n" : $"best {Mathf.Max(best, _score.Score):N0}\n") +
                $"accuracy {_score.Accuracy:P0}   best combo {_score.BestCombo}");
            resultsRoot.SetActive(true);
        }

        private void Update()
        {
            SyncPhysicsRate();

            bool restart = XRInput.AnySecondaryButton() || (Keyboard.current != null && Keyboard.current.rKey.isPressed);
            if (restart && !_restartHeld && Current != State.Menu) GoToMenu();
            _restartHeld = restart;

            if (Keyboard.current != null && Current == State.Menu)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) StartGame(0);
                if (Keyboard.current.digit2Key.wasPressedThisFrame) StartGame(1);
                if (Keyboard.current.digit3Key.wasPressedThisFrame) StartGame(2);
            }

            if (Current != State.Playing) return;
            float left = _roundEndsAt - Time.time;
            hud.SetTime(left);
            hud.SetCombo(_score.Combo, _score.Multiplier, GoldenActive);
            if (left <= 0f) EndRound();
        }

        /// <summary>One physics step per displayed frame keeps racket sweeps and ball flight in lockstep (72/90/120 Hz).</summary>
        private void SyncPhysicsRate()
        {
            SubsystemManager.GetSubsystems(_displays);
            if (_displays.Count == 0 || !_displays[0].TryGetDisplayRefreshRate(out float hz)) return;
            if (hz < 30f || Mathf.Approximately(hz, _syncedRefreshRate)) return;
            _syncedRefreshRate = hz;
            Time.fixedDeltaTime = 1f / hz;
        }

        private void OnBallHit(TennisBall ball, Vector3 contact, float swingSpeed, bool sweet) =>
            feedback.Hit(contact, swingSpeed, sweet);

        private void OnBallResolved(TennisBall ball, ShotOutcome outcome)
        {
            if (Current != State.Playing) return;

            if (outcome.Kind != ShotKind.In)
            {
                _score.RegisterMiss();
                feedback.Miss(outcome.Position, outcome.Kind == ShotKind.Out ? "OUT" : "MISS");
                hud.SetScore(_score.Score);
                return;
            }

            Target target = outcome.Target;
            bool golden = target && target.IsGolden;
            if (golden)
            {
                _goldenUntil = Time.time + goldenDuration;
                hud.Flash("GOLD x2!", new Color(1f, 0.82f, 0.2f), 1.2f);
            }

            int points = _score.RegisterIn(outcome.BasePoints, GoldenActive);
            Color color = target ? target.Color : Color.white;
            feedback.Score(outcome.Position, points, color, target, golden);
            if (target) targets.OnTargetHit(target);
            hud.SetScore(_score.Score);
        }

        private void RefreshHandLabel()
        {
            if (handButton) handButton.SetLabel(racket.LeftHanded ? "LEFT\nHAND" : "RIGHT\nHAND");
        }

        private string HighScoreSummary()
        {
            var text = "BEST  ";
            for (int i = 0; i < difficulties.Length; i++)
                text += $"{difficulties[i].displayName} {PlayerPrefs.GetInt(HighScoreKey(i), 0):N0}   ";
            return text.TrimEnd();
        }

        private static string HighScoreKey(int index) => $"highscore_{index}";
    }
}
