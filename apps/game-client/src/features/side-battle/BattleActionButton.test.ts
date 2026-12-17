// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import { useEmotionalRegisterCatalog } from '../emotional-registers/store';
import BattleActionButton from './BattleActionButton.vue';
import type { LiveCommand } from './liveBattle';

describe('spell appearance in the action menu', () => {
  it('shows the Catalog tint and register label even on a cooling spell', () => {
    useEmotionalRegisterCatalog().install('spell-tint-test', [{
      code: 'rupture', displayName: 'Rupture', glyph: '⟡', color: '#fc864f',
      incomingAffinities: [{ incomingRegister: 'rupture', outcome: 'Neutral', multiplier: 1 }],
    }]);
    const command: LiveCommand = {
      key: 'skill:breath', label: 'Souffle', description: 'Un souffle ardent', action: 'strike',
      needsTarget: true, targetIds: [], unavailableTargetIds: [], disabled: true, register: 'Rupture',
      cooldown: { remaining: 1, total: 2 },
    };
    const view = mount(BattleActionButton, { props: { command, busy: false, selected: false } });
    expect(view.get('button').attributes('data-spell-register')).toBe('rupture');
    expect(view.get('button').attributes('style')).toContain('--spell-tint: #fc864f');
    expect(view.get('.command-register').text()).toContain('Rupture');
    expect(view.get('.recharge').attributes('title')).toBe('Recharge : 1 tour restant');
    expect(view.get('button').attributes('disabled')).toBeDefined();
  });
});
