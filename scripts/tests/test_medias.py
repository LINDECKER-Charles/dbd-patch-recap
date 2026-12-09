"""media/ : une copie derivee pour chaque chemin que l'API peut emettre, aucune de trop, toutes sous Git LFS."""

from __future__ import annotations

import subprocess
import sys
import unittest

from support import ROOT

sys.path.insert(0, str(ROOT / "tools" / "catalog"))
import build_media  # noqa: E402

MEDIA = ROOT / "media"


class MediaTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.expected = {build_media.derived_name(path) for path in build_media.served_usages()}
        cls.present = {p.relative_to(MEDIA).as_posix() for p in MEDIA.rglob(f"*{build_media.SUFFIX}")}

    def test_every_served_path_has_its_derived_copy(self) -> None:
        missing = sorted(self.expected - self.present)
        self.assertFalse(missing, f"{len(missing)} visuel(s) a deriver (build_media.py), dont {missing[:5]}")

    def test_no_copy_outlives_its_path(self) -> None:
        orphans = sorted(self.present - self.expected)
        self.assertFalse(orphans, f"{len(orphans)} copie(s) sans chemin (build_media.py), dont {orphans[:5]}")

    def test_copies_are_stored_in_git_lfs(self) -> None:
        sample = sorted(self.present)[:: max(1, len(self.present) // 50)]
        # Octets bruts : en mode texte, Windows ajouterait un \r a chaque chemin lu par git.
        result = subprocess.run(
            ["git", "check-attr", "filter", "--stdin"],
            cwd=ROOT,
            input="\n".join(f"media/{name}" for name in sample).encode(),
            capture_output=True,
            check=True,
        )
        lines = result.stdout.decode().splitlines()
        outside = [line for line in lines if not line.endswith(": filter: lfs")]
        if len(lines) != len(sample) or outside:
            self.fail(f"hors Git LFS : {outside[:5]}")


if __name__ == "__main__":
    unittest.main()
