"""livrer.sh : ce qui doit etre refuse l'est sur le runner, avant le premier SSH."""

from __future__ import annotations

import subprocess
import unittest

from support import FIXTURE, IMAGES, ROOT, FakeBin, TemporaryDirectoryTestCase, bash, dotenv


class LivrerTests(TemporaryDirectoryTestCase):
    def setUp(self) -> None:
        super().setUp()
        self.log = self.tmp / "ssh.log"
        self.fake = FakeBin(self.tmp / "bin")
        # Aucun hote n'est jamais joint : le premier SSH note son passage et echoue.
        self.fake.add("ssh", f'echo ssh >> "{self.log.as_posix()}"; exit 97')

    def deliver(self, **overrides: str | None) -> subprocess.CompletedProcess[str]:
        values = dotenv(FIXTURE)
        for key, value in overrides.items():
            if value is None:
                values.pop(key, None)
            else:
                values[key] = value
        environment = self.fake.environment(
            TARGET="prod", SSH_HOST="vps.exemple.fr", DEPLOY_PATH="/opt/dbd-recap-prod",
            ENV_FILE="".join(f"{key}={value}\n" for key, value in values.items()),
            API_IMAGE=IMAGES["api"], WORKER_IMAGE=IMAGES["worker"], WEB_IMAGE=IMAGES["web"],
            APPLICATION_VERSION="0" * 40, REGISTRY_USER="ci", REGISTRY_TOKEN="jeton-factice")
        return subprocess.run([bash(), "scripts/delivery/livrer.sh"], cwd=ROOT, env=environment,
                              capture_output=True, text=True, encoding="utf-8", check=False)

    def reached_host(self) -> bool:
        return self.log.exists()

    def assertRefusedBeforeSsh(self, result: subprocess.CompletedProcess[str], key: str) -> None:
        self.assertNotEqual(0, result.returncode)
        self.assertIn(key, result.stderr)
        self.assertFalse(self.reached_host())

    def test_complete_prod_dotenv_reaches_the_host(self) -> None:
        result = self.deliver()
        self.assertTrue(self.reached_host(), result.stderr)

    def test_stack_subnet_belongs_to_the_delivery_not_to_the_dotenv(self) -> None:
        # Une valeur du dotenv servi est retiree puis reposee : une plage de Docker ne passe pas.
        result = self.deliver(STACK_SUBNET="172.18.0.0/16")
        self.assertTrue(self.reached_host(), result.stderr)

    def test_metrics_layer_is_refused_while_the_api_serves_no_metrics(self) -> None:
        self.assertRefusedBeforeSsh(self.deliver(METRICS_ENABLED="true"), "METRICS_ENABLED")

    def test_worker_password_is_required(self) -> None:
        self.assertRefusedBeforeSsh(self.deliver(WORKER_DB_PASSWORD=None), "WORKER_DB_PASSWORD")

    def test_worker_password_differs_from_the_other_roles(self) -> None:
        values = dotenv(FIXTURE)
        for other in ("POSTGRES_PASSWORD", "API_DB_PASSWORD"):
            with self.subTest(other=other):
                self.assertRefusedBeforeSsh(self.deliver(WORKER_DB_PASSWORD=values[other]), "WORKER_DB_PASSWORD")


    def test_published_local_password_is_never_delivered(self) -> None:
        published = dotenv(ROOT / ".env.example")["POSTGRES_PASSWORD"]
        for key in ("POSTGRES_PASSWORD", "API_DB_PASSWORD", "WORKER_DB_PASSWORD", "BACKUP_ROLE_PASSWORD"):
            with self.subTest(key=key):
                self.assertRefusedBeforeSsh(self.deliver(**{key: published}), key)

if __name__ == "__main__":
    unittest.main()
