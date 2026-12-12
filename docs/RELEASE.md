# Development and release

## Development

1. Start from fresh `main` in a worktree, since other sessions may be editing the main checkout.
   Prefer `~/projects/worktrees/chop_chop_meow-<name>` where the agent can choose its checkout path.
   When the host requires a different location, use that location and attach the checkout to the chat if required.
   Codex Desktop uses `~/.codex/worktrees/<name>/chop_chop_meow`.
   Use `git worktree list` to find an existing checkout.

   From the main checkout, set `branch` to the new branch name and `worktree` to the absolute path for its checkout.

   ```sh
   git fetch origin main:main
   git worktree add -b "$branch" "$worktree" main
   ln -s "$PWD/.tools" "$worktree/.tools"
   ```

   The symlink reuses the downloaded Godot, .NET and Python tools and is ignored by git.
   Leave the main checkout on whatever branch it is on:
   `git fetch origin main:main` fast-forwards `main` without switching to it. Git refuses that while a checkout is on
   `main`: run `git fetch origin` and `git merge --ff-only origin/main` in that checkout instead.

   A worktree shares only the tools:
   - Its saves, settings and logs are its own, in `build/xdg-data`, so checks and games in two checkouts never write
     the same files.
   - `./build.py play` in a worktree first replaces its save slots, autosave and settings with the main checkout's.
     The game opens on the player's own saves that way, and what it saves in the worktree is gone on the next launch.
     Use the [my-playtest skill](../.agents/skills/my-playtest/SKILL.md) to prepare a separate copy with your settings
     and a single debug chest that grows to hold its supplies.
   - Each run of the checks claims a block of game ports of its own, past the ones a played game takes.
     So checks can run while a game is played or while another checkout runs its own.
2. Make the change and update the docs it affects in the same commit.
3. Run `./build.py check`. For a visual change, also inspect a rendered screenshot.
4. Follow the `self-review` skill. Post the requirements and get the user's approval before reviewing the branch's
   commits against `main`. Finish the branch review against specific commits even when there is no pull request yet.
5. Run `./build.py build` before handing off a pull request. It runs the checks and smoke-tests the extracted bundle.
6. When asked for a pull request, push the branch and give the user the title, short description and compare link so
   they can open it against `main`. Include any nonstandard checks performed. CI runs `./build.py check` on the pull request.
7. Once it is merged, run the `post-merge` skill (`.agents/skills/post-merge`). It validates any save conversions
   before installing them and removes the merged branch's worktree and local branch.

## Release bundle

`./build.py build` produces the portable bundle described in the [README](../README.md#release-bundle).
