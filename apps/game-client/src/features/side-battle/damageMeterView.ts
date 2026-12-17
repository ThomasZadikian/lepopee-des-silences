import type { DamageMeterDto } from '../combat/types/combatContracts';

type Entry = DamageMeterDto['entries'][number];
export type MeterSide = Entry['side'];
const metrics = ['normal', 'critical', 'periodic', 'guard', 'hits', 'criticalHits', 'periodicHits',
  'misses', 'dodges', 'immunities'] as const;
type Totals = Record<(typeof metrics)[number], number> & { total: number };

export function meterTotals(entries: readonly Entry[]): Totals {
  const sums: Totals = {
    total: 0, normal: 0, critical: 0, periodic: 0, guard: 0, hits: 0, criticalHits: 0,
    periodicHits: 0, misses: 0, dodges: 0, immunities: 0,
  };
  for (const entry of entries)
    for (const metric of metrics) sums[metric] += entry[metric];
  sums.total = sums.normal + sums.critical + sums.periodic;
  return sums;
}

type Source = { id: string; name: string; total: Totals; entries: Entry[] };
export function meterSources(entries: readonly Entry[]): Source[] {
  const groups = new Map<string, Entry[]>();
  for (const entry of entries) {
    // IDs distinguish two enemies sharing a display name. The display name is
    // only used for unattributed/environmental rows without a source ID.
    const key = JSON.stringify([entry.side, entry.sourceId ?? entry.sourceName]);
    const group = groups.get(key) ?? [];
    group.push(entry);
    groups.set(key, group);
  }
  const sources = [...groups].map(([id, entries]) => ({
    id, name: entries[0]!.sourceName, total: meterTotals(entries),
    entries: entries.slice().sort((a, b) => damageOf(b) - damageOf(a) || b.guard - a.guard
      || a.skillName.localeCompare(b.skillName, 'fr')),
  }));
  const counts = new Map<string, number>();
  for (const source of sources) counts.set(source.name, (counts.get(source.name) ?? 0) + 1);
  const known = new Map<string, number>();
  for (const source of sources.slice().sort((a, b) => a.id.localeCompare(b.id))) {
    if ((counts.get(source.name) ?? 0) < 2) continue;
    const index = (known.get(source.name) ?? 0) + 1;
    known.set(source.name, index);
    source.name = `${source.name} ${index}`;
  }
  return sources.sort((a, b) => b.total.total - a.total.total || b.total.guard - a.total.guard
    || a.name.localeCompare(b.name, 'fr'));
}

export function damageOf(entry: Entry) {
  return entry.normal + entry.critical + entry.periodic;
}

export function damageRate(total: number, denominator: number) {
  return Number.isFinite(denominator) && denominator > 0 ? total / denominator : null;
}

export function damageMeterExport(report: DamageMeterDto, context?: Readonly<Record<string, unknown>>) {
  const { rounds, partial, entries } = report;
  return { schemaVersion: 1, context: context ?? {}, report: { rounds, partial, entries } };
}
