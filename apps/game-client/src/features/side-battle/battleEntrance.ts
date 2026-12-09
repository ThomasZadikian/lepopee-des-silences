import type { Fighter } from './battle';
import { entranceDuration } from './poses';

type EntranceFighter = Pick<Fighter, 'id' | 'side' | 'hp' | 'rarity'>;
type EntranceHighlight = { id: string; rarity: 'epic' | 'legendary' };

export function entranceHighlight(fighters: readonly EntranceFighter[]): EntranceHighlight | null {
  let selected: EntranceHighlight | null = null;
  for (const fighter of fighters) {
    if (fighter.side !== 'enemy' || fighter.hp <= 0) continue;
    const rarity = fighter.rarity?.trim().toLowerCase();
    if (rarity === 'legendary') return { id: fighter.id, rarity };
    if (rarity === 'epic' && !selected) selected = { id: fighter.id, rarity };
  }
  return selected;
}

export function presentationDuration(motion: boolean, exceptional: boolean) {
  return motion ? entranceDuration + (exceptional ? 360 : 0) : exceptional ? 760 : 580;
}
