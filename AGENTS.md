# Chop Chop Meow

Linux-first isometric woodland survival and production POC for one player, or up to four over the network, in Godot 4.7.2 .NET, C# / .NET 10.
The Python launcher `build.py` uses only the standard library.
Icons and models are committed; playing does not call an image-generation service.

## Read before changing

| Doc | Read when |
| --- | --- |
| [CODING.md](CODING.md) | Writing, changing or reviewing any code or test |
| [docs/DESIGN.md](docs/DESIGN.md) | Changing game code: source files, simulation rules, confirmed design decisions |
| [README.md](README.md) | Changing anything the player sees: controls, rules, panels, saves |
| [docs/ECONOMY.md](docs/ECONOMY.md) | Changing prices, wages, recipes or demand |
| [src/world/model/GameTables.cs](src/world/model/GameTables.cs) and [src/world/model/GameData.cs](src/world/model/GameData.cs) | Tuning items, recipes, building costs and pacing |
| [assets/README.md](assets/README.md) | Changing models, icons, sounds, music or their sources |
| [docs/RELEASE.md](docs/RELEASE.md) | Branching, checking and handing off a change |

## Source map

- `src/world/World.cs`: authoritative simulation, independent of menus and rendering.
- `src/world/display/WorldView.cs`: reads world state and draws it.
- `src/Game.cs`: creates and holds the interface's parts, routes input.
- `src/SidePanel.cs` and `src/*Panel.cs`: the side panel and its pages, one node per feature.
- `src/world/model/GameData.cs` and `src/world/model/GameTables.cs`: items, buildings, recipes, trade and time values, checked to fit together.
- `src/Inventory.cs`: inventory rules, used by every worker job.
- `src/intro/`: the intro film. `IntroMovie.cs` plays it when the game opens; `WorldIntro.cs`, `IntroSets.cs` and
  `IntroPoses.cs` draw its frames (`intro-film` skill).
- `src/Server.cs`: the headless server every game runs on.
- `src/network/Net.cs`: the connection between a server and its players.
- `tests/<feature>/`: every check of a feature, such as `tests/hauling/`, as a player or worker sees it.
  `tests/*Checks.cs`, `src/GameChecks.cs`, `src/NetChecks.cs` and `src/ServerChecks.cs`: checks of features with no folder yet, and the real server checks.
- `build.py` and `tools/`: launcher, checks and asset tools.

[docs/DESIGN.md](docs/DESIGN.md#source-files) maps every source file.

## Working rules

- Plan ahead and split work into well-defined tasks.
- Continue until the requested goal is achieved. Ask about material design ambiguities rather than quietly changing the game.
- Several agent sessions share the main checkout: do branch work in a worktree ([docs/RELEASE.md](docs/RELEASE.md)).
- Keep tool downloads and build output ignored, and never depend on another local checkout.
- Never put a worktree or any other copy of the game's sources inside a checkout, except in its `tmp/`.
  The game compiles every C# file in its checkout outside `tmp/`, so a copy in `build/` fails every build there with
  duplicate definitions.
  Prefer `~/projects/worktrees` and follow the host's required path when it manages worktrees ([docs/RELEASE.md](docs/RELEASE.md#development)).
- Always run Godot through `./build.py`. The binary in `.tools/` picks up the system .NET and crashes when called directly; add a `build.py` action or pass flags after `./build.py play --` instead.
- Docs describe the game as it is now. Update them in the same change as the code; git keeps the history.
- All menus and popups must use common templates where possible.
  Show mouse controls with the shared mouse icon and the relevant button highlighted, not words such as "click", "LMB" or "RMB".
  Keep the modifier and action as text.
- Use the shared assembly page for every building that assembles a product in stages. Follow the Pier and Workshop layout in [CODING.md](CODING.md#architecture).
  A new product supplies its own materials, stage times, output and actions to the same controls.
- Keep instructions out of descriptions, including item descriptions and building plans.
  Describe what the item or building is and what it does. Put controls in shortcut rows and placement guidance in placement feedback.
- `./build.py play` runs the optimized release export, which leaves out Godot's debug-only warnings.
  A clean `play` log does not replace the checks, which run the debug build.
  Until Godot 4.8, its log also shows `Attempt to disconnect a nonexistent connection` for `tree_exited` or
  `focus_entered` when a game ends or a dropdown closes.
  This is a harmless engine bug in release builds ([godotengine/godot#87626](https://github.com/godotengine/godot/issues/87626)),
  with a fix pending in [godotengine/godot#123998](https://github.com/godotengine/godot/pull/123998).
  Remove this note after upgrading.
- For a visual change, look at a rendered screenshot (`./build.py play -- --showcase --screenshot /absolute/path.png`); headless checks cannot verify presentation.
- To make or change a 3D model, use the [modeling skill](.agents/skills/modeling/SKILL.md).
- When using ImageGen, use renders of existing game models as references wherever possible.
- Two renders of one build differ slightly, from wind and edge smoothing caught at another moment. To check that a
  change leaves a view alone, compare its render with the one before by overall difference
  (`magick compare -metric RMSE before.png after.png null:`) against a second render of the same build, not pixel by
  pixel.
  For motion, record a movie at a fixed frame rate with `./build.py record` (`animation` skill), which reuses the last export while the sources are unchanged.
- To play the real window with keyboard and mouse, use the `playtest` skill (`.agents/skills/playtest`).
- After any merge into main, run the `post-merge` skill (`.agents/skills/post-merge`): it brings the player's saves
  forward when the merge raised the save version, and removes the merged branch's worktree and local branch.
- After a scripted rename, run `python3 tools/compare_strings.py <base>`: checks do not read most text, and a rename can reach into it.
  It does not see names in code: also search the diff for the old and the new word (`git diff <base> | grep -nw -e Old -e New`) and read each hit, since a rename by word also renames unrelated things that share it, such as a test helper.
- `./build.py icons` renders every icon again, each with slightly different bytes.
  After adding or changing one, stage the icons you meant to change (`git add assets/icons/<name>.png`), then put the
  rest back with `git checkout -- assets/icons`.
- `python3 tools/doc_names.py` lists the files, types, members, checks and flags the docs name in backticks that the code no longer has.
- Report limitations candidly; do not claim a full playthrough from a fixture that injects finished goods.

## Checks

`./build.py check` runs every offline check: C# compile with warnings as errors, C# format, Python `mypy --strict` and `ruff`, the code names in the docs, then the simulation, UI, network and server tests, printing each stage's time and the total.
`./build.py test sim`, `ui`, `net` or `server` runs one stage.
CI runs the same command.
Treat Godot error output as a failure even when the process exits zero; `build.py` does.

CI runs on GitHub's `ubuntu-24.04` runner: 4 cores, each about half as fast as one of this machine's 32.
A check that spreads its work over every core, as with `Parallel.ForEach`, takes up to about 16 times longer there than here,
and others about twice as long.
On 2026-11-30 a cave check took 34 s here, 179 s on 4 of these cores, and ran past its 180-second limit on CI.
About one CI run in four lands on a runner twice as slow again: on 2026-12-12 the simulation stage took 480 to 495 s
there against 240 to 280 s on the others, and the UI stage 580 s or more against 420 to 450 s.
Plan a new or heavier check for that runner: under half its limit (10 of 20 seconds, 90 of 180).
A stage has no limit on its total time, which grows with every check: `build.py` stops it only once it prints nothing
for 240 seconds, longer than any check may run, so it is stuck outside any check.
Time it like CI: four cores, each shared with a busy loop, and stop the loops after.

```sh
(
  mkdir -p tmp
  load_pids=()
  trap 'kill "${load_pids[@]}" 2>/dev/null || true' EXIT
  for core in 0 1 2 3; do
    taskset -c "$core" yes > /dev/null &
    load_pids+=("$!")
  done
  TMPDIR="$PWD/tmp" taskset -c 0-3 ./build.py test sim
)
# Read each check's time in build/test.log after the run exits.
```

To wait for a `./build.py` run, run it in the background and wait for it to exit.
Wait on the process ending, not on a line in its log: a line printed after the run, such as `echo EXIT $?` after
`./build.py check > log`, goes to the shell's output, not to the log, so a wait for it never ends.
Never find or stop its processes with `pgrep -f` or `pkill -f`: both match the calling shell's own command line, so a
wait loop on `pgrep -f` never ends and `pkill -f` kills that shell.
Find them by name instead: `pgrep -a Godot` for a check run, `pgrep -a ChopChopMeow` for the exported game.

## Admin access

None: the game has no servers, accounts or deployments.
