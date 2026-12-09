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

export function placeActionMenu(
  actor: Rect, area: Rect, size: { width: number; height: number },
  obstacles: Rect[], preferLeft: boolean, status?: Pick<Rect, 'top' | 'bottom'>,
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
  const candidates = sides.flatMap(side => {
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
      return { left, top, align: side.align, score };
    }));
  });
  const best = candidates.reduce((a, b) => a.score <= b.score ? a : b);
  return { left: best.left, top: best.top, align: best.align, linkY: clamp(actor.top - best.top + 10, 9, height - 9) };
}

export function placeActionMenuBranch(
  ancestors: [Rect, ...Rect[]], area: Rect, size: { width: number; height: number }, obstacles: Rect[],
) {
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
  const row = sides.flatMap(side => {
    const xs = [side.x, ...blockers.map(rect => side.align === 'right'
      ? Math.max(side.x, rect.right + gap) : Math.min(side.x, rect.left - gap - width))];
    return [...new Set(xs.map(x => clamp(x, area.left, area.right - width)))].flatMap(left =>
      [...new Set(ys.map(y => clamp(y, area.top, area.bottom - height)))].map(top => {
        const rect = { left, top, right: left + width, bottom: top + height };
        // Absolute overlap penalties keep panel/target occlusion out of spacious
        // layouts, while compact windows fan over previous cards if unavoidable.
        const sceneCover = obstacles.reduce((sum, obstacle) => sum + overlap(rect, obstacle), 0);
        const deckCover = ancestors.reduce((sum, ancestor) => sum + overlap(rect, ancestor), 0);
        const score = sceneCover * 8 + deckCover * 3 +
          Math.abs(left - side.x) * 1.8 + Math.abs(top - desiredY) + side.penalty;
        return { left, top, align: side.align, score };
      }),
    );
  });
  const best = row.reduce((a, b) => a.score <= b.score ? a : b);
  return { left: best.left, top: best.top, align: best.align, linkY: clamp(parent.top + 26 - best.top, 9, height - 9) };
}
