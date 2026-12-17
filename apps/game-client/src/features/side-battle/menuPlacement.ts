export type Rect = { left: number; top: number; right: number; bottom: number };

const overlap = (a: Rect, b: Rect) => Math.max(0, Math.min(a.right, b.right) - Math.max(a.left, b.left))
  * Math.max(0, Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top));

/** Treat a unit and its visible status card as one anchor and obstacle. */
export function actionMenuAnchor(sprite: Rect, status?: Rect): Rect {
  if (!status) return sprite;
  return { left: Math.min(sprite.left, status.left), top: Math.min(sprite.top, status.top),
    right: Math.max(sprite.right, status.right), bottom: Math.max(sprite.bottom, status.bottom) };
}

/** On desktop the action deck should never hide the active initiative list. */
export function reserveInitiativeColumn(area: Rect, railRight: number, panelWidth: number): Rect {
  const reservedLeft = railRight + 10;
  return reservedLeft > area.left && reservedLeft + panelWidth <= area.right
    ? { ...area, left: reservedLeft } : area;
}

type PanelSize = { width: number; height: number };
type StatusRow = Pick<Rect, 'top' | 'bottom'>;
type Side = 'left' | 'right';
type BranchSide = Side | 'above' | 'below';
function bestCandidate<T extends { score: number }>(candidates: T[]): T {
  const [first, ...others] = candidates;
  if (!first) throw new RangeError('No valid combat menu position');
  return others.reduce((best, candidate) => best.score <= candidate.score ? best : candidate, first);
}

type RootPosition = { left: number; top: number; align: Side; linkY: number };
type BranchPosition = { left: number; top: number; align: BranchSide; linkY: number; linkX: number };

export function placeActionMenu(
  actor: Rect, area: Rect, size: PanelSize, obstacles: Rect[], preferLeft: boolean, status?: StatusRow,
): RootPosition {
  const best = bestCandidate(rootCandidates(actor, area, size, obstacles, preferLeft, status));
  return rootPosition(best);
}

function rootPosition({ left, top, align, linkY }: RootPosition): RootPosition {
  return { left, top, align, linkY };
}

function rootCandidates(
  actor: Rect, area: Rect, size: PanelSize, obstacles: Rect[], preferLeft: boolean, status?: StatusRow,
) {
  const { width, height } = size;
  const gap = 10;
  const actorY = actor.top - 10;
  const clamp = (value: number, min: number, max: number) => Math.max(min, Math.min(value, max));
  // Try the spot beside the actor, then slide along the edge of nearby fighters
  // before ever accepting a position over one of them.
  const sides = [
    { left: actor.right + gap, align: 'right' },
    { left: actor.left - gap - width, align: 'left' },
  ] as const;
  const ys = [actorY, area.top, area.bottom - height, ...obstacles.flatMap(o => [o.top - height - gap, o.bottom + gap])];
  return sides.flatMap(side => {
    const moveOutwards = (x: number) => side.align === 'right' ? Math.max(side.left, x) : Math.min(side.left, x);
    const xs = new Set([side.left, moveOutwards(area.left), moveOutwards(area.right - width),
      ...obstacles.flatMap(o => [moveOutwards(o.right + gap), moveOutwards(o.left - gap - width)])]);
    return [...xs].flatMap(x => ys.map(y => {
      const left = clamp(x, area.left, area.right - width);
      const top = clamp(y, area.top, area.bottom - height);
      const rect = { left, top, right: left + width, bottom: top + height };
      const covered = [actor, ...obstacles].reduce((sum, o) => sum + overlap(rect, o), 0);
      // If two clear positions exist, prefer the row of the active unit's card.
      // In a narrow viewport a genuinely obstructed position remains a last resort.
      const offRow = status ? Math.max(0, top - status.bottom + 18, status.top - rect.bottom + 18) : 0;
      const score = 20 * covered + 2 * Math.abs(left - side.left) + Math.abs(top - actorY) + 5 * offRow
        + ((side.align === 'left') === preferLeft ? 0 : 7);
      return { left, top, align: side.align, score, linkY: clamp(actor.top - top + 10, 9, height - 9) };
    }));
  });
}

export function placeActionMenuBranch(
  ancestors: [Rect, ...Rect[]], area: Rect, size: PanelSize, obstacles: Rect[],
): BranchPosition {
  const parent = ancestors.at(-1)!;
  const { width, height } = size;
  const gap = 9;
  const stagger = 14;
  const desiredY = parent.top + stagger;
  const clamp = (value: number, min: number, max: number) => Math.max(min, Math.min(value, max));
  const blockers = [...ancestors, ...obstacles];
  const ys = [desiredY, ...blockers.flatMap(rect => [rect.top - height - gap, rect.bottom + gap])];
  // The left side is a last resort on desktop; neither side is allowed to hide
  // a legal scene target just to keep the visual cascade going to the right.
  const sides = [
    { x: parent.right + gap, align: 'right', penalty: 0 },
    { x: parent.left - gap - width, align: 'left', penalty: 28 },
  ] as const;
  const scoreOverlap = (rect: Rect) => {
    const sceneCover = obstacles.reduce((sum, obstacle) => sum + overlap(rect, obstacle), 0);
    const deckCover = ancestors.reduce((sum, ancestor) => sum + overlap(rect, ancestor), 0);
    return sceneCover * 8 + deckCover * 3;
  };
  const rectAt = (left: number, top: number): Rect =>
    ({ left, top, right: left + width, bottom: top + height });
  const row = sides.flatMap(side => {
    const xs = [side.x, ...blockers.map(rect => side.align === 'right'
      ? Math.max(side.x, rect.right + gap) : Math.min(side.x, rect.left - gap - width))];
    return [...new Set(xs.map(x => clamp(x, area.left, area.right - width)))].flatMap(left =>
      [...new Set(ys.map(y => clamp(y, area.top, area.bottom - height)))].map(top => ({
        left, top, align: side.align,
        linkY: clamp(parent.top + 26 - top, 9, height - 9),
        linkX: 26,
        score: scoreOverlap(rectAt(left, top))
          + Math.abs(left - side.x) * 1.8 + Math.abs(top - desiredY) + side.penalty,
      })),
    );
  });
  // When both sides are blocked near the parent, fold the menu above or below
  // it. Keep a shared edge instead of jumping to an empty corner of the arena.
  const stacked = [
    { top: parent.bottom + gap, align: 'below', penalty: 64 },
    { top: parent.top - gap - height, align: 'above', penalty: 74 },
  ] as const;
  const stack = stacked.flatMap(({ top, align, penalty }) => {
    if (top < area.top || top + height > area.bottom) return [];
    const xs = [parent.left, parent.right - width, ...blockers.flatMap(rect => [rect.left - width - gap, rect.right + gap])];
    return [...new Set(xs.map(x => clamp(x, area.left, area.right - width)))].flatMap(left => {
      const sharedLeft = Math.max(left, parent.left);
      const sharedRight = Math.min(left + width, parent.right);
      if (sharedRight - sharedLeft < 36) return [];
      return [{
        left, top, align, linkY: 0,
        linkX: clamp(parent.left + 26, sharedLeft + 9, sharedRight - 9) - left,
        score: scoreOverlap(rectAt(left, top)) + penalty + Math.abs(left - parent.left) * 1.8,
      }];
    });
  });
  const best = bestCandidate([...row, ...stack]);
  return { left: best.left, top: best.top, align: best.align, linkY: best.linkY, linkX: best.linkX };
}

function distance(a: Rect, b: Rect): number {
  return Math.hypot(Math.max(0, a.left - b.right, b.left - a.right),
    Math.max(0, a.top - b.bottom, b.top - a.bottom));
}

export function placeActionMenuDeck(
  actor: Rect, area: Rect, [rootSize, ...branches]: [PanelSize, ...PanelSize[]], obstacles: Rect[],
  preferLeft: boolean, status?: StatusRow,
): [RootPosition, ...BranchPosition[]] {
  const primary = placeActionMenu(actor, area, rootSize, obstacles, preferLeft, status);
  if (!branches.length) return [primary];
  const scene = [actor, ...obstacles];
  const buildDeck = (root: RootPosition) => {
    const rectOf = (position: RootPosition | BranchPosition, size: PanelSize): Rect =>
      ({ left: position.left, top: position.top, right: position.left + size.width, bottom: position.top + size.height });
    const deck: [RootPosition, ...BranchPosition[]] = [root];
    const rects: [Rect, ...Rect[]] = [rectOf(root, rootSize)];
    let separation = 0;
    let cover = 0;
    for (const size of branches) {
      const position = placeActionMenuBranch(rects, area, size, scene);
      const rect = rectOf(position, size);
      separation += Math.max(0, distance(rect, rects.at(-1)!) - 22);
      cover += 8 * scene.reduce((sum, obstacle) => sum + overlap(rect, obstacle), 0)
        + 3 * rects.reduce((sum, ancestor) => sum + overlap(rect, ancestor), 0);
      deck.push(position);
      rects.push(rect);
    }
    return { deck, separation, cover };
  };
  const initial = buildDeck(primary);
  if (initial.separation === 0) return initial.deck;

  // If a narrow lane leaves a child floating far from its parent, look for a
  // nearby anchor for the entire stack. Never cover a target to close a gap.
  const candidates = rootCandidates(actor, area, rootSize, obstacles, preferLeft, status)
    .sort((a, b) => a.score - b.score);
  const primaryScore = candidates[0]!.score;
  let best = initial;
  let bestScore = initial.cover + initial.separation * 9;
  const visited = new Set([Math.round(primary.left / 12) + ':' + Math.round(primary.top / 12)]);
  for (const candidate of candidates) {
    const delta = candidate.score - primaryScore;
    if (delta > bestScore || visited.size >= 24) break;
    if (Math.hypot(candidate.left - primary.left, candidate.top - primary.top) > 210) continue;
    const key = Math.round(candidate.left / 12) + ':' + Math.round(candidate.top / 12);
    if (visited.has(key)) continue;
    visited.add(key);
    const result = buildDeck(rootPosition(candidate));
    if (result.cover > initial.cover) continue;
    const score = delta + result.cover + 9 * result.separation;
    if (score < bestScore) {
      best = result;
      bestScore = score;
    }
  }
  return best.deck;
}
