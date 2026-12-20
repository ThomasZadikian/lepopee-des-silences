import { describe, expect, it, vi } from 'vitest';
import { createHallSpatialParty } from './hallSpatialParty';

describe('the Hall free-roam party', () => {
  it('keeps followers on the old legs of a turn until each reaches its corner', () => {
    const arrival = vi.fn();
    const party = createHallSpatialParty({x: 0, z: 2}, arrival);
    party.move([{x: 0, z: 2}, {x: 0, z: 0}, {x: 2, z: 0}]);
    const [front, first, second] = party.frame(.8, true);
    expect(front!.x).toBeCloseTo(.4);
    expect(front!.z).toBe(0);
    expect(first!.x).toBe(0);
    expect(first!.z).toBeCloseTo(.44);
    expect(second!.x).toBe(0);
    expect(second!.z).toBeCloseTo(1.28);
    expect(first!.heading).toBeCloseTo(Math.PI);
    expect(front!.heading).toBeCloseTo(Math.PI / 2);
    expect(arrival).not.toHaveBeenCalled();
    party.frame(1, true);
    party.frame(1, true);
    expect(arrival).toHaveBeenCalledOnce();
  });

  it('replaces a move from its current point and stops without completing it', () => {
    const arrival = vi.fn();
    const party = createHallSpatialParty({x: 0, z: 0}, arrival);
    party.move([{x: 0, z: -6}]);
    expect(party.frame(.5, true)[0]!.z).toBeCloseTo(-1.5);
    party.move([{x: 0, z: -1.5}, {x: 3, z: -1.5}]);
    expect(party.frame(.5, true)[0]!.x).toBeCloseTo(1.5);
    party.stop();
    expect(party.frame(1, true)[0]).toMatchObject({ x: 1.5, z: -1.5, walking: false });
    expect(arrival).not.toHaveBeenCalled();
  });

  it('keeps the final polyline in reduced motion without playing any stride', () => {
    const party = createHallSpatialParty({x: 0, z: 0});
    party.move([{x: 0, z: -2}, {x: 1, z: -2}]);
    const poses = party.frame(0, false);
    expect(poses[0]).toMatchObject({ x: 1, z: -2, walking: false });
    expect(poses[3]!.x).toBe(0);
    expect(poses[3]!.z).toBeCloseTo(-.48);
    expect(poses.every(pose => !pose.walking)).toBe(true);
  });
});
