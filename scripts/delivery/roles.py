"""SQL idempotent des roles PostgreSQL poses par la livraison.

Usage (sur l'hote) : python3 roles.py <dotenv> <owner|api|worker|sauvegarde>  ->  SQL sur la sortie
standard, lu par `psql` (socket local du conteneur postgres) sur son entree standard. Le mot de
passe est lu dans le dotenv, jamais passe en argument ; Postgres n'en recoit que le verificateur
SCRAM-SHA-256 : rien de reutilisable n'atteint ses journaux, meme quand une instruction echoue.

- `owner` est joue AVANT `migrate` : l'image postgres ne lit POSTGRES_PASSWORD qu'a l'initdb, une
  rotation n'atteindrait jamais un cluster existant.
- `api`, `worker` et `sauvegarde` sont joues APRES `migrate` et avant `up` : rejoues a chaque
  livraison, ils couvrent les tables des nouvelles migrations avant que le code ne demarre.

Un role appartient au cluster, pas a la base : jamais pose par une migration EF."""

from __future__ import annotations

import base64
import hashlib
import hmac
import re
import secrets
import sys
from typing import NamedTuple

SCRAM_ITERATIONS = 4096
PASSWORD_FORMAT = re.compile(r"[A-Za-z0-9_-]{16,}")
IDENTIFIER = re.compile(r"[a-z_][a-z0-9_]{0,62}")
OWNER_DEFAULT = "dbd_recap"  # ${POSTGRES_USER:-dbd_recap} de compose.yaml


class Role(NamedTuple):
    name: str
    password_variable: str
    # CONNECTION LIMIT du role ; verifier_compose.py exige pool x pools <= limite, pour qu'un pic
    # attende dans le pool Npgsql au lieu de recevoir 53300 « too many connections for role ».
    connection_limit: int
    # Pools Npgsql simultanes sous ce role : API = EF + sonde /health/ready ; worker = service
    # continu + une commande ponctuelle (`run --rm worker reparse`).
    pools: int


# Somme des limites (32) + 3 connexions reservees au superutilisateur <= max_connections (40).
ROLES = {
    "api": Role("dbd_recap_api", "API_DB_PASSWORD", 20, 2),
    "worker": Role("dbd_recap_worker", "WORKER_DB_PASSWORD", 10, 2),
    "sauvegarde": Role("dbd_recap_sauvegarde", "BACKUP_ROLE_PASSWORD", 2, 1),
}
KINDS = ("owner", *ROLES)


def declared(dotenv: str, name: str) -> str:
    value = ""
    with open(dotenv, encoding="utf-8") as stream:
        for line in stream:
            if line.startswith(name + "="):
                value = line.split("=", 1)[1].strip().strip("\"'")
    return value


def scram_verifier(password: str) -> str:
    salt = secrets.token_bytes(16)
    salted = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt, SCRAM_ITERATIONS)
    client_key = hmac.digest(salted, b"Client Key", "sha256")
    stored_key = hashlib.sha256(client_key).digest()
    server_key = hmac.digest(salted, b"Server Key", "sha256")
    b64 = lambda raw: base64.b64encode(raw).decode("ascii")
    return f"SCRAM-SHA-256${SCRAM_ITERATIONS}:{b64(salt)}${b64(stored_key)}:{b64(server_key)}"


def login_role(role: Role, password: str) -> str:
    return f"""DO $$
BEGIN
  IF NOT EXISTS (SELECT FROM pg_catalog.pg_roles WHERE rolname = '{role.name}') THEN
    CREATE ROLE {role.name};
  END IF;
END
$$;
ALTER ROLE {role.name} WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS
  CONNECTION LIMIT {role.connection_limit} PASSWORD '{scram_verifier(password)}';
"""


def data_role_script(role: Role, password: str, settings: dict[str, str], table_privileges: str) -> str:
    """Role applicatif borne aux donnees du schema public : droits remis a plat puis reposes a
    chaque livraison, jamais l'historique des migrations ni le DDL."""
    lines = [f"ALTER ROLE {role.name} SET {name} = {value};" for name, value in settings.items()]
    return "BEGIN;\n" + login_role(role, password) + "\n".join(lines) + f"""
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM {role.name};
REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM {role.name};
GRANT USAGE ON SCHEMA public TO {role.name};
GRANT {table_privileges} ON ALL TABLES IN SCHEMA public TO {role.name};
REVOKE ALL ON public."__EFMigrationsHistory" FROM {role.name};
COMMIT;
"""


def owner_script(dotenv: str, password: str) -> str:
    owner = declared(dotenv, "POSTGRES_USER") or OWNER_DEFAULT
    if not IDENTIFIER.fullmatch(owner):
        sys.exit("roles.py : POSTGRES_USER doit etre un identifiant [a-z_][a-z0-9_]*")
    # Seul le mot de passe change : le role reste celui que l'initdb a cree (superutilisateur).
    return f"""ALTER ROLE "{owner}" WITH PASSWORD '{scram_verifier(password)}';\n"""


def script(dotenv: str, kind: str, password: str) -> str:
    if kind == "owner":
        return owner_script(dotenv, password)
    role = ROLES[kind]
    if kind == "api":
        # Lecture seule, bornee : une injection SQL ne change ni le schema ni les donnees, et une
        # requete pathologique ne tient pas la base.
        return data_role_script(role, password, {"default_transaction_read_only": "on", "statement_timeout": "'5s'"}, "SELECT")
    if kind == "worker":
        # Ingestion de contenu externe : DML seul (EF, ExecuteDelete/Update), aucun DDL, aucun
        # superutilisateur. Borne au-dessus des 10 min d'attente du verrou d'ingestion
        # (EfIngestionStore.LockTimeout) ; pas d'idle_in_transaction : une reanalyse tient toute
        # l'archive dans une transaction, analyse C# comprise entre deux requetes.
        return data_role_script(role, password, {"statement_timeout": "'15min'"}, "SELECT, INSERT, UPDATE, DELETE")
    # Contrat infra-vps (APPLICATIONS.md §7) : pg_read_all_data, rien d'autre, aucun
    # statement_timeout (un dump dure). Pas de journal des passes : le projet n'en tient pas.
    return login_role(role, password) + f"GRANT pg_read_all_data TO {role.name};\n"


def main(dotenv: str, kind: str) -> None:
    if kind not in KINDS:
        sys.exit("roles.py : " + ", ".join(KINDS))
    variable = "POSTGRES_PASSWORD" if kind == "owner" else ROLES[kind].password_variable
    password = declared(dotenv, variable)
    if not PASSWORD_FORMAT.fullmatch(password):
        sys.exit(f"roles.py : {variable} absent ou mal forme")
    sys.stdout.write(script(dotenv, kind, password))


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("usage : roles.py <dotenv> <" + "|".join(KINDS) + ">")
    main(sys.argv[1], sys.argv[2])
