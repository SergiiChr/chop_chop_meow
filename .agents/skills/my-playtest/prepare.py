#!/usr/bin/env python3
"""Copy the player's latest save into a worktree, stock a debug chest beside them and test that the copy loads.

Usage: prepare.py <worktree> <feature> <item>=<count> ... [--fresh]

The copy goes to slot 1 under the prefix my-playtest-<feature>-, with the player's settings beside it.
A later run for the same feature restocks the copy's debug chest; --fresh copies the latest save again first.
Each count is the chest's total of that item: the game lays it out in stacks of the item's real size when it loads.
"""

import json
import math
import os
import re
import subprocess
import sys
import time
from pathlib import Path
from typing import Any

GAME_DATA = Path("godot/app_userdata/Chop Chop Meow")
SLOTS = ("autosave.json", "settlement.json", "settlement-2.json", "settlement-3.json")
TERRAIN_SIZE = 216
CHEST_FOOTPRINT = 0.45
# Space kept between the chest and another thing's footprint, as when building one beside it.
ROOM = 0.45
LOAD_TIMEOUT = 900


def main_checkout(worktree: Path) -> Path:
    common = subprocess.run(
        [
            "git",
            "-C",
            str(worktree),
            "rev-parse",
            "--path-format=absolute",
            "--git-common-dir",
        ],
        check=True,
        capture_output=True,
        text=True,
    ).stdout.strip()
    return Path(common).parent


def save_version(worktree: Path) -> int:
    found = re.search(
        r"int Version \{ get; set; \} = (\d+)",
        (worktree / "src/world/World.cs").read_text(),
    )
    if not found:
        sys.exit("Cannot find SaveState.Version in src/world/World.cs.")
    return int(found.group(1))


def footprints(worktree: Path) -> tuple[dict[str, float], float]:
    """Each kind's half size from World.Footprint, by its saved snake_case name, and the size of every other kind."""
    source = (worktree / "src/world/World.cs").read_text()
    line = re.search(
        r"static float Footprint\(ThingKind kind\) => kind switch \{(.*?)\};", source
    )
    if not line:
        sys.exit("Cannot find World.Footprint in src/world/World.cs.")
    sizes: dict[str, float] = {}
    other = 0.35
    for arm in line.group(1).split(","):
        kinds, _, value = arm.partition("=>")
        number = re.fullmatch(r"\s*([\d.]+)f\s*", value)
        # A size named by a constant, such as a farm's, is taken as large.
        size = float(number.group(1)) if number else 3.0
        if kinds.strip() == "_":
            other = size
        for name in re.findall(r"ThingKind\.(\w+)", kinds):
            sizes[re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()] = size
    return sizes, other


def free_spot(
    save: dict[str, Any], player: dict[str, Any], worktree: Path
) -> tuple[float, float]:
    """The nearest open point 1.2 to 2.4 m from the player, clear of every thing and gravel path tile."""
    sizes, other = footprints(worktree)
    paths = set(save.get("GravelPaths") or [])
    px, py = player["PlayerX"], player["PlayerY"]
    for step in range(7):
        radius = 1.2 + step * 0.2
        for turn in range(24):
            angle = turn * math.tau / 24
            x, y = px + radius * math.cos(angle), py + radius * math.sin(angle)
            if any(
                math.dist((x, y), (t["X"], t["Y"]))
                < CHEST_FOOTPRINT + ROOM + sizes.get(t["Kind"], other)
                for t in save["Things"]
            ):
                continue
            tiles = {
                (round(x + dx), round(y + dy))
                for dx in (-0.5, 0, 0.5)
                for dy in (-0.5, 0, 0.5)
            }
            if any(ty * TERRAIN_SIZE + tx in paths for tx, ty in tiles):
                continue
            return round(x, 2), round(y, 2)
    sys.exit(
        "No open ground within 2.4 m of the player: move them in the game, save, and run this again."
    )


def settings_key(contents: str, settings: Path) -> str:
    found = re.search(r'^key="(\w+)"', contents, re.MULTILINE)
    if not found:
        sys.exit(f"{settings} names no player key.")
    return found.group(1)


def stock(
    save: dict[str, Any], player: dict[str, Any], items: dict[str, int], worktree: Path
) -> dict[str, Any]:
    chest = next(
        (
            t
            for t in save["Things"]
            if t["Kind"] == "chest" and (t.get("Inventory") or {}).get("UnlimitedSlots")
        ),
        None,
    )
    if chest is None:
        x, y = free_spot(save, player, worktree)
        chest = {"Id": save["NextId"], "Kind": "chest", "X": x, "Y": y}
        save["NextId"] += 1
        save["Things"].append(chest)
    # Plain items go in as totals: on load the game lays them out at each item's own stack size, with a spare slot.
    totals = {name: count for name, count in items.items() if name != "lantern"}
    layout = []
    for _ in range(items.get("lantern", 0)):
        # A lantern is an object with its own number and an empty jar, as the game makes one at a bench.
        lantern = save["NextId"]
        save["NextId"] += 1
        key = f"lantern#{lantern}"
        totals[key] = 1
        jar = {
            "Items": {},
            "Layout": [],
            "InputFilter": [],
            "OutputFilter": [],
            "Slots": 1,
            "StackSize": 10,
        }
        layout.append(
            {
                "Item": key,
                "Count": 1,
                "Units": [{"Kind": "lantern", "Id": lantern, "Contents": jar}],
            }
        )
    previous = chest.get("Inventory") or {}
    chest["Inventory"] = {
        "Items": totals,
        "Layout": layout,
        "Gated": True,
        "InputFilter": previous.get("InputFilter", []),
        "OutputFilter": previous.get("OutputFilter", []),
        "Slots": 1,
        "StackSize": 64,
        "CoinStack": 1000,
        "Capacity": 0,
        "UnlimitedSlots": True,
    }
    return chest


def load_test(worktree: Path, prefix: str) -> None:
    """Start a headless server on slot 1 of the copy and report whether the target build loads it."""
    scratch = worktree / "tmp/my-playtest"
    scratch.mkdir(parents=True, exist_ok=True)
    run = 1
    while (scratch / f"server-{run}.log").exists():
        run += 1
    log, port = scratch / f"server-{run}.log", scratch / f"port-{run}.txt"
    print(f"Loading the copy on a headless server, log in {log}")
    with log.open("w") as out:
        server = subprocess.Popen(
            [
                "./build.py",
                "play",
                "--",
                "--server",
                "--slot",
                "1",
                "--file-prefix",
                prefix,
                "--port-file",
                str(port),
            ],
            cwd=worktree,
            stdout=out,
            stderr=subprocess.STDOUT,
            env={**os.environ, "TMPDIR": str(worktree / "tmp")},
        )
    deadline = time.monotonic() + LOAD_TIMEOUT
    while time.monotonic() < deadline and server.poll() is None:
        text = log.read_text(errors="replace")
        if port.exists() and port.stat().st_size > 0:
            break
        if "Cannot load slot" in text:
            server.kill()
            server.wait()
            reason = next(
                line for line in text.splitlines() if "Cannot load slot" in line
            )
            sys.exit(f"The target build refused the copy: {reason}")
        time.sleep(1)
    else:
        if server.poll() is None:
            server.kill()
            sys.exit(
                f"The server did not load the copy within {LOAD_TIMEOUT} s: see {log}"
            )
    # With nobody joined the server ends by itself.
    server.wait()
    errors = [
        line
        for line in log.read_text(errors="replace").splitlines()
        if "ERROR" in line or "Exception" in line
    ]
    if not port.exists() or errors:
        sys.exit(
            "The server reported errors:\n"
            + "\n".join(errors[:20] or [f"no port written; see {log}"])
        )
    print("The target build loads the copy.")


def main() -> None:
    args = [a for a in sys.argv[1:] if a != "--fresh"]
    if len(args) < 3 or any("=" not in a for a in args[2:]):
        sys.exit(__doc__)
    worktree, feature = Path(args[0]).resolve(), args[1]
    items = {
        name: int(count) for name, _, count in (a.partition("=") for a in args[2:])
    }
    prefix = f"my-playtest-{feature}-"
    source = main_checkout(worktree) / ".tools/xdg-data" / GAME_DATA
    target = worktree / "build/xdg-data" / GAME_DATA
    copy, settings = (
        target / f"{prefix}settlement.json",
        target / f"{prefix}settings.cfg",
    )

    fresh = "--fresh" in sys.argv or not copy.exists()
    if fresh:
        latest = max(
            (source / name for name in SLOTS if (source / name).exists()),
            key=lambda p: p.stat().st_mtime,
        )
        written = time.strftime(
            "%Y-%m-%d %H:%M", time.localtime(latest.stat().st_mtime)
        )
        print(f"Copying {latest} (written {written})")
        save = json.loads(latest.read_bytes())
    else:
        print(f"Restocking the existing copy {copy}")
        save = json.loads(copy.read_bytes())

    settings_source = source / "settings.cfg" if fresh else settings
    settings_text = settings_source.read_text()
    key = settings_key(settings_text, settings_source)
    player = save["Party"].get(key) or (save.get("Absent") or {}).get(key)
    if player is None:
        sys.exit(f"The save has no player with the settings key {key}.")
    if player.get("CaveFloor") is not None:
        sys.exit(
            "The saved player is underground. Return to the surface in your own game, save, and run again with --fresh."
        )
    chest = stock(save, player, items, worktree)
    target_version = save_version(worktree)
    if save["Version"] != target_version:
        # The game refuses any other version outright, so the copy is first tried as it is under the target's number.
        print(
            f"Save version {save['Version']} marked as the target build's {target_version}"
        )
        save["Version"] = target_version
    target.mkdir(parents=True, exist_ok=True)
    if fresh:
        settings.write_text(settings_text)
    copy.write_text(json.dumps(save))
    away = math.dist((chest["X"], chest["Y"]), (player["PlayerX"], player["PlayerY"]))
    print(
        f"Debug chest {chest['Id']} at ({chest['X']}, {chest['Y']}), {away:.1f} m from the player"
    )
    print("Chest: " + ", ".join(f"{name} {count}" for name, count in items.items()))

    load_test(worktree, prefix)
    print(
        f"Play it from {worktree} and choose Continue:\n  ./build.py play -- --file-prefix {prefix}"
    )


if __name__ == "__main__":
    main()
