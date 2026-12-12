---
name: intro-film
description: Change the intro film the game opens with, check it shot by shot and make its movie file again. Use when changing a shot, pose, set, camera or sound of the intro, or after changing a model the film shows.
---

# Intro film

The film's code lives in `src/intro/`.
The game opens by playing `assets/intro.ogv` over the start menu (`IntroMovie.cs`); Esc skips it.
The game draws the film's frames itself (`WorldIntro.cs`, `IntroSets.cs`, `IntroPoses.cs`), and a movie tool outside
this project turns them into the movie.
[docs/DESIGN.md](../../../docs/DESIGN.md#intro-film) describes how the film is built.

## Workflow

1. Change the shot in `src/intro/WorldIntro.cs`: each shot is one method given the seconds since its cut.
2. Look at single moments first; a stills run takes about 15 seconds:

   ```sh
   ./tools/intro_film.py --stills 12.4,13.1,16.9      # build/intro/stills/still_12.40.png ...
   ```

   Put them on one sheet and look at the sheet, not at each still (see [Tools](#tools)).
   For the catgirl's solo dance (`CatgirlDance.Solo`), `./tools/intro_film.py --dance` draws only her, as tall as
   the picture, into `build/intro/dance`, and writes the beat she dances to into its cue sheet.
   Work on the dance there and draw the film only once it is approved.
3. When the stills are right, draw the whole film (about a minute) and look at each changed shot as a strip of
   frames:

   ```sh
   ./tools/intro_film.py                               # build/intro/frames/00000.png ... and cues.tsv
   ```

4. Make the movie the game plays, and a large one to show:

   ```sh
   T=~/projects/agents/skills
   $T/retro-movie/retro_movie.py build/intro/frames --cues build/intro/frames/cues.tsv \
       --movie-size 480x270 --movie-fps 15 --quality 4 \
       --sounds assets/sounds --sounds assets --gain 5 --ogv assets/intro.ogv --mp4 build/intro/intro.mp4
   ```

5. Play it in the real window with the `playtest` skill: a shot of the film right after launch, Esc, a shot of the menu.
6. Run `./build.py check`; `CheckIntroFilmCoversTheStartMenuUntilEsc` covers the film taking input and Esc.

## Tools

The movie, sound and sheet tools are in `~/projects/agents/skills`, each with its own skill (`retro-movie`,
`sound-cues`, `shot-review`).
They are not part of this project and nothing in it may call them: only `assets/intro.ogv` is committed.

```sh
T=~/projects/agents/skills
mkdir -p tmp
$T/shot-review/contact_sheet.py build/intro/stills tmp/sheet.png --cols 3                       # every still, named
$T/shot-review/contact_sheet.py build/intro/frames tmp/strip.png --from 12 --to 17 --count 12   # a shot as a strip, timed
$T/sound-cues/loudness.py assets/intro/bag.mp3 --from 5.4 --length 1.6 --step 0.02         # where a sound's parts are
```

## Shots

Times are from the film's start; a change to a shot's length moves every later shot.

| Starts | Shot | Method |
| --- | --- | --- |
| 0 | Bored at the desk | `DeskShot` |
| 5 | Hand on the mouse | `MouseShot` |
| 7.5 | Catgirls dancing on his screen | `ScreenShot` |
| 12.5 | Boss yelling | `BossShot` |
| 16.5 | Blank stare | `StareShot` |
| 19.5 | Monitor smash | `SmashShot` |
| 21.9 | Boss impact in slow motion | `BossImpactShot` |
| 25.5 | Escape down the office aisle | `OfficeEscapeShot` |
| 27.5 | Packing at home at night | `PackingShot` |
| 32.5 | Alley at night | `AlleyShot` |
| 36.5 | Train | `TrainShot` |
| 39.5 | Forest approach | `ForestApproachShot` |
| 42.5 | Picking berries | `BerryPickingShot` |
| 45.2 | Eating berries on the trail | `ForestDepartureShot` |
| 48 | Arrival at the shore | `ArrivalShot` |
| 52.4 | Touching the sea, fade | `ShoreShot` |
| 56 | Black | |
| 58 | Night by the fire, wolves and fade | `NightShot` |

## What goes wrong

- **Something stands between the camera and the hero.** A prop, a partition or a tree hides him in a still that
  looked fine in the head. Check the first and last frame of every shot whose camera or set changed.
- **A hand misses what it reaches for.** `Reaching` bends an arm to a point but an arm is only so long: lower the squat,
  lean the body further or move the thing closer.
- **An arm will not cross the body.** A pose's elbow folds only forward; `ArmReach.WithHandAt` with `ActorRig.RollArm`
  turns the upper arm too, as the crossed arms by the fire do.
- **Only the cue sheet changed.** A stills run writes the whole `cues.tsv` too: copy `build/intro/stills/cues.tsv` over
  `build/intro/frames/cues.tsv` and make the movie again, without drawing the frames again.
- **Sound cannot be heard from here.** Place sounds by measuring them (`$T/sound-cues/loudness.py`) and check the mix by its loudness
  per shot; say that it was measured, not heard, and what to check by ear.
- **The film is drawn by its own clock.** Anything that moves by real time, such as a shader's `TIME`, runs at the wrong
  speed in the frames; give it the film's time, as the sea's waves get.
- **A hand or a desk lies in a dark band.** The office's strip lights cast shadows on the desks under them. A close-up
  can pass its own light direction to `OfficeLight`, as the mouse shot does, to move the band off its subject.
- **The page on his screen comes out pale.** `CatgirlPage` has its own light; a lit colour over 1 is cut off to white,
  so keep its key and fill light together near 1.
- **A new model in the film.** The film's own sets belong in `IntroSets`; anything the game already has is taken from
  the game's builders, so it stays the same model.
