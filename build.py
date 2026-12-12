#!/usr/bin/env python3
"""Small Linux launcher and build helper for Chop Chop Meow.

Godot, .NET, the Python check tools and export templates are kept under .tools/. Set GODOT_BIN to use an
existing Godot 4.7.2 .NET executable.
"""

from __future__ import annotations

import argparse
import fcntl
import hashlib
import heapq
import itertools
import os
import random
import re
import select
import shutil
import socket
import subprocess
import sys
import tarfile
import tempfile
import threading
import time
import urllib.request
import zipfile
from collections.abc import Iterator, Mapping
from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager, suppress
from pathlib import Path
from typing import Literal

GODOT_VERSION = "4.7.2"
DOTNET_CHANNEL = "10.0"
ROOT = Path(__file__).resolve().parent
TOOLS = ROOT / ".tools"
BUILD = ROOT / "build"
GODOT_DIR_NAME = f"Godot_v{GODOT_VERSION}-stable_mono_linux_x86_64"
GODOT_RELATIVE = (
    Path(GODOT_DIR_NAME) / f"Godot_v{GODOT_VERSION}-stable_mono_linux.x86_64"
)
GODOT = (
    Path(os.environ["GODOT_BIN"]).expanduser()
    if os.environ.get("GODOT_BIN")
    else TOOLS / GODOT_RELATIVE
)
DOTNET_LOCAL = TOOLS / "dotnet"
# A worktree's .tools links to the main checkout's and shares its downloads.
# Godot's user data (saves, settings and logs) then stays in the worktree, so two checkouts never write the same files.
SHARED_DATA = TOOLS / "xdg-data"
XDG_DATA = BUILD / "xdg-data" if TOOLS.is_symlink() else SHARED_DATA
USER_DATA = Path("godot") / "app_userdata" / "Chop Chop Meow"
# What a game keeps for its player: the save slots, the autosave and the settings.
PLAYER_FILES = ("settlement*.json", "autosave*.json", "settings.cfg")
TEMPLATES = SHARED_DATA / "godot" / "export_templates" / f"{GODOT_VERSION}.stable.mono"
BASE_URL = (
    f"https://github.com/godotengine/godot/releases/download/{GODOT_VERSION}-stable"
)
OUTPUT = BUILD / "ChopChopMeow.x86_64"
# Each play launch exports into a folder named after its process id, which the game keeps after exec.
PLAY_EXPORTS = BUILD / "play"
RECORD_EXPORTS = BUILD / "record"
RECORD_MIN_SECONDS = 600
RECORD_SECONDS_PER_FRAME = 2
PYTHON_TOOLS = TOOLS / "python"
REQUIREMENTS = ROOT / "requirements-dev.txt"
# Seconds a test stage may go without printing before it counts as hung and is stopped.
# Each check has its own time limit in tests/Checks.cs, at most 180 seconds, and logs a line when it ends,
# so a stage that prints nothing for longer than that is stuck outside any check.
# It goes by output rather than the stage's total time, which grows with every check and doubles on a slow CI runner.
TEST_STAGE_IDLE = 240
ERRORS = re.compile(r"SCRIPT ERROR|Parse Error|ERROR:|Unhandled exception")


def command(args: list[str | Path], *, env: dict[str, str] | None = None) -> None:
    result = subprocess.run([str(arg) for arg in args], cwd=ROOT, env=env, check=False)
    if result.returncode:
        sys.exit(result.returncode)


def download(url: str, target: Path) -> None:
    target.parent.mkdir(parents=True, exist_ok=True)
    # Some hosts refuse Python's default client name.
    request = urllib.request.Request(
        url, headers={"User-Agent": "chop-chop-meow-build"}
    )
    for attempt in range(5):
        try:
            with (
                urllib.request.urlopen(request, timeout=60) as response,
                target.open("wb") as output,
            ):
                shutil.copyfileobj(response, output)
            return
        except OSError as error:
            target.unlink(missing_ok=True)
            if attempt == 4:
                raise SystemExit(f"Could not download {url}: {error}") from error
            print(f"Download failed ({error}); retrying...")
            time.sleep(2 * (attempt + 1))


def fetch_pinned(url: str, archive: Path, sha256: str) -> None:
    """Downloads url into archive unless it is already there, and deletes it and stops when its SHA-256 is not sha256."""
    if not archive.is_file():
        print(f"Downloading {url}...")
        download(url, archive)
    digest = hashlib.sha256()
    with archive.open("rb") as source:
        while block := source.read(1 << 20):
            digest.update(block)
    actual = digest.hexdigest()
    if actual != sha256:
        archive.unlink()
        raise SystemExit(
            f"{archive.name} SHA-256 mismatch: expected {sha256}, got {actual}"
        )


# Patch's asset library serves each file under its SHA-256.
PATCH_ASSETS = "https://assets.patchusercontent.com/sha256"


def fetch_patch_asset(name: str, sha256: str, cache: Path) -> Path:
    """Downloads a file of Patch's asset library into cache unless it is there, checks its SHA-256 and returns its path."""
    cache.mkdir(parents=True, exist_ok=True)
    fetch_pinned(f"{PATCH_ASSETS}/{sha256}/{name}", cache / name, sha256)
    return cache / name


AMBIENTCG = TOOLS / "ambientcg"
POLYHAVEN = TOOLS / "polyhaven"
# The Godot script that packs photoscans into the game's textures.
PACK_SCRIPT = ROOT / "tools" / "pack_textures.gd"
SCRIPT_PROJECT = """; Isolated project for running one tool script.
config_version=5

[application]
config/name="Tool script"

[rendering]
renderer/rendering_method="gl_compatibility"
"""


def run_tool_script(
    script: Path, args: list[str | Path], success_marker: str, timeout: float
) -> None:
    """Runs a Godot tool script headless from a throwaway project of its own, and stops unless it prints the marker.

    Godot ignores projects nested under the repository's .tools/.gdignore, so the project is a temporary folder.

    """
    with tempfile.TemporaryDirectory(prefix="chop-chop-tool-") as temporary:
        project = Path(temporary) / "project"
        project.mkdir()
        (project / "project.godot").write_text(SCRIPT_PROJECT, encoding="utf-8")
        shutil.copy(script, project / script.name)
        run_godot(
            script.stem,
            [
                GODOT,
                "--headless",
                "--path",
                project,
                "--script",
                f"res://{script.name}",
                "--",
                *args,
            ],
            isolated_env(Path(temporary)),
            timeout=timeout,
            success_marker=success_marker,
        )


def pack_photoscans(
    sets: dict[str, tuple[str, str]],
    maps: tuple[str, ...],
    size: int,
    output: Path,
    kind: Literal["ground", "surface"],
    detail: Mapping[str, float | Literal["scan"]] | None = None,
    polyhaven: Mapping[str, tuple[str, str, str, str]] | None = None,
) -> None:
    """Fetches each set's pinned photoscan, extracts its maps and packs them into output as the kind says.

    A set maps its name in the game to the ambientCG asset and the SHA-256 of that asset's 1K PNG zip; polyhaven maps
    a name to a Poly Haven asset and the SHA-256 of its 1K PNG colour, OpenGL normal and height maps.
    Detail gives a surface set the share of the photoscan's brightness variation its grain keeps, where the packer's
    default is not wanted, or "scan" for a set drawn as the photoscan is, with parallax.

    """
    fetch_godot()
    BUILD.mkdir(exist_ok=True)
    AMBIENTCG.mkdir(parents=True, exist_ok=True)
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="chop-chop-textures-") as temporary:
        source = Path(temporary)
        for asset, sha256 in sets.values():
            archive = AMBIENTCG / f"{asset}_1K-PNG.zip"
            fetch_pinned(
                f"https://ambientcg.com/get?file={archive.name}", archive, sha256
            )
            with zipfile.ZipFile(archive) as bundle:
                for name in maps:
                    bundle.extract(f"{asset}_1K-PNG_{name}.png", source)
        for asset, color, normal, height in (polyhaven or {}).values():
            for upstream, name, sha256 in (
                ("diff", "Color", color),
                ("nor_gl", "NormalGL", normal),
                ("disp", "Displacement", height),
            ):
                image = POLYHAVEN / f"{asset}_{upstream}_1k.png"
                fetch_pinned(
                    f"https://dl.polyhaven.org/file/ph-assets/Textures/png/1k/{asset}/{image.name}",
                    image,
                    sha256,
                )
                # Named as an ambientCG map, the one way the packer reads them.
                shutil.copy(image, source / f"{asset}_1K-PNG_{name}.png")
        run_tool_script(
            PACK_SCRIPT,
            [
                kind,
                source,
                output,
                str(size),
                *(
                    f"{name}={asset}"
                    + (f":{detail[name]}" if detail and name in detail else "")
                    for name, asset in [
                        *((name, asset) for name, (asset, _) in sets.items()),
                        *(
                            (name, asset)
                            for name, (asset, _, _, _) in (polyhaven or {}).items()
                        ),
                    ]
                ),
            ],
            "TEXTURE-PACK PASS",
            timeout=600,
        )
    print(
        f"Packed {len(sets) + len(polyhaven or {})} texture sets into {output.relative_to(ROOT)}"
    )


def dotnet_env() -> dict[str, str]:
    env = os.environ.copy()
    env["XDG_DATA_HOME"] = str(XDG_DATA)
    env["XDG_CONFIG_HOME"] = str(TOOLS / "xdg-config")
    env["XDG_CACHE_HOME"] = str(TOOLS / "xdg-cache")
    return env


def isolated_env(home: Path) -> dict[str, str]:
    """The dotnet environment with Godot's user data under home, so a throwaway project leaves nothing in .tools."""
    env = dotnet_env()
    env["XDG_DATA_HOME"] = str(home / "xdg-data")
    env["XDG_CONFIG_HOME"] = str(home / "xdg-config")
    env["XDG_CACHE_HOME"] = str(home / "xdg-cache")
    return env


def dotnet_supported(executable: str | Path, env: dict[str, str]) -> bool:
    sdk = subprocess.run(
        [str(executable), "--list-sdks"],
        capture_output=True,
        text=True,
        env=env,
        check=False,
    )
    runtime = subprocess.run(
        [str(executable), "--list-runtimes"],
        capture_output=True,
        text=True,
        env=env,
        check=False,
    )
    return any(line.startswith("10.") for line in sdk.stdout.splitlines()) and any(
        line.startswith("Microsoft.NETCore.App 10.")
        for line in runtime.stdout.splitlines()
    )


def ensure_dotnet() -> dict[str, str]:
    env = dotnet_env()
    system_dotnet = shutil.which("dotnet")
    if system_dotnet and dotnet_supported(system_dotnet, env):
        system_root = Path(system_dotnet).resolve().parent
        env["DOTNET_ROOT"] = str(system_root)
        env["PATH"] = f"{system_root}{os.pathsep}{env.get('PATH', '')}"
        return env
    local = DOTNET_LOCAL / "dotnet"
    if not local.exists() or not dotnet_supported(local, env):
        print(f"Installing the .NET {DOTNET_CHANNEL} SDK into .tools/dotnet...")
        installer = TOOLS / "dotnet-install.sh"
        download("https://dot.net/v1/dotnet-install.sh", installer)
        command(
            [
                "bash",
                installer,
                "--channel",
                DOTNET_CHANNEL,
                "--install-dir",
                DOTNET_LOCAL,
            ],
            env=env,
        )
    env["DOTNET_ROOT"] = str(DOTNET_LOCAL)
    env["PATH"] = f"{DOTNET_LOCAL}{os.pathsep}{env.get('PATH', '')}"
    return env


def fetch_godot() -> None:
    if not GODOT.is_file() and os.environ.get("GODOT_BIN"):
        raise SystemExit(f"GODOT_BIN does not point to a file: {GODOT}")
    if not GODOT.is_file():
        print(f"Downloading Godot {GODOT_VERSION} .NET into .tools/...")
        archive = TOOLS / "godot.zip"
        download(f"{BASE_URL}/{GODOT_DIR_NAME}.zip", archive)
        with zipfile.ZipFile(archive) as zipped:
            zipped.extractall(TOOLS)
        archive.unlink(missing_ok=True)
        GODOT.chmod(0o755)
    version = subprocess.run(
        [str(GODOT), "--version"], capture_output=True, text=True, check=False
    )
    if version.returncode or not version.stdout.startswith(
        f"{GODOT_VERSION}.stable.mono"
    ):
        raise SystemExit(
            f"Godot must be the {GODOT_VERSION} .NET build: {version.stdout.strip()}"
        )


def run_godot(
    name: str,
    args: list[str | Path],
    env: dict[str, str],
    *,
    timeout: float | None = None,
    idle: float | None = None,
    success_marker: str | None = None,
    cwd: Path = ROOT,
) -> None:
    """Runs Godot into build/<name>.log; stops it after timeout seconds, or once its log has not grown for idle seconds."""
    log = BUILD / f"{name}.log"
    started = time.monotonic()
    with log.open("w") as output:
        process = subprocess.Popen(
            [str(arg) for arg in args],
            cwd=cwd,
            env=env,
            stdout=output,
            stderr=subprocess.STDOUT,
        )
        size, grew = 0, started
        try:
            while (returncode := process.poll()) is None:
                time.sleep(1)
                now = time.monotonic()
                if (logged := log.stat().st_size) != size:
                    size, grew = logged, now
                if timeout is not None and now - started > timeout:
                    stopped = f"ran out of time after {timeout:.0f}s"
                elif idle is not None and now - grew > idle:
                    stopped = f"printed nothing for {idle:.0f}s, so it hung"
                else:
                    continue
                raise SystemExit(f"{name} {stopped}; see {log.relative_to(ROOT)}")
        finally:
            # Also on Ctrl+C, so no Godot is left running.
            if process.poll() is None:
                process.kill()
                process.wait()
    text = log.read_text(errors="replace")
    failures = list(
        dict.fromkeys(line.strip() for line in text.splitlines() if ERRORS.search(line))
    )
    missing_marker = success_marker is not None and success_marker not in text
    if returncode or failures or missing_marker:
        if failures:
            print("\n".join(failures[:20]), file=sys.stderr)
        detail = (
            f"; missing success marker {success_marker!r}" if missing_marker else ""
        )
        raise SystemExit(
            f"{name} failed (exit {returncode}{detail}); see {log.relative_to(ROOT)}"
        )
    if success_marker is not None:
        seconds = time.monotonic() - started
        print(f"{success_marker} in {seconds:.1f}s ({log.relative_to(ROOT)})")


@contextmanager
def build_lock() -> Iterator[None]:
    """Make launchers in this checkout take turns at work that writes Godot's C# build and import folders."""
    with (BUILD / "build.lock").open("w") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        yield


def build_project(env: dict[str, str]) -> None:
    command(
        ["dotnet", "build", "--nologo", "-v", "quiet", ROOT / "ChopChopMeow.csproj"],
        env=env,
    )
    import_args: list[str | Path] = [GODOT, "--headless", "--path", ROOT, "--import"]
    try:
        run_godot("import", import_args, env)
    except SystemExit as error:
        # Godot 4.7.2 can crash on the first import of a fresh checkout with this
        # native extension, at its first scan or at shutdown. Preserve that failure
        # and retry once, only for this exact exit with no reported engine errors.
        log = BUILD / "import.log"
        text = log.read_text(errors="replace") if log.is_file() else ""
        if "import failed (exit -11)" not in str(error) or ERRORS.search(text):
            raise
        shutil.copyfile(log, BUILD / "terrain3d-first-import.log")
        print(
            "Terrain3D first import crashed; retrying once. See build/terrain3d-first-import.log."
        )
        run_godot("import", import_args, env)


def share_templates() -> None:
    """Link the export templates .tools holds into a worktree's own data folder, where Godot looks for them."""
    shared = TEMPLATES.parent
    link = XDG_DATA / shared.relative_to(SHARED_DATA)
    shared.mkdir(parents=True, exist_ok=True)
    link.parent.mkdir(parents=True, exist_ok=True)
    # Another launcher in this worktree may be making the link too.
    with suppress(FileExistsError):
        link.symlink_to(shared)


def bring_player_files() -> None:
    """Replace a worktree's saves and settings with those of the checkout its .tools links to.

    A game played from a worktree opens on the player's own saves that way, and what it saves never reaches them.
    """
    ours, theirs = XDG_DATA / USER_DATA, SHARED_DATA / USER_DATA
    ours.mkdir(parents=True, exist_ok=True)
    for pattern in PLAYER_FILES:
        for file in ours.glob(pattern):
            file.unlink()
        for file in theirs.glob(pattern):
            shutil.copy2(file, ours)
    print(f"Copied the player's saves and settings from {theirs.resolve()}")


def setup() -> dict[str, str]:
    for directory in (TOOLS, BUILD, ROOT / "tmp"):
        directory.mkdir(exist_ok=True)
        (directory / ".gdignore").touch()
    if XDG_DATA != SHARED_DATA:
        share_templates()
    fetch_godot()
    # Terrain3D is part of the default renderer, so every setup path (play,
    # tests, and builds) must provision its pinned native runtime.
    from tools import terrain3d

    terrain3d.install_runtime()
    env = ensure_dotnet()
    with build_lock():
        build_project(env)
    return env


# The port a played game's server takes first, and how many it tries from there: Net.DefaultPort and Server.GamePorts.
GAME_PORT = 24565
GAME_PORTS = 16
# The lag relay's port, counted from the game port it relays to.
LAG_OFFSET = 10


@contextmanager
def check_ports() -> Iterator[int]:
    """Claim a block of game ports for one run of the checks and give its first.

    Blocks start past the ports a played game takes and end below the ones the system hands out by itself.
    A run holds the last port of its block until it ends, so its checks never meet a game being played or another run.
    """
    for first in range(GAME_PORT + GAME_PORTS, 2**15 - GAME_PORTS, GAME_PORTS):
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as claim:
            try:
                claim.bind(("", first + GAME_PORTS - 1))
            except OSError:
                continue
            yield first
            return
    raise SystemExit("Every block of game ports for the checks is taken.")


def lag_proxy(
    stop: threading.Event, game_port: int, delay: float = 0.08, loss: float = 0.05
) -> None:
    """Relay UDP between guests and the host on game_port, delaying and dropping packets both ways as a long connection would.

    Guests reach it LAG_OFFSET ports above the host's.
    """
    queue: list[tuple[float, int, socket.socket, tuple[str, int] | None, bytes]] = []
    order = itertools.count()
    upstreams: dict[tuple[str, int], socket.socket] = {}
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as front:
        front.bind(("127.0.0.1", game_port + LAG_OFFSET))
        while not stop.is_set():
            wait = queue[0][0] - time.monotonic() if queue else 0.05
            ready, _, _ = select.select(
                [front, *upstreams.values()], [], [], max(0, min(wait, 0.05))
            )
            for sock in ready:
                # A port that is not listening yet or any more refuses; the game resends what matters.
                try:
                    data, sender = sock.recvfrom(65536)
                except ConnectionRefusedError:
                    continue
                if sock is front:
                    if sender not in upstreams:
                        upstreams[sender] = socket.socket(
                            socket.AF_INET, socket.SOCK_DGRAM
                        )
                        upstreams[sender].connect(("127.0.0.1", game_port))
                    target, client = upstreams[sender], None
                else:
                    target, client = (
                        front,
                        next(a for a, s in upstreams.items() if s is sock),
                    )
                if random.random() >= loss:
                    due = time.monotonic() + delay * random.uniform(0.75, 1.25)
                    heapq.heappush(queue, (due, next(order), target, client, data))
            while queue and queue[0][0] <= time.monotonic():
                _, _, target, client, data = heapq.heappop(queue)
                try:
                    if client:
                        target.sendto(data, client)
                    else:
                        target.send(data)
                except ConnectionRefusedError:
                    pass
    for upstream in upstreams.values():
        upstream.close()


def python_checks() -> None:
    """Install the pinned check tools into .tools/python when their list changes, then run them.

    The tools run through the environment's own interpreter rather than their launcher scripts,
    which hard-code the path the environment was made at; a worktree's .tools links to another checkout's
    and the environment keeps working after that worktree is gone.
    """
    python = PYTHON_TOOLS / "bin" / "python"
    stamp = PYTHON_TOOLS / "requirements.txt"
    current = stamp.is_file() and stamp.read_text() == REQUIREMENTS.read_text()
    # A system Python upgrade leaves the environment's interpreter link dangling.
    if not current or not python.exists():
        print("Installing pinned Python check tools into .tools/python...")
        shutil.rmtree(PYTHON_TOOLS, ignore_errors=True)
        command([sys.executable, "-m", "venv", PYTHON_TOOLS.resolve()])
        command(
            [
                python,
                "-m",
                "pip",
                "install",
                "-q",
                "--disable-pip-version-check",
                "-r",
                REQUIREMENTS,
            ]
        )
        shutil.copyfile(REQUIREMENTS, stamp)
    command([python, "-m", "mypy"])
    command([python, "-m", "ruff", "check"])
    command([python, "-m", "ruff", "format", "--check"])


def default_port(port: int) -> list[str]:
    """The game flag that makes its servers take their ports from port on."""
    return ["--default-port", str(port)]


def test_simulation(env: dict[str, str], _port: int) -> None:
    run_godot(
        "test",
        [GODOT, "--headless", "--path", ROOT, "--", "--self-test"],
        env,
        idle=TEST_STAGE_IDLE,
        success_marker="SELF-TEST PASS",
    )


def test_ui(env: dict[str, str], port: int) -> None:
    run_godot(
        "ui-test",
        [GODOT, "--headless", "--path", ROOT, "--", "--ui-test", *default_port(port)],
        env,
        idle=TEST_STAGE_IDLE,
        success_marker="UI-TEST PASS",
    )


def test_network(env: dict[str, str], port: int) -> None:
    # The host and guest of the network check talk to each other, so both run at once.
    # The guest joins through a relay that adds lag and packet loss.
    stop = threading.Event()
    roles = {"host": ["host"], "guest": ["guest", "--port", str(port + LAG_OFFSET)]}
    with ThreadPoolExecutor() as pool:
        relay = pool.submit(lag_proxy, stop, port)
        checks = [
            pool.submit(
                run_godot,
                f"net-{role}",
                [
                    GODOT,
                    "--headless",
                    "--path",
                    ROOT,
                    "--",
                    "--net-check",
                    *args,
                    *default_port(port),
                ],
                env,
                idle=TEST_STAGE_IDLE,
                success_marker=f"NET-{role.upper()} PASS",
            )
            for role, args in roles.items()
        ]
        try:
            for check in checks:
                check.result()
        finally:
            stop.set()
            relay.result()


def test_server(env: dict[str, str], port: int) -> None:
    run_godot(
        "server-test",
        [
            GODOT,
            "--headless",
            "--path",
            ROOT,
            "--",
            "--server-check",
            *default_port(port),
        ],
        env,
        idle=TEST_STAGE_IDLE,
        success_marker="SERVER-TEST PASS",
    )


TEST_STAGES = {
    "sim": test_simulation,
    "ui": test_ui,
    "net": test_network,
    "server": test_server,
}


def test(env: dict[str, str], stage: str | None = None) -> None:
    """Run one test stage, or every stage in order, each stopped once it hangs."""
    started = time.monotonic()
    with check_ports() as port:
        for name, run in TEST_STAGES.items():
            if stage in {None, name}:
                run(env, port)
    print(
        f"Tests took {time.monotonic() - started:.0f}s (a stage stops after {TEST_STAGE_IDLE}s without output)"
    )


def fetch_templates(env: dict[str, str]) -> None:
    if (TEMPLATES / "linux_release.x86_64").is_file():
        return
    print("Downloading Godot Linux export templates into .tools/...")
    archive = TOOLS / "templates.tpz"
    download(
        f"{BASE_URL}/Godot_v{GODOT_VERSION}-stable_mono_export_templates.tpz", archive
    )
    TEMPLATES.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(archive) as zipped:
        for name in ("linux_release.x86_64", "linux_debug.x86_64", "version.txt"):
            (TEMPLATES / name).write_bytes(zipped.read(f"templates/{name}"))
    archive.unlink(missing_ok=True)


def package_linux(archive: Path) -> None:
    """Keep exported native extensions beside the executable in the portable bundle."""
    paths = [
        OUTPUT,
        OUTPUT.with_suffix(".pck"),
        BUILD / "data_ChopChopMeow_linuxbsd_x86_64",
        ROOT / "README.md",
        ROOT / "LICENSE",
        BUILD / "libterrain.linux.release.x86_64.so",
    ]
    with tarfile.open(archive, "w:gz") as bundle:
        for path in paths:
            bundle.add(path, arcname=f"ChopChopMeow/{path.name}")


def check_raw_save() -> None:
    """Fail when a check or step outside tests/SetupSteps.cs uses a world's raw save."""
    raw = re.compile(r"\b(?!Key\b)\w+\.S\b")
    files = [
        *ROOT.glob("tests/**/*.cs"),
        *ROOT.glob("src/*Checks.cs"),
        *ROOT.glob("src/*Steps.cs"),
    ]
    found = [
        f"{path.relative_to(ROOT)}:{number}: {line.strip()}"
        for path in sorted(files)
        if path.name != "SetupSteps.cs"
        for number, line in enumerate(path.read_text().splitlines(), 1)
        if raw.search(line)
    ]
    if found:
        raise SystemExit(
            "Raw save used outside tests/SetupSteps.cs:\n" + "\n".join(found)
        )


def run_check(env: dict[str, str]) -> None:
    """Verify the docs' code names, C# format and raw save use, then run every test."""
    command([sys.executable, ROOT / "tools" / "doc_names.py"])
    check_raw_save()
    command(
        ["dotnet", "format", ROOT / "ChopChopMeow.csproj", "--verify-no-changes"],
        env=env,
    )
    test(env)


def export_release(name: str, output: Path, env: dict[str, str]) -> None:
    """Export the optimized game to output: Godot's release template with Release C# and native libraries."""
    fetch_templates(env)
    print(
        f"Exporting the optimized release build to {output.relative_to(ROOT)}...",
        flush=True,
    )
    with build_lock():
        run_godot(
            name,
            [
                GODOT,
                "--headless",
                "--path",
                ROOT,
                "--export-release",
                "Linux/X11",
                output,
            ],
            env,
        )


def running_folders() -> set[Path]:
    """The folders holding the executables of this user's running processes."""
    folders = set()
    for process in Path("/proc").iterdir():
        try:
            folders.add(Path(os.readlink(process / "exe")).parent)
        except OSError:
            continue
    return folders


def export_play(env: dict[str, str]) -> Path:
    """Export the optimized game for this launch and return its executable.

    Each launch gets its own folder, since a running game and its server process keep using theirs.
    Folders of launches that ended are removed first.
    """
    busy = running_folders()
    for folder in PLAY_EXPORTS.glob("*"):
        if folder not in busy and not Path("/proc", folder.name).exists():
            # Another launch starting at the same time may be removing it too.
            shutil.rmtree(folder, ignore_errors=True)
    output = PLAY_EXPORTS / str(os.getpid()) / OUTPUT.name
    # A launch that ended can leave a folder under a process id this one now reuses.
    output.parent.mkdir(parents=True, exist_ok=True)
    export_release("play-export", output, env)
    return output


# Files that never go into the game: its docs, the launcher's tools and agent skills.
NOT_EXPORTED = re.compile(rb"\.md$|^(docs|tools|\.agents|\.claude|\.github)/")


def source_fingerprint() -> str:
    """A fingerprint of every file git tracks or would track here that goes into the game, by path, size and change time."""
    listed = subprocess.run(
        ["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
        cwd=ROOT,
        capture_output=True,
        check=True,
    ).stdout.split(b"\0")
    digest = hashlib.sha256()
    for name in sorted(
        name for name in listed if name and not NOT_EXPORTED.search(name)
    ):
        try:
            stat = (ROOT / os.fsdecode(name)).stat()
        except FileNotFoundError:
            continue
        digest.update(name + f"\0{stat.st_size}\0{stat.st_mtime_ns}\0".encode())
    return digest.hexdigest()[:16]


def export_record() -> tuple[Path, dict[str, str]]:
    """The export to record from, and the environment to run it in.

    An export of these exact sources is reused; otherwise the project is set up and exported again into a folder named by
    the sources' fingerprint, and folders of older exports that no recording is running from are removed.
    """
    fingerprint = source_fingerprint()
    output = RECORD_EXPORTS / fingerprint / OUTPUT.name
    if output.is_file():
        print(
            f"Reusing the export of unchanged sources {output.relative_to(ROOT)}",
            flush=True,
        )
        return output, dotnet_env()
    env = setup()
    busy = running_folders()
    for folder in RECORD_EXPORTS.glob("*"):
        if folder.name != fingerprint and folder not in busy:
            shutil.rmtree(folder, ignore_errors=True)
    staging = RECORD_EXPORTS / f"{fingerprint}.partial" / OUTPUT.name
    staging.parent.mkdir(parents=True, exist_ok=True)
    export_release("record-export", staging, env)
    # A finished export appears under its fingerprint all at once, so a run that fails halfway is never reused.
    shutil.rmtree(output.parent, ignore_errors=True)
    staging.parent.rename(output.parent)
    return output, env


def record_timeout(frames: int) -> int:
    """Allow time for slow rendering while still stopping a recording that hangs."""
    return max(RECORD_MIN_SECONDS, frames * RECORD_SECONDS_PER_FRAME)


def run_record(movie: Path, fps: int, game_args: list[str]) -> None:
    """Record the exported game to a movie at a fixed frame rate, with its sound, through Godot's Movie Maker.

    Each frame advances the window by exactly 1/fps seconds, however long it takes to draw, so recordings of the same flags
    match frame for frame when the world runs in the window, as with --showcase or --animation-review; a normal game's
    server runs on real time in its own process. The game's own flags end the run, such as --frames.
    """
    movie = movie if movie.is_absolute() else ROOT / movie
    if movie.suffix != ".avi":
        raise SystemExit(f"record writes an .avi movie, not {movie.name}")
    movie.parent.mkdir(parents=True, exist_ok=True)
    movie.unlink(missing_ok=True)
    game, env = export_record()
    # A native Wayland window draws about one frame a second; XWayland draws at full speed.
    env.pop("WAYLAND_DISPLAY", None)
    # Read the count for the timeout. Godot validates the forwarded arguments.
    frames = 0
    with suppress(IndexError, ValueError, OverflowError):
        frames = int(float(game_args[game_args.index("--frames") + 1]))
    run_godot(
        "record",
        [game, "--write-movie", movie, "--fixed-fps", str(fps), "--", *game_args],
        env,
        timeout=record_timeout(frames),
    )
    if not movie.is_file() or movie.stat().st_size == 0:
        raise SystemExit(
            f"record wrote no movie; see {(BUILD / 'record.log').relative_to(ROOT)}"
        )
    print(f"Recorded {movie} at {fps} frames a second")


def run_build(env: dict[str, str]) -> None:
    """Run every check, export the Linux build and smoke-test the extracted bundle."""
    run_check(env)
    export_release("export", OUTPUT, env)
    archive = BUILD / "ChopChopMeow-linux-x86_64.tar.gz"
    scratch = ROOT / "tmp"
    scratch.mkdir(exist_ok=True)
    with (
        build_lock(),
        tempfile.TemporaryDirectory(prefix="bundle-", dir=scratch) as folder,
    ):
        staging = Path(folder)
        candidate = staging / archive.name
        package_linux(candidate)
        # The launcher only extracts the bundle it just wrote in this private directory.
        with tarfile.open(candidate, "r:gz") as bundle:
            bundle.extractall(staging)
        game = staging / "ChopChopMeow"
        smoke_env = {
            "PATH": str(staging / "bin"),
            "TMPDIR": folder,
            "XDG_DATA_HOME": str(staging / "xdg-data"),
            "XDG_CONFIG_HOME": str(staging / "xdg-config"),
            "XDG_CACHE_HOME": str(staging / "xdg-cache"),
        }
        run_godot(
            "export-smoke",
            [game / OUTPUT.name, "--headless", "--", "--smoke-test"],
            smoke_env,
            timeout=120,
            success_marker="SMOKE-TEST PASS",
            cwd=game,
        )
        candidate.replace(archive)
    print(
        f"Built {OUTPUT.relative_to(ROOT)}\nPortable bundle: {archive.relative_to(ROOT)}"
    )


def run_icons(env: dict[str, str]) -> None:
    """Render the icons from their models, then re-import the project."""
    # Rendering needs a real window; the headless renderer draws nothing.
    run_godot(
        "icons",
        [GODOT, "--path", ROOT, "--", "--render-icons", ROOT / "assets/icons"],
        env,
        timeout=300,
        success_marker="ICONS RENDERED",
    )
    run_godot("import", [GODOT, "--headless", "--path", ROOT, "--import"], env)


def build_parser() -> argparse.ArgumentParser:
    """Describe the subcommands and their help text."""
    parser = argparse.ArgumentParser(
        prog="build.py",
        description=__doc__,
        formatter_class=argparse.RawDescriptionHelpFormatter,
    )
    commands = parser.add_subparsers(dest="action", metavar="command")
    helps = {
        "play": "Set up the local tools, export the optimized release build, then run "
        "it. Forward flags after --.",
        "editor": "Set up the project and open the Godot editor.",
        "setup": "Download tools if needed, compile C#, and import the project.",
        "check": "Check Python and C#, documentation code names and test save access, "
        "then run the simulation, UI, network and server tests.",
        "test": "Run the simulation, UI, network and server tests, or one stage.",
        "build": "Check, export, package and smoke-test the extracted Linux bundle.",
        "icons": "Render item and building icons from their models into assets/icons.",
        "record": "Record the optimized release export to an .avi movie at a fixed frame "
        "rate, reusing the last export while the sources are unchanged. Forward flags after "
        "--, such as --frames to end it.",
    }
    for name, text in helps.items():
        subparser = commands.add_parser(name, help=text, description=text)
        if name == "play":
            subparser.usage = "build.py play [-h] [-- GAME_ARGS ...]"
        if name == "test":
            subparser.add_argument("stage", nargs="?", choices=TEST_STAGES)
        if name == "record":
            subparser.usage = (
                "build.py record [-h] [--fps FPS] MOVIE.avi -- GAME_ARGS ..."
            )
            subparser.add_argument("movie", type=Path, help="the .avi movie to write")
            subparser.add_argument(
                "--fps",
                type=int,
                default=60,
                help="frames a second (default %(default)s)",
            )
    return parser


def main() -> int:
    argv = sys.argv[1:]
    # Everything after the first `--` belongs to the game, not to this launcher.
    split = argv.index("--") if "--" in argv else len(argv)
    own_args, game_args = argv[:split], argv[split + 1 :]
    parser = build_parser()
    args = parser.parse_args(own_args)
    if args.action is None:
        parser.print_help()
        return 2
    if game_args and args.action not in {"play", "record"}:
        parser.error(f"{args.action} does not take arguments after --")
    if args.action in {"check", "build"}:
        python_checks()
    if args.action == "record":
        if "--frames" not in game_args:
            parser.error("record needs --frames after -- to end the movie")
        run_record(args.movie, args.fps, game_args)
        return 0
    env = setup()
    match args.action:
        case "play":
            if XDG_DATA != SHARED_DATA:
                bring_player_files()
            game = export_play(env)
            print(
                f"Playing the optimized release export {game.relative_to(ROOT)}",
                flush=True,
            )
            # A server runs without a window, as the game starts its own (Game.RunServer).
            engine = ["--headless"] if "--server" in game_args else []
            forwarded = [*engine, "--", *game_args] if game_args else []
            # Relative paths in the game's flags start from the project folder, as Godot's --path made them.
            os.chdir(ROOT)
            os.execve(game, [str(game), *forwarded], env)
        case "editor":
            os.execve(GODOT, [str(GODOT), "--editor", "--path", str(ROOT)], env)
        case "setup":
            print("Ready. Run ./build.py play to launch the game.")
        case "check":
            run_check(env)
        case "test":
            test(env, args.stage)
        case "build":
            run_build(env)
        case "icons":
            run_icons(env)
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except KeyboardInterrupt:
        sys.exit(130)
