import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { makeBattleFixture } from './battle.fixture';
import { projectSpellFootprint } from './formation';
import { spellCastFootprint, spellContactFootprint, spellFootprintStyle } from './spellFootprint';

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

  it.each(['miss', 'dodge', 'immune'])('does not stamp %s as an impact', kind => {
    expect(spellContactFootprint([{ kind, text: kind }, { kind: 'status', text: 'Analyse' }], 'scan')).toBeUndefined();
  });

  it('projects different shapes onto the actual floor and stays bounded on resize', () => {
    const { fighters } = makeBattleFixture();
    const anchor = fighters[0]!.id;
    const healing = projectSpellFootprint(fighters, 16 / 9, anchor, spellFootprintStyle.mend.shape, 1.4)!;
    const ward = projectSpellFootprint(fighters, 16 / 9, anchor, spellFootprintStyle.ward.shape, 1.4)!;
    const narrow = projectSpellFootprint(fighters, 4 / 3, anchor, spellFootprintStyle.ward.shape, 1.4)!;
    expect(healing.border.split('L')).toHaveLength(28);
    expect(ward.border.split('L')).toHaveLength(6);
    expect(ward.flecks).toHaveLength(6);
    expect(ward.border).not.toBe(narrow.border);
    expect(projectSpellFootprint(fighters, 16 / 9, 'missing', 'hex', 1.4)).toBeUndefined();
  });
});
