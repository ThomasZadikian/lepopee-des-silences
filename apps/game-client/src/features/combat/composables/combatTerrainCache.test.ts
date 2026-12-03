import { describe, expect, it, vi } from 'vitest';
import { createCombatTerrainCache, mergeCombatDrawOrder } from './combatTerrainCache';

describe('combat terrain preparation', () => {
  it('resolves terrain once per stable plan, reusing native and procedural sprite references', () => {
    const cache = createCombatTerrainCache<{ id: string }, object, object>();
    const plan = [{ id: 'floor' }, { id: 'obstacle' }];
    const scenery = {};
    const resolve = vi.fn((entry: { id: string }) => ({ sprite: entry.id }));
    const first = cache.read(plan, scenery, 0, resolve);

    for (let frame = 0; frame < 60; frame += 1) {
      expect(cache.read(plan, scenery, 0, resolve)).toBe(first);
    }
    expect(resolve).toHaveBeenCalledTimes(2);
  });

  it('refreshes for projection, scenery or native-to-procedural revision changes and keeps only the last plan', () => {
    const cache = createCombatTerrainCache<{ id: string }, object | null, string>();
    const firstPlan = [{ id: 'floor' }];
    const reframedPlan = [{ id: 'floor' }];
    const roomScenery = {};
    let backend = 'canvas';
    const resolve = vi.fn((entry: { id: string }) => `${backend}:${entry.id}`);

    expect(cache.read(firstPlan, null, 0, resolve)).toEqual(['canvas:floor']);
    backend = 'three';
    expect(cache.read(firstPlan, null, 1, resolve)).toEqual(['three:floor']);
    cache.read(firstPlan, roomScenery, 1, resolve);
    cache.read(reframedPlan, roomScenery, 1, resolve);
    cache.read(firstPlan, roomScenery, 1, resolve);
    expect(resolve).toHaveBeenCalledTimes(5);
  });
});

describe('isometric depth order', () => {
  const item = (id: string, sortKey: number) => ({ id, entry: { sortKey } });

  it('keeps stable order within each layer and places terrain first at ties', () => {
    const terrain = [item('floor', 0), item('highlight', 0.1), item('prop-a', 4), item('prop-b', 4)];
    const units = [item('ally', 0.1), item('enemy-a', 4), item('enemy-b', 4), item('ally-front', 8)];
    const legacy = [...terrain, ...units].sort((a, b) => a.entry.sortKey - b.entry.sortKey);

    expect(mergeCombatDrawOrder(terrain, units)).toEqual(legacy);
    expect(terrain.map((entry) => entry.id)).toEqual(['floor', 'highlight', 'prop-a', 'prop-b']);
    expect(units.map((entry) => entry.id)).toEqual(['ally', 'enemy-a', 'enemy-b', 'ally-front']);
  });

  it('covers the empty cases without cloning the layer that already exists', () => {
    const terrain = [item('floor', 0)];
    const units = [item('ally', 1)];
    expect(mergeCombatDrawOrder(terrain, [])).toBe(terrain);
    expect(mergeCombatDrawOrder([], units)).toBe(units);
    expect(mergeCombatDrawOrder([], [])).toEqual([]);
  });
});
