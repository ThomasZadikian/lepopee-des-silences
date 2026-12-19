import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../runs/types/runTypes';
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
    expect(profile.navigationDoors([]).every(door => door.id.startsWith('hall-architecture-'))).toBe(true);
  });

  it('distinguishes authored doors from a real server exit', () => {
    const profile = roomVisualProfile('room.palier').exploration;
    if (profile.mode !== 'diorama') throw new Error('Diorama expected');
    const door: NodeDto = { id: 'real', type: 'Exit', row: 1, lane: 8, parentNodeIds: ['step'],
      riskLevel: 0, rewardProfile: 'standard', state: 'Available', isBoss: false, isInitial: false,
      hasChosenEventOption: false, exitDestinationRoomKey: 'room.meditation' };
    expect(profile.doors([door])).toEqual([
      expect.objectContaining({ id: 'palier-architecture-0', node: undefined, name: 'Couloirs' }),
      expect.objectContaining({ id: 'real', node: door, name: 'Méditation' }),
    ]);
  });
});
