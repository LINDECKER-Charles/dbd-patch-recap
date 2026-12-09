"""verifier_compose.py : chaque combinaison servie passe, chaque configuration mutee est refusee."""

from __future__ import annotations

import contextlib
import copy
import io
import json
import sys
import unittest

from support import DELIVERY, FIXTURE, IMAGES, ROOT, TemporaryDirectoryTestCase, dotenv, resolve

sys.path.insert(0, str(DELIVERY))
import verifier_compose  # noqa: E402

DEPLOY = ("compose.yaml", "compose.deploy.yaml")
PROD = "dbd-recap-prod"
OWNER_PASSWORD = dotenv(FIXTURE)["POSTGRES_PASSWORD"]


class VerifierComposeTests(TemporaryDirectoryTestCase):
    _cache: dict[tuple[str, ...], dict] = {}

    def served(self, *layers: str, project: str = PROD) -> dict:
        key = (project, *layers)
        if key not in self._cache:
            extra = {"COMPOSE_PROJECT_NAME": project} if project != PROD else {}
            extra.update({f"{service.upper()}_IMAGE": image for service, image in IMAGES.items()})
            # Pose par la livraison selon la cible (livrer.sh), jamais par le dotenv servi.
            extra["STACK_SUBNET"] = "10.233.2.0/24" if project == PROD else "10.233.1.0/24"
            self._cache[key] = resolve(FIXTURE, *DEPLOY, *layers, **extra)
        return copy.deepcopy(self._cache[key])

    def refusal(self, config: dict, project: str = PROD) -> str | None:
        """Message de refus, ou None si la configuration passe."""
        path = self.tmp / "resolved.json"
        path.write_text(json.dumps(config), encoding="utf-8")
        stderr = io.StringIO()
        with contextlib.redirect_stderr(stderr):
            try:
                verifier_compose.main(str(path), project, IMAGES["api"], IMAGES["worker"], IMAGES["web"])
            except SystemExit as exit_:
                self.assertNotEqual(exit_.code, 0)
                return stderr.getvalue()
        return None

    def assertRefused(self, config: dict, *fragments: str) -> None:
        message = self.refusal(config)
        self.assertIsNotNone(message, "configuration acceptee a tort")
        for fragment in fragments:
            self.assertIn(fragment, message)
        self.assertNotIn(OWNER_PASSWORD, message, "un refus ne doit jamais imprimer de valeur")

    def test_every_served_layer_set_passes(self) -> None:
        combinations = [
            ((), "dbd-recap-staging"),
            ((), PROD),
            (("compose.umami.yaml",), PROD),
            (("compose.sauvegarde.yaml",), PROD),
            (("compose.umami.yaml", "compose.sauvegarde.yaml", "compose.cloudflare.yaml"), PROD),
            (("compose.metriques.yaml",), PROD),
        ]
        for layers, project in combinations:
            with self.subTest(layers=layers, project=project):
                self.assertIsNone(self.refusal(self.served(*layers, project=project), project))

    def test_development_stack_is_refused_as_a_served_stack(self) -> None:
        config = resolve(ROOT / ".env.example", "compose.yaml", "compose.override.yaml")
        # Images de dev : le refus doit venir des ports publies, pas du digest.
        for service, image in IMAGES.items():
            config["services"][service]["image"] = image
        config["services"]["migrate"]["image"] = IMAGES["api"]
        self.assertIsNotNone(self.refusal(config, "dbd-recap"))

    def test_private_network_needs_a_fixed_subnet_outside_docker_pools(self) -> None:
        for subnets in ([], ["172.18.0.0/16"], ["192.168.64.0/20"], ["10.233.1.0/24", "10.233.2.0/24"], ["?"]):
            with self.subTest(subnets=subnets):
                config = self.served()
                config["networks"]["default"]["ipam"] = {"config": [{"subnet": s} for s in subnets]}
                self.assertRefused(config, "STACK_SUBNET")

    def test_served_stack_emits_the_visuals_baked_in_the_web_image(self) -> None:
        for value in ("false", None):
            with self.subTest(value=value):
                config = self.served()
                environment = config["services"]["api"]["environment"]
                if value is None:
                    environment.pop("Media__Enabled", None)
                else:
                    environment["Media__Enabled"] = value
                self.assertRefused(config, "Media__Enabled")

    def test_owner_password_value_anywhere_in_the_api_environment_is_refused(self) -> None:
        config = self.served()
        config["services"]["api"]["environment"]["Owner__Secret"] = OWNER_PASSWORD
        self.assertRefused(config, "api")

    def test_worker_connects_under_its_own_role(self) -> None:
        connection = self.served()["services"]["worker"]["environment"]["ConnectionStrings__Default"]
        self.assertIn("Username=dbd_recap_worker;", connection)
        self.assertNotIn(OWNER_PASSWORD, connection)

    def test_worker_with_the_owner_connection_is_refused(self) -> None:
        config = self.served()
        config["services"]["worker"]["environment"]["ConnectionStrings__Default"] = \
            config["services"]["migrate"]["environment"]["ConnectionStrings__Default"]
        self.assertRefused(config, "worker")

    def test_a_pool_without_bound_or_above_the_role_limit_is_refused(self) -> None:
        for service in ("api", "worker"):
            environment = self.served()["services"][service]["environment"]
            connection = environment["ConnectionStrings__Default"]
            self.assertRegex(connection, r";Maximum Pool Size=\d+")
            for mutated in (connection.split(";Maximum Pool Size=")[0], connection.split(";Maximum Pool Size=")[0] + ";Maximum Pool Size=100"):
                with self.subTest(service=service, connection=mutated.rsplit(";", 1)[-1]):
                    config = self.served()
                    config["services"][service]["environment"]["ConnectionStrings__Default"] = mutated
                    self.assertRefused(config, service, "Maximum Pool Size")

    def test_cloudflare_client_ip_goes_with_the_origin_guard_and_only_with_it(self) -> None:
        guarded = self.served("compose.cloudflare.yaml")
        self.assertEqual("true", str(guarded["services"]["api"]["environment"].get("ForwardedHeaders__CloudflareClientIp")).lower())
        self.assertIsNone(self.refusal(guarded))

        del guarded["services"]["api"]["environment"]["ForwardedHeaders__CloudflareClientIp"]
        self.assertRefused(guarded, "CF-Connecting-IP")

        unguarded = self.served()
        unguarded["services"]["api"]["environment"]["ForwardedHeaders__CloudflareClientIp"] = "true"
        self.assertRefused(unguarded, "CF-Connecting-IP")


if __name__ == "__main__":
    unittest.main()
