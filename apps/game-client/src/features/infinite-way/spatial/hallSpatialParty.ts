import type { HallSpatialPoint } from './hallSpatialNavigation';

export type HallSpatialPose = HallSpatialPoint & { heading: number; walking: boolean };
const spacing = .84;
const defaultSpeed = 3;
const epsilon = .00001;

const distance = (a: HallSpatialPoint, b: HallSpatialPoint) => Math.hypot(b.x - a.x, b.z - a.z);
const direction = (a: HallSpatialPoint, b: HallSpatialPoint) => Math.atan2(b.x - a.x, b.z - a.z);
const interpolate = (a: HallSpatialPoint, b: HallSpatialPoint, ratio: number) => ({
  x: a.x + (b.x - a.x) * ratio, z: a.z + (b.z - a.z) * ratio,
});

/** Keep the bends that the leader actually walked through. A follower is
 * sampled by distance, never by a world-space offset around the leader. */
export function createHallSpatialParty(entry: HallSpatialPoint, onArrival: () => void = () => {}) {
  const trail: HallSpatialPoint[] = [
    { x: entry.x - 3 * spacing, z: entry.z }, entry,
  ];
  let speed = defaultSpeed;
  let position = entry, heading = Math.PI;
  let route: HallSpatialPoint[] = [];

  function record(point: HallSpatialPoint) {
    if (distance(position, point) < epsilon) return;
    heading = direction(position, point);
    position = point;
    trail.push(point);
    let total = 0;
    for (let i = trail.length - 1; i > 0; i--) {
      total += distance(trail[i]!, trail[i - 1]!);
      if (total >= 3 * spacing) {
        if (i > 1) trail.splice(0, i - 1);
        break;
      }
    }
  }

  function follower(distanceBehind: number, walking: boolean): HallSpatialPose {
    let remaining = distanceBehind;
    for (let i = trail.length - 1; i > 0; i--) {
      const newer = trail[i]!, older = trail[i - 1]!;
      const length = distance(older, newer);
      if (remaining <= length) {
        return { ...interpolate(newer, older, remaining / length), heading: direction(older, newer), walking };
      }
      remaining -= length;
    }
    const first = trail[0]!;
    return { ...first, heading: direction(first, trail[1] ?? first), walking: false };
  }

  function advance(budget: number) {
    while (route.length && budget > epsilon) {
      const next = route[0]!;
      const length = distance(position, next);
      if (length <= budget || length < epsilon) {
        route.shift();
        record(next);
        budget -= length;
      } else {
        record(interpolate(position, next, budget / length));
        break;
      }
    }
  }

  return {
    position: () => position,
    /** Rebuild a server-approved path at its authoritative elapsed time,
     * without firing a local arrival callback during synchronization. */
    restore(path: readonly HallSpatialPoint[], elapsedSeconds: number, pace = defaultSpeed) {
      speed = pace > 0 ? pace : defaultSpeed;
      const start = path[0];
      if (!start) return;
      if (distance(position, start) >= epsilon) {
        position = start;
        trail.splice(0, trail.length, start);
      }
      route = path.slice(1);
      advance(Math.max(0, elapsedSeconds) * speed);
    },
    move(path: readonly HallSpatialPoint[]) {
      route = path.filter((point, index) => index > 0 || distance(position, point) >= epsilon);
    },
    stop() { route = []; },
    frame(dt: number, motion: boolean): readonly HallSpatialPose[] {
      const wasWalking = route.length > 0;
      advance(motion ? Math.max(0, dt) * speed : Number.POSITIVE_INFINITY);
      if (wasWalking && !route.length) onArrival();
      const walking = motion && route.length > 0;
      return [{ ...position, heading, walking }, ...[1, 2, 3].map(i => follower(i * spacing, walking))];
    },
  };
}
