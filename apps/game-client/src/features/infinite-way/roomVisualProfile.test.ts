import { describe, expect, it } from 'vitest';
import { roomVisualProfile } from './roomVisualProfile';

describe('profils visuels des salles', () => {
  it.each([
    ['room.halldentree', 'hall', 'diorama'],
    ['room.palier', 'palier', 'diorama'],
    ['room.developer-island.hub', 'island', 'three'],
    ['room.developer-island.aux', 'island', 'three'],
    ['room.couloirs', 'classic', 'three'],
  ])('associates %s to its authored scene without inventing gameplay', (key, combatBackdrop, mode) => {
    const profile = roomVisualProfile(key);
    expect(profile.combatBackdrop).toBe(combatBackdrop);
    expect(profile.exploration.mode).toBe(mode);
    expect(profile.stageDoors.every(door => door.id.startsWith('hall-architecture-'))).toBe(true);
  });

  it('keeps the four Hall door decorations independent of traversal state', () => {
    const doors = roomVisualProfile('room.halldentree').stageDoors;
    expect(doors.map(d => d.lane).sort()).toEqual([1, 5, 7, 9]);
  });
});
