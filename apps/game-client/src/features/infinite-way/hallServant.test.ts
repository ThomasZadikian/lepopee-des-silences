import { describe, expect, it } from 'vitest';
import { hallServantFrame } from './hallServant';


describe('Le plateau fêlé', () => {

  it('lands the plate, holds the pickup pose and loops instead of drifting', () => {
    expect(hallServantFrame(0)).toEqual(hallServantFrame(4.8));
    expect(hallServantFrame(.95).fall).toBeGreaterThan(0);
    expect(hallServantFrame(.95).fall).toBeLessThan(1);
    expect(hallServantFrame(1.7)).toEqual({ pose: 1, fall: 1 });
    expect(hallServantFrame(2.8)).toEqual({ pose: 2, fall: null });
    expect(hallServantFrame(4).pose).toBe(0);
  });
});
