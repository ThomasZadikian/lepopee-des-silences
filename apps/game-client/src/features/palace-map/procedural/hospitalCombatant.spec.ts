import { describe, expect, it, vi } from 'vitest';
import { renderProceduralCombatant } from './hospitalCombatant';

describe('hospital combat figure selection', () => {
  it('routes the protagonist and a canon hospital enemy to the procedural baker', () => {
    const sprite = {} as HTMLCanvasElement;
    const getSprite = vi.fn(() => sprite);
    expect(renderProceduralCombatant(getSprite, 'room.hopital', 'character.player.self', 'Porteur', 1)).toBe(sprite);
    expect(getSprite).toHaveBeenLastCalledWith({
      kind: 'actor', theme: 'room.hopital', elevation: 1, figureId: 'porteur', variant: 0,
    });
    expect(renderProceduralCombatant(getSprite, 'room.hopital', 'canon.enemy.infirmiere-deni', 'Infirmière du Déni', 0)).toBe(sprite);
    expect(getSprite).toHaveBeenLastCalledWith(expect.objectContaining({ figureId: 'infirmiere-deni' }));
  });

  it('uses native actors in any room and returns to the silhouettes on unknown figures or unavailable WebGL', () => {
    const getSprite = vi.fn(() => null);

    expect(renderProceduralCombatant(getSprite, 'room.hopital', 'unknown', '', 0)).toBeNull();
    expect(getSprite).not.toHaveBeenCalled();
    expect(renderProceduralCombatant(getSprite, 'room.halldentree', 'character.player.self', 'Porteur', 0, 2)).toBeNull();
    expect(getSprite).toHaveBeenLastCalledWith(expect.objectContaining({ theme: 'room.halldentree', figureId: 'porteur', variant: 2 }));
    expect(renderProceduralCombatant(getSprite, 'room.hopital', 'character.player.self', 'Porteur', 0)).toBeNull();
    expect(getSprite).toHaveBeenCalledTimes(2);
  });
});
