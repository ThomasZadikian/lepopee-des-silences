import { figureIdFor } from '../../combat/composables/useCombatantSprites';
import type { HospitalSpriteKey } from './hospitalScene';

export function renderProceduralCombatant(
  getSprite: (key: HospitalSpriteKey) => HTMLCanvasElement | null,
  theme: string, sourceKey: string, displayName: string, elevation: number, variant = 0,
): HTMLCanvasElement | null {
  const figureId = figureIdFor(sourceKey, displayName);
  return figureId ? getSprite({ kind: 'actor', theme, elevation, figureId, variant }) : null;
}
