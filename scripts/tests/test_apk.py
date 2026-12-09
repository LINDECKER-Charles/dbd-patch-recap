"""apk.py : configuration publique du canal, identite de l'APK, signature hors du depot."""

from __future__ import annotations

import argparse
import base64
import importlib.util
import json
import os
import subprocess
import sys
from pathlib import Path
from types import ModuleType
from unittest import mock

from support import MOBILE, ROOT, TemporaryDirectoryTestCase

KEYSTORE = b"\x30\x82keystore-pkcs12-factice"
STORE_PASSWORD = "mot_de_passe_du_keystore"
KEY_PASSWORD = "mot_de_passe_de_la_cle"


def dotenv(**overrides: str) -> str:
    values = {"PUBLIC_SITE_URL": "https://test.exemple.fr", "PUBLIC_SITE_ENVIRONMENT": "staging",
              "POSTGRES_PASSWORD": "secret_qui_ne_sort_jamais",
              "CORS_ORIGINS": "https://localhost,capacitor://localhost,https://tauri.localhost",
              **overrides}
    return "".join(f"{key}={value}\n" for key, value in values.items() if value is not None)


def signing_dotenv(**overrides: str) -> str:
    values = {"ANDROID_KEYSTORE_BASE64": base64.b64encode(KEYSTORE).decode("ascii"),
              "ANDROID_KEYSTORE_PASSWORD": STORE_PASSWORD, "ANDROID_KEY_ALIAS": "dbd-recap-staging",
              "ANDROID_KEY_PASSWORD": KEY_PASSWORD, **overrides}
    return "".join(f"{key}={value}\n" for key, value in values.items() if value is not None)


def load_apk() -> ModuleType:
    """Import direct : aapt, zipalign et apksigner se remplacent par un executeur injecte."""
    spec = importlib.util.spec_from_file_location("apk", MOBILE / "apk.py")
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    return module


class ApkTestCase(TemporaryDirectoryTestCase):
    def run_apk(self, *args: str, env_file: str | None = None,
                signing: str | None = "true") -> subprocess.CompletedProcess[str]:
        environment = {key: value for key, value in os.environ.items()
                       if key not in ("ENV_FILE", "GITHUB_OUTPUT", "SIGNING_CONFIGURED")}
        environment["GITHUB_OUTPUT"] = str(self.tmp / "outputs")
        if env_file is not None:
            environment["ENV_FILE"] = env_file
        if signing is not None:
            environment["SIGNING_CONFIGURED"] = signing
        return subprocess.run([sys.executable, "-X", "utf8", str(MOBILE / "apk.py"), *args],
                              cwd=ROOT, env=environment, capture_output=True, text=True, encoding="utf-8",
                              check=False)

    def outputs(self) -> dict[str, str]:
        path = self.tmp / "outputs"
        if not path.exists():
            return {}
        return dict(line.split("=", 1) for line in path.read_text(encoding="utf-8").splitlines())

    def package(self, version: str = "0.4.2") -> Path:
        path = self.tmp / "package.json"
        path.write_text(json.dumps({"name": "dbd-recap-front", "version": version}), encoding="utf-8")
        return path

    def build_tools(self, *names: str) -> Path:
        """Faux build-tools : seuls les noms comptent, l'executeur est injecte."""
        directory = self.tmp / "build-tools"
        directory.mkdir(exist_ok=True)
        for name in names:
            (directory / name).write_text("", encoding="utf-8")
        return directory


class PrepareTests(ApkTestCase):
    def prepare(self, version: str = "0.4.2", signing: str | None = "true", **overrides: str):
        return self.run_apk("preparer", "--channel", "staging", "--build", "183",
                            "--package", str(self.package(version)), "--output", str(self.tmp / "config"),
                            env_file=dotenv(**overrides), signing=signing)

    def test_staging_gets_its_package_version_and_site_origin(self) -> None:
        result = self.prepare()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual({"enabled": "true", "version-name": "0.4.2", "version-code": "183",
                          "application-id": "com.lindecker.deadbydaylightrecap.staging", "tag": "apk-staging",
                          "asset": "dbd-patch-recap-staging.apk", "site": "https://test.exemple.fr"},
                         self.outputs())
        environment = (self.tmp / "config" / "environment.mobile.ts").read_text(encoding="utf-8")
        self.assertIn('"apiUrl": "https://test.exemple.fr"', environment)
        self.assertIn('"siteUrl": "https://test.exemple.fr"', environment)
        self.assertIn('"environment": "staging"', environment)
        self.assertIn('"umamiWebsiteId": ""', environment)
        self.assertIn("satisfies AppEnvironment;", environment)
        self.assertNotIn("10.0.2.2", environment)

    def test_no_signing_key_means_no_apk(self) -> None:
        for signing in ("false", "", None):
            with self.subTest(signing=signing):
                (self.tmp / "outputs").unlink(missing_ok=True)
                result = self.prepare(signing=signing)
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertIn("::notice::", result.stdout)
                self.assertEqual({"enabled": "false"}, self.outputs())
                self.assertFalse((self.tmp / "config").exists())

    def test_secrets_never_leave_the_dotenv(self) -> None:
        result = self.prepare()
        self.assertEqual(0, result.returncode, result.stderr)
        produced = "".join(path.read_text(encoding="utf-8") for path in (self.tmp / "config").iterdir())
        for text in (produced, result.stdout, result.stderr, json.dumps(self.outputs())):
            self.assertNotIn("secret_qui_ne_sort_jamais", text)

    def test_the_dotenv_of_another_channel_is_refused(self) -> None:
        result = self.prepare(PUBLIC_SITE_ENVIRONMENT="production")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("canal staging", result.stderr)

    def test_site_must_be_a_plain_https_origin(self) -> None:
        for url in ("http://test.exemple.fr", "https://test.exemple.fr/app", "https://user@test.exemple.fr", ""):
            with self.subTest(url=url):
                result = self.prepare(PUBLIC_SITE_URL=url)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("PUBLIC_SITE_URL", result.stderr)

    def test_the_api_must_admit_the_capacitor_origin(self) -> None:
        result = self.prepare(CORS_ORIGINS="capacitor://localhost,https://tauri.localhost")
        self.assertEqual(1, result.returncode)
        self.assertIn("https://localhost", result.stderr)
        self.assertEqual(0, self.prepare(CORS_ORIGINS="").returncode, "liste vide = origines par defaut")

    def test_package_version_must_be_a_plain_release(self) -> None:
        for version in ("0.4", "0.4.2-beta.1", "0.4.2+7"):
            with self.subTest(version=version):
                result = self.prepare(version=version)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("X.Y.Z", result.stderr)

    def test_missing_dotenv_is_an_error(self) -> None:
        result = self.run_apk("preparer", "--channel", "staging", "--build", "1",
                              "--output", str(self.tmp / "config"), env_file="")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("ENV_FILE", result.stderr)

    def test_only_the_staging_channel_exists(self) -> None:
        result = self.run_apk("preparer", "--channel", "production", "--build", "1",
                              "--output", str(self.tmp / "config"), env_file=dotenv())
        self.assertNotEqual(0, result.returncode)
        self.assertFalse((self.tmp / "config").exists())

    def test_versioned_front_package_is_accepted(self) -> None:
        result = self.run_apk("preparer", "--channel", "staging", "--build", "9",
                              "--output", str(self.tmp / "config"), env_file=dotenv())
        self.assertEqual(0, result.returncode, result.stderr)


class VerifyTests(ApkTestCase):
    def setUp(self) -> None:
        super().setUp()
        self.apk = load_apk()
        self.calls: list[list[str]] = []

    def verify(self, badging: str, returncode: int = 0, build: int = 183) -> None:
        def run(command: list[str], **_: object) -> subprocess.CompletedProcess:
            self.calls.append(command)
            return subprocess.CompletedProcess(command, returncode, stdout=badging, stderr="")

        args = argparse.Namespace(channel="staging", build=build, package=self.package(),
                                  build_tools=self.build_tools("aapt.exe"), apk=Path("app-release-unsigned.apk"))
        self.apk.verify(args, run=run)

    @staticmethod
    def badging(name: str = "com.lindecker.deadbydaylightrecap.staging", code: str = "183",
                version: str = "0.4.2", extra: str = "") -> str:
        return (f"package: name='{name}' versionCode='{code}' versionName='{version}' "
                "platformBuildVersionName='16'\nsdkVersion:'24'\napplication-label:'DBD Patch Recap Staging'\n"
                + extra)

    def test_the_staging_release_apk_is_accepted(self) -> None:
        self.verify(self.badging())
        (command,) = self.calls
        self.assertEqual([str(self.tmp / "build-tools" / "aapt.exe"), "dump", "badging",
                          "app-release-unsigned.apk"], command)

    def test_a_foreign_identity_is_refused(self) -> None:
        for badging in (self.badging(name="com.lindecker.deadbydaylightrecap"), self.badging(code="182"),
                        self.badging(version="0.4.1"), "rien de lisible\n"):
            with self.subTest(badging=badging), self.assertRaises(self.apk.MobileError):
                self.verify(badging)

    def test_a_debuggable_apk_is_refused(self) -> None:
        with self.assertRaisesRegex(self.apk.MobileError, "debuggable"):
            self.verify(self.badging(extra="application-debuggable\n"))

    def test_a_failed_badging_stops_the_delivery(self) -> None:
        with self.assertRaisesRegex(self.apk.MobileError, "code 1"):
            self.verify("", returncode=1)

    def test_missing_build_tools_are_named(self) -> None:
        args = argparse.Namespace(channel="staging", build=1, package=self.package(),
                                  build_tools=self.tmp / "vide", apk=Path("x.apk"))
        with self.assertRaisesRegex(self.apk.MobileError, "aapt introuvable"):
            self.apk.verify(args, run=lambda *a, **k: None)


class SignTests(ApkTestCase):
    def setUp(self) -> None:
        super().setUp()
        self.apk = load_apk()
        self.calls: list[tuple[list[str], dict[str, str]]] = []
        self.keystores: list[bytes] = []
        self.args = argparse.Namespace(build_tools=self.build_tools("zipalign", "apksigner"),
                                       unsigned=Path("unsigned/app-release-unsigned.apk"),
                                       output=self.tmp / "release" / "dbd-patch-recap-staging.apk")

    def runner(self, failing: str | None = None):
        def run(command: list[str], *, env: dict[str, str], check: bool) -> subprocess.CompletedProcess:
            self.calls.append((command, env))
            if "--ks" in command:
                self.keystores.append(Path(command[command.index("--ks") + 1]).read_bytes())
            failed = failing is not None and failing in command
            return subprocess.CompletedProcess(command, 1 if failed else 0)
        return run

    def sign(self, signing_env_file: str, failing: str | None = None) -> None:
        environment = {"SIGNING_ENV_FILE": signing_env_file, "ANDROID_KEY_ALIAS": "alias_du_poste"}
        with mock.patch.dict(os.environ, environment):
            self.apk.sign(self.args, run=self.runner(failing))

    def keystore_path(self) -> Path:
        signing = next(command for command, _ in self.calls if "sign" in command)
        return Path(signing[signing.index("--ks") + 1])

    def test_the_apk_is_aligned_signed_and_checked(self) -> None:
        self.sign(signing_dotenv())
        tools = self.tmp / "build-tools"
        commands = [command for command, _ in self.calls]
        self.assertEqual([str(tools / "zipalign"), "-P", "16", "-f", "4", str(self.args.unsigned)], commands[0][:6])
        self.assertEqual([str(tools / "apksigner"), "sign"], commands[1][:2])
        self.assertIn("--ks-key-alias", commands[1])
        self.assertEqual("dbd-recap-staging", commands[1][commands[1].index("--ks-key-alias") + 1])
        self.assertEqual(str(self.args.output), commands[1][commands[1].index("--out") + 1])
        self.assertEqual([str(tools / "zipalign"), "-c", "-P", "16", "4", str(self.args.output)], commands[2])
        self.assertEqual([str(tools / "apksigner"), "verify", "--print-certs", str(self.args.output)], commands[3])
        self.assertEqual([KEYSTORE], self.keystores)

    def test_passwords_reach_only_apksigner_through_its_environment(self) -> None:
        self.sign(signing_dotenv())
        for command, env in self.calls:
            self.assertNotIn(STORE_PASSWORD, " ".join(command))
            self.assertNotIn(KEY_PASSWORD, " ".join(command))
            self.assertNotIn("SIGNING_ENV_FILE", env)
            self.assertNotIn("ANDROID_KEY_ALIAS", env)
            signs = "sign" in command
            self.assertEqual(signs, env.get("APK_STORE_PASSWORD") == STORE_PASSWORD, command)
            self.assertEqual(signs, env.get("APK_KEY_PASSWORD") == KEY_PASSWORD, command)

    def test_the_keystore_never_outlives_the_signature(self) -> None:
        self.sign(signing_dotenv())
        keystore = self.keystore_path()
        self.assertFalse(keystore.exists())
        self.assertFalse(keystore.parent.exists())
        self.assertNotIn(ROOT, keystore.parents)

    def test_a_failed_step_stops_the_delivery_and_removes_the_keystore(self) -> None:
        for failing in ("sign", "verify", "-c"):
            with self.subTest(failing=failing):
                self.calls.clear()
                with self.assertRaisesRegex(self.apk.MobileError, "code 1"):
                    self.sign(signing_dotenv(), failing=failing)
                self.assertFalse(self.keystore_path().exists())

    def test_an_incomplete_signing_dotenv_is_refused_before_any_tool(self) -> None:
        for key in ("ANDROID_KEYSTORE_BASE64", "ANDROID_KEYSTORE_PASSWORD", "ANDROID_KEY_ALIAS",
                    "ANDROID_KEY_PASSWORD"):
            with self.subTest(key=key), self.assertRaisesRegex(self.apk.MobileError, key):
                self.sign(signing_dotenv(**{key: ""}))
        with self.assertRaisesRegex(self.apk.MobileError, "SIGNING_ENV_FILE"):
            self.sign("")
        self.assertEqual([], self.calls)

    def test_a_keystore_that_is_not_base64_is_refused(self) -> None:
        with self.assertRaisesRegex(self.apk.MobileError, "base64"):
            self.sign(signing_dotenv(ANDROID_KEYSTORE_BASE64="pas du base64 !"))
        self.assertEqual([], self.calls)
