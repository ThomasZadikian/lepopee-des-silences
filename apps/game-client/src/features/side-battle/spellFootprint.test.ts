import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { spellCastFootprint } from './spellFootprint';

const cast = (skillKey: string): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'caster', actorName: 'Lanceur', targetId: 'target', skillKey, skillName: 'Technique', impacts: [],
});

describe('empreintes en perspective des techniques', () => {
  it.each([
    ['skill.thomas.erudition', 'scan'], ['skill.mina.the-world', 'binding'], ['skill.porteur.last-oath', 'ward'],
    ['skill.hall.watcher.lantern', 'lantern'], ['skill.hall.plateau.service', 'sweep'],
    ['skill.hall.butler.tea', 'bloom'], ['skill.unknown', 'sweep'],
  ])('has a distinct wind-up for %s without requiring a hit', (key, tone) => {
    expect(spellCastFootprint(cast(key))).toBe(tone);
  });

  it('selects semantic profiles for future skills without an authored profile', () => {
    const event = cast('skill.future');
    expect(spellCastFootprint(event, { category: 'Magic', skillType: 'Heal' })).toBe('mend');
    expect(spellCastFootprint(event, { category: 'Physical', skillType: 'Guard' })).toBe('ward');
    expect(spellCastFootprint(event, { category: 'Magic', skillType: 'Disrupt' })).toBe('binding');
    expect(spellCastFootprint(event, { category: 'Magic', skillType: 'Damage' })).toBe('ember');
    expect(spellCastFootprint(cast('skill.mane.compassion'), undefined, true)).toBe('mend');
    expect(spellCastFootprint(cast('skill.mane.compassion'), undefined, false)).toBe('ember');
  });

});
