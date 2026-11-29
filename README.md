# Target Rush: VR Tennis Arcade

A small VR tennis prototype for PC VR, built with Unity 6.3 and OpenXR. A ball robot called **BallBot** serves to you. You hit the ball back with a racket held in your hand and try to land on scoring targets on the other side of the court. Each round lasts 60 seconds. Shots that land in a row build a combo, and a golden orb doubles your points for a short time.

## The idea

I compared existing VR racket games before deciding:

- **What gets praise:** a swing that feels real (*First Person Tennis*, *Racket Club*), and fast score-chasing where you stand still and aim at targets (*C-Smash VRS*).
- **What gets criticised:** court locomotion such as running or teleporting, which causes motion sickness, and rackets that reward small wrist flicks more than a full swing.

I shortlisted five ideas: target practice, brick wall, AI rally, tennis defense and rhythm tennis. I chose **target practice against a robot ball machine**. It covers every requirement with the lowest risk for one week. It keeps the effort on how the racket feels. The player never moves artificially, so there is nothing to cause motion sickness. The robot has a face, slides along the baseline and flashes its eyes before each serve, so it reads as an opponent rather than a machine.

## How to play

| Action | How |
| --- | --- |
| Start a round | Swing the racket through **EASY**, **NORMAL** or **HARD** |
| Switch racket hand | Swing through **RIGHT HAND / LEFT HAND** (the choice is saved) |
| Hit the ball | Swing at it. Swing speed, racket angle and where the ball meets the strings all change the shot |
| Restart or go to the menu | **B / Y** on either controller at any time |
| End of a round | Swing through **RETRY** or **MENU** |
| Desktop debug | `1` `2` `3` start a difficulty, `R` returns to the menu |

Stand on the yellow marker. Every ball bounces once on your side and arrives beside you, on your forehand or backhand, so you never need to walk.

### Scoring

| Shot | Points |
| --- | --- |
| Lands in the court but misses every target | 5 |
| Blue / orange / red floor disc (smaller discs are worth more) | 10 / 25 / 50 |
| Floating purple orb | 30 |
| Golden orb (appears about every 14 s) | 50, and doubles all points for 8 s |
| Combo | Multiplier ×1 to ×4, rising every 3 shots in a row. An out ball or a miss resets it |

### Difficulty

| | Easy | Normal | Hard |
| --- | --- | --- | --- |
| Serve every | 3.0 s | 2.4 s | 1.9 s |
| Ball speed | slow | medium | fast |
| Backhand balls | none | 25 % | 50 % |
| Aim assist | 60 % | 35 % | 15 % |
| Floating orbs | 1 | 2 | 3, moving |

## Technical notes

- **Hit detection never misses a ball.** Every physics step I take the ball's previous and current positions and express them in the racket's previous and current poses. A ball that crosses the string plane inside the head ellipse counts as a hit. This is a sweep, so it does not depend on collider overlap and cannot tunnel through the racket, however fast the swing. See `Racket.cs`.
- **Hit response.** The ball reflects off the strings in the racket's frame: restitution on the normal part, friction on the tangential part, then the velocity of the exact point on the strings that met the ball is added back. That velocity includes wrist rotation. The sweet spot in the middle of the strings adds 15 % pace and stronger haptics. On top of that, a light aim assist bends the shot toward the nearest target or back inside the lines. Its strength depends on the difficulty. See `HitResponse.cs`.
- **Serves.** BallBot solves the ballistics so each ball clears the net, bounces once and reaches a point next to the player's current head position. See `Ballistics.SolveBounceServe`.
- **Bounces.** The ground bounce is computed by the game instead of PhysX, so a real flight matches the serve solver exactly. The net and the robot still use real PhysX collisions.
- **Physics rate.** The physics timestep follows the headset refresh rate (`XRDisplaySubsystem.TryGetDisplayRefreshRate`), so the racket sweep and the ball move in step at 72, 90 or 120 Hz.
- **Comfort.** All locomotion is turned off, the horizon is stable, the camera never shakes, and walls around the court give a fixed frame of reference.
- **Feedback.** Hits trigger haptics that scale with swing speed. Every sound effect is synthesised in code (`ProceduralSfx.cs`), so the project contains no third-party audio. There are particle bursts, floating score popups, a ball trail and a blob shadow under the ball to help judge depth.
- **Atmosphere.**
  - *Adaptive music* (`MusicDirector`, `ProceduralMusic`): a 112 BPM loop in four layers (pad, bass, drums, lead). All layers start on the same DSP time so they stay in sync. The menu plays only the soft layers. Drums come in during play, the lead comes in on a combo or golden ×2, and every layer plays in the last 10 seconds.
  - *Crowd* (`Crowd`): a constant murmur, cheers for target hits, applause for plain in-court shots, and a groan for misses that grows louder when a combo breaks. About 300 instanced spectators bounce when they cheer.
  - *Combo calls*: NICE! / GREAT! / ON FIRE! / UNSTOPPABLE! with a short jingle.
  - *BallBot reacts*: it wobbles when you score and hops when you miss.
  - *Hot trail*: the ball trail turns orange during a combo and gold during ×2.
  - *Clock tick* during the last 10 seconds.
- **Court surfaces.** Swing through **COURT** in the menu to switch between Hard, Clay and Grass. Each surface changes how the ball bounces, the way real courts do:
  - **Hard:** restitution 0.75, horizontal speed kept 0.85.
  - **Clay:** 0.82 / 0.72, so the ball bounces higher and slows down, and each bounce kicks up dust.
  - **Grass:** 0.70 / 0.92, so the ball bounces low and skids through.

  The serve solver reads the active surface. On a fast, low court it retries with a slightly slower serve, so every serve still reaches you. Tests cover all three surfaces.
- **Swing and hit feel.**
  - A racket trail appears only on fast swings, with a whoosh sound.
  - On hard hits the player gives an "akh!" effort grunt, synthesised from a falling glottal buzz shaped by vowel formants.
  - Every hit flashes at the contact point, with bigger target bursts and sparks.
- **Points fly to the scoreboard.** Each "+N" pops up, then flies into the scoreboard. The score only changes when it lands, and the board pulses.
- **End of round.** A whistle blows and "TIME!" appears. A ball already in the air still counts. Then:
  - The results card counts up to the final score.
  - Up to 3 stars light up at score thresholds set per difficulty.
  - NEW BEST, the crowd cheers, and BallBot reacts.
  - Only then do RETRY and MENU appear.
- **Ball kids** wait at the net posts. They run out to collect dead balls on their side, stoop, and jog back.
- **Look.** One deliberate "toy stadium" style instead of raw primitives:
  - A light grade and HDR bloom (URP Volume, `Settings/Post FX.asset`). Floodlights, board rims, targets, orbs and BallBot's eyes glow.
  - Rounded scoreboard, results card and candy-style buttons with a darker lip, and real star badges. The meshes are generated in code (`Editor/ArtFactory.cs`).
  - Floor targets have a pulsing glow wall and a standing points label, so they read from the baseline 20 m away.
  - **Stadium** (`Editor/SceneBuilder.Stadium.cs`): a seating bowl wraps the court, including behind the player.
    - It has seats, aisles with stairs and handrails, and cantilever roofs with beams and struts.
    - Floodlights and a ribbon board run along the roof edge. There are lit suites, an umpire's chair and players' benches.
    - The big screen behind BallBot shows the title in the menu, then the score, time and combo during a round. Nothing floats over the court.
    - All static parts are merged into one mesh per material, so the whole stadium costs a few draw calls.
  - **Sponsors** are made-up brands, so there are no trademark or licence issues. Their logos are baked to PNGs by `Editor/SponsorArt.cs` into `Textures/Sponsors`.
    - They appear on the LED boards around the court and on the roof ribbon.
    - To use your own artwork, replace a PNG and rebuild the scene.
  - About 520 spectators wave their arms, and some wear caps. The back rows are emptier.
  - The court has subtle surface noise and a painted logo. BallBot is 1.4× bigger, so it reads as a character.
- **Mix.** The master level is set to -4.4 dB. Measured on a captured round: about -19 LUFS integrated and -1.8 dBFS peak.
- **Code structure.** All game code is in `Assets/_Project/Scripts` (assembly `TennisArcade`). The maths has no MonoBehaviour dependency (`Ballistics`, `HitResponse`, `ScoreKeeper`) and is covered by EditMode tests in `Assets/_Project/Tests`.
- **The scene is generated by code.** **Tools ▸ Tennis Arcade ▸ Build Scene** creates `Assets/_Project/Scenes/TennisArcade.unity` from primitives. It is reproducible and readable as a diff.

## Building

1. Open the project in Unity **6000.3.16f1**.
2. Run **Tools ▸ Tennis Arcade ▸ Build Scene**.
3. To play in the editor, connect a headset through Quest Link or Air Link (or SteamVR) and press Play.
4. To build the `.exe`, run **Tools ▸ Tennis Arcade ▸ Build Windows (PC VR)**. The output goes to `Builds/Windows/TargetRush.exe`. The build uses the Mono scripting backend, so the IL2CPP Hub module is not needed. Leave out the `*_BurstDebugInformation_DoNotShip` folder when you zip the build.

The build uses OpenXR on Windows with the Oculus Touch controller profile. Meta Quest through Link works. Valve Index and HTC Vive need their profile enabled in *Project Settings ▸ XR Plug-in Management ▸ OpenXR*.

### Recording a preview without a headset

`Assets/_Project/Tests/PlayMode/PreviewCapture.cs` records with a demo bot that plays like a person: it winds up and follows through, chops menu buttons and turns its head to follow the ball. The bot moves the real racket, so it goes through the same hit detection and scoring as a player. It uses a much stronger aim assist than the game and goes for the golden orb or a random disc. Each test saves JPG frames and `audio.wav`, which ffmpeg then turns into a video. Set one or both folders:

- `TENNIS_SESSION_DIR`: one full session through the player's eyes, in 1080p. It goes from the menu (COURT to clay, then NORMAL) through a whole 60-second round and the results, then back to the menu.
- `TENNIS_CAPTURE_DIR`: a shortened Normal round from cameras beside the court.

```
set TENNIS_SESSION_DIR=C:\temp\session
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter TennisArcade.Capture -testResults C:\temp\capture.xml
ffmpeg -framerate 30 -i C:\temp\session\frame_%05d.jpg -i C:\temp\session\audio.wav -crf 27 -pix_fmt yuv420p session.mp4
```

## What works

- Racket in hand, swept hit detection, hits that react to swing speed and angle, a sweet spot, haptics.
- BallBot serves with forehand and backhand mixes, and its eyes warn you before each serve.
- Floor targets, floating and moving orbs, the golden ×2 orb, combos, 60-second rounds, results screen, high score for each difficulty.
- A menu you hit with the racket, three difficulty levels, a left-hand mode, restart at any time.

## What is missing or cut

- **No spin.** There is no Magnus effect or topspin. The ball only spins for looks.
- **No rally mode.** A boss mode where BallBot returns your shots was planned as a stretch goal and cut to keep the scope safe.
- **No full UI system.** Only world-space text is used: no settings menu and no comfort options such as seated height.
- **Most of the art is still built from primitives.** It is styled on purpose (see *Look*), but the crowd has no animated characters. The racket, ball and BallBot use Sketchfab models.

## Assets and tools

- Unity XR Interaction Toolkit 3.5.1, from the *Starter Assets* sample: only the XR Origin rig, with locomotion and interactors turned off.
- TextMeshPro, Unity URP, OpenXR and Meta OpenXR.
- **3D models from Sketchfab**, all licensed **CC Attribution 4.0** (https://creativecommons.org/licenses/by/4.0/). I prepared them in Blender through Blender MCP: joined the meshes, straightened the racket head so the strings line up with the hit plane, scaled them to real sizes, set the pivots and exported them as FBX to `Assets/_Project/Models/`. The scene builder replaces their materials with the project's own URP materials, and falls back to primitives if a model file is missing.
  - "Tennis racket" by **turtlemode**: https://sketchfab.com/3d-models/a79f01ba56774f61bbe5a3196e2d7cf4
  - "Simple Tennis Ball" by **photogrammetryblender3D**: https://sketchfab.com/3d-models/1d1deedefdfe47e9835f0703957e576e
  - "Low-Poly Robot" by **Noddity** (used as BallBot): https://sketchfab.com/3d-models/86d19d907c344ee68fe4a00ae6f169e8
- No third-party textures or sounds. Everything else is built from Unity primitives, and all audio is generated in code.
- **AI tools:** Claude (Anthropic) was used to research the design, plan the scope, write the code and write this README, and to pick, prepare and export the Sketchfab models in Blender through Blender MCP. Playtesting and tuning in the headset: *(fill in what you changed after testing)*.
