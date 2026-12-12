import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

const countFields = ['normal', 'critical', 'periodic', 'guard', 'hits', 'criticalHits',
  'periodicHits', 'misses', 'dodges', 'immunities'];
const validNumber = value => typeof value === 'number' && Number.isFinite(value) && value >= 0;
const rate = (total, duration) => duration > 0 ? total / duration : null;

function readExport(value) {
  const report = value?.report;
  if (value?.schemaVersion !== 1 || typeof value.context !== 'object' || value.context === null
    || !report || !validNumber(report.seconds) || !Number.isInteger(report.rounds) || report.rounds < 1
    || typeof report.partial !== 'boolean' || !Array.isArray(report.entries)
    || report.entries.some(entry => !entry || !['Player', 'Enemy', 'Unattributed'].includes(entry.side)
      || typeof entry.sourceName !== 'string' || typeof entry.skillName !== 'string'
      || countFields.some(field => !validNumber(entry[field]) || !Number.isInteger(entry[field]))))
    throw new Error('Format non reconnu : sélectionne un relevé JSON exporté depuis le compteur de dégâts.');
  return value;
}

function totals(rows, report) {
  const sums = Object.fromEntries(countFields.map(key => [key, rows.reduce((total, row) => total + row[key], 0)]));
  const vitality = sums.normal + sums.critical + sums.periodic;
  return { vitality, perRound: rate(vitality, report.rounds), dps: rate(vitality, report.seconds), ...sums };
}

function scenario(context) {
  const enemies = (context.enemies ?? []).map(unit => JSON.stringify([
    unit.definitionKey ?? unit.displayName, unit.level, unit.rarity, unit.branch,
  ])).sort();
  return JSON.stringify([context.mode, context.roomKey, context.roomNumber, context.enemyRoomStatBonusPercent,
    context.climate, (context.laws ?? []).slice().sort(), enemies]);
}

export function compareMeters(before, after) {
  const a = readExport(before);
  const b = readExport(after);
  const aReport = a.report;
  const bReport = b.report;
  const warnings = [];
  if (aReport.partial || bReport.partial) warnings.push('Au moins un relevé est partiel : ne pas conclure sur l’équilibrage.');
  if (a.context.status !== 'Completed' || b.context.status !== 'Completed')
    warnings.push('Les deux relevés ne correspondent pas à deux victoires terminées.');
  if (!a.context.enemies?.length || !b.context.enemies?.length)
    warnings.push('Composition ennemie manquante dans au moins un relevé.');
  else if (scenario(a.context) !== scenario(b.context))
    warnings.push('Conditions différentes : vérifier la composition adverse, la salle, la météo et les lois.');
  const rowsA = aReport.entries.filter(row => row.side === 'Player');
  const rowsB = bReport.entries.filter(row => row.side === 'Player');
  const names = [...new Set([...rowsA, ...rowsB].map(row => row.sourceName))].sort();
  const summary = (label, left, right) => {
    const baseline = totals(left, aReport);
    const variation = totals(right, bReport);
    return { label, baseline, variation, deltaPerRound: variation.perRound - baseline.perRound };
  };
  return {
    warnings,
    rounds: { baseline: aReport.rounds, variation: bReport.rounds },
    competitors: [
      summary('Équipe', rowsA, rowsB),
      ...names.map(name => summary(name, rowsA.filter(row => row.sourceName === name), rowsB.filter(row => row.sourceName === name))),
    ],
  };
}

if (process.argv[1] && pathToFileURL(process.argv[1]).href === import.meta.url) {
  try {
    if (process.argv.length !== 4)
      throw new Error('Usage : node scripts/dev/compare-damage-meters.mjs reference.json variante.json');
    const [a, b] = process.argv.slice(2).map(file => JSON.parse(readFileSync(file, 'utf8')));
    console.log(JSON.stringify(compareMeters(a, b), null, 2));
  } catch (error) {
    console.error(error instanceof Error ? error.message : String(error));
    process.exitCode = 1;
  }
}
