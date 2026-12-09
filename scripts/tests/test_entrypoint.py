"""docker/web/entrypoint.sh : /config.json ecrit au demarrage de l'image web."""

from __future__ import annotations

import json
import shutil
import subprocess
import unittest

from support import ROOT, FakeBin, TemporaryDirectoryTestCase, posix

SITE = "https://recap.exemple.fr"


class EntrypointTests(TemporaryDirectoryTestCase):
    def config(self, **environment: str) -> dict:
        shell = shutil.which("sh")
        if not shell or "system32" in shell.lower():
            raise unittest.SkipTest("sh POSIX introuvable")
        fake = FakeBin(self.tmp / "bin")
        # `exec nginx` : le faux nginx rend le fichier ecrit puis le retire de /tmp.
        fake.add("nginx", "cat /tmp/runtime/config.json && rm -rf /tmp/runtime")
        result = subprocess.run([shell, posix(ROOT / "docker" / "web" / "entrypoint.sh")],
                                env=fake.environment(**environment), capture_output=True, text=True,
                                encoding="utf-8", check=False)
        self.assertEqual(0, result.returncode, result.stderr)
        return json.loads(result.stdout)

    def test_api_is_called_on_the_same_origin_whatever_host_serves_the_site(self) -> None:
        # Une origine absolue serait bloquee par `connect-src 'self'` sous tout autre nom
        # (www, second domaine de CADDY_DOMAINS, 127.0.0.1 en local).
        config = self.config(PUBLIC_SITE_URL=SITE + "/", PUBLIC_SITE_ENVIRONMENT="production")
        self.assertEqual("", config["apiUrl"])
        self.assertEqual(SITE, config["siteUrl"])
        self.assertEqual("production", config["environment"])


if __name__ == "__main__":
    unittest.main()
