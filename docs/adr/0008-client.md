# 0008 — Récap chargé en une fois, filtré côté client

## Contexte

Les filtres (rôle, catégorie, nature, élément) se combinent et le compte de résultats suit
(F4). Le dernier récap doit rester lisible hors ligne. Le volume est modeste.

## Décision

- `GET /api/recap` renvoie l'intervalle entier, regroupé par élément ; filtres, comptes et vue
  chronologique sont dérivés dans le client.
- Cache hors ligne en IndexedDB : dernier récap, fiches et patchs consultés, stratégie réseau
  d'abord.
- Date de dernière partie conservée sur l'appareil ; pas de compte utilisateur.
- Bureau (Q8) : la même application en PWA, Tauri reporté.

## Conséquences

- La charge d'un récap long est compressée (Brotli) et revalidée par `ETag`.
