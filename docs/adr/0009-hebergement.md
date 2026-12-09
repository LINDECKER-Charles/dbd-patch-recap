# 0009 — VPS partagé derrière l'edge d'infra-vps

## Contexte

L'hôte mutualisé de l'utilisateur porte déjà BBLR et LoDb ; son infrastructure partagée (edge
Caddy, observabilité, sauvegardes, veille des stagings) appartient au dépôt `infra-vps`.

## Décision

- Piles Compose `dbd-recap-staging` et `dbd-recap-prod`. Seul `web` rejoint le réseau `edge`,
  par un label `caddy` ; l'API est relayée sous `/api/` par nginx.
- Images construites une fois (GHCR), promues par re-étiquetage `dev → test → main`.
- Migrations par un service ponctuel `migrate` (bundle EF), jamais au démarrage de l'API.
- L'API lit sous un rôle PostgreSQL en lecture seule.
- Le worker écrit sous son propre rôle (`dbd_recap_worker` : SELECT, INSERT, UPDATE, DELETE, ni DDL
  ni superutilisateur) ; seul `migrate` garde le propriétaire de la base.

## Conséquences

- La publication demande un dépôt distant, un domaine, des secrets et une clé SSH : voir
  [devops/SECRETS.md](../devops/SECRETS.md). Rien n'a été publié.
