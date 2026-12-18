import type { Fighter } from './battle';

type EntranceFighter = Pick<Fighter, 'id' | 'side' | 'hp' | 'rarity'>;

const warningTiming = {
  uncommon: { priority: 1, ms: 160 },
  rare: { priority: 2, ms: 400 },
  epic: { priority: 3, ms: 1000 },
  legendary: { priority: 4, ms: 1700 },
  chromatic: { priority: 5, ms: 1900 },
} as const;
export type EntranceRarity = keyof typeof warningTiming;
type EntranceHighlight = { id: string; rarity: EntranceRarity };

function isEntranceRarity(value: string | undefined): value is EntranceRarity {
  return value !== undefined && Object.hasOwn(warningTiming, value);
}

export function entranceHighlight(fighters: readonly EntranceFighter[]): EntranceHighlight | null {
  let selected: EntranceHighlight | null = null;
  for (const fighter of fighters) {
    if (fighter.side !== 'enemy' || fighter.hp <= 0) continue;
    const rarity = fighter.rarity?.trim().toLowerCase();
    if (!isEntranceRarity(rarity)) continue;
    if (!selected || warningTiming[rarity].priority > warningTiming[selected.rarity].priority) {
      selected = { id: fighter.id, rarity };
    }
  }
  return selected;
}

export type OpeningPhase = 'faceoff' | 'rarity';

export function faceoffDuration(motion: boolean) {
  return motion ? 1200 : 580;
}

export function rarityDuration(motion: boolean, rarity?: EntranceRarity) {
  return rarity ? (motion ? warningTiming[rarity].ms : 600) : 0;
}

// A single visual timeline spans formation and the optional extra hold.
export function openingPlan(fighters: readonly Fighter[], motion: boolean, actorId?: string) {
  const living = fighters.filter(unit => unit.hp > 0);
  const enemies = living.filter(unit => unit.side === 'enemy');
  const highlight = entranceHighlight(enemies);
  const tome = enemies.find(unit => unit.figure === 'tome-ouvert');
  const boss = enemies.find(unit => unit.isBoss);
  const enemy = tome ?? boss ?? enemies.find(unit => unit.id === highlight?.id) ?? enemies[0];
  const hero = living.find(unit => unit.side === 'ally' && unit.id === actorId)
    ?? living.find(unit => unit.side === 'ally');
  const tier = highlight?.rarity;
  const mode = tome ? 'pages' : boss ? 'boss'
    : tier === 'legendary' || tier === 'chromatic' ? 'duel' : tier === 'epic' ? 'portrait' : 'ink';
  const extra = motion && tome ? 1200 : motion && boss ? 2700 : rarityDuration(motion, tier);
  return { mode, hero, enemy, tier, extra, duration: faceoffDuration(motion) + extra };
}
