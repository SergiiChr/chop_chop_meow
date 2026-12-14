---
name: playtest
description: Play the real rendered game window with keyboard and mouse events and take screenshots, without OS input tools. Use for a manual playthrough, checking a visual or input change in a normal game, or reproducing a player-reported problem.
---

# Playtest

There is no xdotool or ydotool on this Wayland machine, so the game drives itself.
Started with `--drive <dir>`, its `ReviewDrive` node (`src/playtest/ReviewDrive.cs`) reads commands from a file in that folder
and sends them through `Input.ParseInputEvent`, like real input.

## Set up

1. A driven game keeps the player's files out of it: it reads and writes `playtest-*` saves and settings. They live in
   the checkout's own user data: `build/xdg-data/godot/app_userdata/Chop Chop Meow/` in a worktree,
   `.tools/xdg-data/godot/app_userdata/Chop Chop Meow/` in the main checkout. Each `./build.py play` in a worktree
   first copies the player's saves and settings there from the main checkout.
   Every driven start deletes `playtest-settings.cfg`, so every playtest starts the same: each option at its default,
   in a 1440x900 window. Don't copy the player's settings in.
   To test with one of the player's saves, copy it to a `playtest-` name first; loading it, you play the player who
   saved it.
2. Start the game in the background with a new driver folder in the checkout's `tmp/`.

   ```sh
   mkdir -p tmp
   drive_dir=$(mktemp -d "$PWD/tmp/playtest.XXXXXXXX")
   env -u WAYLAND_DISPLAY TMPDIR="$PWD/tmp" ./build.py play -- --drive "$drive_dir" &
   ```

   On native Wayland the window runs at about one frame a second. Add `--showcase` and its flags for a late-game fixture
   instead of a fresh start.
3. When testing another save fixture, send `quit`, wait for the game and its local server to exit, then start a fresh process and load that fixture.
   Loading a second save in the same process can log a `tree_exited` signal connection error during the local server join.
4. When done, send `quit` and delete the `playtest-*` files.

## Drive

The game opens with the intro film over the start menu: send `key Escape` and take a `shot` before anything else.

Write commands, one per line, to `<dir>/cmd.txt`.
The driver runs them, renames the file to `cmd-N.done`, appends `ok …` or `failed …` per line to `log.txt`, and sets `status.txt` to `ready` when idle.
Wait for `ready` before writing the next `cmd.txt`.
`.agents/skills/playtest/drive.sh <dir> "cmd" …` waits for `ready`, sends the commands and prints their replies.
It exits unsuccessfully if either wait times out or the driver reports a failed command.
Send one batch at a time per game.
When `quit` is the last command, its reply can finish the batch as the window closes.

| Command | Does |
| --- | --- |
| `key W [down\|up]` | Taps, presses or releases a key by Godot `Key` name (`W`, `Escape`, `Tab`, `Space`, `Shift`, `Ctrl`); digits `1`–`9` work as is |
| `hold W 1.5` | Holds a key for real seconds |
| `move X Y` | Moves the cursor (hover, placement ghost) |
| `click X Y [right] [ctrl] [shift] [alt] [double]` | Clicks at screen pixels; `double` clicks twice, a double click. Code that reads `Input.IsKeyPressed`, such as Ctrl item moves, needs `key Ctrl down` first instead of `ctrl`. A click on an item slot with a use picks up its stack after 200 ms, or 400 ms for food, bottles and torches, once no second click came |
| `down X Y [right]` / `up X Y [right]` | Presses or releases a button, e.g. hold right mouse to gather |
| `wheel X Y up\|down [steps]` | Zooms |
| `wait 2` | Waits real seconds, whatever the time scale |
| `scale 10` | Sets `Engine.TimeScale` to skip game time |
| `shot name` | Saves `<dir>/name.png` from the viewport |
| `track name` / `track off` | Writes every frame to `<dir>/name.csv` until turned off: real seconds, where the player stands, their health, the step of their run, the keys held, and each wolf's distance and what it is doing. Use it to time how the game answers the keys |
| `quit` | Closes the game |

Coordinates are window pixels at the game's resolution, 1440x900 for a showcase and a driven game alike; screenshots use the same pixels, so read positions off the last shot.
Look at every screenshot before deciding the next step.

## Pitfalls

- A `key Escape` tap can do nothing, so a menu may not have opened or closed. Take a `shot` after it before the next
  step, and prefer clicking the Resume or Back button.
- `shot` lines in a row without a `wait` between them all capture the same frame: put `wait 0.05` between them for a
  sequence of a motion.
- If the game no longer answers `quit`, stop it by PID from `pgrep -a ChopChopMeow`, never with `pkill -f`
  (AGENTS.md, Checks).
- A showcase switches panels and pages on its own, so a click there can land on a different page than the last
  screenshot showed. Take a `shot` right before clicking, or play a normal game for input checks.
- A playtest game left running takes processor time from `./build.py check`, whose per-frame checks can then fail.
  Quit the game before running checks.
- A run driven by `scale` or a showcase fixture is not a fair timing or full-playthrough result; say what was skipped.
- Treat Godot errors in the game output as failures, except the release-build engine bug AGENTS.md describes:
  `Attempt to disconnect a nonexistent connection` for `tree_exited` or `focus_entered` when a game ends or a dropdown
  closes.
