# 0002 — Intervalle en dates civiles UTC, bornes incluses

## Contexte

Le joueur exprime son absence par une date (« ma dernière partie ») ou une version. Un patch
peut sortir le jour même de la dernière partie.

## Décision

- Un intervalle est un couple de dates civiles, `from` et `to`, **toutes deux incluses**.
- La date d'un patch est la date UTC de publication de sa note principale.
- Une version se convertit en cette date (`fromVersion=10.2.0` inclut 10.2.0).
- `to` vaut par défaut la date du jour.

## Conséquences

- Un patch publié le jour de la dernière partie apparaît : on montre trop plutôt que pas assez.
- Les tests d'API couvrent les deux bornes (patch le jour de `from`, le jour de `to`, la veille,
  le lendemain).
