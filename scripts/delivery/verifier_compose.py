"""Gardes de la configuration Compose RESOLUE d'une cible, avant tout SSH.

Usage : verifier_compose.py <resolved.json> <projet> <api> <worker> <web>
Chaque refus nomme la regle, jamais une valeur de variable."""

from __future__ import annotations

import ipaddress
import json
import sys

from roles import ROLES

SERVICES = {"postgres", "migrate", "api", "worker", "web"}
CONTINUOUS = {"postgres", "api", "worker", "web"}
# Plage des reseaux prives figes : hors des pools par defaut de Docker (172.17-31/16, 192.168/16).
STACK_RANGE = ipaddress.ip_network("10.0.0.0/8")


def fail(message: str) -> None:
    print("verifier_compose: " + message, file=sys.stderr)
    sys.exit(1)


def main(path: str, project: str, api: str, worker: str, web: str) -> None:
    with open(path, encoding="utf-8") as stream:
        config = json.load(stream)
    services = config["services"]
    if config.get("name") != project:
        fail("projet Compose inattendu")
    if set(services) != SERVICES:
        fail("services inattendus : " + ", ".join(sorted(set(services) ^ SERVICES)))
    expected = {"api": api, "migrate": api, "worker": worker, "web": web}
    for name, service in services.items():
        if not service.get("read_only"):
            fail(f"{name} : systeme de fichiers en lecture seule requis")
        if "no-new-privileges:true" not in service.get("security_opt", []):
            fail(f"{name} : no-new-privileges manquant")
        for volume in service.get("volumes") or []:
            # En servi, seul le volume nomme de Postgres existe : aucun dossier de l'hote n'entre,
            # pas meme sur /srv/media, dont les visuels viennent de l'image web (ADR 0016).
            if volume.get("type") != "volume" or volume.get("target") == "/srv/media":
                fail(f"{name} : montage de l'hote interdit en environnement servi")
        if name != "web" and any(key.startswith("caddy") for key in service.get("labels") or {}):
            fail(f"{name} : seul web declare un site sur l'edge")
        if service.get("ports"):
            fail(f"{name} : port hote interdit en environnement servi")
        if service.get("logging", {}).get("driver") != "json-file":
            fail(f"{name} : seul json-file est relu par le collecteur de l'hote")
        if "ALL" not in service.get("cap_drop", []):
            fail(f"{name} : cap_drop ALL manquant")
        if not service.get("deploy", {}).get("resources", {}).get("limits", {}).get("memory"):
            fail(f"{name} : limite memoire manquante")
        if service.get("deploy", {}).get("resources", {}).get("limits", {}).get("cpus"):
            fail(f"{name} : plafond cpus interdit (ConteneurCpuBride)")
        if name in expected and service.get("image") != expected[name]:
            fail(f"{name} : l'image n'est pas le digest livre")
        for key, value in (service.get("labels") or {}).items():
            if key.startswith("caddy") and (".log" in key or key.endswith("log")):
                fail(f"{name} : directive log interdite sur un site de l'edge")
            if key.startswith("caddy") and ".import" in key and (not value or "journal-acces" in value):
                fail(f"{name} : import vide ou journal-acces interdit")
    for name in CONTINUOUS:
        if services[name].get("restart") != "unless-stopped":
            fail(f"{name} : restart unless-stopped requis (veille des stagings)")
    if services["migrate"].get("restart") != "no":
        fail("migrate : restart \"no\" requis")
    public = [name for name, service in services.items() if "edge" in (service.get("networks") or {})]
    if public != ["web"]:
        fail("seul web rejoint le reseau edge")
    if not (services["web"].get("labels") or {}).get("caddy"):
        fail("web : label caddy (domaines du site) manquant")
    if "dbd-recap-api" not in services["api"]["networks"]["default"].get("aliases", []):
        fail("alias dbd-recap-api manquant")
    if not has_fixed_stack_subnet(config):
        fail("reseau default : un sous-reseau fige dans 10.0.0.0/8 requis (STACK_SUBNET)")
    if str(services["api"].get("environment", {}).get("Media__Enabled", "false")).lower() != "true":
        fail("Media__Enabled doit etre vrai : l'image web porte les visuels (ADR 0016)")
    # Par VALEUR : la configuration est resolue, aucun nom de variable n'y survit.
    owner_password = services["postgres"].get("environment", {}).get("POSTGRES_PASSWORD")
    if not owner_password:
        fail("postgres : POSTGRES_PASSWORD requis")
    for name in ("api", "worker"):
        role = ROLES[name]
        environment = services[name].get("environment") or {}
        if owner_password in json.dumps(environment):
            fail(f"{name} : le mot de passe du proprietaire n'a rien a faire dans son environnement")
        settings = connection_settings(environment.get("ConnectionStrings__Default", ""))
        if settings.get("username") != role.name:
            fail(f"{name} : connexion sous {role.name} requise")
        pool = settings.get("maximumpoolsize", settings.get("maxpoolsize", ""))
        if not pool.isdigit() or int(pool) * role.pools > role.connection_limit:
            fail(f"{name} : Maximum Pool Size requis, x{role.pools} pools <= CONNECTION LIMIT {role.connection_limit}")
    guarded = any(key.startswith("caddy") and ".import" in key and value == "origine-cloudflare"
                  for key, value in (services["web"].get("labels") or {}).items())
    trusts_cloudflare = str(services["api"].get("environment", {}).get("ForwardedHeaders__CloudflareClientIp", "")).lower() == "true"
    if guarded != trusts_cloudflare:
        # Sans la garde, CF-Connecting-IP vient du client ; sans l'en-tete, le debit est limite par
        # noeud Cloudflare : l'un ne va jamais sans l'autre (compose.cloudflare.yaml).
        fail("CF-Connecting-IP n'est lu par l'API que sous la garde origine-cloudflare, et toujours sous elle")


def has_fixed_stack_subnet(config: dict) -> bool:
    """Le reseau prive porte un seul sous-reseau, fige dans STACK_RANGE."""
    ipam = (config.get("networks") or {}).get("default", {}).get("ipam") or {}
    subnets = [entry.get("subnet", "") for entry in ipam.get("config") or []]
    if len(subnets) != 1:
        return False
    try:
        return ipaddress.ip_network(subnets[0]).subnet_of(STACK_RANGE)
    except (TypeError, ValueError):
        return False


def connection_settings(connection: str) -> dict[str, str]:
    """Cles Npgsql normalisees (minuscules, sans espace) ; les valeurs ne sortent jamais d'ici."""
    settings = {}
    for part in connection.split(";"):
        key, _, value = part.partition("=")
        settings[key.replace(" ", "").lower()] = value.strip()
    return settings


if __name__ == "__main__":
    if len(sys.argv) != 6:
        fail("usage : verifier_compose.py <resolved.json> <projet> <api> <worker> <web>")
    main(*sys.argv[1:])
