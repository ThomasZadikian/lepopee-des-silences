import type { Fighter } from './battle';
import { entranceDuration } from './poses';

type EntranceFighter = Pick<Fighter, 'id' | 'side' | 'hp' | 'rarity'>;

const warningTiming = {
  uncommon: { priority: 1, extraMs: 200 },
  rare: { priority: 2, extraMs: 350 },
  epic: { priority: 3, extraMs: 750 },
  legendary: { priority: 4, extraMs: 950 },
  chromatic: { priority: 5, extraMs: 1250 },
} as const;
type EntranceRarity = keyof typeof warningTiming;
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

export function presentationDuration(motion: boolean, rarity?: EntranceRarity) {
  if (!motion) return rarity ? 760 : 580;
  return entranceDuration + (rarity ? warningTiming[rarity].extraMs : 0);
}
