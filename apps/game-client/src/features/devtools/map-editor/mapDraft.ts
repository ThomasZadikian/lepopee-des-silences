import type { NodeDto, RoomDto } from '../../runs/types/runTypes';

export const MAP_THEMES = {
  Threshold: 'Seuil', Memory: 'Mémoire', Forest: 'Forêt', Rupture: 'Rupture',
  Silence: 'Silence', Antechamber: 'Antichambre', Final: 'Confrontation',
} as const;
export type MapTheme = keyof typeof MAP_THEMES;
export type MapCoordinate = { x: number; y: number };
export type MapDraftCell = MapCoordinate & {
  elevation: number;
  blocked: boolean;
  door: boolean;
  surface?: string;
  decor?: string;
  encounter?: boolean;
};
export type MapDraft = {
  name: string;
  theme: MapTheme;
  width: number;
  height: number;
  start: MapCoordinate;
  exit: MapCoordinate;
  cells: MapDraftCell[];
};

export const MIN_MAP_SIDE = 4;
export const MAX_MAP_SIDE = 26;
export const MAX_MAP_NAME = 60;
export const MAP_SURFACES = {
  flagstone: 'Dalles', plank: 'Parquet', marble: 'Marbre', parchment: 'Parchemin', moss: 'Mousse',
  fracture: 'Faille', pulse: 'Veines', ripple: 'Ondes', carpet: 'Tapis', clinic: 'Carrelage clinique', crystal: 'Cristal',
} as const;
export const MAP_DECORS = {
  column: 'Colonne', urn: 'Urne', banner: 'Bannière', bench: 'Banc', candelabra: 'Candélabre',
  cot: 'Lit', medicineCabinet: 'Armoire à pharmacie', windowDrape: 'Paravent', nightstandCandle: 'Lampe',
  IVStand: 'Perfusion', basin: 'Bassin', chest: 'Coffre', rack: 'Râtelier', statue: 'Statue',
} as const;
export type MapTool = 'floor' | 'void' | 'elevation' | 'obstacle' | 'door' | 'start' | 'exit' | 'surface' | 'decor' | 'encounter';
type PaintSettings = { elevation?: number; surface?: string; decor?: string };

const has = (dictionary: object, key: unknown): key is string =>
  typeof key === 'string' && Object.hasOwn(dictionary, key);
export const mapCellKey = ({ x, y }: MapCoordinate) => `${x},${y}`;
export const sameMapCell = (left: MapCoordinate, right: MapCoordinate) => left.x === right.x && left.y === right.y;
const integerBetween = (value: unknown, min: number, max: number): value is number =>
  typeof value === 'number' && Number.isInteger(value) && value >= min && value <= max;

function makeCell(x: number, y: number): MapDraftCell {
  return { x, y, elevation: 0, blocked: false, door: false };
}

export function createMapDraft(): MapDraft {
  const width = 12;
  const height = 8;
  return {
    name: 'Carte sans titre', theme: 'Threshold', width, height,
    start: { x: 1, y: 3 }, exit: { x: 10, y: 3 },
    cells: Array.from({ length: width * height }, (_, i) => makeCell(i % width, Math.floor(i / width))),
  };
}

function toggleObstacle(cell: MapDraftCell, isEndpoint: boolean): boolean {
  if (isEndpoint) return false;
  cell.blocked = !cell.blocked;
  if (cell.blocked) {
    cell.door = false;
    delete cell.encounter;
    delete cell.decor;
  }
  return true;
}

function toggleDoor(cell: MapDraftCell, isEndpoint: boolean): boolean {
  if (isEndpoint || cell.blocked) return false;
  cell.door = !cell.door;
  if (cell.door) {
    delete cell.encounter;
    delete cell.decor;
  }
  return true;
}

function paintExistingCell(
  cell: MapDraftCell, tool: Exclude<MapTool, 'floor' | 'void' | 'start' | 'exit' | 'encounter'>,
  settings: PaintSettings, isEndpoint: boolean,
): boolean {
  switch (tool) {
    case 'elevation':
      if (!integerBetween(settings.elevation, 0, 3)) return false;
      cell.elevation = settings.elevation;
      return true;
    case 'obstacle':
      return toggleObstacle(cell, isEndpoint);
    case 'door':
      return toggleDoor(cell, isEndpoint);
    case 'surface':
      if (has(MAP_SURFACES, settings.surface)) cell.surface = settings.surface;
      else delete cell.surface;
      return true;
    case 'decor':
      if (cell.blocked || cell.door) return false;
      if (has(MAP_DECORS, settings.decor)) cell.decor = settings.decor;
      else delete cell.decor;
      return true;
  }
}

function toggleEncounter(draft: MapDraft, target: MapDraftCell, isEndpoint: boolean): MapDraft {
  if (isEndpoint || target.blocked || target.door) return draft;
  const adding = !target.encounter;
  const cells = draft.cells.map((existing) => {
    if (existing === target) {
      const updated = { ...existing };
      if (adding) {
        updated.encounter = true;
        delete updated.decor;
      } else {
        delete updated.encounter;
      }
      return updated;
    }
    if (!adding || !existing.encounter) return existing;
    const updated = { ...existing };
    delete updated.encounter;
    return updated;
  });
  return { ...draft, cells };
}

function validEndpoint(cell: MapDraftCell | undefined): cell is MapDraftCell {
  return !!cell && !cell.blocked && !cell.door && !cell.encounter;
}

export function paintMapCell(
  draft: MapDraft, coordinate: MapCoordinate, tool: MapTool, settings: PaintSettings = {},
): MapDraft {
  if (!integerBetween(coordinate.x, 0, draft.width - 1) || !integerBetween(coordinate.y, 0, draft.height - 1)) return draft;
  const isEndpoint = sameMapCell(coordinate, draft.start) || sameMapCell(coordinate, draft.exit);
  const index = draft.cells.findIndex((cell) => sameMapCell(cell, coordinate));
  const existing = draft.cells[index];
  if (tool === 'void') return existing && !isEndpoint
    ? { ...draft, cells: draft.cells.filter((_, position) => position !== index) } : draft;
  if (tool === 'floor') return existing ? draft : { ...draft, cells: [...draft.cells, makeCell(coordinate.x, coordinate.y)] };
  if (!existing) return draft;
  if (tool === 'start' || tool === 'exit') {
    return validEndpoint(existing) ? { ...draft, [tool]: { ...coordinate } } : draft;
  }
  if (tool === 'encounter') return toggleEncounter(draft, existing, isEndpoint);
  const cell = { ...existing };
  if (!paintExistingCell(cell, tool, settings, isEndpoint)) return draft;
  const cells = draft.cells.slice();
  cells[index] = cell;
  return { ...draft, cells };
}

/** Decode untrusted local JSON without trusting its shape, size or dictionary keys. */
export function decodeMapDraft(json: string): MapDraft {
  if (json.length > 200_000) throw new Error('Brouillon trop volumineux.');
  const raw: unknown = JSON.parse(json);
  if (!raw || typeof raw !== 'object') throw new Error('Format de carte invalide.');
  const data = raw as Record<string, unknown>;
  const { name, theme, width, height } = data;
  if (typeof name !== 'string' || name.length > MAX_MAP_NAME || !has(MAP_THEMES, theme)
      || !integerBetween(width, MIN_MAP_SIDE, MAX_MAP_SIDE) || !integerBetween(height, MIN_MAP_SIDE, MAX_MAP_SIDE)
      || !Array.isArray(data.cells) || data.cells.length > width * height) {
    throw new Error('Nom, thème ou dimensions de la carte invalides.');
  }
  const point = (value: unknown): MapCoordinate => {
    const { x, y } = (value ?? {}) as { x?: unknown; y?: unknown };
    if (!integerBetween(x, 0, width - 1) || !integerBetween(y, 0, height - 1)) {
      throw new Error('Une coordonnée dépasse les dimensions de la carte.');
    }
    return { x, y };
  };
  const used = new Set<string>();
  const cells = data.cells.map((value: unknown): MapDraftCell => {
    const coordinate = point(value);
    const key = mapCellKey(coordinate);
    if (used.has(key)) throw new Error('Deux cases occupent les mêmes coordonnées.');
    used.add(key);
    const cell = value as Record<string, unknown>;
    if (!integerBetween(cell.elevation, 0, 3) || typeof cell.blocked !== 'boolean' || typeof cell.door !== 'boolean'
        || (cell.encounter != null && typeof cell.encounter !== 'boolean')
        || (cell.surface != null && !has(MAP_SURFACES, cell.surface))
        || (cell.decor != null && !has(MAP_DECORS, cell.decor))) {
      throw new Error('Une case utilise un relief, un état, une surface ou un décor inconnu.');
    }
    return {
      ...coordinate, elevation: cell.elevation, blocked: cell.blocked, door: cell.door,
      ...(typeof cell.surface === 'string' ? { surface: cell.surface } : {}),
      ...(typeof cell.decor === 'string' ? { decor: cell.decor } : {}),
      ...(typeof cell.encounter === 'boolean' ? { encounter: cell.encounter } : {}),
    };
  });
  return { name, theme: theme as MapTheme, width, height, start: point(data.start), exit: point(data.exit), cells };
}

/** Report topology problems without preventing draft editing, import or export. */
export function validateMapDraft(draft: MapDraft): string[] {
  const errors: string[] = [];
  if (!draft.name.trim()) errors.push('Donne un nom à la carte.');
  if (sameMapCell(draft.start, draft.exit)) errors.push('Le départ et la sortie doivent être sur des cases différentes.');
  const cells = new Map(draft.cells.map((cell) => [mapCellKey(cell), cell]));
  const start = cells.get(mapCellKey(draft.start));
  const exit = cells.get(mapCellKey(draft.exit));
  if (!validEndpoint(start)) errors.push('Le départ doit être sur une case libre.');
  if (!validEndpoint(exit)) errors.push('La sortie doit être sur une case libre.');
  const encounters = draft.cells.filter((cell) => cell.encounter);
  if (encounters.length > 1) errors.push('Une seule rencontre est autorisée.');
  if (draft.cells.some(({ blocked, door, encounter }) => (blocked && (door || encounter)) || (door && encounter))) {
    errors.push('Une porte ou une rencontre ne peut pas partager une case bloquée.');
  }
  if (!validEndpoint(start) || !validEndpoint(exit)) return errors;

  const queue = [start];
  const visited = new Set<string>([mapCellKey(start)]);
  // Array iteration also visits cells enqueued during the breadth-first traversal.
  for (const { x, y } of queue) {
    for (const [dx, dy] of [[-1, 0], [1, 0], [0, -1], [0, 1]]) {
      const key = mapCellKey({ x: x + dx, y: y + dy });
      const next = cells.get(key);
      if (!next || next.blocked || visited.has(key)) continue;
      visited.add(key);
      queue.push(next);
    }
  }
  if (!visited.has(mapCellKey(exit))) errors.push('La sortie est inaccessible depuis le départ.');
  if (encounters.some((cell) => !visited.has(mapCellKey(cell)))) errors.push('La rencontre est inaccessible depuis le départ.');
  return errors;
}

export function resizeMapDraft(draft: MapDraft, width: number, height: number): MapDraft {
  if (!integerBetween(width, MIN_MAP_SIDE, MAX_MAP_SIDE) || !integerBetween(height, MIN_MAP_SIDE, MAX_MAP_SIDE)) return draft;
  const clamp = ({ x, y }: MapCoordinate) => ({ x: Math.min(x, width - 1), y: Math.min(y, height - 1) });
  return {
    ...draft, width, height, start: clamp(draft.start), exit: clamp(draft.exit),
    cells: draft.cells.filter(({ x, y }) => x < width && y < height),
  };
}

export function previewMapRoom(draft: MapDraft): RoomDto {
  const cellIndex = new Map(draft.cells.map((cell) => [mapCellKey(cell), cell]));
  const grid = Array.from({ length: draft.width * draft.height }, (_, index) =>
    cellIndex.get(mapCellKey({ x: index % draft.width, y: Math.floor(index / draft.width) })));
  const node = (coordinate: MapCoordinate, type: 'Exit' | 'Combat'): NodeDto => ({
    id: `atelier-${type}`, type, row: coordinate.y, lane: coordinate.x,
    riskLevel: 0, rewardProfile: 'combat-common', parentNodeIds: [], state: 'Available',
    isBoss: false, isInitial: false, hasChosenEventOption: false,
  });
  const encounter = draft.cells.find((cell) => cell.encounter);
  const nodes = [node(draft.exit, 'Exit'), ...(encounter ? [node(encounter, 'Combat')] : [])];
  return {
    id: 'map-editor-preview', depth: 0, roomType: draft.theme, theme: draft.theme, state: 'Active',
    catalogName: draft.name, currentNodeDepth: 0, maxNodeDepth: 0, totalNodeCount: nodes.length,
    bossPreview: null, nodes, availableNodes: nodes, roomNpcs: [],
    layoutTemplateKey: 'developer.map-playtest', layoutTemplateVersion: 'v1',
    grid: {
      width: draft.width, height: draft.height, partyX: draft.start.x, partyY: draft.start.y,
      revealedCells: draft.cells.map(({ x, y }) => [x, y]),
      floorCells: grid.map(Boolean), elevation: grid.map((cell) => cell?.elevation ?? 0),
      obstacleCells: draft.cells.filter(({ blocked }) => blocked).map(({ x, y }) => [x, y]),
      doorCells: draft.cells.filter(({ door }) => door).map(({ x, y }) => [x, y]),
      surfaceOverrides: draft.cells.flatMap(({ x, y, surface }) => surface ? [{ x, y, key: surface, actorKind: 'Npc' as const }] : []),
      decorPlacements: draft.cells.flatMap(({ x, y, decor }) => decor ? [{ x, y, key: decor, actorKind: 'Npc' as const }] : []),
      canSearch: false, hintCells: [], groundItems: [],
    },
  };
}
