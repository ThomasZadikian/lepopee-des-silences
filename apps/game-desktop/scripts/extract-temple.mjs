import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
import { cpSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { tmpdir } from 'node:os';

const [repo, project] = process.argv.slice(2);
if (!repo || !project) throw Error('Usage: node extract-temple.mjs <racine du dépôt> <racine Godot>');
const app = resolve(repo, 'apps/game-client');
const temple = resolve(app, 'src/features/temple');
const req = createRequire(resolve(app, 'package.json'));
const { rolldown } = await import(pathToFileURL(req.resolve('rolldown')).href);
const temp = mkdtempSync(join(tmpdir(), 'iw-extract-temple-'));
try {
  const script = join(temp, 'entry.mjs');
  writeFileSync(script, `
    export * from ${JSON.stringify(join(temple, 'temple.ts'))};
    export * from ${JSON.stringify(join(temple, 'templeScenery.ts'))};
  `);
  const bundle = await rolldown({ input: script });
  const result = join(temp, 'result.mjs');
  await bundle.write({ file: result, format: 'esm' });
  await bundle.close();
  const t = await import(pathToFileURL(result));
  const unit = 8, col = t.width / unit, row = Math.ceil(t.height / unit);
  const mask = open => ({
    unit, col, row, mask: Array.from({ length: col * row }, (_, i) =>
      +t.templeWalkable({ x: (i % col) * unit, y: Math.floor(i / col) * unit }, open)),
  });
  const closed = mask(false), opened = mask(true);
  for (const p of [t.inscription, t.threshold]) {
    if (!t.templePath(t.entrance, p, false).length) throw Error('Le parcours Temple de référence ne peut atteindre un repère');
  }
  if (t.templePath(t.threshold, t.exit, false).length
      || !t.templePath(t.threshold, t.exit, true).length) throw Error('Le masque du seuil ne respecte pas le contrat web');
  const supports = t.templeDoorSupports.map(s => ({
    id: s.id, foot: s.foot,
    shape: [...s.clipPath.matchAll(/([\d.]+)%\s+([\d.]+)%/g)].map(([, x, y]) =>
      [+x * t.width / 100, +y * t.height / 100]),
  }));
  if (supports.some(s => s.shape.length < 3)) throw Error('Polygone d’occlusion de stèle illisible');
  const out = resolve(project, 'assets', 'temple');
  mkdirSync(out, { recursive: true });
  cpSync(resolve(temple, 'art/temple.webp'), resolve(out, 'temple.webp'));
  const d = {
    width: t.width, height: t.height, entrance: t.entrance, inscription: t.inscription, threshold: t.threshold,
    exit: t.exit, carvedSymbol: t.carvedSymbol, symbols: t.symbols,
    texture: 'res://assets/temple/temple.webp', supports, grids: { closed, opened },
  };
  writeFileSync(resolve(out, 'temple.json'), JSON.stringify(d));
  console.log(`Temple exporté : ${col}×${row}, ${closed.mask.filter(Boolean).length} cellules fermées / ${opened.mask.filter(Boolean).length} ouvertes, ${supports.length} supports.`);
} finally { rmSync(temp, { recursive: true, force: true }); }
