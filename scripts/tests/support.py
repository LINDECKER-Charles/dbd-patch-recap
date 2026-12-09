"""Outillage commun des tests de livraison : racine du depot, bash, faux binaires sur le PATH.

Lancer depuis la racine du depot : `python3 -m unittest discover -s scripts/tests -v`
(sous Windows : Git Bash et `python -X utf8`, pour que `bash` soit celui de Git et non WSL)."""

from __future__ import annotations

import json
import os
import shutil
import stat
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DELIVERY = ROOT / "scripts" / "delivery"
DESKTOP = ROOT / "scripts" / "desktop"
MOBILE = ROOT / "scripts" / "mobile"
FIXTURE = ROOT / ".github" / "fixtures" / "env.ci"
IMAGES = {
    service: f"ghcr.io/exemple/dbd-recap/{service}@sha256:" + "a" * 64
    for service in ("api", "worker", "web")
}


def posix(path: Path | str) -> str:
    return str(path).replace("\\", "/")


def bash() -> str:
    found = shutil.which("bash")
    if not found or "system32" in found.lower():
        raise unittest.SkipTest("bash de Git (ou Linux) introuvable : WSL ne voit pas les chemins Windows")
    return found


def dotenv(path: Path) -> dict[str, str]:
    values: dict[str, str] = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        if line and not line.startswith("#") and "=" in line:
            key, value = line.split("=", 1)
            values[key] = value
    return values


def isolated_environment(**extra: str) -> dict[str, str]:
    """Environnement du processus sans aucune cle qu'un dotenv pourrait aussi declarer : une
    variable du shell l'emporterait sur le fichier et fausserait la resolution."""
    shadowed = set(dotenv(FIXTURE)) | set(dotenv(ROOT / ".env.example"))
    environment = {
        key: value for key, value in os.environ.items()
        if key not in shadowed and not key.startswith("COMPOSE_") and not key.endswith("_IMAGE")
    }
    environment.update(extra)
    return environment


def resolve(env_file: Path, *files: str, **extra: str) -> dict:
    """Configuration Compose resolue, comme la livraison la calcule (jamais imprimee)."""
    command = ["docker", "compose", "--env-file", str(env_file)]
    for file in files:
        command += ["-f", file]
    command += ["--profile", "migrations", "config", "--format", "json"]
    result = subprocess.run(command, cwd=ROOT, env=isolated_environment(**extra), capture_output=True,
                            text=True, encoding="utf-8", check=False)
    if result.returncode != 0:
        raise AssertionError("docker compose config a echoue : " + result.stderr.strip().splitlines()[-1])
    return json.loads(result.stdout)


class FakeBin:
    """Dossier de faux executables places en tete du PATH ; `python3` pointe sur l'interpreteur
    courant (l'alias du Microsoft Store n'en est pas un)."""

    def __init__(self, directory: Path) -> None:
        self.directory = directory
        directory.mkdir(parents=True, exist_ok=True)
        self.add("python3", f'exec "{posix(sys.executable)}" -X utf8 "$@"')

    def add(self, name: str, body: str) -> None:
        path = self.directory / name
        path.write_text("#!/usr/bin/env bash\n" + body + "\n", encoding="utf-8", newline="\n")
        path.chmod(path.stat().st_mode | stat.S_IEXEC)

    def environment(self, **extra: str) -> dict[str, str]:
        environment = isolated_environment(**extra)
        environment["PATH"] = str(self.directory) + os.pathsep + os.environ["PATH"]
        return environment


class TemporaryDirectoryTestCase(unittest.TestCase):
    def setUp(self) -> None:
        handle = tempfile.TemporaryDirectory(prefix="dbd-recap-tests-")
        self.addCleanup(handle.cleanup)
        self.tmp = Path(handle.name)
