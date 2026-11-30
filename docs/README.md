# Target Rush: developer documentation

Target Rush is a VR tennis arcade for PC VR and Meta Quest, made in Unity. You stand on the baseline with a racket in your hand. A robot called BallBot serves to you from the far side of the net, and you hit the balls onto targets for points. A round lasts 60 seconds and has combos, a golden ×2 orb, and wide serves that you reach by stepping sideways. The top-level [README](../README.md) covers the game itself. These pages are for the developer who takes the project over.

## Read in this order

| Page | What it covers | When you need it |
|---|---|---|
| [Game tour](GAME_TOUR.md) | The game from the player's eyes, screen by screen, with numbered screenshots and the code behind each element | First, if you haven't played it |
| [Architecture](ARCHITECTURE.md) | Folders, assemblies, the scene's objects, who talks to whom, the game states, timing, coordinates, data | Next. Gives you the map. |
| [Systems](SYSTEMS.md) | How each mechanic works: hit detection, serves, wide serves, the ball's life, scoring, targets, the menu, snap step, hands, audio, HUD | When you change or debug a mechanic |
| [Workflows](WORKFLOWS.md) | Step-by-step tasks: building the scene, tests, captures, tuning, adding content, prefabs, the Windows build, comparing scene builds | When you do something |
| [Class reference](CLASS_REFERENCE.md) | Every class: what it does, where it lives, its settings, its public API, who uses it, things to watch for | As a lookup |

## Your first 30 minutes

1. Install Unity **6000.3.16f1** and open the project folder.
2. Run **Tools ▸ Tennis Arcade ▸ Build Scene**. It generates `Assets/_Project/Scenes/TennisArcade.unity`.
3. Press Play with a headset connected through Quest Link, Air Link or SteamVR. Without a headset, press **1**, **2** or **3** in the Game view to start a round (editor and development builds only). The capture tools in [Workflows](WORKFLOWS.md#record-stills-or-a-video-without-a-headset) also play the game with a bot.
4. Read `GameManager.cs` from top to bottom. Everything else hangs off it.

## Four rules that save you time

1. **The scene is generated.** `Editor/SceneBuilder*.cs` builds the whole scene from code. If you edit an object in the scene by hand, the next **Build Scene** throws that edit away. Edit the builder instead, or stop using it (see [Workflows](WORKFLOWS.md#stop-using-the-scene-builder)).
2. **Data assets and prefabs are yours.** The builder creates the assets in `Settings/` and the prefabs in `Prefabs/` only when they are missing, and never overwrites them. Tune those freely. The one exception is `Settings/Post FX`: the builder sets its bloom and grade every time.
3. **Batch commands need the editor closed.** Unity cannot open one project twice.
4. **Check builder changes with `SceneDump`.** Dump the scene before and after a change to `SceneBuilder`, then diff the two files. See [Workflows](WORKFLOWS.md#change-the-builder-without-changing-the-game).

## Known debt

- **Only the reusable pieces are prefabs.** The ball, BallBot, targets and menu target are prefabs. The court, stadium, pedestal, racket, hands, HUD and menus are still built straight into the scene by `SceneBuilder`.
- **Two builder outputs ignore the "only when missing" rule:** `Settings/Post FX` gets its values set on every build, and the sponsor PNGs are re-baked whenever a GPU is present. See [Workflows](WORKFLOWS.md#replace-the-sponsor-logos).
- **`GameManager` does a lot:** round flow, scoring, high scores, the court surface, and the music and crowd intensity. Split it (for example a high-score store and a court selector) when a new mode such as Rally is added.
- **No automated gameplay test.** The unit tests cover the maths. Gameplay is checked with the capture bot and by playing in the headset.
- Game limitations (no spin, no rally mode, few comfort options) are listed in the main [README](../README.md#what-is-missing-or-cut).

## Versions

| Part | Version |
|---|---|
| Unity | 6000.3.16f1 |
| Universal Render Pipeline | 17.3.0 |
| XR Interaction Toolkit | 3.5.1 (only the XR Origin rig and the controller model from its Starter Assets sample) |
| OpenXR / Meta OpenXR | 1.17.1 / 2.5.1 |
| XR Hands | 1.8.1 (only the hand meshes from its sample) |
| Input System | 1.19.0 |

## Glossary

| Term | Meaning |
|---|---|
| **Serve** | BallBot fires a ball. It bounces once on the player's side and arrives beside the player's head. |
| **Strike point** | The spot a serve is aimed at, next to the head (forehand or backhand side). |
| **Telegraph** | BallBot's warning before a serve: its eyes turn yellow, or orange for a wide serve. |
| **Wide serve** | A serve aimed 1.2 to 2.8 m to one side, so the player has to step. |
| **Snap step** | Flick the thumbstick to hop 1 m sideways behind a short black fade. It is the only locomotion. |
| **Return** | A served ball the player has hit back. |
| **In / Out / Missed** | How a ball ends: it landed in the opponent's court or hit an orb, it landed outside, or the player never hit it. |
| **Floor target / disc** | A scoring circle on the opponent's court: large 10, medium 25, small 50 points. |
| **Orb / golden orb** | A floating target (30 points). The golden one (50 points) also turns on ×2 scoring for 8 seconds. |
| **Combo / multiplier** | In-court shots in a row. The 3rd shot in a row scores ×2, the 6th ×3 and the 9th ×4 (the maximum). A miss resets it. |
| **Sweet spot** | The middle of the strings. Hits there go 15 % faster and rumble longer. |
| **Aim assist** | The game bends a shot toward the nearest target or back inside the lines. The strength depends on the difficulty. |
| **Menu ball** | A ball from the pedestal. You throw it or hit it at a menu target. It never scores. |
| **Pedestal** | The stand that rises in the menu, carrying the racket and a menu ball. |
| **Menu target** | A round button floating 4 m out. A ball that flies into it presses it. |
