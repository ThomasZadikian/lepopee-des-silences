export type Rect = { left: number; top: number; right: number; bottom: number };

const overlap = (a: Rect, b: Rect) => Math.max(0, Math.min(a.right, b.right) - Math.max(a.left, b.left))
  * Math.max(0, Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top));

export function placeActionMenu(
  actor: Rect, area: Rect, size: { width: number; height: number },
  obstacles: Rect[], preferLeft: boolean,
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
  const ys = [actorY, ...obstacles.flatMap(o => [o.top - height - gap, o.bottom + gap])];
  const candidates = sides.flatMap(side => {
    const xs = [side.left, ...obstacles.map(o => side.align === 'right'
      ? Math.max(side.left, o.right + gap)
      : Math.min(side.left, o.left - gap - width))];
    return xs.flatMap(x => ys.map(y => {
      const left = clamp(x, area.left, area.right - width);
      const top = clamp(y, area.top, area.bottom - height);
      const rect = { left, top, right: left + width, bottom: top + height };
      const covered = [actor, ...obstacles].reduce((sum, o) => sum + overlap(rect, o), 0);
      const score = 20 * covered + 2 * Math.abs(left - side.left) + Math.abs(top - actorY)
        + ((side.align === 'left') === preferLeft ? 0 : 7);
      return { left, top, align: side.align, score };
    }));
  });
  const best = candidates.reduce((a, b) => a.score <= b.score ? a : b);
  return { left: best.left, top: best.top, align: best.align, linkY: clamp(actor.top - best.top + 10, 9, height - 9) };
}
