# Systems

How each mechanic works, with the numbers that matter and where to change them. For the class-by-class API, see the [class reference](CLASS_REFERENCE.md).

## 1. Racket and hit detection

**Files:** `Racket.cs`, `HitResponse.cs`, `PoseVelocity.cs`, `Settings/Racket Feel`.

The racket has no rigidbody and does not follow the hand through physics. Once a hand takes it (`Racket.TakeInHand`), it is parented straight to that controller, so the pose the hit test reads is exactly the tracked pose.

**Hit detection is a sweep, so a fast swing cannot pass through the ball.** On every physics step, for every ball in `TennisBall.Active`:

1. The ball's previous and current positions are expressed in the racket's previous and current local frames. The face normal is local X.
2. If the ball's local X changes sign between the two, it crossed the string plane. It also counts if it ends within one ball radius of the plane.
3. The crossing point is interpolated. It must lie inside the head ellipse (`headHalfWidth`, `headHalfLength`, plus the ball radius).
4. If the ball and racket are already separating along the normal, nothing happens. This stops a second hit on the next step.

This needs `Racket` to run before `TennisBall` (`[DefaultExecutionOrder(-50)]`). The racket's velocity comes from `PoseVelocity`, built from the last two distinct tracked poses. Tracking updates once per rendered frame while physics may step 0 to n times, so a step that sees an unchanged pose keeps the last estimate instead of reading zero.

**The response** is calculated in `HitResponse.Reflect`:

- The relative velocity's normal part is reflected and scaled by `restitution` (0.8).
- Its tangential part keeps `tangentKeep` (0.7).
- The velocity of the exact string point that met the ball, wrist rotation included, is added back.

| Step | Rule | Setting (`Racket Feel`) |
|---|---|---|
| Sweet spot | Contact within 6.5 cm of the string centre: pace ×1.15, "SWEET!" popup, a longer rumble | `sweetSpotRadius`, `sweetSpotBoost` |
| Minimum pace | A forward return (velocity z > 0) is lifted to at least 9 m/s so a soft block still carries | `minReturnSpeed` |
| Aim assist | Forward returns only. See below. | strength from the difficulty |
| Maximum pace | Clamped to 32 m/s | `maxReturnSpeed` |
| Launch point | Just in front of where the strings are at the **end** of the step, not the contact point. The racket keeps moving, and a ball left behind the face would be hit again. | |
| Haptics | Rumble `lerp(0.35, 1, swingSpeed / 12)` for 0.06 s, or 0.09 s on the sweet spot | `hitRumble`, `fullRumbleSwing` |

The racket also raises `Swung` once per fast swing (head speed above 4 m/s, with hysteresis) for the whoosh, and shows its trail above 2.5 m/s.

## 2. Aim assist

A light assist bends a shot toward a sensible landing point while keeping its pace (`HitResponse.Assist`). Strength 0 is pure physics and 1 always lands on the aim point.

| Situation | Aim point | Strength |
|---|---|---|
| A hit during a round | The nearest live floor disc within 2.5 m of the natural landing point (`TargetManager.GetAssistPoint`). Otherwise the landing point is pulled inside the singles lines (0.6 m in, z between 3 m and 9.9 m). A shot heading into the net is lifted into the court. | Difficulty `aimAssist`: Easy 0.6, Normal 0.35, Hard 0.15 |
| A hit in the menu | The live menu target the ball is heading for (`MenuTarget.AssistPoint`). For each target within 22° of the shot's direction, it finds where the ball will be once it has travelled that far and measures the miss as an angle. Height counts, so the Settings rows stacked in a column are told apart. | `GameManager.menuAimAssist` 0.7 |
| A throw in the menu | The same menu target rule, only for throws faster than 3 m/s horizontally | `Grabber.throwAssist` 0.6 |

`GameManager.Start` sets the `AssistPointProvider` delegates on the racket and both grabbers. They receive a `BallLaunch` (start, velocity and landing point), ask whether we are in a menu and pick the right rule.

## 3. Serves (BallBot)

**Files:** `BallMachine.cs`, `Ballistics.cs`, `Settings/Difficulty *`.

`BallMachine.Begin` starts a serve loop that runs until `StopServing`:

1. BallBot slides to a random x within ± `robotSlideRange` of its home.
2. It decides whether this serve is wide (`wideChance`).
3. It waits `serveInterval` minus the telegraph time.
4. **Telegraph:** the eyes turn yellow for 0.45 s. For a wide serve they turn orange for 0.8 s, and the wide serve is announced (see section 4).
5. **Fire:** it takes a free ball from its pool of 6, picks a strike point and solves the serve.

**Normal strike point:** beside the player's head, 0.6 m to the forehand side (mirrored for a left-handed player), 0.35 m forward, at a height of 0.85 to 1.15 m. With probability `backhandChance` the serve goes to the backhand side, and `sideJitter` adds some randomness.

**Solving the serve** (`Ballistics.SolveBounceServe`):

- It scans bounce points along the line from the muzzle to the strike point.
- For each one it computes the launch velocity that reaches the bounce in `preBounceTime`, applies the court's bounce (restitution and friction), and keeps the bounce whose post-bounce path passes closest to the strike height.
- The flight must clear the net by 15 cm (`Court.NetHeightCenter + 0.15`).
- On a low, fast court (grass) a quick serve cannot rise high enough after the bounce, so `SolveBounceServeWithRetry` tries slightly slower serves.
- If every attempt fails, BallBot sends a volley straight at the strike point instead.

A serve that gets 1.8 m behind the strike point (`missBehind`) without being hit counts as missed.

**Difficulty values** (`Settings/Difficulty *`):

| Field | Easy | Normal | Hard |
|---|---|---|---|
| `roundSeconds` | 60 | 60 | 60 |
| `serveInterval` (s) | 3.0 | 2.4 | 1.9 |
| `preBounceTime` (s, launch to bounce; lower is faster) | 1.25-1.4 | 1.0-1.15 | 0.8-0.95 |
| `backhandChance` | 0 | 0.25 | 0.5 |
| `sideJitter` (m) | 0.1 | 0.2 | 0.3 |
| `robotSlideRange` (m) | 1 | 2 | 3 |
| `wideChance` | 0.25 | 0.4 | 0.55 |
| `wideDistance` (m) | 1.2-1.8 | 1.4-2.4 | 1.6-2.8 |
| `aimAssist` | 0.6 | 0.35 | 0.15 |
| `floatingTargets` (purple orbs) | 1 | 2 | 3 |
| `movingTargets` | no | no | yes |
| `starScores` (1/2/3 stars) | 120/280/450 | 150/350/600 | 200/450/800 |

**Body language:** BallBot looks at the strike point and its barrel squashes on each shot. `React(true)` (the player scored) makes it wobble with red eyes; `React(false)` (the player missed) makes it hop with green eyes. It also bobs gently while idle.

## 4. Wide serves, step cue and snap step

**Files:** `BallMachine.cs` (wide parts), `StepCue.cs`, `SnapStep.cs`, `FeedbackHub.WideWarning`.

Wide serves exist so the player learns to move. A wide serve picks a spot `wideDistance` to a random side of the head. If that spot would be beyond x = ±3.4 m (`wideMaxX`: snap steps reach ±3 m, and the racket about 0.4 m further), it flips to the other side.

When BallBot announces a wide serve:

- `BallMachine.WideStrike` is set to the spot. It stays set until that ball is hit or decided, then is cleared.
- BallBot turns to the spot and its eyes glow orange for 0.8 s instead of 0.45 s.
- `FeedbackHub.WideWarning` plays a low beep **from the spot**, so the player hears the side.
- The `Wide Serve Marker` appears: a pulsing orange disc on the spot, and a 6 m lane from it toward the net. The disc alone sits outside the headset's view while the player watches BallBot, so the lane brings the cue into view.
- `StepCue` places chevrons on the floor 3 m in front of the player. There is one chevron per snap step still needed, `ceil((|dx| - 0.9) / 1)`, and they drift toward the lane. For the first 3 wide serves of a session, a hint also appears: "FLICK THE STICK RIGHT TO STEP >>", or the left-hand version.
- With **STEP HELP** off in Settings, the marker, lane, chevrons and hint stay hidden. BallBot's orange eyes and the beep still warn of a wide serve.

**Snap step** (`SnapStep`, on the XR Origin):

| Rule | Value |
|---|---|
| Input | Either thumbstick's x. A press past the sensitivity threshold triggers one step: 0.9 on LOW, 0.75 on MEDIUM (default), 0.55 on HIGH (Settings, `GameOptions.StickPress`). The stick must return under 0.3 before the next one. |
| Step | 1 m along x, up to ±3 m from the stand |
| Transition | Black fade, 0.08 s out, hop, 0.08 s in. There is no smooth motion, so nothing for the inner ear to disagree with. |
| When | Countdown and Playing only. Outside a round the rig hops back to the stand, so the pedestal and results are in front again. |
| After each hop | `Racket.ResetMotion()` and `Grabber.ResetMotion()`. Otherwise the 1 m jump reads as a 60 m/s swing or throw. |

## 5. The ball's life

**File:** `TennisBall.cs`.

Gravity, net and orb contacts come from PhysX. **The ground bounce is done by hand** (`Ballistics.Bounce` with the court's restitution and friction), so a real flight matches the serve solver exactly and the referee logic sees every bounce.

```mermaid
stateDiagram-v2
    [*] --> Served: BallMachine Launch
    Served --> Returned: racket hit
    Served --> Resolved: Missed (2nd bounce, past the player, or off the world)
    Returned --> Resolved: In (lands in court or hits an orb) / Out (lands outside or leaves the world)
    [*] --> Held: Pedestal or Grabber Hold (menu ball)
    Held --> Free: thrown, dropped, or hit off the stand
    Free --> [*]: into a menu target, or after 5 s
    Resolved --> [*]: despawn after 1.5 s (6 s while a ball kid has claimed it)
```

| Event | Outcome (`ShotOutcome`) | Points (base) |
|---|---|---|
| A returned ball bounces inside the opponent's singles court (lines count) | `In`, with the smallest floor disc containing the bounce, if any | that disc's points, or `courtPoints` (5) when it hit no disc |
| A returned ball touches a live orb (trigger) | `In`, with the orb | orb points (30, golden 50) |
| A returned ball bounces anywhere else | `Out` | 0 |
| A served ball bounces twice, passes `missBehind`, or falls off the world | `Missed` | 0 |

`TennisBall.Resolved` fires once per ball with the outcome. Menu balls (`Held`, `Free`) never raise it and never score. They can only press menu targets. Every active ball is in `TennisBall.Active`, which the racket sweeps and the grabbers search.

## 6. Scoring

**Files:** `ScoreKeeper.cs`, `ScoringRules.cs`, `GameManager.OnBallResolved`, `Settings/Scoring Rules`.

- `GameManager` creates a new `ScoreKeeper` from `Scoring Rules` at every round start, so rule edits apply from the next round.
- **In:** the combo goes up by one, **then** `points = base × multiplier × (golden active ? goldenMultiplier : 1)`.
  - The multiplier is `min(1 + combo / shotsPerMultiplierStep, maxMultiplier)`.
  - So the 3rd shot in a row already scores ×2, the 6th ×3 and the 9th ×4. Three 10-point shots give 10 + 10 + 20.
- **Out or Missed:** the combo resets, the crowd groans (louder when a combo of 3 or more is lost), and "COMBO LOST" shows when the combo was 6 or more.
- **Golden orb:** hitting it turns on golden for `goldenDuration` (8 s). The trail turns gold, and the trail turns orange while a combo of 3 or more is running.
- **Combo calls:** NICE! at 3, GREAT! at 6, ON FIRE! at 10, UNSTOPPABLE! at 15, then "N IN A ROW!" every 5.
- **The score board only changes when the flying "+N" lands on it** (`FeedbackHub.Score` → `ScorePopup` → callback → `Hud.SetScore` and `PulseScore`).
- **End of a round:**
  - Whistle and "TIME!". Balls still in the air count, for up to 3 s.
  - The results card counts up over 1.6 s, and stars light at the difficulty's `starScores`.
  - NEW BEST if the score beats the saved one.
  - Then RETRY and MENU appear.

## 7. Targets

**Files:** `Target.cs`, `TargetManager.cs`, prefabs `Floor Target*`, `Orb`, `Golden Orb`.

| Target | Count | Points | Placement | Scored by |
|---|---|---|---|---|
| Floor disc, large / medium / small | 3 | 10 / 25 / 50 | Random on the opponent's half: x within ±3.3, z from 3 to 10.6. Up to 20 tries so the discs don't overlap (0.3 m gap). | A bounce inside it. The smallest containing disc wins. |
| Purple orb | 1 to 3 (difficulty) | 30 | Floating 1.3 to 2.4 m high, z from 4 to 9. On Hard they move side to side (±1.5 m). | Touching it |
| Golden orb | 1 | 50, and turns on golden | Like an orb. First appears 0.6 × 14 s after the countdown starts (about 5.4 s into play), then every 14 s, and leaves after 6 s if not hit. | Touching it |

A hit target hides and comes back 0.6 s later somewhere new. The golden orb is the exception: it waits for its next turn. Points come from `Scoring Rules` (`TargetManager.ApplyScoring`, every round), and the floor discs' standing numbers update with them. Floor discs pulse a glowing band so they read from 20 m away.

## 8. Menu, pedestal and grabbing

**Files:** `Pedestal.cs`, `Grabber.cs`, `MenuTarget.cs`, `SettingsPanel.cs`, `GameManager.ShowHowTo`, `GameManager.ShowSettings`.

The menu is played with balls, not with a laser pointer.

- **Pedestal:**
  - In Menu and Results it rises out of the floor in front of the player (1.1 s). It carries the racket (floating until taken) and one menu ball.
  - A new ball pops onto the stand 0.6 s after the last one leaves.
  - Its hint reads "GRAB THE RACKET", then "THROW THE BALL AT A TARGET OR HIT IT WITH THE RACKET".
  - It sinks at round start and clears every menu ball, even one in a hand.
- **Grabber:**
  - Squeezing grip **or** trigger near something takes it. The racket handle has a 13 cm reach and a menu ball 15 cm.
  - The racket stays in that hand once taken; the other hand can take it over.
  - A ball is held until the grip is released, then thrown with the palm's average velocity over the last 6 physics steps (×1.1).
  - An empty hand coming within reach gets a light haptic tick.
- **MenuTarget:**
  - A menu ball that enters its trigger at more than 2 m/s presses it. Its `onHit` UnityEvent fires, it punches, plays a sound and bursts in its colour, and the ball is used up.
  - It then ignores balls for 0.8 s.
  - The targets float 4 m from the player.
- **How to Play:** HOW TO PLAY calls `ShowHowTo(true)`, which hides `Menu` and shows the panel (four cells: grip/trigger, swing, thumbstick, B/Y). BACK calls `ShowHowTo(false)`. Starting a round or `GoToMenu` also closes it.
- **Settings:** SETTINGS calls `ShowSettings(true)` and shows the settings panel in the same place. See section 15.
- **B or Y** (`XRInput.AnySecondaryButton`) goes back to the menu from any state. In the editor and development builds, the keyboard also works: R goes back, and 1/2/3 start a level from the menu.

## 9. Hands

**Files:** `HandVisual.cs`, `Shaders/HologramHand.shader`, hand meshes from the XR Hands sample.

The hands are posed from the controller, so no hand tracking is needed:

- **Racket held:** a fist round the handle.
- **Menu ball held:** a cup.
- **Otherwise:** the index finger follows the trigger, the other fingers follow the grip, and the thumb follows 0.6 × the larger of the two.

Poses blend at `poseSpeed` 12, about 0.08 s from open to fist. Every joint bends about its local X axis, following the OpenXR joint convention.

The hologram shader draws:

- a depth-only pass first (`SRPDefaultUnlit`), so the hand's own layers don't show through each other;
- a transparent fill with a fresnel rim (HDR, so it blooms);
- slow scan lines;
- a fade toward the wrist, so the cut end of the mesh never shows.

## 10. Feedback and audio

**Files:** `FeedbackHub.cs`, `ProceduralSfx.cs`, `ProceduralMusic.cs`, `MusicDirector.cs`, `Crowd.cs`, `ScorePopup.cs`.

**Every sound is synthesised in code at startup.** The project ships no audio files.

| System | How it works |
|---|---|
| `FeedbackHub` | 12 pooled 3D audio voices (linear roll-off from 2 to 40 m), particle systems (target burst, hit sparks, clay dust), 6 pooled impact flashes, 10 pooled score popups. Methods by event: `Hit`, `Swing`, `Bounce`, `Serve`, `Net`, `WideWarning`, `Score`, `Miss`, `Button`, `TargetPop`, `Countdown`, `Tick`, `Stinger`, `Whistle`, `Fanfare`. A hit at 6 m/s or faster also plays an effort grunt at the player's mouth. |
| `ProceduralSfx` | Hit, sweet hit, bounce, serve, net, target and golden arpeggios, miss, beep, go, button, fanfare, whoosh, grunts (glottal buzz through vowel formants), whistle, crowd murmur, cheer, aww, applause |
| `ProceduralMusic` + `MusicDirector` | A 4-bar loop in A minor at 112 BPM, in four equal-length stems (pad, bass, drums, lead) started on the same DSP time so they never drift. The mood sets each stem's volume, and `Duck` dips the music for stingers. |
| `Crowd` | A murmur bed, cheers, applause and groans, and about 520 spectators who bounce and wave with the excitement |

| Music mood | Pad | Bass | Drums | Lead | Set when |
|---|---|---|---|---|---|
| Menu | 0.8 | 0.45 | 0 | 0 | menu |
| Countdown | 0.6 | 0.6 | 0.45 | 0 | countdown |
| Playing | 0.45 | 0.8 | 0.85 | 0 | in a round |
| Hype | 0.45 | 0.85 | 1 | 0.8 | combo of 3 or more, or golden |
| Finale | 0.6 | 1 | 1 | 1 | last 10 s |
| Results | 0.8 | 0.35 | 0 | 0 | "TIME!" and results |

**Levels:**
- The master gain is `AudioListener.volume = 0.6` (−4.4 dB). The music stems' master is 0.35, and ducking takes it to 45 %.
- A captured round measured about −19 LUFS integrated with −1.8 dBFS peak.
- The player's settings scale on top of this: MUSIC scales the stems, and EFFECTS scales every `FeedbackHub` voice and the crowd (`GameOptions`, 0-100 %).

## 11. HUD

**File:** `Hud.cs`. There is no canvas and no UI raycasting. All text is world-space TextMeshPro.

| Element | Where | Shows |
|---|---|---|
| Big screen | Stadium end behind BallBot | Title and best scores in the menu. Score, time and combo in a round. |
| Message line | 3.2 m in front of the player, 1.8 m high | Countdown, "GO!", "TIME!", combo calls, "GOLD x2!", "COMBO LOST" (`Hud.Flash`) |
| Results card and stars | 2.6 m in front of the player | Level and court, score count-up, best line, accuracy and best combo, 3 stars |

## 12. Court surfaces

Pressing **COURT** in the menu cycles Hard → Clay → Grass (`GameManager.CycleCourt`). The choice is saved in PlayerPrefs `court`.

| Surface | Restitution (bounce height) | Friction (speed kept) | Extra |
|---|---|---|---|
| Hard | 0.75 | 0.85 | |
| Clay | 0.82 | 0.72 | dust on every bounce |
| Grass | 0.70 | 0.92 | |

`ApplySurface` sends the bounce values to every pooled ball (`BallMachine.SetSurface`), so the serve solver uses them too. It also tints the court and apron with a `MaterialPropertyBlock` and relabels the COURT target.

## 13. Ball kids

`BallKid` (two of them, one per net post) listens to `TennisBall.Resolved`. When a point ends with the ball on its half, the kid claims the ball, runs out, stoops for 0.4 s and jogs back. A claimed ball stays on court for up to 6 s instead of 1.5 s. Ball kids have no colliders and never touch live balls.

## 14. Performance

- **Budget:** 11.1 ms per frame at 90 Hz.
- `FrameTimeLog` writes CPU and GPU frame time (average and p95) to the log every 900 frames (10 s at 90 Hz). It needs Frame Timing Stats, which **Build Windows** turns on. Check `Player.log` after a headset session.
- The stadium's static parts are merged into one mesh per material at build time (`SceneBuilder.Stadium.CombineStatic`). Only the crowd stays separate.
- Balls, audio voices, popups and flashes are pooled. Tints and eye colours use `MaterialPropertyBlock`, so those don't create materials at runtime.

## 15. Settings

**Files:** `GameOptions.cs`, `SettingsPanel.cs`, `SceneBuilder.BuildSettings`.

SETTINGS in the menu opens a panel in the menu targets' place. A row is changed by throwing or hitting a ball at its – or + target, like any menu target. The menu aim assist judges the ball's whole path (section 2), so a throw goes to the row it was aimed at.

| Row | Values | Default | What it changes |
|---|---|---|---|
| MUSIC | 0-100 % in 20 % steps | 100 % | `MusicDirector` stem volume |
| EFFECTS | 0-100 % in 20 % steps | 100 % | Every `FeedbackHub` sound, the crowd murmur and reactions |
| STICK SENSITIVITY | LOW, MEDIUM, HIGH | MEDIUM | How far the stick must be pushed for a snap step: 0.9, 0.75 or 0.55 |
| STEP HELP | ON, OFF | ON | The wide-serve marker, lane, chevrons and hint. The toggle turns grey when off. |

- `GameOptions` keeps the values in static fields, saves them to PlayerPrefs on every change (see [Architecture § Saved data](ARCHITECTURE.md#saved-data-playerprefs)) and raises `Changed`.
- Systems read the values when they need them, so a change applies at once. The defaults reproduce the game as it was before the settings existed.

## 16. Look

One deliberate "toy stadium" style instead of raw primitives.

- **Light and glow:** a light grade and HDR bloom (URP Volume, `Settings/Post FX`). Floodlights, board rims, targets, orbs and BallBot's eyes glow.
- **Panels and badges:** a rounded scoreboard, results card and candy-style buttons with a darker lip, and real star badges. The meshes are generated in code (`Editor/ArtFactory.cs`).
- **Targets that read from 20 m:** floor targets have a pulsing glow wall and a standing points label.
- **Stadium** (`Editor/SceneBuilder.Stadium.cs`):
  - A seating bowl wraps the court, including behind the player, with seats, aisles with stairs and handrails, and cantilever roofs with beams and struts.
  - Floodlights and a ribbon board run along the roof edge. There are lit suites, an umpire's chair and players' benches.
  - The big screen behind BallBot shows the title in the menu, then the score, time and combo during a round. Nothing floats over the court.
  - All static parts are merged into one mesh per material, so the whole stadium costs a few draw calls.
- **Sponsors:** made-up brands, so there are no trademark or licence issues. Their logos are baked to PNGs by `Editor/SponsorArt.cs` and appear on the LED boards around the court and on the roof ribbon (see [Workflows](WORKFLOWS.md#replace-the-sponsor-logos) to use your own art).
- **Crowd:** about 520 spectators wave their arms, and some wear caps. The back rows are emptier.
- **Details:** the court has subtle surface noise and a painted logo. BallBot is 1.4× bigger than the model, so it reads as a character.
