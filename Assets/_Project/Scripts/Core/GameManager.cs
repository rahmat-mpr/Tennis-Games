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
        [SerializeField] private MusicDirector music;
        [SerializeField] private Crowd crowd;
        [SerializeField] private float goldenDuration = 8f;

        private const float FinaleSeconds = 10f;
        private static readonly Color Gold = new(1f, 0.82f, 0.2f);
        private static readonly Color HotTrail = new(1f, 0.45f, 0.1f);
        private int _lastTick;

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
            music.SetMood(MusicDirector.Mood.Menu);
            crowd.SetBuzz(0.7f);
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
            _lastTick = -1;
            music.SetMood(MusicDirector.Mood.Countdown);
            crowd.SetBuzz(1f);
            crowd.Applaud(0.5f);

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
            music.SetMood(MusicDirector.Mood.Results);
            music.Duck(1.5f);
            crowd.Cheer(1f);
            crowd.SetBuzz(0.8f);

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
            UpdateIntensity(left);
            if (left <= 0f) EndRound();
        }

        /// <summary>Music layers, crowd buzz and a ticking clock rise with the combo and the final seconds.</summary>
        private void UpdateIntensity(float secondsLeft)
        {
            bool finale = secondsLeft <= FinaleSeconds;
            bool hot = _score.Combo >= ScoreKeeper.ShotsPerMultiplierStep || GoldenActive;
            music.SetMood(finale ? MusicDirector.Mood.Finale : hot ? MusicDirector.Mood.Hype : MusicDirector.Mood.Playing);
            crowd.SetBuzz(finale || hot ? 1.5f : 1f);

            int tick = Mathf.CeilToInt(secondsLeft);
            if (finale && tick != _lastTick && tick > 0)
            {
                _lastTick = tick;
                feedback.Tick(tick <= 3);
            }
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

        private void OnBallHit(TennisBall ball, Vector3 contact, float swingSpeed, bool sweet)
        {
            feedback.Hit(contact, swingSpeed, sweet);
            if (GoldenActive) ball.SetTrailColor(Gold);
            else if (_score.Combo >= ScoreKeeper.ShotsPerMultiplierStep) ball.SetTrailColor(HotTrail);
        }

        private void OnBallResolved(TennisBall ball, ShotOutcome outcome)
        {
            if (Current != State.Playing) return;

            if (outcome.Kind != ShotKind.In)
            {
                int lostCombo = _score.Combo;
                _score.RegisterMiss();
                feedback.Miss(outcome.Position, outcome.Kind == ShotKind.Out ? "OUT" : "MISS");
                hud.SetScore(_score.Score);
                machine.React(false);
                crowd.Groan(lostCombo >= ScoreKeeper.ShotsPerMultiplierStep ? 1f : 0.35f);
                if (lostCombo >= 6) hud.Flash("COMBO LOST", new Color(1f, 0.45f, 0.4f), 0.9f);
                return;
            }

            Target target = outcome.Target;
            bool golden = target && target.IsGolden;
            if (golden)
            {
                _goldenUntil = Time.time + goldenDuration;
                hud.Flash("GOLD x2!", Gold, 1.2f);
                music.Duck(0.8f);
            }

            int points = _score.RegisterIn(outcome.BasePoints, GoldenActive);
            Color color = target ? target.Color : Color.white;
            feedback.Score(outcome.Position, points, color, target, golden);
            if (target) targets.OnTargetHit(target);
            hud.SetScore(_score.Score);

            machine.React(true);
            if (target) crowd.Cheer(golden || target.Points >= 50 ? 1f : 0.6f);
            else crowd.Applaud(0.35f);
            AnnounceCombo(_score.Combo);
        }

        private void AnnounceCombo(int combo)
        {
            string call = combo switch
            {
                3 => "NICE!",
                6 => "GREAT!",
                10 => "ON FIRE!",
                15 => "UNSTOPPABLE!",
                _ => combo > 15 && combo % 5 == 0 ? $"{combo} IN A ROW!" : null,
            };
            if (call == null) return;
            hud.Flash(call, combo >= 10 ? HotTrail : new Color(0.55f, 0.95f, 1f), 1.1f);
            feedback.Stinger();
            music.Duck(0.6f);
            crowd.Cheer(Mathf.Clamp01(0.5f + combo / 20f));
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
