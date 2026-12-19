import type { NodeDto } from '../runs/types/runTypes';
import { HALL_DECOR_ASPECT, HALL_ROOM_KEY, HALL_MAIN_DOOR_LANE, hallArchitectureDoors, hallDoorAnchors, hallSecondaryDoor, type HallDoorAnchor } from './hallDecor';
import {
  EXPLORATION_ROOM_FOOTPRINT, HALL_DIORAMA_ENTRY, HALL_DIORAMA_EXIT_REST, HALL_DIORAMA_MERCHANT,
  layoutHallDiorama, nocturneHallWideOrbit, type HallDioramaCameraOrbit,
} from './hallDioramaLayout';
import { hallFloorLayout, type HallFloorPoint } from './hallFloorLayout';
import { isDeveloperIslandRoom } from './islandDecor';
import { layoutPalierDiorama, PALIER_DOORS, PALIER_ENTRY, PALIER_MERCHANT, PALIER_ORBIT } from './palierDioramaLayout';
import { PALIER_ROOM_KEY } from './palierRoomKey';

type WorldPoint = Readonly<{ x: number; z: number }>;
type DioramaDoor = WorldPoint & {
  id: string;
  node?: NodeDto;
  name: string;
  height: number;
  artName: string;
  architecture?: HallDoorAnchor;
};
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
  flatFloor(nodes: readonly NodeDto[]): HallFloorPoint[];
  worldFloor(flatFloor: readonly HallFloorPoint[]): readonly HallFloorPoint[];
  doors(nodes: readonly NodeDto[]): DioramaDoor[];
  loadArt?: () => Promise<Awaited<ReturnType<typeof import('./palierDioramaArt')['loadPalierDioramaArt']>>>;
}>;
type RoomVisualProfile = Readonly<{
  kind: 'hall' | 'palier' | 'island' | 'generic';
  combatBackdrop: 'hall' | 'palier' | 'island' | 'classic';
  perspective: boolean;
  routePreviewId: string;
  navigationDoors(nodes: readonly NodeDto[]): HallDoorAnchor[];
  exploration: DioramaRoomVisualProfile | Readonly<{ mode: 'three'; art: 'island' | 'generic' }>;
}>;

const hallExitLabels: Readonly<Record<number, string>> = { 1: 'Sous-sol', 5: 'Palier', 7: 'Salle de la tortue', 9: 'Salle des émotions' };
const palierExits = [
  { key: 'room.couloirs', name: 'Couloirs' },
  { key: 'room.meditation', name: 'Méditation' },
] as const;
const hall: RoomVisualProfile = {
  kind: 'hall', combatBackdrop: 'hall', perspective: true, routePreviewId: 'hall-route-preview',
  navigationDoors: hallArchitectureDoors,
  exploration: {
    mode: 'diorama', art: 'hall', cameraLabel: 'Caméra du Hall', viewportAspect: HALL_DECOR_ASPECT,
    wideOrbit: nocturneHallWideOrbit, entry: { x: 0, z: HALL_DIORAMA_ENTRY },
    merchant: HALL_DIORAMA_MERCHANT, rest: HALL_DIORAMA_EXIT_REST,
    partySpread: 1, partyMaxZ: EXPLORATION_ROOM_FOOTPRINT.depth / 2 - .22, spriteScale: 1,
    flatFloor: hallFloorLayout, worldFloor: layoutHallDiorama,
    doors: nodes => hallArchitectureDoors(nodes).map(anchor => {
      const lane = anchor.lane ?? HALL_MAIN_DOOR_LANE;
      const side = hallSecondaryDoor(lane);
      const wall = anchor.sideWall;
      const node = nodes.find(candidate => candidate.id === anchor.id && candidate.type === 'Exit');
      return {
        id: anchor.id, node, name: node?.exitDestinationDisplayName || hallExitLabels[lane] || 'Sortie du Hall',
        x: wall ? wall * (EXPLORATION_ROOM_FOOTPRINT.width / 2 - .24) : side?.along ?? 0,
        z: wall ? side!.along * wall : -EXPLORATION_ROOM_FOOTPRINT.depth / 2 + .20,
        height: side ? side.height * .45 : 2.32,
        artName: side ? `hall-diorama-side-door-${lane}` : 'hall-diorama-wall-0',
        architecture: anchor,
      };
    }),
  },
};
const palier: RoomVisualProfile = {
  kind: 'palier', combatBackdrop: 'palier', perspective: true, routePreviewId: 'palier-route-preview',
  navigationDoors: hallDoorAnchors,
  exploration: {
    mode: 'diorama', art: 'palier', cameraLabel: 'Caméra du Palier',
    viewportAspect: HALL_DECOR_ASPECT, flatCameraAspect: 16 / 9, wideOrbit: PALIER_ORBIT, entry: PALIER_ENTRY,
    merchant: PALIER_MERCHANT, rest: { x: 3.42, z: -5.14 },
    partySpread: 1.5, partyMaxZ: 9.73, spriteScale: 1.58,
    flatFloor: layoutPalierDiorama, worldFloor: floor => floor,
    loadArt: async () => (await import('./palierDioramaArt')).loadPalierDioramaArt(),
    doors: nodes => PALIER_DOORS.flatMap((point, index) => {
      const exit = palierExits[index];
      if (!exit) return [];
      const node = nodes.find(candidate => candidate.type === 'Exit' && candidate.exitDestinationRoomKey === exit.key);
      return [{ id: node?.id ?? `palier-architecture-${index}`, node,
        name: exit.name, x: point.x, z: point.z - .72, height: 1.74, artName: exit.name }];
    }),
  },
};
const island: RoomVisualProfile = {
  kind: 'island', combatBackdrop: 'island', perspective: true, routePreviewId: 'island-route-preview',
  navigationDoors: hallDoorAnchors,
  exploration: { mode: 'three', art: 'island' },
};
const generic: RoomVisualProfile = {
  kind: 'generic', combatBackdrop: 'classic', perspective: false, routePreviewId: 'hall-route-preview',
  navigationDoors: hallDoorAnchors,
  exploration: { mode: 'three', art: 'generic' },
};

/** Select how an existing graph is rendered, never a gameplay rule or destination. */
export function roomVisualProfile(key?: string | null): RoomVisualProfile {
  return key === HALL_ROOM_KEY ? hall : key === PALIER_ROOM_KEY ? palier : isDeveloperIslandRoom(key) ? island : generic;
}
