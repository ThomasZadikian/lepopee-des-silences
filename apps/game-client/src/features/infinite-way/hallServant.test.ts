import { describe, expect, it } from 'vitest';
import { hallServantCue, hallServantFrame, HALL_SERVANT_PROFILE } from './hallServant';

const node = { id: 'servant', rewardProfile: HALL_SERVANT_PROFILE, state: 'Available', parentNodeIds: ['parent'] };

describe('Le plateau fêlé', () => {
  it('only loops when the encounter is directly reachable from the current node', () => {
    expect(hallServantCue(node, 'start', false, false, true)).toBe('offstage');
    expect(hallServantCue(node, 'elsewhere', true, false, true)).toBe('still');
    expect(hallServantCue(node, 'parent', true, false, true)).toBe('loop');
    expect(hallServantCue(node, 'parent', true, true, true)).toBe('still');
    expect(hallServantCue(node, 'parent', true, false, false)).toBe('still');
    expect(hallServantCue({ ...node, state: 'Resolved' }, 'parent', true, false, true)).toBe('offstage');
  });

  it('lands the plate, holds the pickup pose and loops instead of drifting', () => {
    expect(hallServantFrame(0)).toEqual(hallServantFrame(4.8));
    expect(hallServantFrame(.95).fall).toBeGreaterThan(0);
    expect(hallServantFrame(.95).fall).toBeLessThan(1);
    expect(hallServantFrame(1.7)).toEqual({ pose: 1, fall: 1 });
    expect(hallServantFrame(2.8)).toEqual({ pose: 2, fall: null });
    expect(hallServantFrame(4).pose).toBe(0);
  });
});
