#!/usr/bin/env python3
"""Livraison de l'application de bureau, appelee par .github/workflows/_desktop.yml.

Une commande par job, chacune ne voyant que ce qu'il lui faut :
  preparer    job `configure` : lit le dotenv de l'environnement deploye (variable ENV_FILE) et
              n'en tire que la configuration publique que l'installeur embarque, sans npm ni
              cargo a cote du secret.
  signataire  job `sign` : manifeste npm du seul CLI de Tauri, aux empreintes du verrou du front,
              pour l'installer sans aucune autre dependance a cote de la cle de signature.
  signer      job `sign` : lit la cle du canal dans son dotenv (variable SIGNING_ENV_FILE, forme
              du coffre) et signe l'installeur pour sa version ; la cle ne vit que dans
              l'environnement du processus signataire, jamais sur disque.
  manifeste   job `sign` : controle la signature produite (cle du canal, version liee) et ecrit
              le latest.json que lit le greffon de mise a jour.

Les releases vivent sur le depot lui-meme (public) : `desktop-staging`, prerelease recreee a
chaque livraison staging, et `vX.Y.Z`, immuable, pour la production. Bibliotheque standard
seulement : le script tourne sur le runner nu."""

from __future__ import annotations

import argparse
import base64
import binascii
import json
import os
import re
import subprocess
import sys
from collections.abc import Callable
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from urllib.parse import urlsplit

STAGING_TAG = "desktop-staging"
PUBKEY_KEY = "DESKTOP_UPDATER_PUBKEY"
SIGNING_KEY = "TAURI_SIGNING_PRIVATE_KEY"
# Origine de la WebView2 (`useHttpsScheme`) ; l'API la reconnait par defaut (CorsSetup).
APP_ORIGIN = "https://tauri.localhost"
CLI_PACKAGE = "@tauri-apps/cli"
CLI_ENTRY = f"node_modules/{CLI_PACKAGE}"
RELEASE = re.compile(r"(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)")
REPOSITORY = re.compile(r"[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?/[A-Za-z0-9._-]+")
NETLOC = re.compile(r"[a-z0-9](?:[a-z0-9.-]*[a-z0-9])?(?::\d{1,5})?")


class DesktopError(Exception):
    """Refus explicite : le message part tel quel dans l'annotation d'erreur du job."""


@dataclass(frozen=True)
class Channel:
    name: str
    product: str
    identifier: str
    binary: str
    # PUBLIC_SITE_ENVIRONMENT attendu : refuse le dotenv d'un autre canal.
    environment: str
    # Release unique recreee a chaque livraison, ou une release immuable par version.
    rolling: bool

    def tag(self, release: str) -> str:
        return STAGING_TAG if self.rolling else f"v{release}"

    def asset(self, release: str) -> str:
        suffix = "windows-x64-setup.exe"
        return f"{self.binary}-{suffix}" if self.rolling else f"{self.binary}-{release}-{suffix}"

    def endpoint(self, repository: str) -> str:
        releases = f"https://github.com/{repository}/releases"
        if self.rolling:
            return f"{releases}/download/{STAGING_TAG}/latest.json"
        # La derniere release publiee qui n'est pas une prerelease : la production seule.
        return f"{releases}/latest/download/latest.json"

    def download_url(self, repository: str, release: str) -> str:
        return f"https://github.com/{repository}/releases/download/{self.tag(release)}/{self.asset(release)}"


# Identifiants distincts : chaque variante s'installe a cote des autres, avec ses propres donnees
# (IndexedDB de la WebView). Ne jamais en changer un : les installations existantes seraient
# orphelines. La variante de developpement est celle de front/desktop/tauri.conf.json.
CHANNELS = {
    "staging": Channel("staging", "DBD Patch Recap Staging", "com.lindecker.deadbydaylight-recap.staging",
                       "dbd-patch-recap-staging", "staging", rolling=True),
    "production": Channel("production", "DBD Patch Recap", "com.lindecker.deadbydaylight-recap",
                          "dbd-patch-recap", "production", rolling=False),
}


@dataclass(frozen=True)
class PublicKey:
    encoded: str
    key_id: bytes


@dataclass(frozen=True)
class Signature:
    key_id: bytes
    trusted_comment: str

    @property
    def version(self) -> str | None:
        """Version que `tauri signer sign --app-version` lie a la signature."""
        for field in self.trusted_comment.split("\t"):
            if field.startswith("version:"):
                return field.removeprefix("version:")
        return None


def parse_dotenv(text: str) -> dict[str, str]:
    values: dict[str, str] = {}
    for raw in text.splitlines():
        line = raw.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        key, value = line.split("=", 1)
        value = value.strip()
        if len(value) >= 2 and value[0] == value[-1] and value[0] in "'\"":
            value = value[1:-1]
        values[key.removeprefix("export ").strip()] = value
    return values


def site_origin(value: str) -> str:
    """Origine https du site : l'application joint l'API et /media par son relais."""
    parts = urlsplit(value.strip())
    netloc = parts.netloc.lower()
    if (parts.scheme != "https" or parts.path not in ("", "/") or parts.query or parts.fragment
            or not NETLOC.fullmatch(netloc)):
        raise DesktopError("PUBLIC_SITE_URL doit etre une origine https (https://hote[:port]), "
                           "sans chemin, identifiants ni parametres.")
    return f"https://{netloc}"


def check_api_admits_the_app(configured: str) -> None:
    """Liste vide : l'API retombe sur ses origines par defaut, qui comprennent celle de l'app."""
    origins = [origin.strip() for origin in configured.split(",") if origin.strip()]
    if origins and APP_ORIGIN not in origins:
        raise DesktopError(f"CORS_ORIGINS n'admet pas {APP_ORIGIN} : l'application livree ne joindrait "
                           "pas l'API de ce canal.")


def _decode_base64_text(value: str) -> str:
    return base64.b64decode(value.strip(), validate=True).decode("utf-8")


def read_public_key(value: str) -> PublicKey:
    """Cle publique telle que `tauri signer generate` l'ecrit : base64 d'un fichier minisign."""
    try:
        lines = _decode_base64_text(value).splitlines()
        raw = base64.b64decode(lines[1].strip(), validate=True)
    except (binascii.Error, UnicodeDecodeError, IndexError) as error:
        raise DesktopError(f"{PUBKEY_KEY} n'est pas une cle publique de `tauri signer generate`.") from error
    if not lines[0].startswith("untrusted comment:") or len(raw) != 42 or raw[:2] != b"Ed":
        raise DesktopError(f"{PUBKEY_KEY} n'est pas une cle publique minisign Ed25519.")
    return PublicKey(value.strip(), raw[2:10])


def read_signature(value: str) -> Signature:
    """Contenu d'un fichier .sig de Tauri : base64 d'une signature minisign."""
    try:
        lines = _decode_base64_text(value).splitlines()
        raw = base64.b64decode(lines[1].strip(), validate=True)
        trusted = lines[2]
        base64.b64decode(lines[3].strip(), validate=True)
    except (binascii.Error, UnicodeDecodeError, IndexError) as error:
        raise DesktopError("La signature produite n'est pas une signature minisign de Tauri.") from error
    if len(raw) != 74 or raw[:2] not in (b"Ed", b"ED") or not trusted.startswith("trusted comment: "):
        raise DesktopError("La signature produite n'est pas une signature minisign Ed25519.")
    return Signature(raw[2:10], trusted.removeprefix("trusted comment: "))


def read_release(package: Path) -> str:
    version = json.loads(package.read_text(encoding="utf-8")).get("version")
    if not isinstance(version, str) or not RELEASE.fullmatch(version):
        raise DesktopError(f"{package} doit porter une version X.Y.Z, sans prerelease ni build.")
    return version


def check_repository(repository: str) -> str:
    if not REPOSITORY.fullmatch(repository):
        raise DesktopError(f"Depot GitHub invalide : {repository!r} (attendu proprietaire/nom).")
    return repository


def release_config(channel: Channel, version: str, origin: str, key: PublicKey, repository: str) -> dict:
    """Surcouche de front/desktop/tauri.conf.json (fusion JSON Merge Patch de `tauri build
    --config`) : identite du canal, version du run, origine du site dans la CSP, canal de mise a
    jour. Les cles CSP absentes gardent la valeur de la configuration de base."""
    return {
        "productName": channel.product,
        "mainBinaryName": channel.binary,
        "identifier": channel.identifier,
        "version": version,
        "app": {"security": {"csp": {
            "img-src": f"'self' data: blob: {origin}",
            "connect-src": f"'self' ipc: http://ipc.localhost {origin}",
        }}},
        # La signature de mise a jour se pose dans le job `sign`, jamais a cote de npm et cargo.
        "bundle": {"createUpdaterArtifacts": False},
        "plugins": {"updater": {
            "pubkey": key.encoded,
            "endpoints": [channel.endpoint(repository)],
            # Un manifeste falsifie ne peut pas annoncer sous une autre version un paquet signe.
            "requireSignedVersion": True,
            "windows": {"installMode": "passive"},
        }},
    }


def environment_module(channel: Channel, origin: str) -> str:
    config = {"apiUrl": origin, "siteUrl": origin, "environment": channel.environment, "umamiWebsiteId": ""}
    body = json.dumps(config, indent=2).replace("\n", "\n  ")
    return (f"// Genere par scripts/desktop/bureau.py pour le canal {channel.name}.\n"
            "import type { AppEnvironment } from './environment.model';\n\n"
            f"export const environment = {{\n  production: true,\n  config: {body},\n}} "
            "satisfies AppEnvironment;\n")


def emit(outputs: dict[str, str]) -> None:
    lines = "".join(f"{key}={value}\n" for key, value in outputs.items())
    target = os.environ.get("GITHUB_OUTPUT")
    if target:
        with open(target, "a", encoding="utf-8") as stream:
            stream.write(lines)
    else:
        sys.stdout.write(lines)


def write_json(path: Path, document: object) -> None:
    path.write_text(json.dumps(document, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def prepare(args: argparse.Namespace) -> None:
    channel = CHANNELS[args.channel]
    dotenv = os.environ.get("ENV_FILE", "")
    if not dotenv.strip():
        raise DesktopError("ENV_FILE est vide : le dotenv de l'environnement manque.")
    values = parse_dotenv(dotenv)
    if not values.get(PUBKEY_KEY):
        print(f"::notice::{PUBKEY_KEY} absent du dotenv {channel.name} : aucune application de "
              "bureau n'est livree sur ce canal.")
        emit({"enabled": "false"})
        return
    if values.get("PUBLIC_SITE_ENVIRONMENT") != channel.environment:
        raise DesktopError(f"Le dotenv fourni n'est pas celui du canal {channel.name} "
                           f"(PUBLIC_SITE_ENVIRONMENT={values.get('PUBLIC_SITE_ENVIRONMENT', '')!r}).")
    origin = site_origin(values.get("PUBLIC_SITE_URL", ""))
    check_api_admits_the_app(values.get("CORS_ORIGINS", ""))
    key = read_public_key(values[PUBKEY_KEY])
    release = read_release(args.package)
    repository = check_repository(args.repository)
    version = f"{release}+{args.build}"

    args.output.mkdir(parents=True, exist_ok=True)
    write_json(args.output / "tauri.release.conf.json",
               release_config(channel, version, origin, key, repository))
    (args.output / "environment.desktop.ts").write_text(environment_module(channel, origin), encoding="utf-8")
    emit({"enabled": "true", "version": version, "release": release,
          "tag": channel.tag(release), "asset": channel.asset(release)})


def signer(args: argparse.Namespace) -> None:
    """package.json et package-lock.json du seul CLI de Tauri et de ses binaires par plateforme,
    recopies du verrou du front avec leurs empreintes : `npm ci --ignore-scripts` n'installe
    rien d'autre."""
    packages = json.loads(args.lock.read_text(encoding="utf-8")).get("packages", {})
    entries = {path: entry for path, entry in packages.items()
               if path == CLI_ENTRY or path.startswith(f"{CLI_ENTRY}-")}
    cli = entries.get(CLI_ENTRY)
    if cli is None:
        raise DesktopError(f"{CLI_PACKAGE} absent de {args.lock}.")
    unpinned = sorted(path for path, entry in entries.items()
                      if not entry.get("resolved") or not entry.get("integrity"))
    if unpinned:
        raise DesktopError(f"Entrees du verrou sans empreinte : {', '.join(unpinned)}.")
    dependencies = {CLI_PACKAGE: cli["version"]}
    args.output.mkdir(parents=True, exist_ok=True)
    write_json(args.output / "package.json",
               {"name": "desktop-signer", "private": True, "devDependencies": dependencies})
    write_json(args.output / "package-lock.json", {
        "name": "desktop-signer",
        "lockfileVersion": 3,
        "requires": True,
        "packages": {"": {"name": "desktop-signer", "devDependencies": dependencies}, **entries},
    })


def sign(args: argparse.Namespace, run: Callable[..., subprocess.CompletedProcess] = subprocess.run) -> None:
    """Cle sans mot de passe (`tauri signer generate --password ""`) : elle ne vit que dans le
    coffre et le secret GitHub du canal."""
    key = parse_dotenv(os.environ.get("SIGNING_ENV_FILE", "")).get(SIGNING_KEY, "")
    if not key:
        raise DesktopError(f"{SIGNING_KEY} absent de SIGNING_ENV_FILE : la cle de signature du canal "
                           "manque (docs/devops/SECRETS.md).")
    version = json.loads(args.release_config.read_text(encoding="utf-8"))["version"]
    environment = {name: value for name, value in os.environ.items()
                   if name not in ("SIGNING_ENV_FILE", f"{SIGNING_KEY}_PATH")}
    environment[SIGNING_KEY] = key
    result = run([str(args.tauri), "signer", "sign", "--password", "", "--app-version", version,
                  str(args.installer)], env=environment, check=False)
    if result.returncode != 0:
        raise DesktopError(f"La signature de mise a jour a echoue (code {result.returncode}).")


def manifest(args: argparse.Namespace) -> None:
    channel = CHANNELS[args.channel]
    config = json.loads(args.release_config.read_text(encoding="utf-8"))
    key = read_public_key(config["plugins"]["updater"]["pubkey"])
    version = config["version"]
    release = version.split("+", 1)[0]
    encoded = args.signature.read_text(encoding="utf-8").strip()
    signature = read_signature(encoded)
    if signature.key_id != key.key_id:
        raise DesktopError(f"La signature ne vient pas de la cle du canal {channel.name} : la cle "
                           f"privee de signature et {PUBKEY_KEY} ne forment pas une paire.")
    if signature.version != version:
        raise DesktopError(f"Signature liee a la version {signature.version!r}, {version!r} attendue.")
    write_json(args.output, {
        "version": version,
        "notes": args.notes,
        "pub_date": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "platforms": {"windows-x86_64": {
            "signature": encoded,
            "url": channel.download_url(check_repository(args.repository), release),
        }},
    })


def positive(value: str) -> int:
    number = int(value)
    if number < 1:
        raise argparse.ArgumentTypeError("entier strictement positif attendu")
    return number


def parser() -> argparse.ArgumentParser:
    root = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = root.add_subparsers(dest="command", required=True)

    prepare_command = commands.add_parser("preparer", help="configuration publique d'un canal")
    prepare_command.add_argument("--channel", choices=CHANNELS, required=True)
    prepare_command.add_argument("--build", type=positive, required=True, help="numero du run")
    prepare_command.add_argument("--repository", required=True, help="proprietaire/nom")
    prepare_command.add_argument("--package", type=Path, default=Path("front/package.json"))
    prepare_command.add_argument("--output", type=Path, required=True)
    prepare_command.set_defaults(handler=prepare)

    signer_command = commands.add_parser("signataire", help="manifeste npm du seul CLI de Tauri")
    signer_command.add_argument("--lock", type=Path, default=Path("front/package-lock.json"))
    signer_command.add_argument("--output", type=Path, required=True)
    signer_command.set_defaults(handler=signer)

    sign_command = commands.add_parser("signer", help="signature de mise a jour de l'installeur")
    sign_command.add_argument("--tauri", type=Path, required=True, help="CLI de Tauri du signataire")
    sign_command.add_argument("--release-config", type=Path, required=True)
    sign_command.add_argument("--installer", type=Path, required=True)
    sign_command.set_defaults(handler=sign)

    manifest_command = commands.add_parser("manifeste", help="latest.json du greffon de mise a jour")
    manifest_command.add_argument("--channel", choices=CHANNELS, required=True)
    manifest_command.add_argument("--repository", required=True)
    manifest_command.add_argument("--release-config", type=Path, required=True)
    manifest_command.add_argument("--signature", type=Path, required=True)
    manifest_command.add_argument("--notes", default="")
    manifest_command.add_argument("--output", type=Path, required=True)
    manifest_command.set_defaults(handler=manifest)
    return root


def main(argv: list[str] | None = None) -> int:
    args = parser().parse_args(argv)
    try:
        args.handler(args)
    except DesktopError as error:
        print(f"::error::{error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
