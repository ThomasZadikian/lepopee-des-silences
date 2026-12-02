import { figureIdFor } from '../../combat/composables/useCombatantSprites';
import type { HospitalSpriteKey } from './hospitalScene';

export function renderHospitalCombatant(
  getSprite: (key: HospitalSpriteKey) => HTMLCanvasElement | null,
  theme: string, sourceKey: string, displayName: string, elevation: number,
): HTMLCanvasElement | null {
  if (theme !== 'room.hopital') return null;
  const figureId = figureIdFor(sourceKey, displayName);
  return figureId ? getSprite({ kind: 'actor', theme, elevation, figureId, variant: 0 }) : null;
}
