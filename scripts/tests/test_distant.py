"""distant.sh, avec un faux `docker` : ordre des etapes et etat de DEPLOY_PATH apres un echec."""

from __future__ import annotations

import shutil
import subprocess
import unittest

from support import DELIVERY, IMAGES, FakeBin, TemporaryDirectoryTestCase, bash, posix

FAKE_DOCKER = r'''
printf '%s\n' "$*" >> "$FAKE_LOG"
case "$1" in
  network) exit 0 ;;
  login) cat > /dev/null; exit 0 ;;
  inspect) service=${!#}; variable="FAKE_IMAGE_${service#cid-}"; variable=${variable^^}; printf '%s\n' "${!variable}"; exit 0 ;;
esac
case "$*" in
  *" run --rm --no-deps migrate"*) [[ "${FAKE_FAIL:-}" == migrate ]] && exit 1; exit 0 ;;
  *" up "*"--remove-orphans"*) [[ "${FAKE_FAIL:-}" == up ]] && exit 1; exit 0 ;;
  *" ps -q "*) echo "cid-${!#}" ;;
  *" exec -T postgres "*) { echo "-- sql"; cat; } >> "$FAKE_LOG" ;;
esac
exit 0
'''

OLD_ENV = "COMPOSE_PROJECT_NAME=dbd-recap-prod\nAPI_IMAGE=ancienne\n"
OLD_COMPOSE = "# version en service\n"


class DistantTests(TemporaryDirectoryTestCase):
    def setUp(self) -> None:
        super().setUp()
        self.work = self.tmp / "paquet"
        self.deploy = self.tmp / "deploy"
        self.log = self.tmp / "docker.log"
        (self.work / "scripts" / "delivery").mkdir(parents=True)
        for script in ("distant.sh", "roles.py"):
            shutil.copy(DELIVERY / script, self.work / "scripts" / "delivery" / script)
        for layer in ("compose.yaml", "compose.deploy.yaml"):
            (self.work / layer).write_text("# version livree\n", encoding="utf-8")
        self.new_env = (
            "COMPOSE_PROJECT_NAME=dbd-recap-prod\nPOSTGRES_USER=dbd_recap\nPOSTGRES_DB=dbd_recap\n"
            "POSTGRES_PASSWORD=owner_password_0000001\nAPI_DB_PASSWORD=api_password_000000001\n"
            "WORKER_DB_PASSWORD=worker_password_000001\nCADDY_DOMAINS=recap.exemple.fr\n"
            "COMPOSE_FILE=compose.yaml:compose.deploy.yaml\nCOMPOSE_PATH_SEPARATOR=:\n"
            + "".join(f"{service.upper()}_IMAGE={image}\n" for service, image in IMAGES.items())
            + "APPLICATION_VERSION=" + "0" * 40 + "\n")
        (self.work / ".env").write_text(self.new_env, encoding="utf-8", newline="\n")
        (self.work / "registry-token").write_text("jeton", encoding="utf-8")
        self.deploy.mkdir()
        (self.deploy / ".env").write_text(OLD_ENV, encoding="utf-8", newline="\n")
        (self.deploy / "compose.yaml").write_text(OLD_COMPOSE, encoding="utf-8", newline="\n")
        self.fake = FakeBin(self.tmp / "bin")
        self.fake.add("docker", FAKE_DOCKER)
        self.fake.add("flock", "exit 0")
        self.fake.add("curl", "exit 0")

    def deliver(self, fail: str = "") -> subprocess.CompletedProcess[str]:
        environment = self.fake.environment(FAKE_LOG=posix(self.log), FAKE_FAIL=fail,
                                            **{f"FAKE_IMAGE_{s.upper()}": i for s, i in IMAGES.items()})
        return subprocess.run(
            [bash(), posix(self.work / "scripts" / "delivery" / "distant.sh"), "prod",
             posix(self.deploy), posix(self.work), "ci"],
            env=environment, capture_output=True, text=True, encoding="utf-8", check=False)

    def calls(self) -> list[str]:
        return self.log.read_text(encoding="utf-8").splitlines()

    def index(self, fragment: str) -> int:
        return next(i for i, line in enumerate(self.calls()) if fragment in line)

    def assertHostUntouched(self) -> None:
        self.assertEqual(OLD_ENV, (self.deploy / ".env").read_text(encoding="utf-8"))
        self.assertEqual(OLD_COMPOSE, (self.deploy / "compose.yaml").read_text(encoding="utf-8"))

    def test_a_failed_migration_leaves_the_host_files_describing_what_runs(self) -> None:
        result = self.deliver(fail="migrate")
        self.assertNotEqual(0, result.returncode)
        self.assertHostUntouched()

    def test_pull_and_migrate_use_the_delivered_files(self) -> None:
        self.deliver(fail="migrate")
        for step in (" pull ", " run --rm --no-deps migrate"):
            line = self.calls()[self.index(step)]
            self.assertIn(f"--env-file {posix(self.work)}/.env", line)
            self.assertIn(f"-f {posix(self.work)}/compose.deploy.yaml", line)

    def test_owner_password_is_reset_before_migrate(self) -> None:
        self.deliver(fail="migrate")
        self.assertLess(self.index('ALTER ROLE "dbd_recap" WITH PASSWORD'), self.index(" run --rm --no-deps migrate"))

    def test_success_installs_the_delivery_then_activates_it_from_deploy_path(self) -> None:
        result = self.deliver()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(self.new_env, (self.deploy / ".env").read_text(encoding="utf-8"))
        activation = self.index("--remove-orphans")
        self.assertIn(f"--env-file {posix(self.deploy)}/.env", self.calls()[activation])
        for role in ("dbd_recap_api", "dbd_recap_worker"):
            self.assertLess(self.index(f"CREATE ROLE {role}"), activation)


if __name__ == "__main__":
    unittest.main()
