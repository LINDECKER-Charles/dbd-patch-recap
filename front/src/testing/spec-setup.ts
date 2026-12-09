/**
 * Les fichiers de spec partagent un même jsdom (le builder lance Vitest sans isolation) : ce que
 * l'appareil retient repart vide avant chaque test.
 */
beforeEach(() => {
  localStorage.clear();
});
