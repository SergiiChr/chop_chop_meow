#!/usr/bin/env python3
"""Draw the loose grains a heap of gravel or black powder shows: their shade, bump and height maps, which tile."""

from __future__ import annotations

import math
import random
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUTPUT = ROOT / "assets" / "models" / "surfaces"
# Pixels along a side, and grains along a side.
SIZE = 512
GRAINS = 22
CELL = SIZE / GRAINS
# How steep the bump map reads the height map.
STEEPNESS = 5.0


def grains() -> list[list[tuple[float, float, float, float]]]:
    """One grain a cell of the grid: where its middle is, how high it stands and how light it is."""
    rolls = random.Random(4127)
    return [
        [
            (
                (column + 0.15 + 0.7 * rolls.random()) * CELL,
                (row + 0.15 + 0.7 * rolls.random()) * CELL,
                0.5 + 0.5 * rolls.random(),
                0.62 + 0.38 * rolls.random(),
            )
            for column in range(GRAINS)
        ]
        for row in range(GRAINS)
    ]


def surface() -> tuple[list[float], list[float]]:
    """Each pixel's height and shade: a grain is a flat-topped lump with straight edges, dark in the gaps between."""
    cells = grains()
    heights = [0.0] * (SIZE * SIZE)
    shades = [0.0] * (SIZE * SIZE)
    for y in range(SIZE):
        row = int(y / CELL)
        for x in range(SIZE):
            column = int(x / CELL)
            nearest = second = math.inf
            stands = light = 0.0
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    grain_x, grain_y, grain_height, grain_light = cells[
                        (row + dy) % GRAINS
                    ][(column + dx) % GRAINS]
                    # The grid wraps, so the maps tile.
                    across = (x - grain_x + SIZE / 2) % SIZE - SIZE / 2
                    down = (y - grain_y + SIZE / 2) % SIZE - SIZE / 2
                    distance = math.hypot(across, down)
                    if distance < nearest:
                        second = nearest
                        nearest, stands, light = distance, grain_height, grain_light
                    elif distance < second:
                        second = distance
            # Zero on the line between two grains, one well inside a grain.
            inside = min(1.0, (second - nearest) / (CELL * 0.45))
            dome = inside**0.55
            heights[y * SIZE + x] = dome * stands
            shades[y * SIZE + x] = light * (0.3 + 0.7 * dome)
    return heights, shades


def write(name: str, channels: int, values: bytes) -> None:
    kind = "gray" if channels == 1 else "rgb"
    subprocess.run(
        [
            "magick",
            "-size",
            f"{SIZE}x{SIZE}",
            "-depth",
            "8",
            f"{kind}:-",
            str(OUTPUT / f"grains_{name}.png"),
        ],
        input=values,
        check=True,
    )


def main() -> None:
    heights, shades = surface()
    write("height", 1, bytes(round(255 * height) for height in heights))
    write("albedo", 3, bytes(round(255 * shade) for shade in shades for _ in range(3)))
    bump = bytearray()
    for y in range(SIZE):
        for x in range(SIZE):
            right = (
                heights[y * SIZE + (x + 1) % SIZE] - heights[y * SIZE + (x - 1) % SIZE]
            )
            below = (
                heights[(y + 1) % SIZE * SIZE + x] - heights[(y - 1) % SIZE * SIZE + x]
            )
            # An OpenGL normal map: green points up the picture.
            normal = (-right * STEEPNESS, below * STEEPNESS, 1.0)
            length = math.sqrt(sum(part * part for part in normal))
            bump.extend(round(255 * (part / length * 0.5 + 0.5)) for part in normal)
    write("bump", 3, bytes(bump))


if __name__ == "__main__":
    main()
