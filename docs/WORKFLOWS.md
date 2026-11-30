# Workflows

Step-by-step recipes. Paths are relative to the project folder.

## What you need

- **Unity 6000.3.16f1** with Windows Build Support. The build uses Mono, so the IL2CPP module is not needed.
- A PC VR headset through Quest Link, Air Link or SteamVR, to play. You can do everything else without one.
- **Git LFS**. PNG textures are stored in LFS.
- **ffmpeg**, only to turn captured frames into a video.

In the commands below, `Unity.exe` is your editor, for example `"H:\Unity\6000.3.16f1\Editor\Unity.exe"`. **Close the editor before you run any batch command.** Unity cannot open one project twice.

## Build the scene

- In the editor, run **Tools ▸ Tennis Arcade ▸ Build Scene**.
- In batch mode:

  ```
  Unity.exe -batchmode -quit -nographics -projectPath . -executeMethod TennisArcade.Editor.SceneBuilder.BuildScene -logFile build.log
  ```

  The log ends with `[TennisArcade] Scene built: Assets/_Project/Scenes/TennisArcade.unity`.

Things to know:

- **What a rebuild does:** it replaces the scene and updates the generated materials and meshes. Once they exist, it never touches the prefabs in `Prefabs/` or the assets in `Settings/`. The exception is `Post FX`, whose bloom and grade it sets every time.
- **Lines you can ignore in the log:** "Pipe is broken" (an editor plugin with no listener) and the sponsor warning under `-nographics`.
- **Sponsor logos:** `-nographics` has no GPU, so the sponsor bake keeps the PNGs already in `Textures/Sponsors`. Run Build Scene from the editor, or in batch mode without `-nographics`, to re-bake them.
- **Material churn:** after a `-nographics` build, some materials can show changes in git, for example `Orb.mat` losing its `_EMISSION` keyword. Batch mode without a GPU writes them differently. Don't commit that churn; restore it with `git checkout -- <file>`.

## Play in the editor

- **With a headset:** connect it through Link or SteamVR and press Play.
- **Without a headset:** press Play, then **1**, **2** or **3** in the Game view to start Easy, Normal or Hard. **R** goes back to the menu. These keys work only in the editor and in development builds. There is no input without a headset, so use the capture tools below to see real play.

## Run the unit tests

- **In the editor:** Window ▸ General ▸ Test Runner ▸ EditMode ▸ Run All.
- **In batch mode:**

  ```
  Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter TennisArcade -testResults C:\temp\editmode.xml
  ```

  The first line of the XML says `result="Passed" total="19" ...`. Don't add `-quit` to a test run.

The tests cover `Ballistics` (launch, bounce serve on all three courts), `HitResponse` (reflect, pace, assist), `ScoreKeeper` and `PoseVelocity`.

## Record stills or a video without a headset

The capture tools in `Tests/PlayMode/PreviewCapture.cs` load the scene and let `DemoAutoPlayer` play it like a person.

- **What the bot drives:** the head and controllers, the grips, and the snap step (it calls `SnapStep.Step` directly instead of using the stick).
- **What runs normally:** grabbing, hit detection, scoring and feedback are the game's own code.
- **Where it is not a normal player:** it replaces the racket's aim assist with its own. It aims at the golden orb or a random live disc at strength 0.97, much stronger than any difficulty, so its shots land in far more often than a player's would.
- Each test skips itself unless its folder variable is set.

| Variable | What it records |
|---|---|
| `TENNIS_STILLS_DIR` | About 20 JPG stills: hands open and holding things, the sweet spot, sponsor boards, the menu, the How to Play and Settings panels (with a value change), a snap step (before, during the fade, after) and a wide serve's warning and marker |
| `TENNIS_SESSION_DIR` | A full first-person session at 1080p, 30 fps, as JPG frames plus `audio.wav`: take the racket, open HOW TO PLAY and read it, open SETTINGS and read it, turn MUSIC down and up again, throw a ball at COURT (clay), hit a ball into the level, play the 60 s round, see the results, go back to the menu |
| `TENNIS_SESSION_LEVEL` | Level for the session: `EASY`, `NORMAL` (default) or `HARD` |
| `TENNIS_CAPTURE_DIR` | A shortened Normal round from cameras beside the court |

Example (Git Bash). In `cmd` or PowerShell, set the variables with `set` or `$env:` first.

```
TENNIS_SESSION_DIR=C:/temp/session TENNIS_SESSION_LEVEL=HARD Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter TennisArcade.Capture -testResults C:/temp/capture.xml -logFile capture.log
ffmpeg -framerate 30 -i C:/temp/session/frame_%05d.jpg -i C:/temp/session/audio.wav -crf 27 -pix_fmt yuv420p -c:a aac session.mp4
ffmpeg -i session.mp4 -vf scale=-2:720 -crf 27 -c:a aac session_720p.mp4
```

The capture log has one line per hit, outcome and snap step (`[Capture] hit at ...`, `[Capture] In at ... points=25 target=Floor Target 25`, `[Capture] snap step toward wide serve ...`). Count them to sanity-check that a change did not break the game: hits, outcomes and steps should look like before. Because of the bot's strong assist, the in/out ratio says nothing about how hard a difficulty feels.

```
grep -c "\[Capture\] hit at" capture.log
grep -oE "\[Capture\] (In|Out|Missed) " capture.log | sort | uniq -c
```

OpenXR errors in the log (`xrCreateInstance`, `Failed to initialize subsystem OpenXR Display`) are normal without a headset. A capture saves and restores the PlayerPrefs it touches, so your high scores survive.

## Build the players

Both builds are called **Target Rush** (window title and headset app list). Each build menu sets the player settings it needs, so a build is reproducible from code. Batch builds exit with code 1 when the build fails.

### Quest (Android APK)

Run **Tools ▸ Tennis Arcade ▸ Build Quest (Android APK)**. The output goes to `Builds/Quest/TargetRush.apk`.

- **Needs:** the Android Build Support module, with Android SDK & NDK Tools and OpenJDK, installed from Unity Hub.
- **What the menu sets:**
  - package `com.targetrush.vrtennis`;
  - IL2CPP on ARM64 (the Quest has no 32-bit);
  - Android 12L (API 32) as the minimum and API 34 as the target;
  - Vulkan, ASTC textures, and an `.apk` rather than a store bundle.
- **OpenXR:** comes from *Project Settings ▸ XR Plug-in Management ▸ OpenXR* (Android tab), which enables Meta Quest Support and the Oculus Touch, Quest Touch Pro and Touch Plus controller profiles.
- **The first build is slow:** switching the project to Android re-imports every asset for that platform. Later builds reuse the import.
- **Install:**
  1. Put the headset in developer mode.
  2. Connect it by USB and allow USB debugging in the headset.
  3. Run `adb install -r Builds/Quest/TargetRush.apk`, or drag the file into Meta Quest Developer Hub.
  4. In the headset, start it from the app library under *Unknown Sources*.
- **Frame times on the headset:** `adb logcat -s Unity` shows the `FrameTimeLog` lines. The budget is 13.9 ms at 72 Hz and 11.1 ms at 90 Hz.

```
Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod TennisArcade.Editor.SceneBuilder.BuildQuest -logFile quest.log
```

### Windows (PC VR)

Run **Tools ▸ Tennis Arcade ▸ Build Windows (PC VR)**. The output goes to `Builds/Windows/TargetRush.exe`.

```
Unity.exe -batchmode -quit -projectPath . -buildTarget StandaloneWindows64 -executeMethod TennisArcade.Editor.SceneBuilder.BuildWindows -logFile windows.log
```

Build Quest first and Windows last if you run both, so the project is left on the Windows platform for the editor.

- It uses the Mono backend and turns on Frame Timing Stats for `FrameTimeLog`.
- Leave out the `*_BurstDebugInformation_DoNotShip` folder when you zip the build.
- OpenXR is set up for the Oculus Touch controller profile. For Valve Index or HTC Vive, enable their profiles in *Project Settings ▸ XR Plug-in Management ▸ OpenXR*.
- After a headset session, read `Player.log`. `FrameTimeLog` writes CPU and GPU frame time every 900 frames (10 s at 90 Hz). The budget is 11.1 ms at 90 Hz.

## Tune the game

| What | Where | Applies |
|---|---|---|
| Serve speed and rhythm, backhands, wide serves, aim assist, orbs, stars, round length | `Settings/Difficulty Easy/Normal/Hard` | Next round |
| Points, combo steps, golden orb | `Settings/Scoring Rules` | Next round |
| String bounce, sweet spot, return speeds, hit rumble | `Settings/Racket Feel` | Next hit |
| Bounce of each court | `Settings/Court Hard/Clay/Grass` | Next time the court is applied (COURT press or restart) |
| Music and effects volume, stick sensitivity, step help (player settings) | In the game: **SETTINGS** in the menu. Saved in PlayerPrefs (`GameOptions`); defaults in `GameOptions.Load` | At once |
| Bloom and colour grade | `SceneBuilder.BuildPostFx`, then rebuild. Edits to `Settings/Post FX` show at once but the next rebuild resets them. | After a rebuild |
| BallBot (strike zone, telegraph time, pool, eye colours), the ball (radius, despawn delay, shadow), target movement, menu target cooldown | The prefab: `Prefabs/BallBot`, `Ball`, `Floor Target*`, `Orb`, `Golden Orb`, `Menu Target` | Immediately, and kept on rebuild |
| Components built straight into the scene (`TargetManager` zones, `SnapStep`, `Pedestal`, `Grabber`, `StepCue`, `GameManager`, `Hud`, `Crowd`, ...) | The field's default in its script, or a `Set(...)` call in `SceneBuilder`, then rebuild | After a rebuild |

ScriptableObject edits made **during Play mode stay** after you stop. That suits tuning in the headset: play, adjust, stop, and the values are kept. Use version control to go back.

A changed field default in a script does not change the scene until you rebuild, because the scene stores the value it was built with. **It never reaches a component inside an existing prefab**: the prefab keeps its saved value. Edit the prefab, or delete it and rebuild to regenerate it with the new defaults.

## Add content

### Add a difficulty

1. Add a line to `CreateDifficulties()` in `Editor/SceneBuilder.cs`. Its values are only used to create the asset. Then rebuild.
2. The menu row in `BuildMenu()` is laid out for three targets: `(i - 1) * 1.4f` spacing between COURT and HOW TO PLAY at ±2.7 m. Move them to make room.
3. High scores are keyed by the asset's name, so order does not matter. Renaming the asset starts a new high score.
4. `PreviewCapture` lists the level names `EASY`, `NORMAL` and `HARD`. Add yours if you want to capture it.

### Add a court surface

Add a line to `CreateSurfaces()` and rebuild. COURT cycles through every entry in `GameManager.surfaces`.

### Change points or add a floor disc

- **Points:** edit `Settings/Scoring Rules`. The standing numbers on the floor discs follow it.
- **Another disc size:**
  1. Add an entry to the `discs` array in `SceneBuilder.BuildTargets()` (size name, radius, points, colour, starting position).
  2. Add its points to `Scoring Rules.floorPoints`, in the same order: large to small.
  3. Rebuild. A new `Floor Target <size>` variant is created.

### Add a menu target that does something new

1. Add a public method to `GameManager` (or another component), for example `public void OpenSettings()`.
2. In `BuildMenu()` (or wherever the target should be), create it and wire it:

   ```csharp
   MenuTarget settings = MenuTargetAt("Settings", menu.transform, new Vector3(0f, 0.6f, MenuTargetDistance), 0.38f,
       "SETTINGS", new Color(0.6f, 0.6f, 1f), feedback);
   UnityEventTools.AddPersistentListener(settings.onHit, game.OpenSettings);
   ```

   Use `AddIntPersistentListener` or `AddBoolPersistentListener` for a method that takes an argument.
3. Rebuild. The target is an instance of `Prefabs/Menu Target`, with its size, colour and label set per instance.

### Restyle the ball, targets, menu targets or BallBot

1. Open the prefab in `Prefabs/` (double-click) and edit it in Prefab Mode.
2. Changes to `Floor Target` reach `Floor Target Large/Medium/Small`, and changes to `Orb` reach `Golden Orb`, except for what a variant overrides (size, colour, materials, points).
3. Keep the parts the scripts look for:

| Prefab | Keep |
|---|---|
| `Ball` | `TennisBall`, `Rigidbody`, `SphereCollider` and the `Blob Shadow` and trail references. The radius in `TennisBall` must match the collider. |
| `Floor Target*` | `Target` with `pulse` and `pointsLabel`. `radius` decides what counts as a hit, so keep it matching the visible disc. |
| `Orb`, `Golden Orb` | `Target`, the trigger `SphereCollider` and the kinematic `Rigidbody` (balls detect orbs by trigger) |
| `Menu Target` | `MenuTarget` with `face` and `label`, and the trigger `SphereCollider`. The builder looks up the children `Face/Rim`, `Face/Fill`, `Face/Ring` and `Face/Label` by name. |
| `BallBot` | `BallMachine` with `muzzle` (where balls leave), `barrel` (squashes on a shot) and `eyes` (two renderers, tinted per state) |

To throw your changes away and get the generated prefab back, delete it and rebuild.

### Replace the sponsor logos

**A Build Scene with a GPU re-bakes every brand and overwrites the PNGs in `Textures/Sponsors`.** To use your own artwork:

- **For a one-off:** replace the PNG (keep the file name). After that, only rebuild in batch mode with `-nographics`, which keeps the PNGs on disk.
- **To keep it permanently:** also remove the `SponsorArt.Bake()` call in `SceneBuilder.Stadium.cs` (or the brand from `SponsorArt.Brands`), so no build overwrites it.

Use only artwork you have the rights to.

## Change the builder without changing the game

`Editor/SceneDump.cs` writes every object in the scene to a sorted text file: its path, world pose and every serialized value of every component, with references written as paths. Two dumps of the same build are byte-identical, so a diff shows exactly what your change did.

```
set TENNIS_DUMP=C:\temp\before.txt
Unity.exe -batchmode -quit -nographics -projectPath . -executeMethod TennisArcade.Editor.SceneDump.Dump -logFile dump.log
rem ... change SceneBuilder, then rebuild ...
set TENNIS_DUMP=C:\temp\after.txt
Unity.exe -batchmode -quit -nographics -projectPath . -executeMethod TennisArcade.Editor.SceneDump.Dump -logFile dump.log
fc C:\temp\before.txt C:\temp\after.txt
```

Lines are long (one per component), so a word-level diff (`git diff --no-index --word-diff before.txt after.txt`) is easier to read than `fc`.

## Stop using the scene builder

If the next team prefers to edit the scene by hand, that works. The scene, prefabs, materials and data assets are complete on their own.

1. Stop running **Build Scene**. You can delete `Editor/SceneBuilder*.cs`, `ArtFactory.cs` and `SponsorArt.cs` later. Nothing at runtime depends on them.
2. Keep `SceneDump.cs` if you like the diff check.
3. The capture tools find a few objects by name (`Target Court`, `Target MENU`, `Pedestal`, `How To Panel`, `Main Camera`, `Right Controller`, `Left Controller`, and the level targets `Target EASY/NORMAL/HARD`). Keep those names, or update `PreviewCapture.cs`.
4. Turn more scene objects into prefabs as you need them (drag them into `Prefabs/`).

## Git hygiene

- Don't commit `Assets/XR/Settings/OpenXRPackageSettings.asset` or `ProjectSettings/ProjectSettings.asset` when the editor changed them on its own.
- `Recordings/` and `Builds/` are ignored. PNGs go through Git LFS.
- Never commit secrets. `.mcp.json` (an editor tool config) stays local and is ignored.

## Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| Batch command fails at once, or the log says the project is open | The editor is running | Close the editor |
| Sponsor boards are blank grey | A bake ran without a GPU (older builder versions) | `git checkout -- Assets/_Project/Textures/Sponsors`, or rebuild in the editor |
| `[TennisArcade] X.field not found` in the build log | A serialized field was renamed or removed, and a `Set(...)` call in the builder still uses the old name | Update the `Set` call. When renaming a field that has saved data, add `[FormerlySerializedAs("old")]`. |
| A ball passes through the racket | The racket is not running before the ball, or the physics rate does not match the headset | Keep `[DefaultExecutionOrder(-50)]` on `Racket`, and check that `GameManager.SyncPhysicsRate` runs (it needs an XR display) |
| A swing right after a snap step fires the ball off at huge speed | The motion history was not reset after the rig moved | Call `ResetMotion()` on `Racket` and the `Grabber`s after any teleport |
| A change is gone after Build Scene | It was made in the scene, in `Settings/Post FX`, in a sponsor PNG (with a GPU build), or the prefab or asset was deleted | Only `Prefabs/` and the other `Settings/` assets are kept. Scene edits are always rebuilt. |
| A new default in a script has no effect | The component lives in a prefab that already exists | Edit the prefab, or delete it and rebuild |
| Values in a data asset changed and you did not mean to | They were edited during Play mode | That is expected for ScriptableObjects. Revert with git. |
