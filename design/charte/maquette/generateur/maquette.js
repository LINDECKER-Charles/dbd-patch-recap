(() => {
  const zone = document.getElementById('assets');
  const champ = document.getElementById('mq-filtre');
  const compte = document.getElementById('mq-compte');
  if (!zone || !champ) return;

  const normaliser = (texte) => texte.toLowerCase().normalize('NFD').replace(/\p{Mn}/gu, '');
  const entrees = [...zone.querySelectorAll('[data-q]')];
  const groupes = [...zone.querySelectorAll('[data-groupe]')];
  const rolesParSection = new Map();

  const appliquer = () => {
    const requete = normaliser(champ.value.trim());
    let visibles = 0;
    for (const entree of entrees) {
      const role = rolesParSection.get(entree.closest('.mq-famille')) ?? '';
      const roleEntree = entree.closest('[data-role]')?.dataset.role ?? '';
      const retenue = entree.dataset.q.includes(requete) && (!role || roleEntree === role);
      entree.hidden = !retenue;
      if (retenue) visibles += 1;
    }
    for (const groupe of groupes) groupe.hidden = !groupe.querySelector('[data-q]:not([hidden])');
    compte.innerHTML = `<strong>${visibles}</strong> ${visibles > 1 ? "entrées affichées" : "entrée affichée"} sur ${entrees.length}`;
  };

  zone.addEventListener('click', (evenement) => {
    const bouton = evenement.target.closest('[data-role-filtre]');
    if (!bouton) return;
    const section = bouton.closest('.mq-famille');
    rolesParSection.set(section, bouton.dataset.roleFiltre);
    for (const autre of section.querySelectorAll('[data-role-filtre]')) {
      autre.setAttribute('aria-pressed', String(autre === bouton));
    }
    appliquer();
  });
  champ.addEventListener('input', appliquer);
  appliquer();
})();
