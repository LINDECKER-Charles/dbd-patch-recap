/**
 * Pictogrammes maison de la charte (ADR 0011) : tracés originaux, aucun visuel de Behaviour, donc
 * servis partout, Q10 ou non. Grille de 24, un seul tracé au trait par pictogramme (sans
 * remplissage) : l'épaisseur se règle en CSS (`.pr-picto`), à toutes les tailles.
 */
export const PICTO_PATHS = {
  // ---------- Familles d'éléments ----------
  /** Couteau. */
  tueur: 'M21 3L8.9 11.9l3.2 3.2zM7 10.5l6.5 6.5M10.3 13.7L4 20',
  /** Buste. */
  survivant:
    'M8.5 7a3.5 3.5 0 1 0 7 0a3.5 3.5 0 1 0-7 0M4.5 21v-1.5a5 5 0 0 1 5-5h5a5 5 0 0 1 5 5V21',
  /** Éclair. */
  pouvoir: 'M13.5 2.5L5 13.5h6l-1 8 8.5-11h-6z',
  /** Losange doublé, la forme des compétences. */
  competence: 'M12 2.5l9.5 9.5-9.5 9.5L2.5 12zM12 8l4 4-4 4-4-4z',
  /** Pièce de puzzle : ce qui se greffe à un pouvoir ou à un objet. */
  addon: 'M5 8h4a2 2 0 1 1 4 0h4v4a2 2 0 1 1 0 4v4H5z',
  /** Caisse à outils. */
  objet: 'M3 9h18v11H3zM8.5 9V6h7v3M3 13.5h18M10.5 12v3h3v-3',
  /** Bougie. */
  offrande:
    'M8.5 11h7v10.5h-7zM12 11V8.5M12 2.5c1.5 1.5 2 2.6 2 3.6a2 2 0 0 1-4 0c0-1 .5-2.1 2-3.6z',
  /** Carte pliée. */
  map: 'M3 6l6-3 6 3 6-3v15l-6 3-6-3-6 3zM9 3v15M15 6v15',
  /** Arche d'entrée. */
  royaume: 'M4 21V11a8 8 0 0 1 16 0v10M2.5 21h19M9 21v-6a3 3 0 0 1 6 0v6',
  /** Livre ouvert. */
  chapitre:
    'M2.5 5h6.5a3 3 0 0 1 3 3v12.5a2 2 0 0 0-2-2H2.5zM21.5 5H15a3 3 0 0 0-3 3v12.5a2 2 0 0 1 2-2h7.5z',
  /** Fanion. */
  mode: 'M5.5 21.5V2.5M5.5 4h12l-2.5 4 2.5 4h-12',
  /** Roue dentée. */
  systeme:
    'M6.5 12a5.5 5.5 0 1 0 11 0a5.5 5.5 0 1 0-11 0M10 12a2 2 0 1 0 4 0a2 2 0 1 0-4 0M12 2.5v4M12 17.5v4M2.5 12h4M17.5 12h4M5.3 5.3l2.8 2.8M15.9 15.9l2.8 2.8M5.3 18.7l2.8-2.8M15.9 8.1l2.8-2.8',

  // ---------- Natures de changement ----------
  ajout: 'M3 12a9 9 0 1 0 18 0a9 9 0 1 0-18 0M12 7.5v9M7.5 12h9',
  buff: 'M12 20.5v-17M5 10.5l7-7 7 7',
  nerf: 'M12 3.5v17M5 13.5l7 7 7-7',
  refonte: 'M20 12a8 8 0 0 1-14.3 4.9M4 12a8 8 0 0 1 14.3-4.9M18.5 2.5v4.6h-4.6M5.5 21.5v-4.6h4.6',
  retrait: 'M3 12a9 9 0 1 0 18 0a9 9 0 1 0-18 0M7.5 12h9',
  /** Insecte : un correctif est la réparation d'un bug. */
  correctif:
    'M8.5 7.5a3.5 3.5 0 0 1 7 0M7 9h10v5.5a5 5 0 0 1-10 0zM12 9v10.5M2.5 13H7M17 13h4.5M3.5 7.5L7 9.5M20.5 7.5L17 9.5M3.5 19.5L7 17M20.5 19.5L17 17',
  /** Cœur : le confort de jeu. */
  confort: 'M12 20.5L4.6 13.1a4.6 4.6 0 0 1 6.5-6.5l.9.9.9-.9a4.6 4.6 0 0 1 6.5 6.5z',
  'non-classee': 'M8.5 9a3.5 3.5 0 1 1 5 3.2c-.9.4-1.5 1.1-1.5 2.1v1.2M12 19v1.5',

  // ---------- Catégories propres (les autres reprennent la famille) ----------
  /** Étoile à quatre branches : la nouveauté. */
  nouveau: 'M12 2.5l2.4 7.1 7.1 2.4-7.1 2.4-2.4 7.1-2.4-7.1L2.5 12l7.1-2.4z',
  /** Écran. */
  interface: 'M2.5 4.5h19v12.5h-19zM8 21h8M12 17v4',
  /** Billet. */
  evenement: 'M2.5 7h19v3.2a1.8 1.8 0 0 0 0 3.6V17h-19v-3.2a1.8 1.8 0 0 0 0-3.6zM15 7v10',
  autre:
    'M3.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0-3 0M10.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0-3 0M17.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0-3 0',

  // ---------- Types de patch propres ----------
  /** Signet : la mise à jour de mi-chapitre. */
  'mi-chapitre': 'M6 2.5h12v19l-6-4-6 4z',
  /** Fiole : le serveur de test public. */
  ptb: 'M9 2.5h6M10 2.5v6.5l-5.5 10.2a1.5 1.5 0 0 0 1.3 2.3h12.4a1.5 1.5 0 0 0 1.3-2.3L14 9V2.5M6.8 15h10.4',
  /** Flamme : le correctif urgent. */
  hotfix:
    'M12 2.5c3 4 5.5 6.8 5.5 10.5a5.5 5.5 0 0 1-11 0c0-2.2 1-3.9 2.3-5 0 2.2 1.1 3.5 2.2 3.5 0-3.3 0-6 1-9z',
  /** Serveurs empilés. */
  backend: 'M3.5 3.5h17v7h-17zM3.5 13.5h17v7h-17zM7 7h2M7 17h2',

  // ---------- Rôles et choix ----------
  /** Deux bustes : tueurs et survivants. */
  'les-deux':
    'M5.5 7a3 3 0 1 0 6 0a3 3 0 1 0-6 0M2 20.5V19a4.5 4.5 0 0 1 4.5-4.5h4A4.5 4.5 0 0 1 15 19v1.5M14.5 4.1a3 3 0 0 1 0 5.8M17.5 14.6A4.5 4.5 0 0 1 22 19v1.5',
  /** Quatre cases : aucune restriction. */
  tout: 'M3.5 3.5h7v7h-7zM13.5 3.5h7v7h-7zM3.5 13.5h7v7h-7zM13.5 13.5h7v7h-7z',
} as const satisfies Readonly<Record<string, string>>;

export type PictoName = keyof typeof PICTO_PATHS;
