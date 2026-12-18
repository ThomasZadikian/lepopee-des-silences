// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { effectScope, nextTick, shallowRef } from 'vue';
import type { RoomDto } from '../runs/types/runTypes';
import { HALL_ROOM_KEY } from './hallDecor';
import { PALIER_ROOM_KEY } from './palierRoomKey';
import { horizonFrame, usePalaceHorizon } from './palaceHorizon';

function visit(index: number, key: string, dark = false, id = 'run') {
  return { id, currentRoomIndex: index, currentRoom: {
    id: 'room-' + index, catalogRoomKey: key, hallSconcesExtinguished: dark,
  } as RoomDto };
}
const scopes: ReturnType<typeof effectScope>[] = [];
function observe(initial: ReturnType<typeof visit>) {
  const snapshot = shallowRef<ReturnType<typeof visit> | undefined>(initial);
  const scope = effectScope();
  scopes.push(scope);
  const previous = scope.run(() => usePalaceHorizon(() => snapshot.value))!;
  return { previous, update: async (run?: ReturnType<typeof visit>) => {
    snapshot.value = run;
    await nextTick();
  } };
}
afterEach(() => {
  scopes.splice(0).forEach(s => s.stop());
  vi.restoreAllMocks();
  sessionStorage.clear();
});
describe('Palace horizon', () => {
  const hall = visit(0, HALL_ROOM_KEY);
  const palier = visit(1, PALIER_ROOM_KEY);
  it('only shows the view around the entry, continuously through full turns', () => {
    const frame = (yaw: number) => horizonFrame(yaw, .62, 1);
    expect(frame(0).opacity).toBe(0);
    expect(frame(Math.PI / 2).opacity).toBe(0);
    expect(frame(Math.PI).opacity).toBeCloseTo(.85);
    expect(frame(-Math.PI).left).toBeCloseTo(50);
    expect(frame(3 * Math.PI).opacity).toBeCloseTo(.85);
    expect(frame(Math.PI - .5).left).toBeLessThan(50);
    expect(frame(Math.PI + .5).left).toBeGreaterThan(50);
    expect(frame(Math.PI + .6).opacity).toBeLessThan(.8);
    expect(horizonFrame(Math.PI, 1.1, 1).opacity).toBe(0);
    expect(horizonFrame(Math.PI, .62, 1.8).opacity).toBe(0);
  });
  it('keeps the last lighting through loading, room refreshes and remounts', async () => {
    const { previous, update } = observe(hall);
    expect(previous.value).toBeUndefined();
    await update(visit(0, HALL_ROOM_KEY, true));
    await update();
    await update(palier);
    expect(previous.value).toBe('hall-eteint');
    await update({ ...palier });
    expect(observe(palier).previous.value).toBe('hall-eteint');
    await update(visit(2, HALL_ROOM_KEY));
    expect(previous.value).toBe('palier');
  });
  it('discards the previous view after a run change, skipped room or unknown view', async () => {
    const { previous, update } = observe(hall);
    await update(palier);
    expect(previous.value).toBe('hall');
    await update(visit(2, HALL_ROOM_KEY, false, 'other'));
    expect(previous.value).toBeUndefined();
    await update(visit(4, PALIER_ROOM_KEY, false, 'other'));
    expect(previous.value).toBeUndefined();
    await update(visit(5, 'other-room', false, 'other'));
    await update(visit(6, PALIER_ROOM_KEY, false, 'other'));
    expect(previous.value).toBeUndefined();
  });
  it('never guesses the previous room when starting directly in the Palier', () => {
    sessionStorage.setItem('infinite-way.horizon.v1', '{');
    expect(observe(palier).previous.value).toBeUndefined();
  });
  it('works in memory when the browser refuses storage', async () => {
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => { throw Error('unavailable'); });
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => { throw Error('unavailable'); });
    const { previous, update } = observe(hall);
    await update(palier);
    expect(previous.value).toBe('hall');
  });
});
