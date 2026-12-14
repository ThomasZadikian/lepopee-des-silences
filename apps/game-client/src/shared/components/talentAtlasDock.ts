/** Keep the floating panel on the opposite side of the visible map from the selected node,
 * taking the actual viewport into account (including current zoom and scroll). */
export function oppositeTalentAtlasEdge(anchor?: HTMLElement | null, map?: HTMLElement | null): 'left' | 'right' {
  if (!anchor || !map) return 'right';
  const node = anchor.getBoundingClientRect();
  const viewport = map.getBoundingClientRect();
  return node.left + node.width / 2 > viewport.left + viewport.width / 2 ? 'left' : 'right';
}
