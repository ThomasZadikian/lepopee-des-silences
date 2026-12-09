import { describe, expect, it } from 'vitest';
import { entranceDuration } from './poses';
import { entranceHighlight, presentationDuration } from './battleEntrance';

describe('battle introduction', () => {
  it('gives the single most dangerous enemy priority, never an ally or a fallen enemy', () => {
    const line = [
      { id: 'hero', side: 'ally', hp: 100, rarity: 'Legendary' },
      { id: 'dead', side: 'enemy', hp: 0, rarity: 'Legendary' },
      { id: 'epic', side: 'enemy', hp: 100, rarity: 'Epic' },
      { id: 'first', side: 'enemy', hp: 100, rarity: 'Legendary' },
      { id: 'tie', side: 'enemy', hp: 100, rarity: 'Legendary' },
    ] as const;
    expect(entranceHighlight(line)).toEqual({ id: 'first', rarity: 'legendary' });
    expect(entranceHighlight(line.slice(0, 3))).toEqual({ id: 'epic', rarity: 'epic' });
    expect(entranceHighlight(line.slice(0, 2))).toBeNull();
    expect(entranceHighlight([{ id: 'rare', side: 'enemy', hp: 1, rarity: 'Rare' }])).toBeNull();
  });

  it('keeps a readable static glimpse but reserves the extra beat for an exceptional enemy', () => {
    expect(presentationDuration(true, false)).toBe(entranceDuration);
    expect(presentationDuration(true, true)).toBeGreaterThan(entranceDuration);
    expect(presentationDuration(false, false)).toBeGreaterThan(0);
    expect(presentationDuration(false, true)).toBeLessThan(entranceDuration);
  });
});
