using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace TennisArcade
{
    /// <summary>Round flow: Menu → Countdown → Playing → Ending → Results. Owns the score and reacts to ball outcomes.</summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { Menu, Countdown, Playing, Ending, Results }

        [SerializeField] private DifficultySettings[] difficulties;
        [SerializeField] private ScoringRules scoring;
        [SerializeField] private BallMachine machine;
        [SerializeField] private TargetManager targets;
        [SerializeField] private Racket racket;
        [SerializeField] private FeedbackHub feedback;
        [SerializeField] private Hud hud;
        [SerializeField] private GameObject menuRoot;
        [SerializeField] private GameObject resultsRoot;
        [SerializeField] private GameObject howToRoot;
        [SerializeField] private GameObject settingsRoot;
        [SerializeField] private Pedestal pedestal;
        [SerializeField] private Grabber[] hands;
        [SerializeField, Range(0f, 1f)] private float menuAimAssist = 0.7f;
        [SerializeField] private MusicDirector music;
        [SerializeField] private Crowd crowd;
        [Tooltip("Master gain (-4.4 dB) so music, crowd and SFX together keep about 1 dB of peak headroom.")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.6f;

        [Header("Court surfaces")]
        [SerializeField] private CourtSurface[] surfaces;
        [SerializeField] private Renderer courtRenderer;
        [SerializeField] private Renderer apronRenderer;
        [SerializeField] private MenuTarget courtTarget;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private int _surfaceIndex;

        private const float FinaleSeconds = 10f;
        private static readonly Color Gold = new(1f, 0.82f, 0.2f);
        private static readonly Color HotTrail = new(1f, 0.45f, 0.1f);
        private int _lastTick;

        public State Current { get; private set; }

        private ScoreKeeper _score;
        private DifficultySettings _difficulty;
        private int _difficultyIndex;
        private float _roundEndsAt;
        private float _goldenUntil;
        private bool _restartHeld;
        private float _syncedRefreshRate;
        private readonly List<XRDisplaySubsystem> _displays = new();

        private bool GoldenActive => Time.time < _goldenUntil;

        private void Awake()
        {
            _score = new ScoreKeeper(scoring);
            MoveOldHighScores();
        }

        private void OnEnable()
        {
            TennisBall.Resolved += OnBallResolved;
            racket.BallHit += OnBallHit;
            racket.Swung += OnSwung;
        }

        private void OnDisable()
        {
            TennisBall.Resolved -= OnBallResolved;
            racket.BallHit -= OnBallHit;
            racket.Swung -= OnSwung;
        }

        private void Start()
        {
            AudioListener.volume = masterVolume;
            racket.AssistPointProvider = AssistPoint;
            foreach (Grabber hand in hands) hand.AssistPointProvider = shot => InMenus ? MenuTarget.AssistPoint(shot) : null;
            ApplySurface(PlayerPrefs.GetInt("court", 0));
            GoToMenu();
        }

        private bool InMenus => Current is State.Menu or State.Results;

        /// <summary>Racket aim assist: toward the menu targets on a menu screen, toward the court targets in a round.</summary>
        private Vector3? AssistPoint(BallLaunch shot) =>
            InMenus ? MenuTarget.AssistPoint(shot) : targets.GetAssistPoint(shot.Landing);

        public void CycleCourt() => ApplySurface(_surfaceIndex + 1);

        private void ApplySurface(int index)
        {
            if (surfaces == null || surfaces.Length == 0) return;
            _surfaceIndex = (index % surfaces.Length + surfaces.Length) % surfaces.Length;
            CourtSurface surface = surfaces[_surfaceIndex];
            PlayerPrefs.SetInt("court", _surfaceIndex);
            machine.SetSurface(surface);
            feedback.DustColor = surface.dustColor;
            Tint(courtRenderer, surface.courtColor);
            Tint(apronRenderer, surface.apronColor);
            if (courtTarget) courtTarget.SetLabel($"COURT\n{surface.displayName.ToUpperInvariant()}");
        }

        private static void Tint(Renderer renderer, Color color)
        {
            if (!renderer) return;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block);
        }

        // ---- Menu targets (wired as persistent UnityEvents by the scene builder) ----

        public void StartGame(int difficultyIndex)
        {
            _difficultyIndex = Mathf.Clamp(difficultyIndex, 0, difficulties.Length - 1);
            _difficulty = difficulties[_difficultyIndex];
            if (!racket.IsHeld) racket.TakeInHand(false); // desktop keys or a capture: a round always starts racket in hand
            pedestal.Lower();
            StopAllCoroutines();
            StartCoroutine(CountdownThenPlay());
        }

        public void Retry() => StartGame(_difficultyIndex);

        /// <summary>The How to Play panel takes the menu targets' place; its BACK target brings them back.</summary>
        public void ShowHowTo(bool open) => ShowScreen(open ? howToRoot : menuRoot);

        /// <summary>The Settings panel takes the menu targets' place; its BACK target brings them back.</summary>
        public void ShowSettings(bool open) => ShowScreen(open ? settingsRoot : menuRoot);

        /// <summary>Shows one of the menu screens (or none during a round) and hides the others.</summary>
        private void ShowScreen(GameObject screen)
        {
            menuRoot.SetActive(screen == menuRoot);
            howToRoot.SetActive(screen == howToRoot);
            settingsRoot.SetActive(screen == settingsRoot);
        }

        public void GoToMenu()
        {
            StopAllCoroutines();
            machine.End();
            targets.End();
            Current = State.Menu;
            ShowHowTo(false);
            resultsRoot.SetActive(false);
            pedestal.Raise();
            racket.AimAssist = menuAimAssist;
            hud.ShowScoreboard(false);
            hud.ShowResults("");
            hud.ShowStars(false);
            hud.SetHighScores(HighScoreSummary());
            music.SetMood(MusicDirector.Mood.Menu);
            crowd.SetBuzz(0.7f);
        }

        // ---- Flow ----

        private IEnumerator CountdownThenPlay()
        {
            Current = State.Countdown;
            ShowScreen(null);
            resultsRoot.SetActive(false);
            hud.ShowResults("");
            hud.ShowStars(false);
            _score = new ScoreKeeper(scoring); // fresh rules each round, so scoring edits apply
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

        /// <summary>
        /// End-of-round beat: whistle and "TIME!", the last ball in the air still counts, then the score
        /// counts up, stars pop one by one, and only then do Retry / Menu appear.
        /// </summary>
        private IEnumerator EndRoundSequence()
        {
            Current = State.Ending;
            machine.StopServing();
            hud.SetTime(0f);
            hud.SetCombo(0, 1, false);
            hud.Flash("TIME!", Color.white, 1.4f);
            feedback.Whistle();
            crowd.Cheer(0.8f);
            music.SetMood(MusicDirector.Mood.Results);

            float giveUpAt = Time.time + 3f;
            while (machine.AnyBallInPlay() && Time.time < giveUpAt) yield return null;
            yield return new WaitForSeconds(0.8f); // let the last "+N" land on the board

            Current = State.Results;
            machine.End();
            targets.End();

            string key = HighScoreKey(_difficulty);
            int best = PlayerPrefs.GetInt(key, 0);
            bool record = _score.Score > best;
            if (record) PlayerPrefs.SetInt(key, _score.Score);
            int earned = 0;
            foreach (int needed in _difficulty.starScores)
                if (_score.Score >= needed) earned++;

            hud.ShowStars(true);
            const float countTime = 1.6f;
            int nextStar = 0;
            for (float t = 0f; t < countTime; t += Time.deltaTime)
            {
                int shown = Mathf.RoundToInt(_score.Score * Mathf.SmoothStep(0f, 1f, t / countTime));
                hud.ShowResults(ResultsText(shown, "", ""));
                while (nextStar < earned && shown >= _difficulty.starScores[nextStar])
                {
                    hud.LightStar(nextStar);
                    feedback.Stinger(1f + 0.15f * nextStar);
                    nextStar++;
                }
                yield return null;
            }
            for (; nextStar < earned; nextStar++) hud.LightStar(nextStar);

            string bestLine = record ? "<color=#FFD233>NEW BEST!</color>" : $"best {Mathf.Max(best, _score.Score):N0}";
            hud.ShowResults(ResultsText(_score.Score, bestLine, $"accuracy {_score.Accuracy:P0}   best combo {_score.BestCombo}"));
            feedback.Fanfare();
            music.Duck(1.5f);
            crowd.Cheer(record || earned == 3 ? 1f : 0.6f);
            crowd.SetBuzz(0.8f);
            machine.React(record || earned >= 2);

            yield return new WaitForSeconds(0.6f);
            resultsRoot.SetActive(true);
            pedestal.Raise();
            racket.AimAssist = menuAimAssist;
        }

        private string ResultsText(int score, string bestLine, string stats) =>
            $"{_difficulty.displayName.ToUpperInvariant()}  ·  {surfaces[_surfaceIndex].displayName.ToUpperInvariant()} COURT\n" +
            $"<size=150%>{score:N0}</size>\n\n\n{bestLine}\n{stats}";

        private void Update()
        {
            SyncPhysicsRate();

            bool restart = XRInput.AnySecondaryButton();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Desktop testing without a headset (left out of release builds): R = back to the menu, 1/2/3 = start a level.
            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                restart |= keys.rKey.isPressed;
                if (Current == State.Menu)
                {
                    if (keys.digit1Key.wasPressedThisFrame) StartGame(0);
                    if (keys.digit2Key.wasPressedThisFrame) StartGame(1);
                    if (keys.digit3Key.wasPressedThisFrame) StartGame(2);
                }
            }
#endif
            if (restart && !_restartHeld && Current != State.Menu) GoToMenu();
            _restartHeld = restart;

            if (Current != State.Playing) return;
            float left = _roundEndsAt - Time.time;
            hud.SetTime(left);
            hud.SetCombo(_score.Combo, _score.Multiplier, GoldenActive);
            UpdateIntensity(left);
            if (left <= 0f) StartCoroutine(EndRoundSequence());
        }

        /// <summary>Music layers, crowd buzz and a ticking clock rise with the combo and the final seconds.</summary>
        private void UpdateIntensity(float secondsLeft)
        {
            bool finale = secondsLeft <= FinaleSeconds;
            bool hot = _score.Combo >= _score.ShotsPerMultiplierStep || GoldenActive;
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
            else if (_score.Combo >= _score.ShotsPerMultiplierStep) ball.SetTrailColor(HotTrail);
        }

        private void OnSwung(float speed) => feedback.Swing(racket.HeadPosition, speed);

        private void OnBallResolved(TennisBall ball, ShotOutcome outcome)
        {
            if (Current != State.Playing && Current != State.Ending) return; // a ball still flying at "TIME!" counts

            if (outcome.Kind != ShotKind.In)
            {
                int lostCombo = _score.Combo;
                _score.RegisterMiss();
                feedback.Miss(outcome.Position, outcome.Kind == ShotKind.Out ? "OUT" : "MISS");
                hud.SetScore(_score.Score);
                machine.React(false);
                crowd.Groan(lostCombo >= _score.ShotsPerMultiplierStep ? 1f : 0.35f);
                if (lostCombo >= 6) hud.Flash("COMBO LOST", new Color(1f, 0.45f, 0.4f), 0.9f);
                return;
            }

            Target target = outcome.Target;
            bool golden = target && target.IsGolden;
            if (golden)
            {
                _goldenUntil = Time.time + scoring.goldenDuration;
                hud.Flash("GOLD x2!", Gold, 1.2f);
                music.Duck(0.8f);
            }

            int points = _score.RegisterIn(outcome.BasePoints, GoldenActive);
            Color color = target ? target.Color : Color.white;
            // The board ticks when the flying "+N" lands, not before.
            feedback.Score(outcome.Position, points, color, target, golden, () =>
            {
                hud.SetScore(_score.Score);
                hud.PulseScore();
            });
            if (target) targets.OnTargetHit(target);

            machine.React(true);
            if (target) crowd.Cheer(golden || target.Points >= scoring.TopFloorPoints ? 1f : 0.6f);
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

        private string HighScoreSummary()
        {
            var text = "BEST  ";
            for (int i = 0; i < difficulties.Length; i++)
                text += $"{difficulties[i].displayName} {PlayerPrefs.GetInt(HighScoreKey(difficulties[i]), 0):N0}   ";
            return text.TrimEnd();
        }

        /// <summary>High scores are kept per difficulty asset name (e.g. "highscore_Difficulty Hard"), so reordering is safe.</summary>
        public static string HighScoreKey(DifficultySettings difficulty) => $"highscore_{difficulty.name}";

        /// <summary>Scores saved before the key change were stored by menu position ("highscore_0"); move them once.</summary>
        private void MoveOldHighScores()
        {
            for (int i = 0; i < difficulties.Length; i++)
            {
                string old = $"highscore_{i}";
                if (!PlayerPrefs.HasKey(old)) continue;
                string key = HighScoreKey(difficulties[i]);
                PlayerPrefs.SetInt(key, Mathf.Max(PlayerPrefs.GetInt(key, 0), PlayerPrefs.GetInt(old)));
                PlayerPrefs.DeleteKey(old);
            }
        }
    }
}
