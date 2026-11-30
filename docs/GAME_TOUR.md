# Game tour

What the player sees, from the menu to the results, with in-game screenshots. Numbered badges on a picture match the numbered list under it, and each item names the code behind it. All pictures are first-person views from the headset camera, recorded with the capture tools (see [Workflows](WORKFLOWS.md#record-stills-or-a-video-without-a-headset)).

## 1. The menu

![The menu as the player sees it after putting the headset on.](images/tour_01_menu.jpg)

1. **Big screen:** the title and the best score for each level. `Hud` shows its idle screen outside a round; the scores come from PlayerPrefs (`GameManager.HighScoreKey`).
2. **Level targets EASY, NORMAL, HARD:** a menu ball that flies into one starts a round at that level. These are `MenuTarget`s wired to `GameManager.StartGame(0/1/2)`. Their label and colour come from `Settings/Difficulty *`.
3. **HOW TO PLAY:** opens the controls panel (`GameManager.ShowHowTo(true)`).
4. **COURT:** shows the current surface and switches to the next one (Hard → Clay → Grass) when hit (`GameManager.CycleCourt`, `Settings/Court *`).
5. **Pedestal hint:** tells the player what to do next. It changes to "THROW THE BALL AT A TARGET OR HIT IT WITH THE RACKET" once the racket is taken (`Pedestal`).
6. **The racket on the pedestal:** grip or trigger near its handle takes it, and it then stays in that hand (`Grabber`, `Racket.TakeInHand`).
7. **A menu ball on the pedestal:** take it and throw it at a target, or hit it off the stand with the racket. A new one appears when it leaves (`Pedestal`, `TennisBall` in the `Held` and `Free` phases).
8. **Hologram hands:** follow the grip and trigger, and close round whatever they hold (`HandVisual`, `Shaders/HologramHand.shader`).
9. **SETTINGS:** opens the settings panel: volumes, stick sensitivity and the step help (`GameManager.ShowSettings(true)`).

**Try it:** take the racket with one hand, the ball with the other, then throw the ball at NORMAL. Or let go of nothing and hit the ball on the stand into a target with the racket.

## 2. Holding the racket and a ball

![The racket in the right hand and a menu ball in the left, ready to throw.](images/tour_02_grab.jpg)

The right hand holds the racket and the left hand holds a menu ball. Releasing the grip throws the ball with the hand's speed. A throw heading roughly at a target is bent toward it (`Grabber.throwAssist`). The hint has changed to the throw instruction.

## 3. How to Play

![The How to Play panel, which replaces the menu targets until BACK is hit.](images/tour_03_howto.jpg)

The panel takes the menu targets' place. It has one cell per control:

- **GRIP or TRIGGER:** take the racket, hold and throw balls.
- **SWING:** hit balls onto targets, harder for more pace, aim with the sweet spot.
- **THUMBSTICK:** snap step during a round.
- **B or Y:** back to the menu.

The pictures are XRI's generic controller model with the relevant part lit orange. A BACK target beside the panel closes it. It is built by `SceneBuilder.BuildHowTo`.

## 4. Settings

![The settings panel, which replaces the menu targets until BACK is hit.](images/tour_03b_settings.jpg)

1. **MUSIC:** music volume, 0 to 100 % in 20 % steps (`GameOptions.MusicLevel`, read by `MusicDirector`).
2. **EFFECTS:** every other sound: hits, bounces, the crowd, the menu (`GameOptions.EffectsLevel`, read by `FeedbackHub` and `Crowd`).
3. **STICK SENSITIVITY:** how far the thumbstick must be pushed for a snap step: LOW, MEDIUM or HIGH (`GameOptions.Sensitivity`, read by `SnapStep`).
4. **STEP HELP:** the lane, arrows and hint before a wide serve (sections 9 and 10). BallBot's orange eyes and the beep stay either way (`GameOptions.StepHelp`, read by `StepCue` and `BallMachine`).
5. **– target:** a ball thrown or hit into it lowers that row (`SettingsPanel.ChangeMusic(-1)` and so on).
6. **The current value**, updated the moment it changes.
7. **+ target:** raises that row.
8. **ON/OFF toggle:** green when on, grey when off (`SettingsPanel.ToggleStepHelp`, `MenuTarget.SetColor`).
9. **BACK:** closes the panel (`GameManager.ShowSettings(false)`).

The values are saved, so they are still there next time (PlayerPrefs). The menu aim assist follows the ball's whole path, so a throw at one row does not slide to the row above or below it.

**Try it:** throw a ball at MUSIC –: the value drops to 80 % and the music gets quieter.

## 5. Countdown

![The countdown on clay: "GO!" on the message line, the score at 0 and the clock at 1:00.](images/tour_04_countdown.jpg)

After a level is chosen:

- the pedestal sinks into the floor;
- the targets are placed;
- the message line counts 3-2-1-GO with beeps;
- the big screen switches to the score and the clock.

The snap step is already active (`GameManager.CountdownThenPlay`).

## 6. A round

![A round in progress on clay, in the middle of a combo with golden ×2 active.](images/tour_05_round.jpg)

1. **Score:** changes when a flying "+N" lands on the board (`Hud.SetScore`, `FeedbackHub.Score`).
2. **Time left:** 60 s per round. It ticks every second in the last 10 s (`Hud.SetTime`, `FeedbackHub.Tick`).
3. **Combo and multiplier:** in-court shots in a row. The 3rd shot in a row scores ×2, up to ×4 (`ScoreKeeper`, `Settings/Scoring Rules`).
4. **GOLD x2:** shown while the golden multiplier from the golden orb lasts (8 s).
5. **Message line:** combo calls (NICE!, GREAT!, ON FIRE!, UNSTOPPABLE!), GOLD x2!, COMBO LOST, TIME! (`Hud.Flash`).
6. **BallBot:** slides along its baseline, flashes its eyes before each serve, and wobbles or hops after a point (`BallMachine`, prefab `BallBot`).
7. **Floating orbs:** 30 points each. One to three of them depending on the level, and moving on Hard. The golden orb (50 points, ×2 for 8 s) visits every 14 s (`TargetManager`, prefabs `Orb` and `Golden Orb`).
8. **Floor discs:** a glowing ring around each disc on the far court, worth 10, 25 or 50, with a standing number. A disc that is hit moves somewhere new (`Target`, prefabs `Floor Target *`).
9. **The ball and its blob shadow:** the shadow on the ground helps judge depth. A trail follows the ball and turns orange in a combo and gold during ×2 (`TennisBall`).
10. **Sponsor boards and crowd:** made-up brands. The crowd cheers, applauds and groans with the play (`Crowd`, `SponsorArt`).

## 7. Hitting the ball

![A sweet-spot return: the "SWEET!" popup, sparks and the racket's swing trail.](images/tour_06_hit.jpg)

A swing faster than 2.5 m/s draws a trail from the racket head, and one faster than 4 m/s plays a whoosh. On contact:

- the hit sound plays with sparks and a flash;
- the controller rumbles;
- on the sweet spot, "SWEET!" pops up and the ball leaves 15 % faster.

Code: `Racket` (swept hit test), `HitResponse`, `FeedbackHub.Hit`, `Settings/Racket Feel`.

## 8. The sweet spot

![The faint yellow disc in the middle of the strings marks the sweet spot.](images/tour_07_sweet_spot.jpg)

The see-through disc marks the middle of the strings. Hits within 6.5 cm of the centre count as sweet (`Racket Feel.sweetSpotRadius`), which is a little wider than the disc drawn.

## 9. A wide serve is coming

![The warning for a wide serve: orange eyes, the hint, arrows and the orange lane.](images/tour_08_wide_warning.jpg)

1. **BallBot** turns toward the spot and its eyes glow orange for 0.8 s instead of yellow. A low beep plays from the spot, so you can hear the side.
2. **Hint line:** "FLICK THE STICK RIGHT TO STEP >>" (or left). It only appears for the first 3 wide serves of a session (`StepCue`).
3. **Arrows on the floor:** 3 m ahead, one per snap step still needed. They drift toward the lane and drop away as you step (`StepCue`).
4. **The orange lane:** runs from the landing spot toward the net, so the warning sits where you are looking (`BallMachine.wideMarker`).
5. **Big screen:** a few seconds into a round.

**What to do:** flick the thumbstick toward the arrows. Each flick hops 1 m behind a short fade (`SnapStep`). Players who no longer need the lane and arrows can switch them off in SETTINGS (STEP HELP).

## 10. The same wide serve, seen from the side

![A camera beside the player: the marker disc where the ball will arrive, the lane, the arrows and the hint.](images/tour_09_wide_marker.jpg)

1. **Marker disc:** where the ball will arrive, 1.2 to 2.8 m to the side depending on the level. It pulses until the ball is hit or the point ends.
2. **The lane** toward the net.
3. **The arrows**, 3 m in front of the player.
4. **The hint line.**
5. **The player:** the hologram hands and the racket. The player starts on the centre mark and can step up to 3 m each way.

This is why the lane exists: the disc itself is outside the headset's view while the player watches BallBot.

## 11. Results

![The results card after a Hard round on clay, with RETRY and MENU below it.](images/tour_10_results.jpg)

1. **Level and court.**
2. **Final score:** counts up over 1.6 s.
3. **Stars:** light one by one at the level's thresholds (`DifficultySettings.starScores`, for example 200, 450 and 800 on Hard).
4. **NEW BEST!** when the score beats the saved high score. Otherwise it shows the best so far.
5. **Accuracy and best combo** for the round (`ScoreKeeper`).
6. **RETRY:** the same level again (`GameManager.Retry`).
7. **MENU:** back to the menu (`GameManager.GoToMenu`).
8. **Pedestal hint:** the pedestal rises again with a ball, so the player picks RETRY or MENU with a throw or a hit. B or Y also goes back to the menu at any time.

## Refreshing these pictures

The pictures are in `docs/images`. To retake them, run the capture tools (`TENNIS_STILLS_DIR` for stills, `TENNIS_SESSION_DIR` for a session), pick the new images, and replace the files. Keep the badge numbers in step with the lists above.
