// Controle des licences npm (Guide C4).
// Usage, depuis realisation/src/web : pnpm licenses list --json | node ../../../.github/licenses/check-npm-licenses.mjs
import { existsSync, readdirSync, readFileSync } from 'node:fs';

const readJson = (path) => JSON.parse(readFileSync(path, 'utf8'));
const { allowed, transitiveToolingOnly } = readJson(
  new URL('./npm-allowed-licenses.json', import.meta.url),
);

// Les licences d'outillage transitif sont refusees pour une dependance directe du monorepo.
const manifests = ['package.json'];
for (const root of ['apps', 'packages']) {
  for (const name of readdirSync(root)) {
    const manifest = `${root}/${name}/package.json`;
    if (existsSync(manifest)) manifests.push(manifest);
  }
}
const direct = new Set(
  manifests.flatMap((path) => {
    const { dependencies, devDependencies, peerDependencies } = readJson(path);
    return Object.keys({ ...dependencies, ...devDependencies, ...peerDependencies });
  }),
);

// Expression SPDX simple : "A OR B" (une suffit), "A AND B" (toutes requises).
const accepts = (expression, licenses) =>
  expression
    .replace(/[()]/g, '')
    .split(/\s+OR\s+/)
    .some((choice) => choice.split(/\s+AND\s+/).every((id) => licenses.includes(id)));

const inventory = JSON.parse(readFileSync(0, 'utf8'));
const rejected = [];
let count = 0;
for (const [license, packages] of Object.entries(inventory)) {
  for (const { name, versions } of packages) {
    count += 1;
    const licenses = direct.has(name) ? allowed : [...allowed, ...transitiveToolingOnly];
    if (!accepts(license, licenses)) {
      rejected.push(`${name}@${(versions ?? []).join(',')} : ${license}`);
    }
  }
}

if (count === 0) {
  console.error('Inventaire de licences vide : controle non concluant.');
  process.exit(1);
}
if (rejected.length > 0) {
  console.error(`Licences non autorisees (Guide C4) :\n${rejected.join('\n')}`);
  process.exit(1);
}
console.log(`${count} paquets npm controles, aucune licence non autorisee.`);
