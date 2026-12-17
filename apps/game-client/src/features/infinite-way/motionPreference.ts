export const HALL_MOTION_STORAGE_KEY = 'leds.infinite-way.hall.motion';

export function allowsPalaceCinematic() {
  if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) return false;
  try {
    return window.localStorage.getItem(HALL_MOTION_STORAGE_KEY) !== 'off';
  } catch {
    return true;
  }
}
