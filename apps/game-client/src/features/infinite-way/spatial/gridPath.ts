type Candidate = { index: number; cost: number; remaining: number };
function before(a: Candidate, b: Candidate) {
  return a.cost + a.remaining < b.cost + b.remaining
    || (a.cost + a.remaining === b.cost + b.remaining
      && (a.remaining < b.remaining || (a.remaining === b.remaining && a.index < b.index)));
}

const STEPS = [
  [-1, -1, 14], [0, -1, 10], [1, -1, 14],
  [-1, 0, 10], [1, 0, 10],
  [-1, 1, 14], [0, 1, 10], [1, 1, 14],
] as const;

/** Octile A* on a row-major collision mask. No diagonal corner cutting. */
export function gridPath(walkable: Uint8Array, COLUMNS: number, first: number, last: number): number[] | null {
  const CELLS = walkable.length;
  const ROWS = CELLS / COLUMNS;
  if (first < 0 || last < 0 || walkable[first] !== 1 || walkable[last] !== 1) return null;
  if (first === last) return [first];

  const goalX = last % COLUMNS;
  const goalZ = Math.floor(last / COLUMNS);
  const heuristic = (x: number, z: number) => {
    const dx = Math.abs(x - goalX);
    const dz = Math.abs(z - goalZ);
    return 10 * Math.max(dx, dz) + 4 * Math.min(dx, dz);
  };
  const costs = new Int32Array(CELLS).fill(-1);
  const predecessor = new Int32Array(CELLS).fill(-1);
  const closed = new Uint8Array(CELLS);
  const queue: Candidate[] = [{ index: first, cost: 0, remaining: heuristic(first % COLUMNS, Math.floor(first / COLUMNS)) }];
  costs[first] = 0;
  const insert = (node: Candidate) => {
    let i = queue.length;
    queue.push(node);
    while (i > 0) {
      const parent = Math.floor((i - 1) / 2);
      if (!before(node, queue[parent]!)) break;
      queue[i] = queue[parent]!;
      i = parent;
    }
    queue[i] = node;
  };
  const take = () => {
    const node = queue[0]!;
    const lastInHeap = queue.pop()!;
    if (queue.length) {
      let i = 0;
      while (i * 2 + 1 < queue.length) {
        let child = i * 2 + 1;
        if (child + 1 < queue.length && before(queue[child + 1]!, queue[child]!)) child++;
        if (!before(queue[child]!, lastInHeap)) break;
        queue[i] = queue[child]!;
        i = child;
      }
      queue[i] = lastInHeap;
    }
    return node;
  };

  // Each valid cell can be expanded at most once; outdated heap entries cannot
  // expand it again. Octile distance is consistent for the two step costs.
  while (queue.length) {
    const { index, cost } = take();
    if (closed[index] || cost !== costs[index]) continue;
    if (index === last) {
      const path: number[] = [];
      for (let at = last; at >= 0; at = predecessor[at]!) path.push(at);
      return path.reverse();
    }
    closed[index] = 1;
    const x = index % COLUMNS;
    const z = Math.floor(index / COLUMNS);
    for (const [dx, dz, move] of STEPS) {
      const xx = x + dx;
      const zz = z + dz;
      if (xx < 0 || zz < 0 || xx >= COLUMNS || zz >= ROWS) continue;
      const next = zz * COLUMNS + xx;
      if (!walkable[next] || closed[next]) continue;
      if (dx && dz && (!walkable[index + dx] || !walkable[index + dz * COLUMNS])) continue;
      const nextCost = cost + move;
      if (costs[next] !== -1 && costs[next]! <= nextCost) continue;
      costs[next] = nextCost;
      predecessor[next] = index;
      insert({ index: next, cost: nextCost, remaining: heuristic(xx, zz) });
    }
  }
  return null;
}
