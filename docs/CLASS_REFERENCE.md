# Class reference

Every class in the project, grouped by folder.

- **Lives on:** where you find an instance.
- **Settings:** its serialized fields (the Inspector).
- **API:** what other code calls.
- **Used by:** who calls it.

Defaults are the values in the scene or asset today. Runtime classes are in the namespace `TennisArcade`, and editor classes in `TennisArcade.Editor`.

**Contents**

- [Core](#core): `GameManager`, `ScoreKeeper`, `ScoringRules`, `DifficultySettings`, `CourtSurface`, `Court`, `SnapStep`, `XRInput`, `GameOptions`, `FrameTimeLog`
- [Ball](#ball): `TennisBall`, `Ballistics`, `HitResponse`, `ShotOutcome` / `ShotKind`, `BallLaunch`
- [Racket and hands](#racket-and-hands): `Racket`, `RacketFeel`, `PoseVelocity`, `Grabber`, `HandVisual`
- [Machine](#machine): `BallMachine`, `StepCue`
- [Targets](#targets): `Target`, `TargetManager`
- [Feedback](#feedback): `FeedbackHub`, `ScorePopup`, `ProceduralSfx`, `ProceduralMusic`, `MusicDirector`, `Crowd`, `BallKid`
- [UI](#ui): `Hud`, `MenuTarget`, `SettingsPanel`, `Pedestal`
- [Editor](#editor): `SceneBuilder` (+ `.Prefabs`, `.Stadium`), `ArtFactory`, `SponsorArt`, `SceneDump`
- [Tests and capture](#tests-and-capture): `GameMathTests`, `PreviewCapture`, `DemoAutoPlayer`

---

## Core

### `GameManager`
`Scripts/Core/GameManager.cs` · MonoBehaviour · lives on **Game**

The round flow and the hub of the game. It runs the state machine Menu → Countdown → Playing → Ending → Results, owns the `ScoreKeeper`, reacts to ball outcomes, and drives the HUD, music, crowd, pedestal and BallBot.

| Settings | |
|---|---|
| `difficulties` | `DifficultySettings[]`, in menu order |
| `scoring` | `ScoringRules` |
| `machine`, `targets`, `racket`, `feedback`, `hud`, `pedestal`, `hands`, `music`, `crowd` | scene references |
| `menuRoot`, `resultsRoot`, `howToRoot`, `settingsRoot` | the menu screens |
| `menuAimAssist` | 0.7, the assist strength for menu hits |
| `masterVolume` | 0.6, set as `AudioListener.volume` (−4.4 dB) |
| `surfaces`, `courtRenderer`, `apronRenderer`, `courtTarget` | court surface switching |

| API | |
|---|---|
| `State Current` | the current state |
| `StartGame(int difficultyIndex)` | starts the countdown for that level. The racket goes into the hand if no hand holds it. |
| `Retry()` | the same level again |
| `GoToMenu()` | stops everything and shows the menu |
| `ShowHowTo(bool open)` | swaps the menu targets for the How to Play panel |
| `ShowSettings(bool open)` | swaps the menu targets for the Settings panel |
| `CycleCourt()` | next court surface |
| `static string HighScoreKey(DifficultySettings)` | `highscore_<asset name>` |

- **Used by:** menu targets (UnityEvents), `SnapStep` (reads `Current`), the capture tools.
- **Subscribes to:** `TennisBall.Resolved`, `Racket.BallHit`, `Racket.Swung` (in `OnEnable` / `OnDisable`).
- **Every frame:** syncs the physics rate to the headset, handles B/Y (and the keyboard in editor and development builds), and in a round updates the timer, combo display, music and crowd intensity, and clock ticks.
- **Notes:**
  - Five jobs live here: flow, scoring, high scores, court surface and intensity. Split out a high-score store or court selector when adding a mode.
  - High scores from older builds (`highscore_0..2`) are moved on Awake.

### `ScoreKeeper`
`Scripts/Core/ScoreKeeper.cs` · plain C# class · created by `GameManager` each round

Score and combo bookkeeping for one round. It is not a MonoBehaviour (it only uses `Mathf`), so it is unit tested without a scene.

| API | |
|---|---|
| `ScoreKeeper(ScoringRules rules)` or `ScoreKeeper(int shotsPerMultiplierStep = 3, int maxMultiplier = 4, int goldenMultiplier = 2)` | |
| `int RegisterIn(int basePoints, bool golden)` | counts a good shot, returns the points after the multipliers |
| `void RegisterMiss()` | counts a miss and resets the combo |
| `Score`, `Combo`, `BestCombo`, `Shots`, `ShotsIn`, `Accuracy`, `Multiplier` | read-only results |
| `ShotsPerMultiplierStep`, `MaxMultiplier`, `GoldenMultiplier` | the rules it was built with |

The multiplier is `min(1 + Combo / ShotsPerMultiplierStep, MaxMultiplier)`. `RegisterIn` raises the combo first, so the 3rd shot in a row already scores ×2.

### `ScoringRules`
`Scripts/Core/ScoringRules.cs` · ScriptableObject · asset **`Settings/Scoring Rules`** · menu *Create ▸ Tennis Arcade ▸ Scoring Rules*

Every scoring number in one place.

| Field | Default | Meaning |
|---|---|---|
| `courtPoints` | 5 | In the opponent's court but no target |
| `floorPoints` | 10, 25, 50 | Floor discs, large to small (same order as `TargetManager.floorTargets`) |
| `orbPoints` | 30 | Purple orbs |
| `goldenPoints` | 50 | Golden orb |
| `shotsPerMultiplierStep` | 3 | Shots in a row per multiplier step |
| `maxMultiplier` | 4 | |
| `goldenMultiplier` | 2 | While golden is active |
| `goldenDuration` | 8 s | How long golden lasts |
| `goldenEvery` | 14 s | Time between golden orb appearances (the first after 60 % of this) |
| `goldenLifetime` | 6 s | How long an unhit golden orb stays |
| `TopFloorPoints` (property) | 50 | A hit worth this much or more gets the big cheer |

- **Used by:** `GameManager`, `TargetManager`.

### `DifficultySettings`
`Scripts/Core/DifficultySettings.cs` · ScriptableObject · assets **`Settings/Difficulty Easy/Normal/Hard`** · menu *Create ▸ Tennis Arcade ▸ Difficulty*

One level. For the values per level, see [Systems § Serves](SYSTEMS.md#3-serves-ballbot).

| Field | Meaning |
|---|---|
| `displayName`, `color` | Menu label and colour, results text, "GO!" colour |
| `roundSeconds` | Round length |
| `serveInterval` | Seconds between serves |
| `preBounceTime` (min, max) | Launch-to-bounce time; lower is faster |
| `backhandChance`, `sideJitter` | Serve placement around the head |
| `robotSlideRange` | How far BallBot wanders along its baseline |
| `wideChance`, `wideDistance` (min, max) | Wide serves |
| `aimAssist` | Racket assist in a round (0 to 1) |
| `starScores` | Scores for 1, 2 and 3 stars |
| `floatingTargets` (0 to 3), `movingTargets` | Orbs per round, and whether they move |

- **Used by:** `GameManager`, `BallMachine`, `TargetManager`, the menu builder.

### `CourtSurface`
`Scripts/Core/CourtSurface.cs` · ScriptableObject · assets **`Settings/Court Hard/Clay/Grass`** · menu *Create ▸ Tennis Arcade ▸ Court Surface*

| Field | Meaning |
|---|---|
| `displayName` | Shown on the COURT target and the results |
| `courtColor`, `apronColor` | Tints of the court and the area around it |
| `restitution` (0.5 to 0.95) | Share of vertical speed kept on a bounce (bounce height) |
| `friction` (0.5 to 1) | Share of horizontal speed kept (court speed) |
| `dustColor` | Dust on each bounce. Alpha 0 means none. |

- **Used by:** `GameManager.ApplySurface`, which passes it on to `BallMachine.SetSurface` and `FeedbackHub.DustColor`.

### `Court`
`Scripts/Core/Court.cs` · static class

Real court dimensions in metres (`HalfLength` 11.885, `SinglesHalfWidth` 4.115, `DoublesHalfWidth`, `ServiceLineZ`, `NetHeightCenter` 0.914, `NetHeightPost` 1.07, `NetHalfWidth`). The net is at z = 0.

| API | |
|---|---|
| `static bool InOpponentCourt(Vector3 p, float margin = 0)` | true for a bounce inside the far singles court. Lines count as in. |

- **Used by:** `TennisBall`, `BallMachine`, `TargetManager`, the builder.

### `SnapStep`
`Scripts/Core/SnapStep.cs` · MonoBehaviour · lives on **XR Origin (XR Rig)**

Flick a thumbstick to hop 1 m along the baseline behind a black fade. It is active in Countdown and Playing. Outside a round it hops back to the stand.

| Settings | |
|---|---|
| `rig` | the XR Origin transform it moves |
| `fade` | the black sphere round the head (`Step Fade` material, Overlay queue) |
| `game`, `racket`, `hands` | to read the state and reset motion |
| `step` | 1 m |
| `limit` | 3 m |
| `fadeTime` | 0.08 s each way |

| API | |
|---|---|
| `void Step(int direction)` | +1 right, −1 left. Ignored at the limit or mid-hop. |
| `bool Busy` | true mid-hop |

- **Notes:**
  - Stick hysteresis: press past `GameOptions.StickPress` (0.9, 0.75 or 0.55 for LOW, MEDIUM or HIGH), re-arm under 0.3.
  - It resets the motion history of the racket and the grabbers after every hop. Do the same after any other teleport.

### `XRInput`
`Scripts/Core/XRInput.cs` · static class

A thin wrapper over `UnityEngine.XR.InputDevices`. It needs no input action assets and returns 0 or false when a device is missing.

| API | |
|---|---|
| `Haptic(XRNode, float amplitude, float duration)` | |
| `bool IsPressed(XRNode, InputFeatureUsage<bool>)` | |
| `float Axis(XRNode, InputFeatureUsage<float>)` | grip, trigger |
| `Vector2 Stick(XRNode)` | the thumbstick |
| `bool AnySecondaryButton()` | B or Y |

### `GameOptions`
`Scripts/Core/GameOptions.cs` · static class

The player's settings, kept in static fields and saved to PlayerPrefs on every change.

| API | |
|---|---|
| `int MusicLevel`, `int EffectsLevel` | 0 to `VolumeSteps` (5), clamped; default 5 |
| `float MusicVolume`, `float EffectsVolume` | the same as 0 to 1 |
| `int Sensitivity` | 0 LOW, 1 MEDIUM (default), 2 HIGH; names in `SensitivityNames` |
| `float StickPress` | stick deflection for a snap step at the current sensitivity |
| `bool StepHelp` | wide-serve marker, lane, arrows and hint; default on |
| `static event Action Changed` | raised after a change; listeners read the new values |

- **Used by:** `SettingsPanel` (changes them), `MusicDirector`, `FeedbackHub`, `Crowd`, `SnapStep`, `StepCue`, `BallMachine` (read them).
- **Notes:** the static values and the event are reset when Play starts, so this is safe with Domain Reload off.

### `FrameTimeLog`
`Scripts/Core/FrameTimeLog.cs` · MonoBehaviour · creates itself after the scene loads

Every 900 frames (10 s at 90 Hz) it logs the average and p95 CPU and GPU frame times. It needs Frame Timing Stats, which the Windows build menu turns on. Without them the GPU time reads 0 and the CPU time falls back to the whole frame time.

---

## Ball

### `TennisBall`
`Scripts/Ball/TennisBall.cs` · MonoBehaviour (requires `Rigidbody`) · prefab **`Ball`**. `Ball Template` in the scene (inactive) is cloned into BallBot's pool (6) and the pedestal's menu balls.

One ball. Gravity and collisions come from PhysX. The ground bounce is done here, so it matches `Ballistics`. It also acts as the referee for its own point. See [Systems § The ball's life](SYSTEMS.md#5-the-balls-life).

| Settings | |
|---|---|
| `radius` | 0.045 m |
| `restitution`, `bounceFriction` | overwritten by the court surface |
| `despawnDelay` | 1.5 s |
| `blobShadow`, `shadowSize` | the shadow on the ground |
| `trail` | |

| API | |
|---|---|
| `static event Action<TennisBall, ShotOutcome> Resolved` | once per ball when its point is decided |
| `static List<TennisBall> Active` | every enabled ball |
| `Phase State` | `Served`, `Returned`, `Resolved`, `Held` or `Free` |
| `Launch(position, velocity, targets, feedback, missZ)` | BallBot serves it |
| `Hit(position, velocity)` | the racket returns it. A served ball becomes `Returned`; a menu ball becomes `Free`. |
| `Hold(holder, inHand, feedback)` / `Throw(velocity)` | menu balls (pedestal, hand) |
| `Despawn()` | |
| `SetBounce(restitution, friction)` | |
| `SetTrailColor(Color)` | |
| `CanBeHit`, `CanBeGrabbed`, `InHand`, `Velocity`, `PreviousPosition`, `Body`, `Radius`, `Claimed` | |
| `NormalTrail` (static colour) | |

- **Used by:** `BallMachine`, `Racket`, `Grabber`, `Pedestal`, `GameManager`, `BallKid`, `MenuTarget` (through its trigger).
- **Notes:**
  - It must step after `Racket`, so `PreviousPosition` is still last step's.
  - A menu ball that flies into a `MenuTarget` faster than 2 m/s presses it.
  - The blob shadow is hidden while the ball is `Held` (on the stand, where it pops in from zero size, or in a hand). Its size is compensated for the ball's scale, which blows up near zero; hiding it also removed one-frame dark flashes from the captures.
  - The static list and event are reset when Play starts, so this is safe with Domain Reload off.

### `Ballistics`
`Scripts/Ball/Ballistics.cs` · static class · unit tested

Drag-free projectile maths.

| API | |
|---|---|
| `Vector3 LaunchVelocity(from, to, time, gravity)` | |
| `Vector3 PositionAt(p0, v0, t, gravity)` | |
| `float TimeToHeight(p0, v0, y, gravity)` | the later root, or −1 |
| `Vector3 Bounce(v, restitution, friction)` | |
| `struct ServeParams` | `Launch`, `Strike`, `PreBounceTime`, `GroundY`, `Restitution`, `Friction`, `Gravity`, `NetClearance` |
| `bool SolveBounceServe(in ServeParams, out velocity, out bouncePoint)` | one bounce on the player's side, then through the strike point |
| `bool SolveBounceServeWithRetry(ServeParams, out velocity, out bouncePoint, out preBounceTime)` | retries slower serves on low, fast courts |
| `bool ClearsNet(p0, v0, maxTime, gravity, clearance)` | |

- **Used by:** `BallMachine`, `TennisBall`, `HitResponse`, tests.

### `HitResponse`
`Scripts/Ball/HitResponse.cs` · static class · unit tested

| API | |
|---|---|
| `Vector3 Reflect(ballVel, racketVel, normal, restitution, tangentKeep)` | the bounce off the strings in the racket's frame |
| `Vector3 PredictLanding(start, velocity, gravity, groundY)` | |
| `Vector3 Assist(start, velocity, aimPoint, strength, gravity)` | bends a shot toward a landing point and keeps its pace. The ideal path is slowed until it clears the net by `NetMargin` (0.2 m). |
| `Vector3 EnsureMinSpeed(velocity, minSpeed)` | |

- **Used by:** `Racket`, `Grabber` (throw assist), tests.

### `ShotOutcome` / `ShotKind`
`Scripts/Ball/ShotOutcome.cs` · readonly struct and enum

`ShotKind` is `In`, `Out` or `Missed`. `ShotOutcome` carries `Kind`, `BasePoints` (before multipliers), `Target` (null when no target was hit) and `Position`. It is the payload of `TennisBall.Resolved`.

### `BallLaunch`
`Scripts/Ball/BallLaunch.cs` · readonly struct

A ball the moment it is hit or thrown: `Start`, `Velocity` and `Landing` (where it would first land). It is what `Racket` and `Grabber` pass to their `AssistPointProvider`, so the court assist can use the landing and the menu assist the whole path.

---

## Racket and hands

### `Racket`
`Scripts/Racket/Racket.cs` · MonoBehaviour · `[DefaultExecutionOrder(-50)]` · lives on **Pedestal/Lift/Racket Slot/Racket** until a hand takes it, then under that controller

The swept hit test and the ball response. See [Systems § Racket](SYSTEMS.md#1-racket-and-hit-detection).

| Settings | |
|---|---|
| `rightHandAnchor`, `leftHandAnchor` | the controllers |
| `gripPosition`, `gripEuler` | the racket's pose in the hand |
| `head` | centre of the strings. Local X is the face normal. |
| `headHalfWidth` 0.14, `headHalfLength` 0.18 | the hit ellipse; matches the model |
| `feel` | `RacketFeel` |
| `swingTrail`, `trailMinSpeed` 2.5, `swingSoundSpeed` 4, `swingSoundCooldown` 0.4 | swing feedback |

| API | |
|---|---|
| `event Action<TennisBall, Vector3, float, bool> BallHit` | ball, contact, swing speed, sweet spot |
| `event Action<float> Swung` | |
| `Func<BallLaunch, Vector3?> AssistPointProvider` | the shot in, a point to steer toward out |
| `float AimAssist` | set per state by `GameManager` |
| `TakeInHand(bool left)`, `Rest(Transform slot)`, `ResetMotion()` | |
| `IsHeld`, `LeftHanded`, `HandNode`, `HeadPosition`, `HeadSpeed`, `GripPoint` | |

- **Used by:** `GameManager`, `Grabber`, `Pedestal`, `BallMachine` (handedness for the forehand side), `SnapStep`.

### `RacketFeel`
`Scripts/Racket/RacketFeel.cs` · ScriptableObject · asset **`Settings/Racket Feel`** · menu *Create ▸ Tennis Arcade ▸ Racket Feel*

| Field | Default | Meaning |
|---|---|---|
| `restitution` | 0.8 | Share of the ball's speed into the strings that comes back |
| `tangentKeep` | 0.7 | Share of the speed along the strings that is kept |
| `sweetSpotRadius` | 0.065 m | |
| `sweetSpotBoost` | 1.15 | Pace multiplier on the sweet spot |
| `minReturnSpeed` / `maxReturnSpeed` | 9 / 32 m/s | |
| `hitRumble` (min, max) | 0.35, 1 | Rumble strength from a still racket to a full swing |
| `fullRumbleSwing` | 12 m/s | Swing speed for full rumble |

### `PoseVelocity`
`Scripts/Racket/PoseVelocity.cs` · plain C# class · unit tested

Velocity of any point on a tracked body, from its last two distinct poses. It copes with physics stepping 0 to n times per rendered frame.

| API | |
|---|---|
| `Push(Pose, float time)` | |
| `Vector3 PointVelocity(Vector3 local)` | includes rotation |
| `Reset()` | |
| `StaleAfter` | 0.1 s without a change means standing still |

### `Grabber`
`Scripts/Racket/Grabber.cs` · MonoBehaviour · `[DefaultExecutionOrder(-60)]` · lives on **each controller** (`Left Controller`, `Right Controller`)

One hand. Grip or trigger near the racket handle takes the racket. Near a menu ball it holds the ball, and releasing throws it.

| Settings | |
|---|---|
| `left` | which hand |
| `racket` | |
| `palm` | the grab point |
| `racketReach` | 0.13 m |
| `ballReach` | 0.15 m |
| `throwScale` | 1.1 |
| `throwAssist` | 0.6 |
| `assistMinSpeed` | 3 m/s |

| API | |
|---|---|
| `Func<bool> Gripping` | grip or trigger. The capture bot replaces it. |
| `Func<Vector3, Vector3?> AssistPointProvider` | |
| `TennisBall Held`, `HoldsRacket`, `IsLeft`, `Palm`, `Node`, `ThrowScale` | |
| `ResetMotion()` | |

- **Used by:** `GameManager` (assist), `SnapStep` (reset), `HandVisual` (pose), `DemoAutoPlayer`.
- **Notes:**
  - It uses its own grab code instead of XRI interactables. The racket must sit exactly on the controller for the swept test, and the capture bot needs to squeeze without a device.
  - The throw velocity is the palm's average over the last 6 physics steps.

### `HandVisual`
`Scripts/Racket/HandVisual.cs` · MonoBehaviour · `[DefaultExecutionOrder(100)]` · lives on **each controller's hand model**

Poses the XR Hands sample hand mesh from the controller and the grabber's state:

- a fist round the racket;
- a cup round a ball;
- otherwise the index follows the trigger and the other fingers follow the grip.

| Settings | |
|---|---|
| `grabber` | |
| `poseSpeed` | 12 |

- **Notes:**
  - Joints are found by name suffix.
  - Every joint bends about its local X axis (OpenXR convention).
  - The material uses `Shaders/HologramHand.shader`.

---

## Machine

### `BallMachine`
`Scripts/Machine/BallMachine.cs` · MonoBehaviour · prefab **`BallBot`** · lives on **BallBot**

BallBot serves, telegraphs, announces wide serves and shows body language. See [Systems § Serves](SYSTEMS.md#3-serves-ballbot) and [§ Wide serves](SYSTEMS.md#4-wide-serves-step-cue-and-snap-step).

| Settings | |
|---|---|
| `ballTemplate`, `playerHead`, `racket`, `targets`, `feedback` | scene references, set per instance by the builder |
| `muzzle`, `barrel`, `eyes` | inside the prefab |
| `strikeSide` 0.6, `strikeForward` 0.35, `strikeHeight` 0.85 to 1.15, `missBehind` 1.8 | strike zone relative to the head |
| `poolSize` 6, `telegraphTime` 0.45, `slideSpeed` 2.5 | behaviour |
| `eyeIdle`, `eyeTelegraph`, `eyeHurt`, `eyeHappy`, `eyeWide` | eye colours (HDR) |
| `wideMarker`, `wideTelegraphTime` 0.8, `wideMaxX` 3.4 | wide serves |

| API | |
|---|---|
| `Begin(DifficultySettings)` | start serving |
| `StopServing()` | no new serves; balls in the air play out |
| `End()` | stop and despawn every ball |
| `bool AnyBallInPlay()` | |
| `SetSurface(CourtSurface)` | bounce values for every pooled ball |
| `React(bool playerScored)` | wobble or hop |
| `Vector3? WideStrike` | the announced wide spot, or null |

- **Used by:** `GameManager`, `StepCue` (reads `WideStrike`), `DemoAutoPlayer`.

### `StepCue`
`Scripts/Machine/StepCue.cs` · MonoBehaviour · lives on **Step Cue**

While `BallMachine.WideStrike` is set, it shows one glowing chevron per snap step still needed, 3 m ahead on the floor and drifting toward the lane. For the first few wide serves it also shows a hint line.

| Settings | |
|---|---|
| `machine`, `playerHead` | |
| `chevrons` | each points along its local +X |
| `hint` | |
| `reach` | 0.9 m, within which no step is needed |
| `step` | 1 m |
| `ahead` | 3 m |
| `spacing` | 0.45 m |
| `hintedServes` | 3 |

It has no public API. It reads the state in `LateUpdate`, and shows nothing while `GameOptions.StepHelp` is off.

---

## Targets

### `Target`
`Scripts/Targets/Target.cs` · MonoBehaviour · prefabs **`Floor Target`** (+ `Large/Medium/Small`), **`Orb`** (+ `Golden Orb`) · lives on **Targets/Floor Target 10/25/50**, **Targets/Orb 0-2**, **Targets/Golden Orb**

A disc scored on bounce, or an orb scored on touch.

| Settings | |
|---|---|
| `floating` | orb or disc |
| `golden` | |
| `points` | replaced from `ScoringRules` |
| `radius` | landing radius for discs; keep it matching the visual (orbs are hit through their trigger collider) |
| `color` | popup and burst colour |
| `moveAmplitude` 1.5, `moveSpeed` 1.2 | moving orbs |
| `pulse` | the disc's glow band |
| `pointsLabel` | the disc's standing number |

| API | |
|---|---|
| `Place(Vector3 position, bool moving)`, `Hide()` | |
| `SetPoints(int)` | also updates the label |
| `bool ContainsLanding(Vector3)` | |
| `IsFloating`, `IsGolden`, `Points`, `Radius`, `Color`, `IsAlive` | |

### `TargetManager`
`Scripts/Targets/TargetManager.cs` · MonoBehaviour · lives on **Targets**

Places, scores and respawns the targets, and supplies the round's aim-assist points.

| Settings | |
|---|---|
| `scoring` | |
| `floorTargets` | large, medium, small |
| `floatingTargets`, `goldenTarget` | |
| `zoneX` ±3.3, `zoneZ` 3 to 10.6, `floatHeight` 1.3 to 2.4 | placement |
| `respawnDelay` | 0.6 s |
| `assistRadius` | 2.5 m |

| API | |
|---|---|
| `Begin(DifficultySettings)`, `End()` | |
| `Target FindLandingTarget(Vector3)` | the smallest disc containing the point |
| `Vector3? GetAssistPoint(Vector3 landing)` | |
| `OnTargetHit(Target)` | hide it, then respawn (not the golden orb) |
| `int CourtPoints` | |

- **Used by:** `GameManager`, `TennisBall`, `BallMachine` (passed on to balls).
- **Notes:** points are applied from `ScoringRules` on Awake and at every `Begin`.

---

## Feedback

### `FeedbackHub`
`Scripts/Feedback/FeedbackHub.cs` · MonoBehaviour · lives on **Feedback**

One place for game juice: positional sounds, particles, impact flashes and score popups, all pooled.

| Settings | |
|---|---|
| `voices` | 12 |
| `burst`, `sparks`, `dust` | particle systems |
| `popupTemplate`, `popupCount` | 10 |
| `flashTemplate`, `flashCount` | 6 |
| `viewer` | the head |
| `scoreTarget` | where "+N" flies |
| `gruntSwingSpeed` | 6 m/s |

| API (by event) | |
|---|---|
| Player | `Swing(head, speed)`, `Hit(p, swingSpeed, sweet)` |
| Ball | `Bounce(p, impactSpeed)`, `Serve(p)`, `Net(p)`, `WideWarning(p)` |
| Score | `Score(p, points, color, target, golden, onArrive)`, `Miss(p, label)` |
| Flow | `Button(p)`, `TargetPop(p, color)`, `Countdown(go)`, `Tick(urgent)`, `Stinger(pitch)`, `Whistle()`, `Fanfare()` |
| Other | `Popup(p, text, color, scale)`, `Color DustColor`, `Transform Viewer` |

- **Used by:** `GameManager`, `BallMachine`, `TennisBall`, `MenuTarget`, `Pedestal`.
- **Notes:** all clips come from `ProceduralSfx` and are made on Awake. Every voice is scaled by `GameOptions.EffectsVolume`.

### `ScorePopup`
`Scripts/Feedback/ScorePopup.cs` · MonoBehaviour (requires `TMP_Text`) · pooled by `FeedbackHub` from **Feedback/Popup Template**

Floating "+N" text. With a fly target it pops up, then flies into the scoreboard and calls back on arrival. Without one it rises and fades. Settings: `lifetime`, `riseSpeed`, `popTime`, `flyTime`. API: `Show(position, text, color, viewer, scale, flyTo, onArrive)`.

### `ProceduralSfx`
`Scripts/Feedback/ProceduralSfx.cs` · static class

Synthesises every sound effect as an `AudioClip`:

- `Hit`, `SweetHit`, `Bounce`, `Serve`, `Net`
- `Target`, `Golden`, `Miss`, `Beep`, `Go`, `Button`, `Fanfare`
- `Whoosh`, `Grunt(pitch, vowelShift)`, `Whistle`
- `CrowdMurmur`, `Cheer`, `Aww`, `Applause`

To use recorded sound instead, swap a clip at its call site in `FeedbackHub` or `Crowd`.

### `ProceduralMusic`
`Scripts/Feedback/ProceduralMusic.cs` · static class

A 4-bar loop (A minor, 112 BPM, 44.1 kHz) as four stems of equal length: `Pad()`, `Bass()`, `Drums()`, `Lead()`. Note tails wrap round, so the loop is seamless.

### `MusicDirector`
`Scripts/Feedback/MusicDirector.cs` · MonoBehaviour · lives on **Music**

Adaptive music by vertical layering. The four stems start on one DSP time, and each mood sets their volumes (see [Systems § Feedback](SYSTEMS.md#10-feedback-and-audio)).

| Settings | |
|---|---|
| `masterVolume` | 0.35 |
| `fadeSpeed` | 0.8 |
| `duckLevel` | 0.45 |

| API | |
|---|---|
| `SetMood(Mood)` | `Menu`, `Countdown`, `Playing`, `Hype`, `Finale` or `Results` |
| `Duck(float seconds)` | |
| `Current` | |

### `Crowd`
`Scripts/Feedback/Crowd.cs` · MonoBehaviour · lives on **Stadium/Crowd**

The murmur bed, reactions, and about 520 spectators who bounce and wave.

| Settings | |
|---|---|
| `spectators`, `leftArms`, `rightArms` | the same order |
| `idleSway`, `cheerBounce`, `excitementDecay` | |
| `murmurVolume` | 0.2 |
| `reactionVolume` | 0.75 |

| API | |
|---|---|
| `Cheer(intensity)`, `Applaud(intensity)`, `Groan(intensity)` | |
| `SetBuzz(level)` | 1 = normal murmur |

### `BallKid`
`Scripts/Feedback/BallKid.cs` · MonoBehaviour · lives on **Ball Kid L**, **Ball Kid R**

Ambience. Listens to `TennisBall.Resolved`. When a point ends on its half, it claims the ball, runs out, stoops and jogs back.

| Settings | |
|---|---|
| `side` | +1 right, −1 left |
| `runSpeed` | 4 |
| `pickTime` | 0.4 |
| `body` | |

---

## UI

### `Hud`
`Scripts/UI/Hud.cs` · MonoBehaviour · lives on **Hud**

The big screen (title or live score), the message line and the results card. It uses world-space TextMeshPro and no canvas.

| Settings | |
|---|---|
| `scoreboard`, `idleScreen` | the two big-screen states |
| `scoreText`, `comboText`, `timeText`, `messageText`, `resultsText`, `highScoreText` | |
| `stars`, `resultsPanel` | |

| API | |
|---|---|
| `ShowScoreboard(bool)` | |
| `SetScore(int)`, `PulseScore()`, `SetTime(float)`, `SetCombo(combo, multiplier, golden)` | |
| `Flash(text, color, duration)` | |
| `ShowResults(string)`, `SetHighScores(string)`, `ShowStars(bool)`, `LightStar(int)` | |

- **Used by:** `GameManager`.

### `MenuTarget`
`Scripts/UI/MenuTarget.cs` · MonoBehaviour (requires `SphereCollider`) · prefab **`Menu Target`** · lives on **Menu/Target EASY, NORMAL, HARD, Court, HowTo, Settings**, **How To Play/Target BACK**, **Settings/Target Music Down/Up, Effects Down/Up, Stick Down/Up, Step Help, Settings Back**, **Results Menu/Target RETRY, MENU**

A round button that a menu ball presses by flying into it.

| Settings | |
|---|---|
| `face` | punches on a hit |
| `label` | |
| `feedback` | |
| `color` | |
| `cooldown` | 0.8 s |

| API | |
|---|---|
| `UnityEvent onHit` | wired by the builder to `GameManager` methods |
| `bool Hit(Vector3 at)` | false while cooling down |
| `SetLabel(string)` | |
| `static List<MenuTarget> Live` | targets on screen |
| `static Vector3? AssistPoint(BallLaunch shot, float maxDegrees = 22)` | the live target the ball is heading for, judged on its whole path (height counts) |
| `SetColor(Color)` | recolours the face at runtime, e.g. the STEP HELP toggle when off |
| `static bool IsBright(Color)`, `static Color LabelColorFor(Color)` | the lettering rule, shared with the builder |

- **Used by:** `TennisBall` (calls `Hit`), `GameManager` (assist, COURT label).
- **Notes:** size, colour and label are per-instance overrides of the prefab, set by `SceneBuilder.ShapeMenuTarget`.

### `SettingsPanel`
`Scripts/UI/SettingsPanel.cs` · MonoBehaviour · lives on **Settings**

The settings screen. Its targets' UnityEvents call these methods, and its labels follow `GameOptions.Changed`.

| Settings | |
|---|---|
| `musicValue`, `effectsValue`, `sensitivityValue` | the value labels |
| `stepHelpToggle` | the ON/OFF target |
| `onColor`, `offColor` | the toggle's colours (green, grey) |

| API | |
|---|---|
| `ChangeMusic(int delta)`, `ChangeEffects(int delta)`, `ChangeSensitivity(int delta)` | wired with −1 and +1 to the – and + targets |
| `ToggleStepHelp()` | wired to the ON/OFF target |

### `Pedestal`
`Scripts/UI/Pedestal.cs` · MonoBehaviour · lives on **Pedestal**

The menu stand. It rises with the racket and a ball, puts out a new ball when one leaves, and sinks at round start.

| Settings | |
|---|---|
| `lift`, `floorGlow`, `ballSlot`, `racketSlot` | |
| `racket`, `ballTemplate`, `feedback` | |
| `hint` | |
| `depth` | 1.3 |
| `riseTime` | 1.1 |
| `respawnDelay` | 0.6 |

| API | |
|---|---|
| `Raise()` | |
| `Lower()` | also despawns every menu ball, even one in a hand |
| `TennisBall BallOnStand` | |

---

## Editor

### `SceneBuilder` (`SceneBuilder.cs`, `SceneBuilder.Prefabs.cs`, `SceneBuilder.Stadium.cs`)
static partial class

| Menu / method | What it does |
|---|---|
| **Tools ▸ Tennis Arcade ▸ Build Scene** / `BuildScene()` | Builds the whole scene. See [Architecture § Generated content](ARCHITECTURE.md#generated-content-what-the-builder-owns). |
| **Tools ▸ Tennis Arcade ▸ Build Windows (PC VR)** / `BuildWindows()` | Builds `Builds/Windows/TargetRush.exe` (Mono, Frame Timing Stats on) |
| **Tools ▸ Tennis Arcade ▸ Build Quest (Android APK)** / `BuildQuest()` | Builds `Builds/Quest/TargetRush.apk` (IL2CPP ARM64, API 32 to 34, Vulkan, ASTC). Both builds go through `Build(...)`, which names the product "Target Rush" and exits with code 1 in batch mode when a build fails. |

Helpers worth knowing when you change the builder:

| Helper | Use |
|---|---|
| `Mat(name, color, unlit, emission)`, `GlowMat`, `SeeThrough`, `ParticleMat`, `CrowdMat` | Create or update a material asset in `Materials/` |
| `Prim(type, name, parent, pos, scale, mat, keepCollider, castShadows, rotation)` | Primitive with its collider removed unless `keepCollider` |
| `Model(name, parent, pos, rot, remap...)` | Instantiates `Models/<name>.fbx` and swaps its materials by name prefix. Returns null when the file is missing, so the caller can fall back to primitives. |
| `Text(...)`, `Slab(...)`, `Framed(...)`, `FlatLayer(...)`, `Particles(...)` | Text, rounded panels, flat meshes, particle systems |
| `Set(component, "field", value)` | Sets a private serialized field through `SerializedObject`. Logs an error if the field does not exist. |
| `DataAsset<T>(name)`, `Difficulty(...)`, `Surface(...)` | Load a data asset in `Settings/`, or create it when missing |
| `LoadOrCreatePrefab(name, build)`, `Spawn(prefab, name, parent, pos, rot)`, `Instance(basePrefab)` | Prefabs in `Prefabs/`, made only when missing, with variants from a base instance |
| `Shape(part, scale, mat)`, `ShapeFloorTarget`, `ShapeOrb`, `ShapeMenuTarget` | Per-variant or per-instance size and look |
| `RecordOverrides(...)` | Records script changes on prefab instances so saving keeps them. It runs on the whole scene before saving. |
| `OutlineMat(name, font, width, color)` | A saved TextMeshPro outline material. TMP's `outlineWidth` setter makes an unsaved copy that a prefab cannot hold. |
| `CombineStatic(root, name)` (Stadium) | Merges static meshes per material |

### `ArtFactory`
`Editor/ArtFactory.cs` · internal static class

Generated meshes and textures, saved as assets and updated in place so GUIDs stay stable: `RoundedSlab`, `Star`, `GlowBand`, `FlatArc`, `FlatDisc`, `FlatPolygon`, `FlatStar`, `FlatRoundedRect`, `Noise`, `SaveMesh`.

### `SponsorArt`
`Editor/SponsorArt.cs` · internal static class

Bakes the made-up sponsor logos (`Brands`) to PNGs in `Textures/Sponsors` with an off-screen camera. It runs on every Build Scene and overwrites the PNGs when a GPU is present. Without one (`-nographics`) it keeps the PNGs on disk. To use your own artwork, see [Workflows](WORKFLOWS.md#replace-the-sponsor-logos).

### `SceneDump`
`Editor/SceneDump.cs` · static class

`SceneDump.Dump()` (batch only, output path in `TENNIS_DUMP`) writes the scene as sorted text, one line per object and per component, so two builds can be diffed. See [Workflows](WORKFLOWS.md#change-the-builder-without-changing-the-game).

---

## Tests and capture

### `GameMathTests`
`Tests/EditMode/GameMathTests.cs` · NUnit · 19 cases

| Test | Checks |
|---|---|
| `LaunchVelocity_ReachesTargetAtGivenTime` | `Ballistics.LaunchVelocity` |
| `BounceServe_ClearsNetBouncesOnPlayerSideAndHitsStrikePoint` | the serve solver |
| `BounceServeWithRetry_WorksOnEveryCourtSurface` | Hard, Clay and Grass |
| `Reflect_StillRacket_ReturnsBallWithRestitution`, `Reflect_SwingAddsPace` | `HitResponse.Reflect` |
| `Assist_FullStrength_LandsOnAimPoint`, `Assist_ShortAimFromLowContact_StillClearsNet` | `HitResponse.Assist` |
| `ScoreKeeper_ComboRaisesMultiplierAndMissResetsIt` | combo and golden maths |
| `PoseVelocity_RepeatedPhysicsStep_NeitherZeroNorDoubled`, `PoseVelocity_IncludesRotation` | tracked velocity |
| `GameOptions_ListenersSeeTheNewValueAndLevelsClamp` | settings: a listener reads the new value; levels clamp |

### `PreviewCapture`
`Tests/PlayMode/PreviewCapture.cs` · Unity PlayMode tests used as recording tools

| Test | Variable |
|---|---|
| `CaptureHandStills` | `TENNIS_STILLS_DIR` |
| `CaptureFirstPersonSession` | `TENNIS_SESSION_DIR`, `TENNIS_SESSION_LEVEL` |
| `CaptureNormalRound` | `TENNIS_CAPTURE_DIR` |

Each test skips itself when its variable is not set. An inner `Recorder` renders a camera to numbered JPGs and records the audio offline, locked to the capture frame rate. See [Workflows](WORKFLOWS.md#record-stills-or-a-video-without-a-headset).

### `DemoAutoPlayer`
`Tests/PlayMode/DemoAutoPlayer.cs` · MonoBehaviour · `[DefaultExecutionOrder(-100)]` · added at runtime by the capture tests

A bot that plays like a person:

- In the menu it takes the racket, throws balls at targets, or tosses one up and hits it.
- In a round it winds up and swings at incoming balls, and snap-steps toward wide serves.
- Its head follows the ball.

It moves the head and controllers, drives `Grabber.Gripping`, reads panels (`Read`, looking spot by spot), and calls `SnapStep.Step` for wide serves. Like a person, it first finishes its stroke, then looks at the lane for 0.45-0.75 s before the first step, and pauses 0.3-0.45 s between steps. It also replaces `Racket.AssistPointProvider`, aiming at the golden orb or a random live disc, and forces `Racket.AimAssist` to its own `AimAssist` (0.97, much stronger than any difficulty, for nicer videos). Grabbing, hit detection, the ball, scoring and feedback are the real game code.

Other settings it exposes include `SwingSpeed` 6.5, `FaceTiltDegrees` −10, `HeadPosition` and `MenuAim`.
