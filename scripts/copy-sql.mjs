// Copia el catálogo SQL (recurso versionado) junto al JS compilado del main.
import * as fs from 'node:fs';
import * as path from 'node:path';
const src = path.join('electron', 'main', 'sql', 'catalog');
const dst = path.join('dist-electron', 'main', 'sql', 'catalog');
fs.mkdirSync(dst, { recursive: true });
for (const f of fs.readdirSync(src)) fs.copyFileSync(path.join(src, f), path.join(dst, f));
console.log('catálogo SQL →', dst);
