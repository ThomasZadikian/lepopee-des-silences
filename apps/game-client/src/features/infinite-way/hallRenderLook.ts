/** An explicit, local art study; removing the query restores the familiar Hall. */
export function isHallHd2dPreview(search: string): boolean {
  return new URLSearchParams(search).get('rendu') === 'hd2d';
}

/** Only the transparent figure layer uses a coarse, CSS-relative grid. */
export const HALL_HD2D_FIGURE_SCALE = .47;
