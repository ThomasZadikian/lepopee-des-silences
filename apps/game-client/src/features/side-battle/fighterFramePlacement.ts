type Rect = { left: number; top: number; right: number; bottom: number };

export type FighterFrameInput = { id: string; x: number; y: number; width: number; height: number };
type FrameAnchor = { x: number; y: number };

const gutter = 6;

function clampAnchor(value: number, min: number, max: number) {
  // If a card is wider/taller than the available space, split unavoidable clipping equally.
  return min > max ? (min + max) / 2 : Math.max(min, Math.min(value, max));
}

function intersectionArea(a: Rect, b: Rect, padding = 0) {
  return Math.max(0, Math.min(a.right, b.right + padding) - Math.max(a.left, b.left - padding)) *
    Math.max(0, Math.min(a.bottom, b.bottom + padding) - Math.max(a.top, b.top - padding));
}

/** Places cards in priority order, without changing the model or target coordinates. */
export function placeFighterFrames(
  cards: readonly FighterFrameInput[], area: Rect, obstacles: readonly Rect[] = [],
): Record<string, FrameAnchor> {
  const occupied = [...obstacles];

  return Object.fromEntries(cards.map(card => {
    const half = card.width / 2;
    const minX = area.left + half, maxX = area.right - half;
    const minY = area.top + card.height, maxY = area.bottom;
    const fitX = (x: number) => clampAnchor(x, minX, maxX);
    const fitY = (y: number) => clampAnchor(y, minY, maxY);
    const x = fitX(card.x), y = fitY(card.y);

    const cardRect = (x: number, y: number): Rect =>
      ({ left: x - half, right: x + half, top: y - card.height, bottom: y });
    const preferred = cardRect(x, y);
    if (!occupied.some(rect => intersectionArea(preferred, rect))) {
      occupied.push(preferred);
      return [card.id, { x, y }] as const;
    }

    // Along each axis only the anchor and rectangle edges matter. Candidate
    // positions include touching edges: in compact areas a missing gutter
    // is preferable to a covered health bar or status badge.
    const xs = new Set([x, fitX(minX), fitX(maxX)]);
    const ys = new Set([y, fitY(minY), fitY(maxY)]);
    for (const rect of occupied) {
      xs.add(fitX(rect.left - half));
      xs.add(fitX(rect.right + half));
      xs.add(fitX(rect.left - half - gutter));
      xs.add(fitX(rect.right + half + gutter));
      ys.add(fitY(rect.top));
      ys.add(fitY(rect.bottom + card.height));
      ys.add(fitY(rect.top - gutter));
      ys.add(fitY(rect.bottom + card.height + gutter));
    }

    let winner = { x, y, rect: preferred, overlap: Infinity, score: Infinity };
    for (const candidateX of xs) for (const candidateY of ys) {
      const rect = cardRect(candidateX, candidateY);
      let overlap = 0, near = 0;
      for (const blocker of occupied) {
        overlap += intersectionArea(rect, blocker);
        near += intersectionArea(rect, blocker, gutter);
      }
      // Minimize actual overlap first; then favor short moves and a small gap.
      const distance = Math.hypot(candidateX - card.x, candidateY - card.y);
      const score = distance + near / Math.max(1, Math.min(card.width, card.height)) * 2;
      if (overlap < winner.overlap || (overlap === winner.overlap && score < winner.score))
        winner = { x: candidateX, y: candidateY, rect, overlap, score };
    }
    occupied.push(winner.rect);
    return [card.id, { x: winner.x, y: winner.y }] as const;
  }));
}
