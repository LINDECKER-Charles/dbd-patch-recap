#!/usr/bin/env python3
"""Livraison de l'application Android de test, appelee par .github/workflows/_apk.yml.

Une commande par job, chacune ne voyant que ce qu'il lui faut :
  preparer  job `configure` : lit le dotenv de l'environnement deploye (variable ENV_FILE) et
            n'en tire que la configuration publique que l'APK embarque. Rien ne se construit sans
            cle de signature du canal (SIGNING_CONFIGURED, booleen calcule par le workflow : le
            secret lui-meme n'entre pas dans ce job).
  verifier  job `sign` : l'APK non signe est bien celui du canal (paquet, versionCode,
            versionName) et n'est pas debuggable, d'apres `aapt dump badging`.
  signer    job `sign` : lit la cle du canal dans son dotenv (variable SIGNING_ENV_FILE, forme du
            coffre), aligne puis signe l'APK et controle le resultat. Le keystore n'existe sur
            disque, hors du depot, que le temps de la signature ; les mots de passe ne passent
            que par l'environnement d'apksigner, jamais par sa ligne de commande.

Canal staging seulement : prerelease `apk-staging`, recreee a chaque livraison staging, sous un
paquet `.staging` qui s'installe a cote d'une future version de production. Bibliotheque standard
seulement : le script tourne sur le runner nu."""

from __future__ import annotations

import argparse
import base64
import binascii
import os
import re
import shutil
import subprocess
import sys
import tempfile
from collections.abc import Callable
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "apps"))
from canal import (  # noqa: E402  (module voisin, charge par chemin)
    ChannelError,
    check_api_admits,
    check_environment,
    emit,
    environment_module,
    parse_dotenv,
    positive,
    read_env_file,
    read_release,
    site_origin,
)

MobileError = ChannelError
Runner = Callable[..., subprocess.CompletedProcess]

# Origine de la WebView Capacitor sous Android (schema https par defaut) ; l'API la reconnait par
# defaut (CorsSetup).
APP_ORIGIN = "https://localhost"
KEYSTORE_KEY = "ANDROID_KEYSTORE_BASE64"
STORE_PASSWORD_KEY = "ANDROID_KEYSTORE_PASSWORD"
ALIAS_KEY = "ANDROID_KEY_ALIAS"
KEY_PASSWORD_KEY = "ANDROID_KEY_PASSWORD"
SIGNING_KEYS = (KEYSTORE_KEY, STORE_PASSWORD_KEY, ALIAS_KEY, KEY_PASSWORD_KEY)
# Noms sous lesquels apksigner lit les mots de passe (`--ks-pass env:...`).
STORE_PASSWORD_ENV = "APK_STORE_PASSWORD"
KEY_PASSWORD_ENV = "APK_KEY_PASSWORD"
BADGING_PACKAGE = re.compile(r"^package: name='([^']*)' versionCode='([^']*)' versionName='([^']*)'", re.M)


@dataclass(frozen=True)
class Channel:
    name: str
    product: str
    application_id: str
    # PUBLIC_SITE_ENVIRONMENT attendu : refuse le dotenv d'un autre canal.
    environment: str
    tag: str
    asset: str


# Paquet suffixe (`-PrecapChannel=staging` dans front/android/app/build.gradle) : ne jamais en
# changer, les installations existantes ne recevraient plus les mises a jour.
CHANNELS = {
    "staging": Channel("staging", "DBD Patch Recap Staging", "com.lindecker.deadbydaylightrecap.staging",
                       "staging", "apk-staging", "dbd-patch-recap-staging.apk"),
}


@dataclass(frozen=True)
class SigningKey:
    keystore: bytes
    store_password: str
    alias: str
    key_password: str


def prepare(args: argparse.Namespace) -> None:
    channel = CHANNELS[args.channel]
    values = read_env_file()
    if os.environ.get("SIGNING_CONFIGURED") != "true":
        print(f"::notice::Aucune cle de signature Android pour le canal {channel.name} "
              "(ANDROID_SIGNING_ENV_STAGING) : aucun APK n'est livre.")
        emit({"enabled": "false"})
        return
    check_environment(values, channel.name, channel.environment)
    origin = site_origin(values.get("PUBLIC_SITE_URL", ""))
    check_api_admits(values.get("CORS_ORIGINS", ""), APP_ORIGIN)
    release = read_release(args.package)

    args.output.mkdir(parents=True, exist_ok=True)
    (args.output / "environment.mobile.ts").write_text(
        environment_module("scripts/mobile/apk.py", channel.name, channel.environment, origin), encoding="utf-8")
    emit({"enabled": "true", "version-name": release, "version-code": str(args.build),
          "application-id": channel.application_id, "tag": channel.tag, "asset": channel.asset,
          "site": origin})


def build_tool(build_tools: Path, name: str) -> str:
    """Outil des build-tools du SDK : binaire sous Linux, .exe ou .bat sous Windows."""
    for candidate in (name, f"{name}.exe", f"{name}.bat"):
        path = build_tools / candidate
        if path.is_file():
            return str(path)
    raise MobileError(f"{name} introuvable dans {build_tools} : build-tools du SDK Android manquants.")


def check_identity(badging: str, channel: Channel, version_code: int, version_name: str) -> None:
    match = BADGING_PACKAGE.search(badging)
    if match is None:
        raise MobileError("`aapt dump badging` ne decrit aucun paquet : ce n'est pas un APK lisible.")
    found = match.groups()
    expected = (channel.application_id, str(version_code), version_name)
    if found != expected:
        raise MobileError(f"APK inattendu : paquet {found[0]!r}, versionCode {found[1]!r}, versionName "
                          f"{found[2]!r} ; attendu {expected[0]!r}, {expected[1]!r}, {expected[2]!r}.")
    # Un APK debuggable exposerait la WebView a l'inspection et les donnees de l'application a adb.
    if re.search(r"^application-debuggable", badging, re.M):
        raise MobileError("L'APK est marque debuggable : ce n'est pas un build de release.")


def verify(args: argparse.Namespace, run: Runner = subprocess.run) -> None:
    channel = CHANNELS[args.channel]
    result = run([build_tool(args.build_tools, "aapt"), "dump", "badging", str(args.apk)],
                 capture_output=True, text=True, encoding="utf-8", errors="replace", check=False)
    if result.returncode != 0:
        raise MobileError(f"`aapt dump badging` a echoue (code {result.returncode}).")
    check_identity(result.stdout, channel, args.build, read_release(args.package))


def read_signing_key(text: str) -> SigningKey:
    values = parse_dotenv(text)
    missing = [key for key in SIGNING_KEYS if not values.get(key)]
    if missing:
        raise MobileError(f"SIGNING_ENV_FILE ne porte pas {', '.join(missing)} : la cle de signature du "
                          "canal manque (docs/devops/SECRETS.md).")
    try:
        keystore = base64.b64decode("".join(values[KEYSTORE_KEY].split()), validate=True)
    except binascii.Error as error:
        raise MobileError(f"{KEYSTORE_KEY} n'est pas du base64.") from error
    if not keystore:
        raise MobileError(f"{KEYSTORE_KEY} est vide une fois decode.")
    return SigningKey(keystore, values[STORE_PASSWORD_KEY], values[ALIAS_KEY], values[KEY_PASSWORD_KEY])


def sign(args: argparse.Namespace, run: Runner = subprocess.run) -> None:
    key = read_signing_key(os.environ.get("SIGNING_ENV_FILE", ""))
    zipalign = build_tool(args.build_tools, "zipalign")
    apksigner = build_tool(args.build_tools, "apksigner")
    # Ni le dotenv de signature ni d'eventuelles variables de signature du poste ne suivent les
    # outils ; les deux mots de passe ne vont qu'a apksigner.
    base = {name: value for name, value in os.environ.items()
            if name != "SIGNING_ENV_FILE" and not name.startswith("ANDROID_KEY")}
    signer_env = {**base, STORE_PASSWORD_ENV: key.store_password, KEY_PASSWORD_ENV: key.key_password}

    def step(command: list[str], label: str, env: dict[str, str]) -> None:
        result = run(command, env=env, check=False)
        if result.returncode != 0:
            raise MobileError(f"{label} a echoue (code {result.returncode}).")

    args.output.parent.mkdir(parents=True, exist_ok=True)
    workdir = Path(tempfile.mkdtemp(prefix="apk-signature-"))
    try:
        keystore = workdir / "signature.p12"
        keystore.write_bytes(key.keystore)
        keystore.chmod(0o600)
        aligned = workdir / "aligned.apk"
        # Pages de 16 Ko pour les bibliotheques natives non compressees (Android 15+).
        step([zipalign, "-P", "16", "-f", "4", str(args.unsigned), str(aligned)], "zipalign", base)
        # v1 a v3 selon le minSdk, sans fichier .idsig v4 que rien ne distribue.
        step([apksigner, "sign", "--ks", str(keystore), "--ks-key-alias", key.alias,
              "--ks-pass", f"env:{STORE_PASSWORD_ENV}", "--key-pass", f"env:{KEY_PASSWORD_ENV}",
              "--v4-signing-enabled", "false", "--out", str(args.output), str(aligned)], "apksigner sign",
             signer_env)
        step([zipalign, "-c", "-P", "16", "4", str(args.output)], "Le controle d'alignement", base)
        step([apksigner, "verify", "--print-certs", str(args.output)], "apksigner verify", base)
    finally:
        shutil.rmtree(workdir, ignore_errors=True)


def parser() -> argparse.ArgumentParser:
    root = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = root.add_subparsers(dest="command", required=True)

    prepare_command = commands.add_parser("preparer", help="configuration publique d'un canal")
    prepare_command.add_argument("--channel", choices=CHANNELS, required=True)
    prepare_command.add_argument("--build", type=positive, required=True, help="numero du run = versionCode")
    prepare_command.add_argument("--package", type=Path, default=Path("front/package.json"))
    prepare_command.add_argument("--output", type=Path, required=True)
    prepare_command.set_defaults(handler=prepare)

    verify_command = commands.add_parser("verifier", help="identite de l'APK non signe")
    verify_command.add_argument("--channel", choices=CHANNELS, required=True)
    verify_command.add_argument("--build", type=positive, required=True, help="versionCode attendu")
    verify_command.add_argument("--package", type=Path, default=Path("front/package.json"))
    verify_command.add_argument("--build-tools", type=Path, required=True, help="build-tools du SDK")
    verify_command.add_argument("--apk", type=Path, required=True)
    verify_command.set_defaults(handler=verify)

    sign_command = commands.add_parser("signer", help="alignement et signature de l'APK")
    sign_command.add_argument("--build-tools", type=Path, required=True, help="build-tools du SDK")
    sign_command.add_argument("--unsigned", type=Path, required=True)
    sign_command.add_argument("--output", type=Path, required=True)
    sign_command.set_defaults(handler=sign)
    return root


def main(argv: list[str] | None = None) -> int:
    args = parser().parse_args(argv)
    try:
        args.handler(args)
    except MobileError as error:
        print(f"::error::{error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
