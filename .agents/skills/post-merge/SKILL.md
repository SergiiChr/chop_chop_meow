---
name: post-merge
description: After a branch is merged into main, bring the player's own save slots up to main's save version when the merge raised it, testing each conversion on a headless server before replacing the slot, then remove the merged branch's worktree, local branch and leftover files. Use after any merge into main, or when the player's save will not load on main.
---

# Post-merge

Run this after any branch is merged into main, for that one merge.
Start without asking. Check for a running game before replacing a real slot.

1. Fast-forward main as [docs/RELEASE.md](../../../docs/RELEASE.md) says.
2. Find the merged branch: a pull request's merge commit names it, as in `Merge pull request #133 from
   SergiiChr/claude/diary`.
3. [Bring the saves forward](#bring-the-saves-forward) if the merge raised the save version, or the player's save will
   not load on main.
   The merge raised it when its first parent holds a lower one:
   `git grep -o "int Version { get; set; } = [0-9]*" <merge>^ <merge> -- src`.
4. [Clean up](#clean-up).

## Small steps for deleting and stopping

A long command that deletes or stops something gets blocked, so split those steps up:

- Each command deletes or stops one small batch and does nothing else: one worktree, one branch, one server, or a few
  files named in full.
  Never join it to other steps with `&&` or `;`, never put it in a loop, and never build its target from `$(...)`.
- First look at what you will remove in a command of its own, such as `git -C <worktree> status --short` or
  `cat tmp/server-<n>-<try>.pid`.
  Then remove it in the next command, with the path or process id written out.
- Never use `rm -rf` or `git worktree remove --force`.
  Use `git branch -D` only for a [branch whose pull request was merged in another form](#clean-up).
- Give each run's scratch files new names instead of deleting the last run's.

## Bring the saves forward

A save holds `SaveState.Version`, and `World.Deserialize` refuses any other version.
The game holds no code that converts an old save ([CODING.md](../../../CODING.md)), so the player's saves are brought
forward by hand once a branch that raises the version is merged into main.
Never commit the conversion.

### Find the slots

The player's slots are in the main checkout's user data, `.tools/xdg-data/godot/app_userdata/Chop Chop Meow/`:
`autosave.json` is slot 0, `settlement.json` slot 1, and `settlement-<n>.json` slot n.
Only the exact slot names above are the player's saves.

Start in the main checkout and return there for cleanup.
Use `git worktree list --porcelain` to confirm the checkout paths.

1. Read main's version with `git grep -h -o "int Version { get; set; } = [0-9]*" main -- src`.
2. Choose a unique absolute path for the test worktree using [the release guide](../../../docs/RELEASE.md).
   Set the shell variable `save_test_worktree` to that path and record it for cleanup.
   Use this worktree for scratch files and test servers.
   The test worktree must ignore `tmp/` as the shared agent guide describes.

   ```sh
   git worktree add --detach "$save_test_worktree" main
   ln -s "$PWD/.tools" "$save_test_worktree/.tools"
   ```

3. Record each real slot's SHA-256 and its modification time with nanosecond precision before [testing its copy](#test-each-slot-on-a-server).
   If either changes during the test, test the new copy again.
   Leave alone each slot that loads.
   If a slot already holds main's version, use the load error to find what is wrong.
   Use a backup from an earlier conversion as input only after confirming it came from that slot and predates the error.
4. For each slot to convert, read its `Version` and keep the modification time from its initial test.
   Keep an initial backup of the real slot beside it as `backup-<slot name without .json>-v<old>-before-v<new>-<yyyymmdd>.json`, for example `backup-settlement-v17-before-v23-20261126.json`.
   Give the backup a unique suffix if the name already exists.
   If the slot changed since the initial test, test it again before preparing a conversion.
   After copying, verify the real slot still matches the recorded SHA-256, modification time and initial backup.
   Keep the initial backup for checking the real slot later, even if the conversion needs an earlier backup as its input.

### Find what changed

List where main's save version went up, starting a few days before the slot was written:

```sh
for c in $(git rev-list --first-parent --reverse --since=<a few days before the slot was written> main); do
  v=$(git grep -h -o "int Version { get; set; } = [0-9]*" $c -- src | grep -o "[0-9]*$" | head -1)
  echo "$v $(git log -1 --format='%h %ad %s' --date=short $c)"
done | awk '$1!=p{print; p=$1}'
```

The first row must hold the slot's version or an older one; otherwise start earlier.
For each raise after the slot's version, compare the merge with its first parent:

- Every type `SaveState` reaches: `Thing`, `Worker`, `TradeOrder` and `SaveState` itself in `src/world/World.cs`,
  `Inventory`, `PlayerState` with its crafting queue (`Queued`, written by `QueueJson`), `Wolf`, the worker jobs in
  `src/jobs/`, and the pipe and sand data `SaveState` holds.
  A property that was removed or became `[JsonIgnore]` loses its value, so carry it over into whatever took its place.
- Enums: `ThingKind` and `JobKind` are saved by their snake_case names, so a renamed member needs renaming in the
  save.
  Every other enum is saved as a number, so a member inserted or moved in the middle shifts the numbers after it.
- Item and recipe ids in `src/world/model/GameTables.cs`.
- The load checks in `World.Deserialize`, `ValidPlayer` and `ValidSettlement`, and the `Valid` methods they call.
  A new rule can refuse an old building that lacks a new part.
  For example, the reinforced furnace gained a one-slot holder for the glassblowing pipe, so older furnaces had none.
- What a new world is given: `World.NewGame` and the `Furnish` methods it calls.
  The game lays these only when a world is created, so an older save loads without them and nothing reports it.
  Add them to the slot, taking them from a new world's save of main's build with new ids from `NextId`.
  For example, saltpeter deposits were added to the caves, so older saves had none to mine.

Write the conversion as a throwaway Python script in the test worktree's `tmp/saves/`.
Run it with `python3 -I` and give it one step per change.
Read from the backup chosen as input on every attempt and write each candidate only in the test worktree.
Use `tmp/` for copies of C# code, which the project excludes from compilation.

### Test each slot on a server

Run the headless server from the test worktree at main's revision.
Its `./build.py play` copies the ordinary slot files into `build/xdg-data/godot/app_userdata/Chop Chop Meow/` on each launch.
An initial test with no prefix loads that worktree's copy of the real slot.

Test one slot at a time.
Set `slot` to its number and choose a `test_name` starting with `post-merge-` and unique to this run, slot and attempt, such as `post-merge-<run>-<slot>-<try>`.
Create the worktree's `tmp/` if needed.
For an initial test set `prefix_args=()` in Bash.
For a candidate test set `prefix_args=(--file-prefix "${test_name}-")` and put the candidate in the worktree's user data with that prefix before its ordinary slot filename.
For example, the candidate for slot 2 is `${test_name}-settlement-2.json`.
Because the prefixed filename starts with `post-merge-`, the copy on launch leaves it in place.
Start the server in the background.

```bash
TMPDIR="$PWD/tmp" ./build.py play -- --server --slot "$slot" "${prefix_args[@]}" \
  --port-file "$PWD/tmp/$test_name.port" > "tmp/$test_name.log" 2>&1 &
echo "$!" > "tmp/$test_name.pid"
```

Wait for the server's port file, a startup error in its log, or the process to exit.
Use the same `test_name` when running the next command.

```bash
read -r test_pid < "tmp/$test_name.pid"
timeout 900 bash -c '
  while kill -0 "$1" 2>/dev/null && [ ! -s "$2" ] && ! grep -qE "ERROR|Exception" "$3"; do
    sleep 1
  done
' bash "$test_pid" "tmp/$test_name.port" "tmp/$test_name.log"
```

`build.py` turns into the game it starts, so `tmp/$test_name.pid` holds the server's process id.
The first run in a fresh worktree builds and exports the game first.
If the wait times out or ends without a port, read `tmp/$test_name.log` for the reason.

A port in `tmp/$test_name.port` shows the server loaded the slot.
With nobody joined, the server does not run the world and ends by itself after 30 seconds.
Wait for it to exit and check its log for errors before accepting the load.

`Cannot load slot <n>.` in the log means the slot was refused, and the rest of that line says why.
If the refused server is still running, read its process id with `cat "tmp/$test_name.pid"`, then stop it in a command of its own with the number written out, such as `kill 12345`.
Use that id because the player's game and server run under the same name.

When the reason is `This save holds unknown items or values out of range`, trace the early rejection checks.
Temporarily make those checks in `src/world/World.cs` print their line numbers, run the server again, then restore the file
and confirm the test worktree is clean.

```sh
cp src/world/World.cs "tmp/${test_name}.World.cs"
python3 - <<'EOF'
p = 'src/world/World.cs'
lines = open(p).read().split('\n')
start = next(i for i, l in enumerate(lines) if '// ---------- Validation of saves' in l)
end = next(i for i, l in enumerate(lines) if 'private bool ValidToolSlot(' in l)
for i in range(start, end):
    lines[i] = lines[i].replace('return false', 'return Fail()')
lines.insert(start, '    private static bool Fail([System.Runtime.CompilerServices.CallerLineNumber] int line = 0)'
             ' { GD.PrintErr($"SAVECHECK failed at original World.cs:{line - 1}"); return false; }')
open(p, 'w').write('\n'.join(lines))
EOF
# run the server as above, read the SAVECHECK line, then:
cp "tmp/${test_name}.World.cs" src/world/World.cs
```

- A line can join several conditions or call a check in another file, such as `GlassBlowing.Valid`: read each one
  against the save.
- If no `SAVECHECK` line appears, inspect the conditions in `World.Deserialize` and the checks the temporary edit did not cover.
  These include the final condition in `ValidPlayer` and the diary, boat and ferry checks.
- A refusal while the JSON is read names the field instead, such as `could not be converted to
  ChopChopMeow.ThingKind. Path: $.Things[410].Kind`.
- `Unsupported or incomplete save` and `invalid wolf movement` come from the conditions in `World.Deserialize` itself:
  compare the fields they require with the save.

Fix the cause in the conversion script, convert again from the backup and test again on clean main until every candidate loads.
Restore any temporary diagnostic edits before a candidate's final test.

### Replace the real slots

Check that no game or server is using the real user data during replacement.
If one is running, keep the tested candidates in the worktree and coordinate with the player before replacing the slots.

For each candidate that passed the server test, write its exact bytes to a new temporary file beside the real slot.
Flush the file to disk and close it.
Immediately before replacing the slot, compare the real slot's bytes with the initial backup and check its recorded modification time again.
If the slot is missing or has changed, stop and preserve both the backup and the candidate.
Retest the new slot contents before deciding whether to convert them.
If the checks pass, use the Python `os` module's `replace` function to rename the sibling file over the real slot in one operation.
Keep the backups beside the slots.

## Clean up

Run every command from the main checkout.
Use `git worktree list --porcelain` to find the recorded test worktree and the worktree Git lists for the merged branch.
Remove one thing a command, as [small steps](#small-steps-for-deleting-and-stopping) says.

1. If you made the test worktree, remove it once the slot work is complete:
   - Stop any server of this run still running. Read its process id from its `tmp/$test_name.pid`, then `kill` that number.
   - Inspect the recorded test worktree's status, then run `git worktree remove <test-worktree>` with its verified absolute path written out.
   - Keep the backups beside the slots.
2. Check that the merged branch is merged with `git merge-base --is-ancestor <branch> main`.
   Only then, each in a command of its own:
   - If it has a worktree, inspect it with `git -C <worktree> status --short`.
   - Remove that worktree, if present, with `git worktree remove <worktree>`.
   - Remove the local branch: `git branch -d <branch>`.

   `git worktree remove` refuses a worktree with changes: stop and ask when it refuses, never force it.

   The merge test also refuses a branch whose pull request was merged in another form, such as squashed, or rebased
   after the local branch was last updated.
   Such a branch counts as merged when both of these hold:
   - Its pull request is merged: `merged_at` is set in
     `https://api.github.com/repos/<owner>/<repo>/pulls?state=closed&head=<owner>:<branch>`, with the owner and repo
     from `git remote get-url origin`.
   - The local branch holds nothing the pull request lacked: its tip, `git rev-parse <branch>`, is the commit that
     pull request gives as its head, or `git cherry main <branch>` lists no line starting with `+`.

   Then remove its worktree as above and the branch with `git branch -D <branch>`, and name the branch's last commit
   in the report.
   Stop and ask when either one fails.
3. Remove any other worktree the merged branch's session made, such as a frozen review copy, once nothing in it is
   uncommitted work.
   Look at and remove each one in its own commands, as in step 2.
   Remove only what belongs to the merge this run is for, never another session's.

## Report

For each slot brought forward, give its version before and after, each change made to it, and its backup's file name.
Name any slot left alone and why, and what the clean up removed.
