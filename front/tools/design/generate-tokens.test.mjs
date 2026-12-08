import assert from 'node:assert/strict';
import { mkdtempSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { after, describe, it } from 'node:test';
import { filterBundleCss, PREVIEW_SELECTORS, renderTokensCss, run } from './generate-tokens.mjs';

const TOKENS = {
  color: {
    tokens: [
      { name: 'fond', value: '#000000' },
      { name: 'texte', value: '#ffffff' },
      { name: 'focus', value: '{texte}' },
    ],
  },
  spacing: { tokens: [{ name: 'espace-1', value: '4px' }] },
  radius: { tokens: [{ name: 'rayon-nul', value: '0' }] },
  shadow: { tokens: [{ name: 'ombre-focus', value: '0 0 3px 2px #000000' }] },
  forme: { tokens: [{ name: 'biseau', value: 'polygon(8px 0,100% 0)' }] },
  type: {
    families: { titre: '"Roboto Condensed", Arial', texte: 'Roboto, Arial' },
    groups: [
      {
        family: 'titre',
        styles: [
          {
            name: 'bouton',
            fontSize: '16px',
            lineHeight: '16px',
            fontWeight: 700,
            letterSpacing: '0.05em',
          },
          {
            name: 'version',
            fontSize: '20px',
            lineHeight: '24px',
            fontWeight: 700,
            letterSpacing: '0',
          },
        ],
      },
    ],
  },
};

const BUNDLE = [
  '/* en-tête */',
  'body { margin: 0; }',
  ':focus-visible { outline: 2px solid var(--focus); }',
  '.pr-apercu { display: flex; }',
  '.pr-apercu--colonne { flex-direction: column; }',
  '.pr-mobile { width: 390px; }',
  '.pr-exemple { margin: 0; }',
  '.pr-figure { display: grid; }',
  '.pr-btn { display: inline-flex; }',
  '@media (min-width: 720px) { .pr-etat__colonnes { grid-template-columns: 1fr 1fr; } }',
].join('\n');

const workspace = mkdtempSync(join(tmpdir(), 'dbd-tokens-'));
after(() => rmSync(workspace, { recursive: true, force: true }));

describe('renderTokensCss', () => {
  it('résout les références et compose les styles typographiques', () => {
    const css = renderTokensCss(TOKENS);
    assert.match(css, /--focus: var\(--texte\);/);
    assert.match(css, /--font-titre: "Roboto Condensed", Arial;/);
    assert.match(css, /\.ts-bouton \{[^}]*text-transform: uppercase;/);
    assert.match(css, /\.ts-version \{[^}]*font-variant-numeric: tabular-nums;/);
    assert.doesNotMatch(css, /Impact/i);
  });

  it('refuse un tokens.json sans groupe attendu', () => {
    assert.throws(() => renderTokensCss({ ...TOKENS, radius: undefined }), /radius/);
  });
});

describe('filterBundleCss', () => {
  it('retire les règles d’aperçu et garde composants et media queries', () => {
    const css = filterBundleCss(BUNDLE);
    for (const selector of PREVIEW_SELECTORS) {
      assert.ok(!css.includes(`\n${selector} {`), `${selector} devrait être retiré`);
    }
    assert.match(css, /:focus-visible/);
    assert.match(css, /\.pr-btn \{/);
    assert.match(css, /@media \(min-width: 720px\)/);
  });

  it('échoue si un sélecteur d’aperçu a disparu de la charte', () => {
    assert.throws(
      () => filterBundleCss(BUNDLE.replace('.pr-mobile { width: 390px; }', '')),
      /pr-mobile/,
    );
  });

  it('échoue sur une règle qui mêle aperçu et composant', () => {
    assert.throws(() => filterBundleCss(`${BUNDLE}\n.pr-figure, .pr-btn { gap: 0; }`), /mêle/);
  });
});

describe('run', () => {
  const quiet = { log: () => undefined, error: () => undefined };

  it('écrit puis valide les fichiers depuis une charte', () => {
    const charteDir = join(workspace, 'charte');
    const outDir = join(workspace, 'out');
    mkdirSync(join(charteDir, 'components'), { recursive: true });
    writeFileSync(join(charteDir, 'tokens.json'), JSON.stringify(TOKENS));
    writeFileSync(join(charteDir, 'components', 'bundle.css'), BUNDLE);

    assert.equal(run({ charteDir, outDir, check: true, ...quiet }), 1);
    assert.equal(run({ charteDir, outDir, check: false, ...quiet }), 0);
    assert.equal(run({ charteDir, outDir, check: true, ...quiet }), 0);
    assert.match(readFileSync(join(outDir, 'tokens.css'), 'utf8'), /--fond: #000000;/);
  });

  it('conserve les fichiers générés quand la charte est absente', () => {
    const outDir = join(workspace, 'out');
    assert.equal(run({ charteDir: join(workspace, 'absente'), outDir, check: false, ...quiet }), 0);
  });

  it('échoue sans charte ni fichier généré', () => {
    const outDir = join(workspace, 'vide');
    assert.equal(run({ charteDir: join(workspace, 'absente'), outDir, check: false, ...quiet }), 1);
  });
});
