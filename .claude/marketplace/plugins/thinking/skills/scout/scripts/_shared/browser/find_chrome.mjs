// Cherche le chemin du navigateur du poste : Chromium, puis Chrome (Linux, Mac). Aucune dépendance (Node >= 22).
//
//   findChrome()   CHROME_PATH s'il désigne un fichier, sinon Chromium puis Chrome installés sur le système.
//                  Rend le chemin, ou undefined. La même recherche pour tous, avec ou sans fenêtre.
// Les navigateurs téléchargés par Playwright ou Puppeteer ne sont pas cherchés : leurs dossiers changent de nom d'une
// version à l'autre (décision du 07/12/2026). Pour en utiliser un, ou un autre navigateur, régler CHROME_PATH.
//
// Import par un script : par la copie ./_shared/browser/find_chrome.mjs, à côté du script (faite par script, jamais
// modifiée à la main ; ce fichier importe le contrat par ../contract/, copié à côté)
//   const { findChrome } = await import(new URL('./_shared/browser/find_chrome.mjs', import.meta.url).href);
//
// Lancé seul (par l'installateur, plugins/setup/scripts/install.py) : node find_chrome.mjs
//   0  {"ok": true, "result": {"path": "..."}}
//   10 usage-unknown-option ; 20 device-tool-missing (aucun navigateur trouvé)
import { realpathSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const CONTRACT_MODULE = new URL('../contract/exit_code_contract.mjs', import.meta.url).href;
// Dans l'ordre de préférence : les noms cherchés dans le PATH, puis l'application Mac.
const BROWSERS = [
  { commands: ['chromium', 'chromium-browser'], macApplication: '/Applications/Chromium.app/Contents/MacOS/Chromium' },
  { commands: ['google-chrome', 'google-chrome-stable'], macApplication: '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome' },
];

function systemCandidates() {
  const folders = (process.env.PATH || '').split(':').filter(Boolean);
  return BROWSERS.flatMap(({ commands, macApplication }) =>
    [...folders.flatMap(folder => commands.map(command => join(folder, command))), macApplication]);
}

function isFile(path) {
  try {
    return statSync(path).isFile();
  } catch {
    return false;
  }
}

export function findChrome() {
  return [process.env.CHROME_PATH, ...systemCandidates()].find(path => path && isFile(path));
}

async function main(argv) {
  const contract = await import(CONTRACT_MODULE);
  if (argv.length) return contract.error(10, 'usage-unknown-option', `option inconnue : ${argv[0]}`, undefined, { hint: 'aucune option' });
  const found = findChrome();
  if (!found) {
    return contract.error(20, 'device-tool-missing', 'aucun Chromium ni Chrome trouvé', undefined,
      { hint: 'installer Chromium ou Chrome, ou régler CHROME_PATH' });
  }
  return contract.ok({ path: found });
}

if (process.argv[1] && realpathSync(process.argv[1]) === realpathSync(fileURLToPath(import.meta.url))) {
  const { run } = await import(CONTRACT_MODULE);
  process.exit(await run(main, { script: 'find_chrome.mjs' }));
}
