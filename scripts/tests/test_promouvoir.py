"""promouvoir.sh (job _promote) : quelle release livrer en prod, et jamais de retag ici."""

from __future__ import annotations

import subprocess
import unittest

from support import DELIVERY, FakeBin, TemporaryDirectoryTestCase, bash, posix

# `docker buildx imagetools inspect <image>:<marque> --format <gabarit>` : une marque absente
# echoue ; REV_<MARQUE> donne son commit, et son digest pour simplifier.
FAKE_DOCKER = r'''
printf '%s\n' "$*" >> "$FAKE_LOG"
[[ "$2" == imagetools && "$3" == inspect ]] || exit 0
tag=${4##*:}; variable="REV_${tag^^}"; revision=${!variable:-}
[[ -n "$revision" ]] || exit 1
if [[ "$6" == *Manifest* ]]; then
  echo "{\"digest\":\"sha256:$revision\"}"
else
  echo "{\"linux/amd64\":{\"config\":{\"Labels\":{\"org.opencontainers.image.revision\":\"$revision\"}}}}"
fi
'''
# `git diff --quiet <revision> HEAD -- ...` : identique seulement pour le commit MAIN.
FAKE_GIT = r'''
case "$1" in
  cat-file) exit 0 ;;
  diff) [[ "$3" == "$MAIN" ]] ;;
esac
'''


class PromouvoirTests(TemporaryDirectoryTestCase):
    def promote(self, **environment: str) -> tuple[int, dict[str, str]]:
        fake = FakeBin(self.tmp / "bin")
        fake.add("docker", FAKE_DOCKER)
        fake.add("git", FAKE_GIT)
        output = self.tmp / "output"
        output.write_text("", encoding="utf-8")
        result = subprocess.run(
            [bash(), posix(DELIVERY / "promouvoir.sh")],
            env=fake.environment(GITHUB_REPOSITORY_OWNER="Owner", GITHUB_OUTPUT=posix(output),
                                 FAKE_LOG=posix(self.tmp / "docker.log"), **environment),
            capture_output=True, text=True, encoding="utf-8", check=False)
        outputs = dict(line.split("=", 1) for line in output.read_text(encoding="utf-8").splitlines())
        return result.returncode, outputs

    def assertDelivers(self, outputs: dict[str, str], revision: str, deploy: str) -> None:
        self.assertEqual(revision, outputs["ref"])
        self.assertEqual(f"ghcr.io/owner/dbd-recap/api@sha256:{revision}", outputs["api"])
        self.assertEqual(deploy, outputs["deploy"])

    def test_new_staging_release_is_delivered_and_never_retagged_here(self) -> None:
        code, outputs = self.promote(REV_STAGING="b2", REV_PROD="a1", MAIN="b2")
        self.assertEqual(0, code)
        self.assertDelivers(outputs, "b2", "true")
        # :prod n'est pose qu'apres une livraison verte : un echec laisse le run suivant relivrer.
        self.assertNotIn("imagetools create", (self.tmp / "docker.log").read_text(encoding="utf-8"))

    def test_first_production_release(self) -> None:
        code, outputs = self.promote(REV_STAGING="b2", MAIN="b2")
        self.assertEqual(0, code)
        self.assertDelivers(outputs, "b2", "true")

    def test_nothing_to_deliver_when_prod_already_runs_it(self) -> None:
        code, outputs = self.promote(REV_STAGING="b2", REV_PROD="b2", MAIN="b2")
        self.assertEqual(0, code)
        self.assertDelivers(outputs, "b2", "false")

    def test_forced_delivery_redelivers_the_same_digests(self) -> None:
        code, outputs = self.promote(REV_STAGING="b2", REV_PROD="b2", MAIN="b2", FORCE="true")
        self.assertEqual(0, code)
        self.assertDelivers(outputs, "b2", "true")

    def test_forced_delivery_falls_back_to_prod_when_staging_is_ahead_of_main(self) -> None:
        code, outputs = self.promote(REV_STAGING="c3", REV_PROD="b2", MAIN="b2", FORCE="true")
        self.assertEqual(0, code)
        self.assertDelivers(outputs, "b2", "true")

    def test_content_never_validated_in_staging_is_refused(self) -> None:
        for environment in ({"REV_STAGING": "c3", "REV_PROD": "b2", "MAIN": "b2"},
                            {"REV_STAGING": "c3", "MAIN": "b2", "FORCE": "true"},
                            {"REV_STAGING": "c3", "REV_PROD": "a1", "MAIN": "b2", "FORCE": "true"}):
            with self.subTest(**environment):
                code, outputs = self.promote(**environment)
                self.assertNotEqual(0, code)
                self.assertNotIn("deploy", outputs)


if __name__ == "__main__":
    unittest.main()
