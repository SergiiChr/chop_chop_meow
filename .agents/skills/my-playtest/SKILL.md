---
name: my-playtest
description: Prepare a playable copy of the user's latest Chop Chop Meow save and settings for testing a change. Put a single unlimited debug chest beside their player with full stacks of the direct supplies and enough ingredients and tools to make any underlying parts.
---

# My playtest

Use the worktree that contains the change being tested. The player's own saves and settings stay untouched.

## 1. Choose what goes in the chest

Read the change, then the recipes and building costs it uses in the worktree's `src/world/model/GameTables.cs`
(the `Recipes` and `Buildings` tables).

- One full stack of each direct resource: 64, or 1 for a tool, an empty bottle or any other item that does not stack.
- One of each required tool.
- For a complex item, follow the recipes down to raw supplies. Add enough of each ingredient, tool, fuel and consumable
  to make one complete set of parts, counting shared ingredients and batch yields.
  Check that the copied settlement has the stations that chain needs.
- Finished items only when the player asks to test using them.

## 2. Run the script

```sh
.agents/skills/my-playtest/prepare.py <worktree> <feature> <item>=<count> ...
```

It copies the latest of the player's four slots and their settings under the prefix `my-playtest-<feature>-`, as slot
1 in the worktree's game data. It then puts an unlimited debug chest on open ground 1.2 to 2.4 m from the player that the
settings select. It loads the copy on a headless server of the worktree's build, and prints the result and the launch
command.
If the saved player is underground, the script stops before changing the copy.
Return to the surface in the player's game, save, then run the script with `--fresh`.
Both worker filters start empty. Players can move items by hand and enable worker access in the chest’s filter window.
Restocking keeps the player’s filter choices.
The counts are totals: the game lays them out in stacks of each item's real size, with a spare slot.
`lantern=<n>` gives that many empty lanterns.

The game refuses any save whose version number differs from its own. So when the versions differ, the script gives the
copy the target's number and tries it as it is. If it loads, nothing in it stops the game from reading it.

A copy that loads can still lack what the change gives a new world, because the game lays that only when a world is
created (`World.NewGame` and the `Furnish` methods it calls), such as saltpeter deposits in the caves.
Read the change for anything it adds there. Add it to the copy's save and autosave by hand, taking it from a new
world's save of the target build with new ids from `NextId`, and check it is there before handing over.

- A later run for the same feature restocks that copy's chest with the new list. Add `--fresh` to copy the latest
  save again first.
- The first run in a fresh worktree builds the game, which can take several minutes.

## 3. If the copy does not load

The script prints the server's reason.
Only then port the copy by hand, as the
[post-merge skill](../post-merge/SKILL.md#find-what-changed) says for a slot, but on
`build/xdg-data/godot/app_userdata/Chop Chop Meow/my-playtest-<feature>-settlement.json` alone. Then run the script
again without `--fresh`.
If the target still cannot load it, report why instead of starting an empty game.

Items that carry their own state, such as live firebugs or a lantern with firebugs in it, need that state written
into the chest by hand. Give it in the same form the target build saves it in.

## 4. Hand over

Tell the player what to try first and what is in the chest. They launch from the worktree and choose **Continue**:

```sh
./build.py play -- --file-prefix my-playtest-<feature>-
```

Do not use `--drive` to launch this copy. Driven play erases the selected settings file at startup.
Use the [playtest skill](../playtest/SKILL.md) for separate input-driven checks that do not need the player's settings.
