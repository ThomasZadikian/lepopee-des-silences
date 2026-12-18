import { shallowRef, watch } from 'vue';
import type { RunDto } from '../runs/types/runTypes';
import { HALL_ROOM_KEY } from './hallDecor';
import { PALIER_ROOM_KEY } from './palierRoomKey';

type View = 'hall' | 'hall-eteint' | 'palier';
type Visit = { run: string; id: string; index: number; view?: View; previous?: View };
const storageKey = 'infinite-way.horizon.v1';
const isView = (value: unknown): value is View => value === 'hall' || value === 'hall-eteint' || value === 'palier';

// The server returns the current room only. Keep one cosmetic breadcrumb,
// never a screenshot, save game, list of visited nodes or URL from storage.
function restore(): Visit | undefined {
  try {
    const saved = JSON.parse(sessionStorage.getItem(storageKey) ?? 'null');
    if (typeof saved?.run === 'string' && typeof saved.id === 'string' && Number.isInteger(saved.index))
      return { run: saved.run, id: saved.id, index: saved.index,
        view: isView(saved.view) ? saved.view : undefined,
        previous: isView(saved.previous) ? saved.previous : undefined };
  } catch { /* Optional, e.g. private browsing. */ }
}

export function usePalaceHorizon(current: () => Pick<RunDto, 'id' | 'currentRoom' | 'currentRoomIndex'> | null | undefined) {
  const previous = shallowRef<View>();
  let last = restore();
  watch(() => {
    const run = current();
    if (!run?.currentRoom) return;
    const room = run.currentRoom;
    const view: View | undefined = room.catalogRoomKey === HALL_ROOM_KEY
      ? room.hallSconcesExtinguished ? 'hall-eteint' : 'hall'
      : room.catalogRoomKey === PALIER_ROOM_KEY ? 'palier' : undefined;
    return { run: run.id, id: room.id, index: run.currentRoomIndex, view };
  }, visit => {
    if (!visit) { previous.value = undefined; return; }
    const before = last?.run === visit.run ? last : undefined;
    if (before && before.id === visit.id && before.index === visit.index && before.view === visit.view) {
      previous.value = visit.index > 0 ? before.previous : undefined;
      return;
    }
    previous.value = before && visit.index > 0
      ? before.id === visit.id && before.index === visit.index ? before.previous
        : before.id !== visit.id && before.index + 1 === visit.index ? before.view : undefined
      : undefined;
    last = { ...visit, previous: previous.value };
    try { sessionStorage.setItem(storageKey, JSON.stringify(last)); } catch { /* In-memory only. */ }
  }, { immediate: true });
  return previous;
}

// The entry lies on +Z. Positive yaw puts it on the left until the camera
// crosses the back. Sine and cosine stay continuous through complete turns.
export function horizonFrame(yaw: number, pitch: number, zoom: number) {
  const clamp = (v: number) => Math.max(0, Math.min(1, v));
  const bearing = clamp((-Math.cos(yaw) - .68) / .25);
  const visibility = bearing * bearing * (3 - 2 * bearing)
    * clamp((1.06 - pitch) / .34) * clamp((1.68 - zoom) / .51);
  return { left: 50 - Math.sin(yaw) * 55, opacity: visibility * .85 };
}
