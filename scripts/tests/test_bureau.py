"""bureau.py : configuration publique d'un canal, signataire isole, manifeste de mise a jour."""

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

from support import DESKTOP, ROOT, TemporaryDirectoryTestCase

REPOSITORY = "exemple/dbd-auto-recap-patch"
KEY_ID = bytes.fromhex("0123456789abcdef")
OTHER_KEY_ID = bytes.fromhex("fedcba9876543210")


def b64(data: bytes) -> str:
    return base64.b64encode(data).decode("ascii")


def public_key(key_id: bytes = KEY_ID) -> str:
    """Forme de `tauri signer generate` : base64 d'un fichier de cle publique minisign."""
    text = f"untrusted comment: minisign public key: {key_id.hex().upper()}\n{b64(b'Ed' + key_id + bytes(32))}\n"
    return b64(text.encode("utf-8"))


def signature(version: str | None, key_id: bytes = KEY_ID) -> str:
    """Forme de `tauri signer sign` : base64 d'un fichier de signature minisign."""
    trusted = "timestamp:1765000000\tfile:installer.exe" + (f"\tversion:{version}" if version else "")
    text = (f"untrusted comment: signature from tauri secret key\n{b64(b'ED' + key_id + bytes(64))}\n"
            f"trusted comment: {trusted}\n{b64(bytes(64))}\n")
    return b64(text.encode("utf-8"))


def dotenv(**overrides: str) -> str:
    values = {"PUBLIC_SITE_URL": "https://test.exemple.fr", "PUBLIC_SITE_ENVIRONMENT": "staging",
              "POSTGRES_PASSWORD": "secret_qui_ne_sort_jamais", "DESKTOP_UPDATER_PUBKEY": public_key(),
              "CORS_ORIGINS": "https://localhost,capacitor://localhost,https://tauri.localhost",
              **overrides}
    return "".join(f"{key}={value}\n" for key, value in values.items() if value is not None)


class BureauTestCase(TemporaryDirectoryTestCase):
    def run_bureau(self, *args: str, env_file: str | None = None) -> subprocess.CompletedProcess[str]:
        environment = {key: value for key, value in os.environ.items() if key not in ("ENV_FILE", "GITHUB_OUTPUT")}
        environment["GITHUB_OUTPUT"] = str(self.tmp / "outputs")
        if env_file is not None:
            environment["ENV_FILE"] = env_file
        return subprocess.run([sys.executable, "-X", "utf8", str(DESKTOP / "bureau.py"), *args],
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


class PrepareTests(BureauTestCase):
    def prepare(self, channel: str = "staging", version: str = "0.4.2", **overrides: str):
        return self.run_bureau("preparer", "--channel", channel, "--build", "183", "--repository", REPOSITORY,
                               "--package", str(self.package(version)), "--output", str(self.tmp / "config"),
                               env_file=dotenv(**overrides))

    def release_config(self) -> dict:
        return json.loads((self.tmp / "config" / "tauri.release.conf.json").read_text(encoding="utf-8"))

    def test_staging_gets_its_own_identity_origin_and_rolling_channel(self) -> None:
        result = self.prepare()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual({"enabled": "true", "version": "0.4.2+183", "release": "0.4.2",
                          "tag": "desktop-staging", "asset": "dbd-patch-recap-staging-windows-x64-setup.exe"},
                         self.outputs())
        config = self.release_config()
        self.assertEqual("com.lindecker.deadbydaylight-recap.staging", config["identifier"])
        self.assertEqual("DBD Patch Recap Staging", config["productName"])
        self.assertEqual("0.4.2+183", config["version"])
        csp = config["app"]["security"]["csp"]
        self.assertTrue(csp["connect-src"].endswith(" https://test.exemple.fr"))
        self.assertTrue(csp["img-src"].endswith(" https://test.exemple.fr"))
        self.assertNotIn("localhost:4310", json.dumps(config))
        updater = config["plugins"]["updater"]
        self.assertEqual([f"https://github.com/{REPOSITORY}/releases/download/desktop-staging/latest.json"],
                         updater["endpoints"])
        self.assertEqual(public_key(), updater["pubkey"])
        self.assertTrue(updater["requireSignedVersion"])
        self.assertFalse(config["bundle"]["createUpdaterArtifacts"])

        environment = (self.tmp / "config" / "environment.desktop.ts").read_text(encoding="utf-8")
        self.assertIn('"apiUrl": "https://test.exemple.fr"', environment)
        self.assertIn('"environment": "staging"', environment)
        self.assertIn('"umamiWebsiteId": ""', environment)
        self.assertIn("satisfies AppEnvironment;", environment)

    def test_production_publishes_an_immutable_versioned_release(self) -> None:
        result = self.prepare("production", PUBLIC_SITE_URL="https://dbd.exemple.fr/",
                              PUBLIC_SITE_ENVIRONMENT="production")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("v0.4.2", self.outputs()["tag"])
        self.assertEqual("dbd-patch-recap-0.4.2-windows-x64-setup.exe", self.outputs()["asset"])
        config = self.release_config()
        self.assertEqual("com.lindecker.deadbydaylight-recap", config["identifier"])
        self.assertEqual([f"https://github.com/{REPOSITORY}/releases/latest/download/latest.json"],
                         config["plugins"]["updater"]["endpoints"])
        self.assertTrue(config["app"]["security"]["csp"]["connect-src"].endswith(" https://dbd.exemple.fr"))

    def test_no_public_key_means_no_desktop_delivery(self) -> None:
        result = self.prepare(DESKTOP_UPDATER_PUBKEY="")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual({"enabled": "false"}, self.outputs())
        self.assertFalse((self.tmp / "config").exists())

    def test_secrets_never_leave_the_dotenv(self) -> None:
        result = self.prepare()
        self.assertEqual(0, result.returncode, result.stderr)
        produced = "".join(path.read_text(encoding="utf-8") for path in (self.tmp / "config").iterdir())
        for text in (produced, result.stdout, result.stderr, json.dumps(self.outputs())):
            self.assertNotIn("secret_qui_ne_sort_jamais", text)

    def test_the_dotenv_of_another_channel_is_refused(self) -> None:
        result = self.prepare("production")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("canal production", result.stderr)

    def test_site_must_be_a_plain_https_origin(self) -> None:
        for url in ("http://test.exemple.fr", "https://test.exemple.fr/app", "https://user@test.exemple.fr",
                    "https://test.exemple.fr?x=1", "https://test.exemple.fr\"';", "https://", ""):
            with self.subTest(url=url):
                result = self.prepare(PUBLIC_SITE_URL=url)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("PUBLIC_SITE_URL", result.stderr)

    def test_the_api_must_admit_the_app_origin(self) -> None:
        result = self.prepare(CORS_ORIGINS="https://localhost,capacitor://localhost")
        self.assertEqual(1, result.returncode)
        self.assertIn("CORS_ORIGINS", result.stderr)
        self.assertEqual(0, self.prepare(CORS_ORIGINS="").returncode, "liste vide = origines par defaut")

    def test_public_key_must_come_from_tauri_signer(self) -> None:
        for key in ("pas-une-cle", b64(b"untrusted comment: x\nAAAA\n"), b64(b"rien\n" + b64(b"Ed" + bytes(40)).encode())):
            with self.subTest(key=key):
                result = self.prepare(DESKTOP_UPDATER_PUBKEY=key)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("DESKTOP_UPDATER_PUBKEY", result.stderr)

    def test_package_version_must_be_a_plain_release(self) -> None:
        for version in ("0.4", "0.4.2-beta.1", "0.4.2+7", "v0.4.2", "01.4.2"):
            with self.subTest(version=version):
                result = self.prepare(version=version)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("X.Y.Z", result.stderr)

    def test_missing_dotenv_is_an_error(self) -> None:
        result = self.run_bureau("preparer", "--channel", "staging", "--build", "1", "--repository", REPOSITORY,
                                 "--package", str(self.package()), "--output", str(self.tmp / "config"),
                                 env_file="")
        self.assertNotEqual(0, result.returncode)
        self.assertIn("ENV_FILE", result.stderr)

    def test_build_number_and_repository_are_checked(self) -> None:
        result = self.run_bureau("preparer", "--channel", "staging", "--build", "0", "--repository", REPOSITORY,
                                 "--package", str(self.package()), "--output", str(self.tmp / "config"),
                                 env_file=dotenv())
        self.assertNotEqual(0, result.returncode)
        result = self.run_bureau("preparer", "--channel", "staging", "--build", "5", "--repository", "../x",
                                 "--package", str(self.package()), "--output", str(self.tmp / "config"),
                                 env_file=dotenv())
        self.assertNotEqual(0, result.returncode)
        self.assertIn("Depot GitHub", result.stderr)

    def test_versioned_front_package_is_accepted(self) -> None:
        # Le vrai front/package.json porte une version que la livraison accepte.
        result = self.run_bureau("preparer", "--channel", "staging", "--build", "9", "--repository", REPOSITORY,
                                 "--output", str(self.tmp / "config"), env_file=dotenv())
        self.assertEqual(0, result.returncode, result.stderr)


class SignerTests(BureauTestCase):
    def lock(self, **extra: dict) -> Path:
        entry = {"resolved": "https://registry.npmjs.org/x.tgz", "integrity": "sha512-abc", "dev": True}
        packages = {
            "": {"name": "dbd-recap-front"},
            "node_modules/@angular/core": {"version": "22.2.6", **entry},
            "node_modules/@tauri-apps/cli": {"version": "2.13.0", **entry},
            "node_modules/@tauri-apps/cli-linux-x64-gnu": {"version": "2.13.0", "optional": True, **entry},
            "node_modules/@tauri-apps/cli-win32-x64-msvc": {"version": "2.13.0", "optional": True, **entry},
            **extra,
        }
        path = self.tmp / "package-lock.json"
        path.write_text(json.dumps({"lockfileVersion": 3, "packages": packages}), encoding="utf-8")
        return path

    def test_only_the_tauri_cli_is_installable(self) -> None:
        result = self.run_bureau("signataire", "--lock", str(self.lock()), "--output", str(self.tmp / "signer"))
        self.assertEqual(0, result.returncode, result.stderr)
        manifest = json.loads((self.tmp / "signer" / "package.json").read_text(encoding="utf-8"))
        lock = json.loads((self.tmp / "signer" / "package-lock.json").read_text(encoding="utf-8"))
        self.assertEqual({"@tauri-apps/cli": "2.13.0"}, manifest["devDependencies"])
        self.assertEqual({"", "node_modules/@tauri-apps/cli", "node_modules/@tauri-apps/cli-linux-x64-gnu",
                          "node_modules/@tauri-apps/cli-win32-x64-msvc"}, set(lock["packages"]))
        self.assertEqual("sha512-abc", lock["packages"]["node_modules/@tauri-apps/cli"]["integrity"])

    def test_an_unpinned_entry_is_refused(self) -> None:
        lock = self.lock(**{"node_modules/@tauri-apps/cli-darwin-arm64": {"version": "2.13.0"}})
        result = self.run_bureau("signataire", "--lock", str(lock), "--output", str(self.tmp / "signer"))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("cli-darwin-arm64", result.stderr)

    def test_the_front_lock_carries_the_cli(self) -> None:
        result = self.run_bureau("signataire", "--output", str(self.tmp / "signer"))
        self.assertEqual(0, result.returncode, result.stderr)


def load_bureau() -> ModuleType:
    """Import direct : la signature se teste avec un executeur injecte, sans CLI ni cle reelle."""
    spec = importlib.util.spec_from_file_location("bureau", DESKTOP / "bureau.py")
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    return module


class SignTests(BureauTestCase):
    def setUp(self) -> None:
        super().setUp()
        self.bureau = load_bureau()
        self.calls: list[tuple[list[str], dict[str, str]]] = []
        config = self.tmp / "tauri.release.conf.json"
        config.write_text(json.dumps({"version": "0.4.2+183"}), encoding="utf-8")
        self.args = argparse.Namespace(tauri=Path("signer/tauri"), release_config=config,
                                       installer=Path("unsigned/installer.exe"))

    def runner(self, returncode: int = 0):
        def run(command: list[str], *, env: dict[str, str], check: bool) -> subprocess.CompletedProcess:
            self.calls.append((command, env))
            return subprocess.CompletedProcess(command, returncode)
        return run

    def sign(self, signing_env_file: str, returncode: int = 0) -> None:
        environment = {"SIGNING_ENV_FILE": signing_env_file, "TAURI_SIGNING_PRIVATE_KEY_PATH": "/tmp/autre.key"}
        with mock.patch.dict(os.environ, environment):
            self.bureau.sign(self.args, run=self.runner(returncode))

    def test_the_key_reaches_only_the_signing_process_for_the_built_version(self) -> None:
        self.sign("# canal staging\nTAURI_SIGNING_PRIVATE_KEY=cle_du_canal\nAUTRE=valeur\n")
        (command, env), = self.calls
        self.assertEqual([str(Path("signer/tauri")), "signer", "sign", "--password", "", "--app-version",
                          "0.4.2+183", str(Path("unsigned/installer.exe"))], command)
        self.assertEqual("cle_du_canal", env["TAURI_SIGNING_PRIVATE_KEY"])
        self.assertNotIn("SIGNING_ENV_FILE", env)
        self.assertNotIn("TAURI_SIGNING_PRIVATE_KEY_PATH", env)
        self.assertNotIn("TAURI_SIGNING_PRIVATE_KEY", os.environ)

    def test_a_missing_key_is_refused_before_any_signature(self) -> None:
        for content in ("", "AUTRE=valeur\n", "TAURI_SIGNING_PRIVATE_KEY=\n"):
            with self.subTest(content=content), self.assertRaisesRegex(self.bureau.DesktopError,
                                                                       "TAURI_SIGNING_PRIVATE_KEY"):
                self.sign(content)
        self.assertEqual([], self.calls)

    def test_a_failed_signature_stops_the_delivery(self) -> None:
        with self.assertRaisesRegex(self.bureau.DesktopError, "code 1"):
            self.sign("TAURI_SIGNING_PRIVATE_KEY=cle_du_canal\n", returncode=1)


class ManifestTests(BureauTestCase):
    def manifest(self, sig: str, channel: str = "staging", version: str = "0.4.2+183"):
        config = self.tmp / "tauri.release.conf.json"
        config.write_text(json.dumps({"version": version, "plugins": {"updater": {"pubkey": public_key()}}}),
                          encoding="utf-8")
        signature_path = self.tmp / "installer.exe.sig"
        signature_path.write_text(sig, encoding="utf-8")
        return self.run_bureau("manifeste", "--channel", channel, "--repository", REPOSITORY,
                               "--release-config", str(config), "--signature", str(signature_path),
                               "--notes", "Commit abc", "--output", str(self.tmp / "latest.json"))

    def latest(self) -> dict:
        return json.loads((self.tmp / "latest.json").read_text(encoding="utf-8"))

    def test_staging_manifest_points_at_the_rolling_release(self) -> None:
        sig = signature("0.4.2+183")
        result = self.manifest(sig)
        self.assertEqual(0, result.returncode, result.stderr)
        latest = self.latest()
        self.assertEqual("0.4.2+183", latest["version"])
        self.assertEqual("Commit abc", latest["notes"])
        self.assertRegex(latest["pub_date"], r"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$")
        self.assertEqual({"windows-x86_64": {
            "signature": sig,
            "url": f"https://github.com/{REPOSITORY}/releases/download/desktop-staging/"
                   "dbd-patch-recap-staging-windows-x64-setup.exe",
        }}, latest["platforms"])

    def test_production_manifest_points_at_the_versioned_release(self) -> None:
        result = self.manifest(signature("0.4.2+183"), channel="production")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(f"https://github.com/{REPOSITORY}/releases/download/v0.4.2/"
                         "dbd-patch-recap-0.4.2-windows-x64-setup.exe",
                         self.latest()["platforms"]["windows-x86_64"]["url"])

    def test_a_signature_from_another_key_is_refused(self) -> None:
        result = self.manifest(signature("0.4.2+183", key_id=OTHER_KEY_ID))
        self.assertNotEqual(0, result.returncode)
        self.assertIn("ne forment pas une paire", result.stderr)
        self.assertFalse((self.tmp / "latest.json").exists())

    def test_the_signature_must_bind_this_version(self) -> None:
        for signed in ("0.4.2+182", "0.4.2", None):
            with self.subTest(signed=signed):
                result = self.manifest(signature(signed))
                self.assertNotEqual(0, result.returncode)
                self.assertIn("attendue", result.stderr)

    def test_a_malformed_signature_is_refused(self) -> None:
        for sig in ("", "pas-du-base64", b64(b"une ligne\n")):
            with self.subTest(sig=sig):
                result = self.manifest(sig)
                self.assertNotEqual(0, result.returncode)
                self.assertIn("signature", result.stderr)
