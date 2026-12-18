// Contrat de sortie des scripts Node (référentiel des codes et bloc de démarrage : voir l'en-tête de exit_code_contract.py).
// Équivalent de exit_code_contract.py ; mêmes champs, mêmes noms.
//
//   ok(result, project)                          écrit le JSON de succès sur la sortie standard, rend 0
//   error(code, name, message, project, extra)   écrit le JSON d'erreur (extra : {hint, retry, details}), rend le code
//   warn(project, script, code, name, message, hint)   ajoute une ligne dans ~/.claude/script-warnings.jsonl (n'échoue jamais)
//   run(main, {project, script, mode, timeout})  appelle main(argv) -> code ; plantage non prévu -> 1 (open) ou 2 (closed) avec JSON ;
//                                                délai interne dépassé -> 40. À utiliser : process.exit(await run(main, {...}))
//                                                LIMITE : ce délai ne coupe pas un appel bloquant (execSync, spawnSync, long calcul),
//                                                il ne se déclenche qu'après. Une commande lancée ainsi porte son propre `timeout`.
//   validate(text, code)                         contrôle la sortie d'un script (sortie standard, code de sortie) ; rend la liste des défauts
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const DEFAULT_PROJECT = 'redlab-toolbox';
const REQUIRED_ERROR_FIELDS = ['ok', 'code', 'name', 'project', 'message'];
const REQUIRED_SUCCESS_FIELDS = ['ok', 'code', 'project', 'result'];
const OPTIONAL_ERROR_FIELDS = ['hint', 'retry', 'details'];

export function warningsFile() {
  return process.env.REDLAB_SCRIPT_WARNINGS_FILE || path.join(os.homedir(), '.claude', 'script-warnings.jsonl');
}

function localDate() {  // heure locale sans fuseau, comme les modules Python et shell (toISOString donne l'heure UTC)
  const now = new Date();
  return new Date(now.getTime() - now.getTimezoneOffset() * 60_000).toISOString().slice(0, 19);
}

export function warn(project, script, code, name, message, hint) {
  const line = { date: localDate(), project, script, code, name, message };
  if (hint) line.hint = hint;
  try {
    const file = warningsFile();
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.appendFileSync(file, JSON.stringify(line) + '\n');
  } catch (e) {
    line.not_written = String(e);
  }
  return line;
}

export function ok(result = {}, project = DEFAULT_PROJECT, warnings = null) {
  const body = { ok: true, code: 0, project, result };
  if (warnings && warnings.length) body.warnings = warnings;
  console.log(JSON.stringify(body));
  return 0;
}

export function error(code, name, message, project = DEFAULT_PROJECT, extra = {}, stream = 'stdout') {
  const body = { ok: false, code, name, project, message };
  for (const field of OPTIONAL_ERROR_FIELDS) if (extra[field] !== undefined) body[field] = extra[field];
  (stream === 'stderr' ? console.error : console.log)(JSON.stringify(body));
  return code;
}

export async function run(main, { project = DEFAULT_PROJECT, script = '?', mode = 'open', timeout = null, stream = 'stdout' } = {}) {
  const failureCode = mode === 'closed' ? 2 : 1;
  let timer = null;
  try {
    const race = [Promise.resolve().then(() => main(process.argv.slice(2)))];
    if (timeout) {
      race.push(new Promise((_, reject) => { timer = setTimeout(() => reject(new Error('__timeout__')), timeout * 1000); }));
    }
    const code = await Promise.race(race);
    return code ?? 0;
  } catch (e) {
    if (e && e.message === '__timeout__') {
      warn(project, script, 40, 'timeout', `délai interne dépassé (${timeout} s)`);
      return error(40, 'timeout', `le script a dépassé son délai interne de ${timeout} s`, project, { details: { timeout_s: timeout } }, stream);
    }
    if (e && e.exitCode) {  // erreur classée : throw Object.assign(new Error(msg), {exitCode: 13, errorName: 'usage-input-not-found', hint: '…'})
      return error(e.exitCode, e.errorName, e.message, project, { hint: e.hint, details: e.details, retry: e.retry }, stream);
    }
    warn(project, script, failureCode, 'unclassified-failure', String(e && e.message || e));
    return error(failureCode, 'unclassified-failure', String(e && e.message || e), project,
      { hint: 'bug du script : voir details.trace', details: { trace: String(e && e.stack || '').split('\n').slice(0, 4) } }, stream);
  } finally {
    if (timer) clearTimeout(timer);
  }
}

export function validate(text, code) {
  if (!text.trim()) return ['sortie vide : un script qui réussit écrit toujours son JSON, une sortie vide est une panne'];
  let body;
  try {
    body = JSON.parse(text);
  } catch {
    return ["sortie qui n'est pas du JSON"];
  }
  if (body === null || typeof body !== 'object' || Array.isArray(body)) return ["le JSON n'est pas un objet"];
  const faults = [];
  if (body.ok === true) {
    for (const f of REQUIRED_SUCCESS_FIELDS) if (!(f in body)) faults.push(`champ manquant : ${f}`);
    if (code !== 0) faults.push(`ok vrai mais code de sortie ${code}`);
    if (body.code !== 0) faults.push(`ok vrai mais champ code = ${JSON.stringify(body.code)}`);
  } else if (body.ok === false) {
    for (const f of REQUIRED_ERROR_FIELDS) if (!(f in body)) faults.push(`champ manquant : ${f}`);
    if (body.code !== code) faults.push(`le champ code (${JSON.stringify(body.code)}) n'est pas le code de sortie (${code})`);
    if (code === 0) faults.push('ok faux avec le code de sortie 0');
    const unknown = Object.keys(body).filter((f) => !REQUIRED_ERROR_FIELDS.includes(f) && !OPTIONAL_ERROR_FIELDS.includes(f));
    if (unknown.length) faults.push(`champs hors contrat : ${unknown.join(', ')}`);
  } else {
    faults.push('champ ok absent ou pas un booléen');
  }
  return faults;
}
