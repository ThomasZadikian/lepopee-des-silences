// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import BattleTalentStageEffect from './BattleTalentStageEffect.vue';
import { impactTalentEffects, talentStageImpactHold } from './talentStageEffects';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';

const point = { x: 30, groundX: 31, y: 33, feet: 60, fxScale: .89 };

describe('heroic survival signals', () => {
  it('only uses the confirmed cues and keeps the existing replay duration', () => {
    const event: TacticalCombatEventDto = {
      kind: 'Skill', actorId: 'foe', actorName: 'Adversaire', skillKey: 'action.basic.attack',
      skillName: 'Attaque', targetId: 'mina',
      impacts: [{ combatantId: 'porteur', vitalityDelta: 42, defeated: false, missed: false }],
    };
    expect(impactTalentEffects(event)).toEqual([]);
    const effects = impactTalentEffects({ ...event,
      heroicCues: [{ key: 'HeroicLastBreath', targetId: 'porteur' }, { key: 'HeroicSecondWind', targetId: 'porteur' }],
    });
    expect(effects).toEqual([
      { kind: 'heroic-accent', anchorId: 'porteur', variant: 'HeroicLastBreath' },
      { kind: 'heroic-accent', anchorId: 'porteur', variant: 'HeroicSecondWind' },
    ]);
    expect(talentStageImpactHold(effects[0]!, true)).toBe(talentStageImpactHold(effects[1]!, true));
    expect(talentStageImpactHold(effects[0]!, false)).toBe(480);
  });

  it('splits the shield around the saved unit and preserves a static spark without motion', () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'heroic-accent', variant: 'HeroicLastBreath', anchorId: 'porteur', id: 1 },
      point, animated: false,
    } });
    const trace = view.get('[data-heroic-survival="HeroicLastBreath"]');
    expect(trace.findAll('.last-breath-shard')).toHaveLength(2);
    expect(trace.get('.last-breath-spark').element.parentElement?.getAttribute('transform'))
      .toBe('translate(310 300.06) scale(0.89)');
    expect(trace.classes()).not.toContain('heroic-survival--animated');
    expect(trace.find('.second-wind-coal').exists()).toBe(false);
  });

  it('shows cyclical flames instead of the Last Breath guard or the generic glyph', async () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'heroic-accent', variant: 'HeroicSecondWind', anchorId: 'porteur', id: 1 },
      point, animated: true,
    } });
    const trace = view.get('[data-heroic-survival="HeroicSecondWind"]');
    expect(trace.classes()).toContain('heroic-survival--animated');
    expect(trace.findAll('.second-wind-coal')).toHaveLength(7);
    expect(view.find('[data-heroic-glyph]').exists()).toBe(false);
    await view.setProps({ cue: { kind: 'heroic-accent', variant: 'HeroicLanding', anchorId: 'porteur', id: 2 } });
    expect(view.find('[data-heroic-survival]').exists()).toBe(false);
    expect(view.get('[data-heroic-glyph="HeroicLanding"]').exists()).toBe(true);
  });
});
