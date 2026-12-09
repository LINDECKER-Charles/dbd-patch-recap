#!/usr/bin/env node
/**
 * Génère le thème du front depuis la charte (design/charte/project) :
 *   - src/theme/tokens.css     : variables CSS et classes typographiques .ts-* depuis tokens.json ;
 *   - src/theme/composants.css : copie de components/bundle.css sans les règles propres aux aperçus.
 *
 * Les deux fichiers sont versionnés : l'image Docker ne reçoit que front/, sans la charte. Charte
 * absente et fichiers présents : rien à faire. Charte absente et fichiers absents : échec.
 *
 * Usage : node tools/design/generate-tokens.mjs [--check]
 *   --check : échoue si les fichiers versionnés ne correspondent plus à la charte.
 * Variable DBD_CHARTE_DIR : autre dossier de charte (tests, CI).
 */
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const FRONT_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const DEFAULT_CHARTE_DIR = resolve(FRONT_ROOT, '..', 'design', 'charte', 'project');
const DEFAULT_OUT_DIR = join(FRONT_ROOT, 'src', 'theme');

/** Styles composés en capitales : l'information n'est pas portée par tokens.json. */
const UPPERCASE_STYLES = new Set([
  'titre-ecran',
  'titre-page',
  'titre-section',
  'bouton',
  'etiquette',
  'meta',
]);
const TABULAR_STYLES = new Set(['version']);

/** Sélecteurs propres aux pages d'aperçu de la charte, retirés de la copie. */
export const PREVIEW_SELECTORS = [
  'body',
  '.pr-apercu',
  '.pr-apercu--colonne',
  '.pr-mobile',
  '.pr-exemple',
  '.pr-figure',
];

const HEADER = (source) =>
  `/* Fichier généré par tools/design/generate-tokens.mjs depuis ${source}.\n` +
  `   Ne pas éditer : modifier la charte puis relancer \`npm run tokens\`. */\n`;

function tokenValue(value) {
  const reference = /^\{(.+)\}$/.exec(String(value));
  return reference ? `var(--${reference[1]})` : String(value);
}

function tokenList(group, label) {
  if (!group || !Array.isArray(group.tokens)) {
    throw new Error(`tokens.json : groupe « ${label} » absent ou sans tokens[].`);
  }
  return group.tokens;
}

/** Construit tokens.css à partir du contenu de tokens.json. */
export function renderTokensCss(tokens) {
  const declarations = [];
  for (const [label, group] of [
    ['color', tokens.color],
    ['spacing', tokens.spacing],
    ['radius', tokens.radius],
    ['shadow', tokens.shadow],
    ['forme', tokens.forme],
  ]) {
    for (const token of tokenList(group, label)) {
      if (!token.name || token.value === undefined) {
        throw new Error(`tokens.json : jeton incomplet dans « ${label} ».`);
      }
      declarations.push(`  --${token.name}: ${tokenValue(token.value)};`);
    }
  }
  const families = tokens.type?.families ?? {};
  for (const [name, stack] of Object.entries(families)) {
    declarations.push(`  --font-${name}: ${stack};`);
  }
  if (!families.titre || !families.texte) {
    throw new Error('tokens.json : familles « titre » et « texte » attendues.');
  }

  const classes = [];
  for (const group of tokens.type?.groups ?? []) {
    for (const style of group.styles ?? []) {
      const rules = [
        `font: ${style.fontWeight} ${style.fontSize}/${style.lineHeight} var(--font-${group.family});`,
      ];
      if (style.letterSpacing !== undefined) {
        rules.push(`letter-spacing: ${style.letterSpacing};`);
      }
      if (UPPERCASE_STYLES.has(style.name)) {
        rules.push('text-transform: uppercase;');
      }
      if (TABULAR_STYLES.has(style.name)) {
        rules.push('font-variant-numeric: tabular-nums;');
      }
      classes.push(`.ts-${style.name} {\n  ${rules.join('\n  ')}\n}`);
    }
  }
  if (classes.length === 0) {
    throw new Error('tokens.json : aucun style typographique.');
  }

  return (
    HEADER('design/charte/project/tokens.json') +
    `\n:root {\n  color-scheme: dark;\n${declarations.join('\n')}\n}\n\n${classes.join('\n\n')}\n`
  );
}

/** Découpe une feuille en instructions de premier niveau (commentaires, règles, at-rules). */
function splitTopLevel(css) {
  const statements = [];
  let index = 0;
  while (index < css.length) {
    if (/\s/.test(css[index])) {
      index += 1;
      continue;
    }
    if (css.startsWith('/*', index)) {
      const end = css.indexOf('*/', index + 2);
      if (end < 0) throw new Error('bundle.css : commentaire non fermé.');
      statements.push({ kind: 'comment', text: css.slice(index, end + 2) });
      index = end + 2;
      continue;
    }
    const open = css.indexOf('{', index);
    if (open < 0)
      throw new Error(`bundle.css : texte hors règle près de « ${css.slice(index, index + 40)} ».`);
    let depth = 0;
    let cursor = open;
    for (; cursor < css.length; cursor += 1) {
      if (css[cursor] === '{') depth += 1;
      else if (css[cursor] === '}') {
        depth -= 1;
        if (depth === 0) break;
      }
    }
    if (depth !== 0) throw new Error('bundle.css : accolades déséquilibrées.');
    statements.push({
      kind: 'rule',
      prelude: css.slice(index, open).trim(),
      text: css.slice(index, cursor + 1),
    });
    index = cursor + 1;
  }
  return statements;
}

/** Copie bundle.css sans les règles d'aperçu ; échoue si la charte a changé de forme. */
export function filterBundleCss(bundle) {
  const css = bundle.replace(/\r\n/g, '\n');
  const found = new Set();
  const kept = [];
  for (const statement of splitTopLevel(css)) {
    if (statement.kind === 'comment' || statement.prelude.startsWith('@')) {
      kept.push(statement.text);
      continue;
    }
    const selectors = statement.prelude.split(',').map((selector) => selector.trim());
    const preview = selectors.filter((selector) => PREVIEW_SELECTORS.includes(selector));
    if (preview.length === 0) {
      kept.push(statement.text);
      continue;
    }
    if (preview.length !== selectors.length) {
      throw new Error(
        `bundle.css : la règle « ${statement.prelude} » mêle aperçu et composant ; adapter le générateur.`,
      );
    }
    preview.forEach((selector) => found.add(selector));
  }
  const missing = PREVIEW_SELECTORS.filter((selector) => !found.has(selector));
  if (missing.length > 0) {
    throw new Error(
      `bundle.css : sélecteurs d'aperçu introuvables (${missing.join(', ')}) ; la charte a changé, adapter le générateur.`,
    );
  }
  return `${HEADER('design/charte/project/components/bundle.css')}\n${kept.join('\n\n')}\n`;
}

/** Point d'entrée testable : renvoie le code de sortie. */
export function run({ charteDir, outDir, check, log = console.log, error = console.error }) {
  const tokensPath = join(charteDir, 'tokens.json');
  const bundlePath = join(charteDir, 'components', 'bundle.css');
  const outputs = {
    tokens: join(outDir, 'tokens.css'),
    components: join(outDir, 'composants.css'),
  };

  if (!existsSync(tokensPath) || !existsSync(bundlePath)) {
    if (existsSync(outputs.tokens) && existsSync(outputs.components)) {
      log(`tokens : charte introuvable (${charteDir}), fichiers générés conservés.`);
      return 0;
    }
    error(`tokens : charte introuvable (${charteDir}) et aucun fichier généré dans ${outDir}.`);
    return 1;
  }

  const generated = {
    tokens: renderTokensCss(JSON.parse(readFileSync(tokensPath, 'utf8'))),
    components: filterBundleCss(readFileSync(bundlePath, 'utf8')),
  };

  const stale = Object.keys(outputs).filter(
    (key) => !existsSync(outputs[key]) || readFileSync(outputs[key], 'utf8') !== generated[key],
  );
  if (check) {
    if (stale.length > 0) {
      error(
        `tokens : fichiers périmés (${stale.map((key) => outputs[key]).join(', ')}) ; lancer npm run tokens.`,
      );
      return 1;
    }
    log('tokens : thème à jour.');
    return 0;
  }
  mkdirSync(outDir, { recursive: true });
  for (const key of stale) {
    writeFileSync(outputs[key], generated[key], 'utf8');
  }
  log(
    stale.length > 0
      ? `tokens : ${stale.length} fichier(s) régénéré(s).`
      : 'tokens : thème à jour.',
  );
  return 0;
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  try {
    process.exitCode = run({
      charteDir: process.env['DBD_CHARTE_DIR']
        ? resolve(process.env['DBD_CHARTE_DIR'])
        : DEFAULT_CHARTE_DIR,
      outDir: DEFAULT_OUT_DIR,
      check: process.argv.includes('--check'),
    });
  } catch (cause) {
    console.error(`tokens : ${cause instanceof Error ? cause.message : String(cause)}`);
    process.exitCode = 1;
  }
}
