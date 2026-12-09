"""Configuration publique d'un canal, commune aux applications empaquetees (bureau, mobile).

Fonctions pures partagees par scripts/desktop/bureau.py et scripts/mobile/apk.py : lecture du
dotenv de l'environnement deploye, origine publique du site, version du front, sorties de job.
Charge par chemin (les scripts sont lances par `python3 scripts/<cible>/<script>.py`), sans
dependance hors bibliotheque standard."""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
from pathlib import Path
from urllib.parse import urlsplit

RELEASE = re.compile(r"(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)")
REPOSITORY = re.compile(r"[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?/[A-Za-z0-9._-]+")
NETLOC = re.compile(r"[a-z0-9](?:[a-z0-9.-]*[a-z0-9])?(?::\d{1,5})?")


class ChannelError(Exception):
    """Refus explicite : le message part tel quel dans l'annotation d'erreur du job."""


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


def read_env_file() -> dict[str, str]:
    """Dotenv de l'environnement deploye, transmis par la variable ENV_FILE."""
    dotenv = os.environ.get("ENV_FILE", "")
    if not dotenv.strip():
        raise ChannelError("ENV_FILE est vide : le dotenv de l'environnement manque.")
    return parse_dotenv(dotenv)


def check_environment(values: dict[str, str], channel: str, environment: str) -> None:
    """PUBLIC_SITE_ENVIRONMENT attendu : refuse le dotenv d'un autre canal."""
    if values.get("PUBLIC_SITE_ENVIRONMENT") != environment:
        raise ChannelError(f"Le dotenv fourni n'est pas celui du canal {channel} "
                           f"(PUBLIC_SITE_ENVIRONMENT={values.get('PUBLIC_SITE_ENVIRONMENT', '')!r}).")


def site_origin(value: str) -> str:
    """Origine https du site : l'application joint l'API et /media par son relais."""
    parts = urlsplit(value.strip())
    netloc = parts.netloc.lower()
    if (parts.scheme != "https" or parts.path not in ("", "/") or parts.query or parts.fragment
            or not NETLOC.fullmatch(netloc)):
        raise ChannelError("PUBLIC_SITE_URL doit etre une origine https (https://hote[:port]), "
                           "sans chemin, identifiants ni parametres.")
    return f"https://{netloc}"


def check_api_admits(configured: str, app_origin: str) -> None:
    """Liste vide : l'API retombe sur ses origines par defaut, qui comprennent celles des apps."""
    origins = [origin.strip() for origin in configured.split(",") if origin.strip()]
    if origins and app_origin not in origins:
        raise ChannelError(f"CORS_ORIGINS n'admet pas {app_origin} : l'application livree ne joindrait "
                           "pas l'API de ce canal.")


def read_release(package: Path) -> str:
    version = json.loads(package.read_text(encoding="utf-8")).get("version")
    if not isinstance(version, str) or not RELEASE.fullmatch(version):
        raise ChannelError(f"{package} doit porter une version X.Y.Z, sans prerelease ni build.")
    return version


def check_repository(repository: str) -> str:
    if not REPOSITORY.fullmatch(repository):
        raise ChannelError(f"Depot GitHub invalide : {repository!r} (attendu proprietaire/nom).")
    return repository


def environment_module(generator: str, channel: str, environment: str, origin: str) -> str:
    """environment.*.ts du build : l'API et /media joints par l'origine publique du site."""
    config = {"apiUrl": origin, "siteUrl": origin, "environment": environment, "umamiWebsiteId": ""}
    body = json.dumps(config, indent=2).replace("\n", "\n  ")
    return (f"// Genere par {generator} pour le canal {channel}.\n"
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


def positive(value: str) -> int:
    number = int(value)
    if number < 1:
        raise argparse.ArgumentTypeError("entier strictement positif attendu")
    return number
