/** Shared coordinates for the graph, HTML hit targets and 3D miniatures. */
export const HALL_VANISHING_POINT = { x: 50, y: 23 } as const;
export const HALL_DOOR_THRESHOLD_Y = 41;

export function projectHallStop(slot: number, count: number, row: number, lastRow: number) {
  const depth = Math.max(0, Math.min(1, row / Math.max(1, lastRow)));
  const lateralScale = .94 - .52 * depth;
  const lane = (slot + .5) / Math.max(1, count) - .5;
  return {
    x: HALL_VANISHING_POINT.x + 100 * lateralScale * lane,
    y: HALL_VANISHING_POINT.y + 16 + 38 * (1 - depth),
    miniatureScale: 1 - .42 * depth,
  };
}

export const HALL_ADVANCE_MS = 620;
const cameraSteps = [1, 1.12, 1.25, 1.40, 1.55] as const;

/** A room snapshot is enough to reconstruct the camera after an event or reload. */
export function hallCameraFor(stop?: { row: number; x: number }, lastRow = 3) {
  // Resample the same ease-in profile over the entire traversal. A more
  // branched room keeps a distinct advance all the way to its door.
  const finalStep = cameraSteps.length - 1;
  const step = stop ? Math.max(0, Math.min(1, (stop.row + 1) / Math.max(4, lastRow + 1))) * finalStep : 0;
  const lower = Math.floor(step);
  const from = cameraSteps[lower]!;
  const to = cameraSteps[Math.min(lower + 1, finalStep)]!;
  const scale = from + (to - from) * (step - lower);
  const drift = stop ? Math.max(-4, Math.min(4, (HALL_VANISHING_POINT.x - stop.x) * .10)) : 0;
  return { scale, drift };
}

type Point = { x: number; y: number };

export function hallRoutePath(from: Point, to: Point) {
  // Start and finish along lines aiming at the same architectural axis. In between,
  // ease onto a different lane if the chosen connection crosses the aisle.
  const interpolateX = (x: number, amount: number) => x + (HALL_VANISHING_POINT.x - x) * amount;
  const gap = from.y - to.y;
  return `M ${from.x} ${from.y} C ${interpolateX(from.x, .08)} ${from.y - gap * .44}, ${interpolateX(to.x, -.12)} ${to.y + gap * .42}, ${to.x} ${to.y}`;
}
