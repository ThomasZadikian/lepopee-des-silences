type BattleSide = 'ally' | 'enemy';
type Metrics = { scale: number; head: number; width: number };

const allies = new Map([
  ['character.player.self', 'porteur'],
  ['player.self', 'porteur'],
  ['archetype.porteur', 'porteur'],
  ['character.thomas', 'thomas'],
  ['character.mane', 'mane-canon'],
  ['character.mina', 'mina'],
  ['character.elise', 'elise-canon'],
  ['character.john', 'john'],
]);

// Renderable catalogue keys, including historic or future content. This
// lookup neither publishes an encounter nor defines the current Hall cast.
export const catalogEnemyFigures = {
  'canon.enemy.veilleur-tapis': 'veilleur-tapis',
  'canon.enemy.majordome': 'majordome',
  'canon.enemy.porteur-plateau': 'porteur-plateau',
  'canon.enemy.sentinelle-seuil': 'sentinelle-seuil',
  'canon.enemy.oeil-du-visionnaire': 'oeil-du-visionnaire',
  'canon.enemy.homoncule': 'homoncule',
  'canon.enemy.enfant-argile': 'enfant-argile',
  'canon.enemy.echo-colere': 'echo-colere',
  'canon.enemy.imperatrice-vipere': 'imperatrice-vipere',
} as const;

const enemies = new Map([
  ...Object.entries(catalogEnemyFigures),
  ['canon.enemy.himlit', 'himlit'],
  ['canon.enemy.himlit.weakened', 'himlit'],
  ['boss.final.himlit', 'himlit'],
  ['canon.enemy.echo-politesse', 'echo-politesse'],
  ['canon.enemy.copiste-aveugle', 'copiste-aveugle'],
  ['canon.enemy.page-inachevee', 'page-inachevee'],
  ['boss.tome-ouvert', 'tome-ouvert'],
  ['developer.enemy.grand-mannequin', 'grand-mannequin'],
  ['developer.enemy.training-dummy', 'training-dummy'],
  ['developer.enemy.training-warden', 'training-warden'],
  ['developer.enemy.rare-training-dummy', 'training-dummy'],
  // The scenario identities are independent of catalogue mannequin templates.
  ['developer.training.instructor', 'training-instructor'],
  ['developer.training.archer', 'training-archer'],
  ['developer.training.mage', 'training-mage'],
  ['developer.training.rank-1', 'training-rank-1'],
  ['developer.training.rank-2', 'training-rank-2'],
  ['developer.training.rank-3', 'training-rank-3'],
  ['developer.training.sweep', 'training-sweep'],
  ['developer.training.sword', 'training-sword'],
  ['developer.training.claw', 'training-claw'],
  ['developer.training.fist', 'training-fist'],
]);

export function knownAllyFigure(sourceKey: string | null | undefined) {
  return allies.get(sourceKey?.trim().toLowerCase() ?? '');
}

export function battleFigureFor(sourceKey: string | null | undefined, side: BattleSide, sourceDefinitionKey?: string | null): string {
  const key = sourceKey?.trim().toLowerCase() ?? '';
  const definition = sourceDefinitionKey?.trim().toLowerCase() ?? '';
  return side === 'ally'
    ? knownAllyFigure(key) ?? 'porteur'
    : enemies.get(key) ?? enemies.get(definition) ?? 'unknown-enemy';
}

export function battleEnemyFigureFor(
  sourceKey: string | null | undefined,
  sourceDefinitionKey?: string | null,
  skills?: readonly { key: string }[],
): string {
  const figure = battleFigureFor(sourceKey, 'enemy', sourceDefinitionKey);
  return figure === 'veilleur-tapis' && skills?.some(skill => skill.key === 'skill.hall.watcher.lantern')
    ? 'veilleur-lanterne' : figure;
}

const metrics: Record<string, Metrics> = {
  porteur: { scale: .49, head: 2.26, width: 2.68 },
  mane: { scale: .49, head: 2.08, width: 1.55 },
  elise: { scale: .49, head: 2.08, width: 1.55 },
  wayfinder: { scale: .49, head: 2.55, width: 1.68 },
  thomas: { scale: .49, head: 2.67, width: 2.06 },
  'mane-canon': { scale: .52, head: 2.10, width: 2.02 },
  mina: { scale: .51, head: 1.60, width: 1.47 },
  'elise-canon': { scale: .51, head: 2.23, width: 1.70 },
  john: { scale: .51, head: 1.98, width: 2.10 },
  'veilleur-tapis': { scale: .74, head: 3.24, width: 4.15 },
  'veilleur-lanterne': { scale: .74, head: 3.24, width: 4.15 },
  himlit: { scale: .58, head: 2.85, width: 2.08 },
  majordome: { scale: .66, head: 2.92, width: 1.91 },
  'porteur-plateau': { scale: .61, head: 2.53, width: 2.57 },
  'sentinelle-seuil': { scale: .7, head: 2.64, width: 2.66 },
  'oeil-du-visionnaire': { scale: .58, head: 2.10, width: 2.64 },
  homoncule: { scale: .62, head: 2.44, width: 2.16 },
  'enfant-argile': { scale: .56, head: 1.71, width: 1.48 },
  'echo-colere': { scale: .62, head: 2.52, width: 2.41 },
  'imperatrice-vipere': { scale: .72, head: 2.91, width: 3.47 },
  'echo-politesse': { scale: .60, head: 2.44, width: 2.34 },
  'copiste-aveugle': { scale: .68, head: 2.44, width: 2.44 * 437 / 431 },
  'page-inachevee': { scale: .60, head: 2.10, width: 2.10 * 276 / 438 },
  'tome-ouvert': { scale: .74, head: 2.69, width: 2.69 / 1.28 },
  'grand-mannequin': { scale: .98, head: 2.45, width: 1.94 },
  'training-dummy': { scale: .64, head: 1.98, width: 1.32 },
  'training-warden': { scale: .66, head: 2.36, width: 2.36 },
  'unknown-enemy': { scale: .60, head: 1.84, width: 1.91 },
  clay: { scale: .64, head: 1.43, width: 2.20 },
  mask: { scale: .59, head: 2.17, width: 1.68 },
};

export function battleFigureMetrics(figure: string, side: BattleSide): Metrics {
  return Object.hasOwn(metrics, figure) ? metrics[figure]! : metrics[side === 'ally' ? 'porteur' : 'unknown-enemy']!;
}

/** The combat archetype covers catalogue bosses; named content can also use its own archetype. */
export function battleFigureIsBoss(figure: string, archetype: string): boolean {
  return archetype.trim().toLowerCase() === 'boss' || figure === 'grand-mannequin' || figure === 'imperatrice-vipere' || figure === 'himlit' || figure === 'tome-ouvert';
}
