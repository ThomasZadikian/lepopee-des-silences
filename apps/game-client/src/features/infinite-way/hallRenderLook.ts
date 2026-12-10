/** An explicit, local art study; removing the query restores the familiar Hall. */
export function isHallHd2dPreview(search: string): boolean {
  return new URLSearchParams(search).get('rendu') === 'hd2d';
}

/** The canvas, never the interactive DOM, is rendered on a coarse pixel grid. */
export const HALL_HD2D_PIXEL_RATIO = .58;
