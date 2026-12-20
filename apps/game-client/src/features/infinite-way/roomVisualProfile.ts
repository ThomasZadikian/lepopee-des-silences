import { HALL_DECOR_ASPECT, HALL_ROOM_KEY, hallArchitectureDoors, type HallDoorAnchor } from './hallDecor';
import {
  EXPLORATION_ROOM_FOOTPRINT, HALL_DIORAMA_ENTRY, HALL_DIORAMA_EXIT_REST, HALL_DIORAMA_MERCHANT,
  nocturneHallWideOrbit, type HallDioramaCameraOrbit,
} from './hallDioramaLayout';
import { isDeveloperIslandRoom } from './islandDecor';
import { PALIER_ENTRY, PALIER_MERCHANT, PALIER_ORBIT } from './palierDioramaLayout';
import { PALIER_ROOM_KEY } from './palierRoomKey';

type WorldPoint = Readonly<{ x: number; z: number }>;
export type DioramaRoomVisualProfile = Readonly<{
  mode: 'diorama';
  art: 'hall' | 'palier';
  cameraLabel: string;
  viewportAspect: number;
  flatCameraAspect?: number;
  wideOrbit: HallDioramaCameraOrbit;
  entry: WorldPoint;
  merchant: WorldPoint;
  rest: WorldPoint;
  partySpread: number;
  partyMaxZ: number;
  spriteScale: number;
  loadArt?: () => Promise<Awaited<ReturnType<typeof import('./palierDioramaArt')['loadPalierDioramaArt']>>>;
}>;
type RoomVisualProfile = Readonly<{
  kind: 'hall' | 'palier' | 'island' | 'generic';
  combatBackdrop: 'hall' | 'palier' | 'island' | 'classic';
  perspective: boolean;
  stageDoors: HallDoorAnchor[];
  exploration: DioramaRoomVisualProfile | Readonly<{ mode: 'three'; art: 'island' | 'generic' }>;
}>;

const hall: RoomVisualProfile = {
  kind: 'hall', combatBackdrop: 'hall', perspective: true,
  stageDoors: hallArchitectureDoors(),
  exploration: {
    mode: 'diorama', art: 'hall', cameraLabel: 'Caméra du Hall', viewportAspect: HALL_DECOR_ASPECT,
    wideOrbit: nocturneHallWideOrbit, entry: { x: 0, z: HALL_DIORAMA_ENTRY },
    merchant: HALL_DIORAMA_MERCHANT, rest: HALL_DIORAMA_EXIT_REST,
    partySpread: 1, partyMaxZ: EXPLORATION_ROOM_FOOTPRINT.depth / 2 - .22, spriteScale: 1,
  },
};
const palier: RoomVisualProfile = {
  kind: 'palier', combatBackdrop: 'palier', perspective: true,
  stageDoors: [],
  exploration: {
    mode: 'diorama', art: 'palier', cameraLabel: 'Caméra du Palier',
    viewportAspect: HALL_DECOR_ASPECT, flatCameraAspect: 16 / 9, wideOrbit: PALIER_ORBIT, entry: PALIER_ENTRY,
    merchant: PALIER_MERCHANT, rest: { x: 3.42, z: -5.14 },
    partySpread: 1.5, partyMaxZ: 9.73, spriteScale: 1.58,
    loadArt: async () => (await import('./palierDioramaArt')).loadPalierDioramaArt(),
  },
};
const island: RoomVisualProfile = {
  kind: 'island', combatBackdrop: 'island', perspective: true,
  stageDoors: [],
  exploration: { mode: 'three', art: 'island' },
};
const generic: RoomVisualProfile = {
  kind: 'generic', combatBackdrop: 'classic', perspective: false,
  stageDoors: [],
  exploration: { mode: 'three', art: 'generic' },
};

/** Door artwork is independent of the server’s spatial passage rules. */
export function roomVisualProfile(key?: string | null): RoomVisualProfile {
  return key === HALL_ROOM_KEY ? hall : key === PALIER_ROOM_KEY ? palier : isDeveloperIslandRoom(key) ? island : generic;
}
