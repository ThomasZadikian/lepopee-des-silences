import { describe, expect, it } from 'vitest';
import { createMapDraft, decodeMapDraft, paintMapCell, previewMapRoom, validateMapDraft } from './mapDraft';

describe('atelier map model', () => {
  it('starts with a valid traversable draft and preserves a data-only export', () => {
    const draft = createMapDraft();
    expect(validateMapDraft(draft)).toEqual([]);
    expect(decodeMapDraft(JSON.stringify(draft))).toEqual(draft);
  });

  it('keeps only one encounter when painting another and refuses blocked markers', () => {
    const draft = createMapDraft();
    const first = paintMapCell(draft, { x: 2, y: 1 }, 'encounter');
    const second = paintMapCell(first, { x: 3, y: 1 }, 'encounter');
    expect(second.cells.filter(({ encounter }) => encounter)).toMatchObject([{ x: 3, y: 1 }]);
    expect(paintMapCell(second, second.start, 'obstacle')).toBe(second);
  });

  it('keeps painting immutable and removes only conflicting overlays', () => {
    const coordinate = { x: 2, y: 1 };
    const draft = createMapDraft();
    expect(paintMapCell(draft, coordinate, 'elevation', { elevation: 4 })).toBe(draft);
    const raised = paintMapCell(draft, coordinate, 'elevation', { elevation: 2 });
    const decorated = paintMapCell(raised, coordinate, 'decor', { decor: 'urn' });
    const encounter = paintMapCell(decorated, coordinate, 'encounter');
    const cell = (map: typeof draft) => map.cells.find(({ x, y }) => x === coordinate.x && y === coordinate.y);
    expect(cell(draft)).toMatchObject({ elevation: 0 });
    expect(cell(decorated)).toMatchObject({ elevation: 2, decor: 'urn' });
    expect(cell(encounter)?.decor).toBeUndefined();
    expect(cell(paintMapCell(encounter, coordinate, 'encounter'))?.encounter).toBeUndefined();
    const door = paintMapCell(encounter, coordinate, 'door');
    expect(cell(door)).toMatchObject({ elevation: 2, door: true });
    expect(cell(door)?.encounter).toBeUndefined();
    expect(paintMapCell(door, coordinate, 'start')).toBe(door);
    expect(paintMapCell(door, coordinate, 'decor', { decor: 'urn' })).toBe(door);
  });

  it('projects authored geometry, surfaces and markers into the real map renderer contract', () => {
    let draft = createMapDraft();
    draft = paintMapCell(draft, { x: 0, y: 1 }, 'void');
    draft = paintMapCell(draft, { x: 1, y: 1 }, 'door');
    draft = paintMapCell(draft, { x: 2, y: 1 }, 'obstacle');
    draft = paintMapCell(draft, { x: 3, y: 1 }, 'surface', { surface: 'moss' });
    draft = paintMapCell(draft, { x: 4, y: 1 }, 'decor', { decor: 'windowDrape' });
    draft = paintMapCell(draft, { x: 5, y: 1 }, 'encounter');
    const room = previewMapRoom(draft);

    expect(room.layoutTemplateKey).toBe('developer.map-playtest');
    expect(room.grid.floorCells[draft.width]).toBe(false);
    expect(room.grid.doorCells).toEqual([[1, 1]]);
    expect(room.grid.obstacleCells).toEqual([[2, 1]]);
    expect(room.grid.surfaceOverrides).toMatchObject([{ x: 3, y: 1, key: 'moss' }]);
    expect(room.grid.decorPlacements).toMatchObject([{ x: 4, y: 1, key: 'windowDrape' }]);
    expect(room.nodes).toMatchObject([{ type: 'Exit' }, { type: 'Combat', lane: 5, row: 1 }]);
  });

  it('detects an exit separated by holes or obstacles and reports invalid import data', () => {
    let draft = createMapDraft();
    for (let y = 0; y < draft.height; y++) draft = paintMapCell(draft, { x: 2, y }, 'void');
    expect(validateMapDraft(draft).some((message) => message.includes('inaccessible'))).toBe(true);
    expect(() => decodeMapDraft('{"width":40000,"cells":[]}')).toThrow();
    expect(() => decodeMapDraft(JSON.stringify({ ...createMapDraft(), cells: [{ x: 1, y: 1, elevation: 99, blocked: true, door: true }] }))).toThrow();
  });
});
