import { describe, expect, it, vi } from 'vitest';
import { buildBattlePlan, type BuildBattlePlanInput } from './useTacticalBattlePlan';
import { buildHospitalBattleScenery, resolveBattleTerrain } from './hospitalBattleScenery';

const input: BuildBattlePlanInput = {
  canvasWidth: 800, canvasHeight: 600, gridWidth: 3, gridHeight: 3,
  floor: [true, true, true, true, false, true, true, true, true],
  walkable: [true, false, true, true, false, true, true, true, true],
  elevation: [0, 2, 1, 0, 0, 1, 2, 1, 1], theme: 'room.hopital', ambientTint: 'neutral',
  reachableCells: new Set(['0,0']),
};

describe('hospital battle art', () => {
  it('uses the real floor mask and never dresses a hole, changes a hit target or blocks a traversable cell', () => {
    const plan = buildBattlePlan(input);
    const scenery = buildHospitalBattleScenery(input.theme, input);
    expect(scenery?.tiles.size).toBe(8);
    expect([...scenery!.fixtures.keys()]).toEqual(['1,0']);
    expect(plan.some(e => e.cellKey === '1,1')).toBe(false);
    expect(plan.filter(e => e.spriteKey.kind === 'obstacle').map(e => e.cellKey)).toEqual(['1,0']);
    expect(plan.some(e => e.cellKey === '0,0:move')).toBe(true);
    expect(buildHospitalBattleScenery('room.halldentree', input)).toBeNull();
    expect(buildHospitalBattleScenery(input.theme, { ...input, floor: undefined })?.tiles.size).toBe(7);
  });

  it('bakes floor and blocked-cell fixtures, keeps highlights in Canvas and falls back without WebGL', () => {
    const plan = buildBattlePlan(input);
    const scenery = buildHospitalBattleScenery(input.theme, input);
    const procedural = {} as HTMLCanvasElement;
    const native = {} as HTMLCanvasElement;
    const bake = vi.fn(() => procedural);
    const canvas = vi.fn(() => native);
    const floor = plan.find(e => e.cellKey === '0,0')!;
    const obstacle = plan.find(e => e.cellKey === '1,0')!;
    const overlay = plan.find(e => e.cellKey === '0,0:move')!;
    expect(resolveBattleTerrain(floor, scenery, bake, canvas)).toMatchObject({ sprite: procedural, light: expect.anything() });
    expect(bake).toHaveBeenLastCalledWith(expect.objectContaining({ kind: 'floor', battle: true, cliffFarLeft: true, cliffFarRight: true }));
    expect(resolveBattleTerrain(obstacle, scenery, bake, canvas)).toEqual({ sprite: procedural });
    expect(bake).toHaveBeenLastCalledWith(expect.objectContaining({ kind: 'obstacle', battle: true, elevation: 2, lamp: true }));
    expect(resolveBattleTerrain(overlay, scenery, bake, canvas)).toEqual({ sprite: native });
    expect(bake).toHaveBeenCalledTimes(2);
    expect(resolveBattleTerrain(floor, scenery, () => null, canvas)).toEqual({ sprite: native });
    expect(resolveBattleTerrain(obstacle, scenery, () => null, canvas)).toEqual({ sprite: native });
    expect(resolveBattleTerrain(floor, null, bake, canvas)).toEqual({ sprite: native });
    expect(bake).toHaveBeenCalledTimes(2);
  });
});
