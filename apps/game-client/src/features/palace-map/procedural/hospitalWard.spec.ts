import { describe, expect, it } from 'vitest';
import { buildHospitalWard, type HospitalWardInput } from './hospitalWard';

const key = (x: number, y: number) => `${x},${y}`;
const base: HospitalWardInput = {
  roomId: 'ward-a',
  width: 26,
  height: 16,
  isFloor: () => true,
};
const expectedBay = ['IVStand', 'cot', 'cot', 'medicineCabinet', 'nightstandCandle', 'windowDrape'];

describe('buildHospitalWard', () => {
  it('creates complete, mirrored care bays on either side of the clear two-row aisle', () => {
    const plan = buildHospitalWard(base);
    expect(plan).toHaveLength(24);
    for (const [index, bay] of Array.from({ length: 4 }, (_, i) => plan.slice(i * 6, i * 6 + 6)).entries()) {
      expect(bay.map(({ prop }) => prop).sort()).toEqual(expectedBay);
      expect(Math.max(...bay.map(({ x }) => x)) - Math.min(...bay.map(({ x }) => x))).toBe(2);
      expect(Math.max(...bay.map(({ y }) => y)) - Math.min(...bay.map(({ y }) => y))).toBe(1);
      expect(bay.every(({ y }) => index % 2 === 0 ? y < 7 : y > 8)).toBe(true);
    }
    expect(new Set(plan.map(({ x, y }) => key(x, y))).size).toBe(plan.length);
  });

  it('never draws into a layout exclusion and fits complete bays elsewhere', () => {
    const original = buildHospitalWard(base);
    expect(original.length).toBeGreaterThan(6);
    const [node, decor, obstacle, door, spawn, hole] = original;
    const keys = [node, decor, obstacle, door, spawn, hole].map(({ x, y }) => key(x, y));
    const [nodeKey, decorKey, obstacleKey, doorKey, spawnKey, holeKey] = keys;
    const plan = buildHospitalWard({
      ...base,
      nodeCells: new Set([nodeKey]),
      authoredCells: new Set([decorKey]),
      obstacleCells: new Set([obstacleKey]),
      doorCells: new Set([doorKey]),
      spawnPath: new Set([spawnKey]),
      isFloor: (x, y) => key(x, y) !== holeKey,
    });
    expect(plan.length).toBeGreaterThan(0);
    expect(plan.length % 6).toBe(0);
    for (const { x, y } of plan) {
      expect(x).toBeGreaterThanOrEqual(0);
      expect(x).toBeLessThan(base.width);
      expect(y).toBeGreaterThanOrEqual(0);
      expect(y).toBeLessThan(base.height);
      expect(keys).not.toContain(key(x, y));
    }
  });

  it('reserves the walkable entrance detour and direct door approach', () => {
    const plan = buildHospitalWard({
      ...base,
      doorCells: new Set(['9,2']),
      // The entrance-to-aisle route must go around the obstacle through row 9.
      obstacleCells: new Set(['6,7', '6,8']),
    });
    expect(plan.length).toBeGreaterThan(0);
    const positions = new Set(plan.map(({ x, y }) => key(x, y)));
    for (const y of [2, 3, 4, 5, 6, 7]) expect(positions.has(key(9, y))).toBe(false);
    expect(positions.has('6,9')).toBe(false);
  });

  it('is deterministic without painting incomplete care bays in small or broken rooms', () => {
    expect(buildHospitalWard({ ...base })).toEqual(buildHospitalWard(base));
    expect(buildHospitalWard({ ...base, roomId: 'ward-z' })).not.toEqual(buildHospitalWard(base));
    expect(buildHospitalWard({ ...base, height: 3 })).toEqual([]);
    expect(buildHospitalWard({ ...base, isFloor: (x, y) => (x + y) % 2 === 0 })).toEqual([]);
  });
  it('plans a conservative bay on a narrow room even if its nominal entrance is obstructed', () => {
    const props = buildHospitalWard({ roomId: 'narrow-blocked', width: 7, height: 7,
      isFloor: (x, y) => x >= 0 && x < 7 && y >= 0 && y < 7,
      obstacleCells: new Set(['0,3']) });
    expect(props.length).toBeGreaterThan(0);
    expect(props.every(({ y }) => y !== 3)).toBe(true);
  });

});
