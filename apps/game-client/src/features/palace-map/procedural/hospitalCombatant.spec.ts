import { describe, expect, it, vi } from 'vitest';
import { renderHospitalCombatant } from './hospitalCombatant';

describe('hospital combat figure selection', () => {
  it('routes the protagonist and a canon hospital enemy to the procedural baker', () => {
    const sprite = {} as HTMLCanvasElement;
    const getSprite = vi.fn(() => sprite);
    expect(renderHospitalCombatant(getSprite, 'room.hopital', 'character.player.self', 'Porteur', 1)).toBe(sprite);
    expect(getSprite).toHaveBeenLastCalledWith({
      kind: 'actor', theme: 'room.hopital', elevation: 1, figureId: 'porteur', variant: 0,
    });
    expect(renderHospitalCombatant(getSprite, 'room.hopital', 'canon.enemy.infirmiere-deni', 'Infirmière du Déni', 0)).toBe(sprite);
    expect(getSprite).toHaveBeenLastCalledWith(expect.objectContaining({ figureId: 'infirmiere-deni' }));
  });

  it('lets the existing renderer handle other rooms, unknown figures and unavailable WebGL', () => {
    const getSprite = vi.fn(() => null);
    expect(renderHospitalCombatant(getSprite, 'room.halldentree', 'character.player.self', 'Porteur', 0)).toBeNull();
    expect(renderHospitalCombatant(getSprite, 'room.hopital', 'unknown', '', 0)).toBeNull();
    expect(getSprite).not.toHaveBeenCalled();
    expect(renderHospitalCombatant(getSprite, 'room.hopital', 'character.player.self', 'Porteur', 0)).toBeNull();
    expect(getSprite).toHaveBeenCalledOnce();
  });
});
