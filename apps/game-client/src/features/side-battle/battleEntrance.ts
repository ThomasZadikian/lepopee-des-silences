import type { Fighter } from './battle';

type EntranceFighter = Pick<Fighter, 'id' | 'side' | 'hp' | 'rarity'>;

const warningTiming = {
  uncommon: { priority: 1, ms: 1300 },
  rare: { priority: 2, ms: 1450 },
  epic: { priority: 3, ms: 1850 },
  legendary: { priority: 4, ms: 2050 },
  chromatic: { priority: 5, ms: 2350 },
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
  return motion ? 3000 : 580;
}

export function rarityDuration(motion: boolean, rarity?: EntranceRarity) {
  return rarity ? (motion ? warningTiming[rarity].ms : 600) : 0;
}
