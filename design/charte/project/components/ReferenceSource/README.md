# ReferenceSource

Rattache chaque changement affiché à sa note et à sa section d'origine (F9) : en lien court dans une carte, en bloc complet dans le détail.

**Le consommateur fournit** : la version, le chemin de section tel qu'il est écrit dans la note (en anglais), le texte d'origine de la ligne, l'URL de la note, la source (Steam, site officiel…), la date de publication et la date d'archivage.

- Lien court (`pr-source`) : « 10.3.0 · Survivor Perks » + glyphe de lien externe, style `meta`, hauteur `cible-tactile`.
- Bloc (`pr-ref`) : fond `fond`, cadre 1 px `surface-haute` sur tout le tour (pas d'accent latéral), citation en style `citation` entre guillemets français, `lang="en"`.
- Libellé du lien : « Lire la note d'origine ». Il ouvre la note dans le navigateur du système.
- Si la note d'origine n'est plus en ligne, garder le bloc et remplacer le lien par « Copie archivée le … ».
