import { describe, expect, it } from 'vitest';
import { placeFighterFrames, type FighterFrameInput } from './fighterFramePlacement';

type Rect = Parameters<typeof placeFighterFrames>[1];

const arena: Rect = { left: 102, top: 100, right: 1184, bottom: 755 };
const card = (id: string, x: number, y: number, width = 140, height = 88): FighterFrameInput => (
  { id, x, y, width, height }
);
function bounds(card: FighterFrameInput, anchor: { x: number; y: number }): Rect {
  return { left: anchor.x - card.width / 2, right: anchor.x + card.width / 2,
    top: anchor.y - card.height, bottom: anchor.y };
}
function intersects(a: Rect, b: Rect) {
  return a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
}

describe('combat fighter card placement', () => {
  it('keeps already distinct cards anchored over their own units', () => {
    const cards = [card('ally', 340, 380), card('enemy', 850, 620)];
    expect(placeFighterFrames(cards, arena)).toEqual({ ally: { x: 340, y: 380 }, enemy: { x: 850, y: 620 } });
  });

  it('keeps higher-priority cards still while separating front-rank cards of different heights', () => {
    const boss = card('boss', 800, 390, 164, 140);
    const reinforcement = card('new', 807, 415);
    const ko = card('ko', 789, 362, 73, 24);
    const cards = [boss, reinforcement, ko];
    const layout = placeFighterFrames(cards, arena);
    expect(layout).toEqual(placeFighterFrames(cards, arena));
    expect(layout.boss).toEqual({ x: boss.x, y: boss.y });
    const boxes = cards.map(c => bounds(c, layout[c.id]!));
    expect(boxes.every((box, i) => boxes.slice(0, i).every(other => !intersects(box, other)))).toBe(true);
    expect(boxes.every(box => box.left >= arena.left && box.top >= arena.top && box.right <= arena.right && box.bottom <= arena.bottom)).toBe(true);
  });

  it('uses the smallest separation near the head and avoids a fixed overlay', () => {
    const front = card('front', 840, 350, 124, 115);
    const back = card('back', 837, 244, 122, 74);
    const journal = { left: 840, top: 550, right: 1184, bottom: 755 };
    const closeToJournal = card('bottom', 1080, 605);
    const layout = placeFighterFrames([front, back, closeToJournal], arena, [journal]);
    // Nine pixels of overlap: lift a little instead of sending the card across the arena.
    expect(layout.back?.x).toBe(back.x);
    expect(layout.back?.y).toBeGreaterThan(back.y - 20);
    expect(layout.back?.y).toBeLessThanOrEqual(front.y - front.height);
    expect(intersects(journal, bounds(closeToJournal, layout.bottom!))).toBe(false);
  });

  it('clamps cards inside the arena and returns finite placements even when overlap is inevitable', () => {
    const narrow = { left: 0, top: 0, right: 160, bottom: 130 };
    const cards = [card('a', -20, 2), card('b', 999, 300), card('c', 46, 60)];
    const layout = placeFighterFrames(cards, narrow);
    for (const c of cards) {
      const box = bounds(c, layout[c.id]!);
      expect(box.left).toBeGreaterThanOrEqual(narrow.left);
      expect(box.top).toBeGreaterThanOrEqual(narrow.top);
      expect(box.right).toBeLessThanOrEqual(narrow.right);
      expect(box.bottom).toBeLessThanOrEqual(narrow.bottom);
    }
    const oversized = card('oversized', 0, 0, 200, 200);
    expect(placeFighterFrames([oversized], narrow).oversized).toEqual({ x: 80, y: 165 });
  });
});
