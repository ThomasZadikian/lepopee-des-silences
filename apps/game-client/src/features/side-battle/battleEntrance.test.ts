import { describe, expect, it } from 'vitest';
import { entranceDuration } from './poses';
import { entranceHighlight, presentationDuration } from './battleEntrance';

describe('battle introduction', () => {
  it('gives the single most dangerous enemy priority, never an ally or a fallen enemy', () => {
    const line = [
      { id: 'hero', side: 'ally', hp: 100, rarity: 'Legendary' },
      { id: 'dead', side: 'enemy', hp: 0, rarity: 'Legendary' },
      { id: 'common', side: 'enemy', hp: 100, rarity: 'Common' },
      { id: 'uncommon', side: 'enemy', hp: 100, rarity: ' Uncommon ' },
      { id: 'rare', side: 'enemy', hp: 100, rarity: 'Rare' },
      { id: 'epic', side: 'enemy', hp: 100, rarity: 'Epic' },
      { id: 'first', side: 'enemy', hp: 100, rarity: 'Legendary' },
      { id: 'tie', side: 'enemy', hp: 100, rarity: 'Legendary' },
      { id: 'prismatic', side: 'enemy', hp: 100, rarity: 'Chromatic' },
    ] as const;
    expect(entranceHighlight(line)).toEqual({ id: 'prismatic', rarity: 'chromatic' });
    expect(entranceHighlight(line.slice(0, -1))).toEqual({ id: 'first', rarity: 'legendary' });
    expect(entranceHighlight(line.slice(0, 6))).toEqual({ id: 'epic', rarity: 'epic' });
    expect(entranceHighlight(line.slice(0, 5))).toEqual({ id: 'rare', rarity: 'rare' });
    expect(entranceHighlight(line.slice(0, 4))).toEqual({ id: 'uncommon', rarity: 'uncommon' });
    expect(entranceHighlight(line.slice(0, 3))).toBeNull();
  });

  it('keeps a readable static glimpse but reserves the extra beat for an exceptional enemy', () => {
    expect(presentationDuration(true)).toBe(entranceDuration);
    const tiers = ['uncommon', 'rare', 'epic', 'legendary', 'chromatic'] as const;
    const animated = tiers.map(tier => presentationDuration(true, tier));
    expect(animated[0]).toBeGreaterThan(entranceDuration);
    expect(animated[2]).toBeGreaterThan(entranceDuration + 360);
    expect(animated.every((duration, i) => i === 0 || duration > animated[i - 1]!)).toBe(true);
    expect(tiers.every(tier => presentationDuration(false, tier) > presentationDuration(false)
      && presentationDuration(false, tier) < entranceDuration)).toBe(true);
  });
});
