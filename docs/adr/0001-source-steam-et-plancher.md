# 0001 — Steam seule source, plancher de couverture 6.0.1

## Contexte

Les forums de Behaviour, où vivaient les notes de patch, sont fermés depuis octobre 2026. Les
annonces Steam (`ISteamNews/GetNewsForApp/v2`, app 381210) sont officielles, vivantes et
interrogeables. Le wiki, nightlight.gg et dbd-info.com sont écartés par décision de
l'utilisateur ; `dbd.tricky.lol` refuse l'accès automatisé.

Mesure sur les 952 annonces (2016-02 → 2026-12) : jusqu'en 2022, Steam ne porte souvent qu'un
résumé renvoyant au forum. À partir de `6.0.1` (16 juin 2022), chaque version live a sa note
complète, sauf `9.3.1` (aucune annonce).

## Décision

- Source unique : annonces Steam, archivées brutes et hachées.
- Plancher de couverture : `6.0.1`. Les patchs antérieurs sont archivés et listés, marqués
  incomplets ; le récap signale un intervalle qui commence avant le plancher.
- Trous connus après le plancher déclarés en configuration (`9.3.1`).

## Conséquences

- La promesse « depuis 2016 » du cadrage n'est pas tenue : l'interface affiche le plancher.
- Un complément par les archives Wayback du forum reste possible, derrière la même interface de
  collecte, sans changer le schéma.
