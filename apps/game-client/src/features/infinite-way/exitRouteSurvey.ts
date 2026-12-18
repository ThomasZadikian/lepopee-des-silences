import type { NodeDto } from '../runs/types/runTypes';

type RouteNode = Pick<NodeDto, 'id' | 'parentNodeIds' | 'state'>;

/** Union of all remaining routes from server-authorized next steps to the exit.
 * Compute reachability in both directions rather than enumerating every path. */
export function exitRouteSurvey(nodes: readonly RouteNode[], available: ReadonlySet<string>, current: string, exit: string) {
  const edges = new Set<string>();
  const byId = new Map(nodes.map(node => [node.id, node]));
  if (!byId.has(exit)) return { reachable: false, edges };
  const parents: Map<string, readonly string[]> = new Map();
  const children: Map<string, string[]> = new Map();
  for (const node of nodes) {
    if (node.id === current || (!available.has(node.id) && ['Selected', 'Resolved'].includes(node.state))) continue;
    const upstream = node.parentNodeIds.length ? node.parentNodeIds : ['start'];
    parents.set(node.id, upstream);
    for (const from of upstream) {
      const row = children.get(from);
      if (row) row.push(node.id);
      else children.set(from, [node.id]);
    }
  }
  const frontier = new Set([...available].filter(id => byId.has(id)));
  const reachable = new Set(frontier);
  const stack = [...frontier];
  while (stack.length) {
    for (const child of children.get(stack.pop()!) ?? []) {
      if (!reachable.has(child)) { reachable.add(child); stack.push(child); }
    }
  }
  if (!reachable.has(exit)) return { reachable: false, edges };

  const pending = [exit];
  const checked = new Set(pending);
  while (pending.length) {
    const to = pending.pop()!;
    for (const from of parents.get(to) ?? []) {
      if (from === current) {
        if (frontier.has(to)) edges.add(`${from}:${to}`);
      } else if (reachable.has(from)) {
        edges.add(`${from}:${to}`);
        if (!checked.has(from)) { checked.add(from); pending.push(from); }
      }
    }
  }
  return { reachable: true, edges };
}
