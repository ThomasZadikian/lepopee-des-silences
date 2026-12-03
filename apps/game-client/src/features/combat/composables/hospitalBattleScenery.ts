import { buildHospitalLighting, type HospitalLight } from '../../palace-map/procedural/hospitalLighting';
import { HOSPITAL_ROOM } from '../../palace-map/procedural/hospitalTheme';
import type { HospitalSpriteKey } from '../../palace-map/procedural/hospitalScene';
import type { SpriteKey } from '../../palace-map/composables/useTerrainSprites';
import type { BattleDrawPlanEntry } from './useTacticalBattlePlan';

interface Battlefield {
  gridWidth: number;
  gridHeight: number;
  floor?: readonly boolean[];
  walkable: readonly boolean[];
}

/** Dress the authoritative combat grid; never introduce a new blocker or cover an interior hole. */
export function buildHospitalBattleScenery(theme: string, field: Battlefield) {
  if (theme !== HOSPITAL_ROOM) return null;
  const { gridWidth, gridHeight, floor, walkable } = field;
  const cells: { x: number; y: number }[] = [];
  const obstacles = new Set<string>();
  const fixtures = new Map<string, string>();
  const firstInRow = new Map<number, number>();
  const firstInColumn = new Map<number, number>();
  const paintedFloor = floor ?? walkable;
  for (let index = 0; index < gridWidth * gridHeight; index++) {
    if (!paintedFloor[index]) continue;
    const x = index % gridWidth;
    const y = Math.floor(index / gridWidth);
    const id = `${x},${y}`;
    cells.push({ x, y });
    if (!firstInRow.has(y)) firstInRow.set(y, x);
    if (!firstInColumn.has(x)) firstInColumn.set(x, y);
    if (!walkable[index]) {
      obstacles.add(id);
      // One warm source dresses an actual blocker. No lamps or beds on playable tiles.
      if (fixtures.size === 0) fixtures.set(id, 'nightstandCandle');
    }
  }
  const { window, tiles } = buildHospitalLighting(cells, fixtures, obstacles,
    ({ x, y }) => ({ left: firstInColumn.get(x) === y, right: firstInRow.get(y) === x }));
  return { window, tiles, fixtures, firstInRow, firstInColumn };
}

type HospitalBattleScenery = ReturnType<typeof buildHospitalBattleScenery>;
type TerrainPaint = { sprite: HTMLCanvasElement; light?: HospitalLight; tall?: boolean };

export function resolveBattleTerrain(
  entry: BattleDrawPlanEntry, scenery: HospitalBattleScenery,
  procedural: (key: HospitalSpriteKey) => HTMLCanvasElement | null,
  native: (key: SpriteKey) => HTMLCanvasElement,
): TerrainPaint {
  const { spriteKey: key, x, y, cellKey } = entry;
  if (scenery && key.kind === 'obstacle') {
    const sprite = procedural({ ...key, battle: true, lamp: scenery.fixtures.has(cellKey) });
    if (sprite) return { sprite };
  }
  if (scenery && key.kind === 'floor') {
    const { window } = scenery;
    const light = scenery.tiles.get(cellKey);
    const wardWindow = window?.x === x && window.y === y ? window.side : undefined;
    const cliffFarLeft = scenery.firstInColumn.get(x) === y;
    const cliffFarRight = scenery.firstInRow.get(y) === x;
    const sprite = procedural({ ...key, battle: true, wardWindow, cliffFarLeft, cliffFarRight });
    if (sprite) return { sprite, light, tall: cliffFarLeft || cliffFarRight };
  }
  return { sprite: native(key) };
}
