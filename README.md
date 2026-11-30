# Target Rush: VR Tennis Arcade

A small VR tennis arcade for PC VR and Meta Quest, made with Unity 6.3 and OpenXR. A ball-machine robot called BallBot serves to you, and you hit the balls back onto scoring targets on the far court. A round lasts 60 seconds. Shots that land in a row build a combo, and a golden orb doubles your points for a while.

## The idea

I developed this idea in a brainstorming session with Claude. We looked at what players like and dislike in VR racket games. A swing that feels real and quick score-chasing get praised; running or teleporting around the court and rackets that reward small wrist flicks get criticised.

From five ideas (target practice, brick wall, AI rally, tennis defense, rhythm tennis) I chose target practice against a robot ball machine. It fits a one-week scope, puts the effort into how the racket feels, and keeps the player in one place, so nothing causes motion sickness. The only movement is a short snap step sideways for wide serves. BallBot has a face, slides along its baseline and reacts to your shots, so it feels like an opponent rather than a machine.

## Controls

| Action | How |
| --- | --- |
| Take the racket | Squeeze **grip** or **trigger** near the handle on the stand in front of you. It stays in that hand |
| Take a ball | Squeeze **grip** or **trigger** near the ball with your other hand. Let go to throw |
| Use the menu | Throw a ball at a target, or hit it there with the racket: **EASY / NORMAL / HARD** start a round, **COURT** changes the surface, **HOW TO PLAY** shows the controls, **SETTINGS** opens the settings |
| Hit the ball | Swing. Swing speed, racket angle and where the ball meets the strings change the shot |
| Step sideways | During a round, flick a **thumbstick** left or right to hop 1 m along the baseline (up to 3 m each way) |
| Back to the menu | **B** or **Y** at any time |

Every ball bounces once on your side and most arrive beside you, on your forehand or backhand. Some serves go wide. BallBot's eyes turn orange, a beep comes from that side, and an orange lane and arrows show where to step.

| Shot | Points |
| --- | --- |
| In the court, no target | 5 |
| Floor disc (large / medium / small) | 10 / 25 / 50 |
| Purple orb | 30 |
| Golden orb | 50, and ×2 on all points for 8 s |
| Combo | ×2 from the 3rd shot in a row, up to ×4. A miss resets it |

| | Easy | Normal | Hard |
| --- | --- | --- | --- |
| Serve every | 3.0 s | 2.4 s | 1.9 s |
| Wide serves | 25 % | 40 % | 55 % |
| Aim assist | 60 % | 35 % | 15 % |
| Floating orbs | 1 | 2 | 3, moving |

## What works

- The racket follows your hand exactly, and hit detection is a sweep between physics steps, so fast swings never pass through the ball. Swing speed, angle and the sweet spot all shape the shot, with haptics on every hit.
- BallBot serves forehands, backhands and wide serves, and warns you before each one.
- Floor targets, floating and moving orbs, the golden orb, combos, 60-second rounds, a results screen with stars, and a high score per level.
- A menu you play by throwing or hitting balls, with How to Play and Settings panels (music, effects, stick sensitivity, step help). Settings are saved.
- Three court surfaces (hard, clay, grass) that bounce differently.
- An adaptive soundtrack, a crowd that reacts, ball kids and combo calls. All sound is generated in code.
- Builds for PC VR (`.exe`) and Quest (`.apk`), 19 automated tests for the maths, and a bot that plays the game to record videos without a headset.

## What is missing or cut

- No spin: the ball has no topspin or Magnus effect.
- No rally mode. A mode where BallBot returns your shots was a stretch goal, cut to keep the scope safe.
- Few comfort options: no seated mode, height calibration or snap turn.
- The Quest build has not been played on a headset yet, so its frame rate is unmeasured. The bloom may need trimming to hold 72 Hz.
- Most of the art is built from primitives on purpose. The crowd is simple, not animated characters.

## Running it

- **PC VR:** unzip and run `TargetRush.exe` with the headset connected through Quest Link, Air Link or SteamVR.
- **Quest:** `adb install -r TargetRush.apk` (or drag it into Meta Quest Developer Hub), then start it from *Unknown Sources*.
- **From source:** open the project in Unity 6000.3.16f1 and use **Tools ▸ Tennis Arcade** (Build Scene, Build Windows, Build Quest).

How the systems work, the code structure and step-by-step workflows are in [`docs/`](docs/README.md).

## Assets and tools

- Unity XR Interaction Toolkit 3.5.1 (the XR Origin rig, and the controller model in the How to Play panel) and XR Hands 1.8.1 (the hand meshes).
- TextMeshPro with its LiberationSans font, URP, OpenXR and Meta OpenXR.
- Three Sketchfab models, licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), prepared in Blender (scale, pivots, racket head aligned with the hit plane):
  - "Tennis racket" by **turtlemode**: https://sketchfab.com/3d-models/a79f01ba56774f61bbe5a3196e2d7cf4
  - "Simple Tennis Ball" by **photogrammetryblender3D**: https://sketchfab.com/3d-models/1d1deedefdfe47e9835f0703957e576e
  - "Low-Poly Robot" by **Noddity** (BallBot): https://sketchfab.com/3d-models/86d19d907c344ee68fe4a00ae6f169e8
- No third-party textures or sounds. The sponsor brands are made up and drawn in code, and all audio is synthesised in code.
- Tools: Blender and ffmpeg.
- **AI:** Claude (Anthropic), through Claude Code, was used to:
  - brainstorm the idea;
  - write the code, tests and capture bot;
  - write this README and the docs;
  - make the builds;
  - prepare the Sketchfab models in Blender through Blender MCP.
