// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { nextTick } from 'vue';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { RunPartyMemberDto } from '../../types/runTypes';
import RunAllyLoadout from './RunAllyLoadout.vue';

const stats = ['MaxVitality', 'Mana', 'AttackPower', 'MagicAttack', 'Focus',
  'Defense', 'MagicDefense', 'StartingGuard', 'Evasion', 'Speed'];

function makeMember(): RunPartyMemberDto {
  return {
    id: 'hero', definitionKey: 'character.player.self', displayName: 'Le Porteur',
    currentVitality: 136, maxVitality: 176, mana: 96, maxMana: 112, guard: 10,
    charge: 0, isActive: true, isDefeated: false, skills: [], combatLevel: 7,
    combatStats: stats.map(stat => ({
      stat, base: 12345, equipment: 24567, talents: 35678, total: 72590,
    })).reverse(),
  };
}

afterEach(() => vi.unstubAllGlobals());

describe('RunAllyLoadout (Nocturne)', () => {
  it('displays the ten attributes and all four numeric source columns with server totals', () => {
    const member = makeMember();
    member.combatStats!.find(row => row.stat === 'Evasion')!.equipment = -1;
    member.combatStats!.find(row => row.stat === 'Speed')!.base = null;
    const wrapper = mount(RunAllyLoadout, { props: { member } });
    expect(wrapper.findAll('table')).toHaveLength(1);
    expect(wrapper.findAll('thead th').map(cell => cell.text()))
      .toEqual(['Attribut', 'Base', 'Tenue', 'Talents', 'Total']);
    expect(wrapper.findAll('[data-stat]').map(row => row.attributes('data-stat'))).toEqual(stats);
    expect(wrapper.get('[data-stat="Evasion"]').findAll('td').map(cell => cell.text()))
      .toEqual(['12345', '-1', '+35678', '72590']);
    expect(wrapper.get('[data-stat="Speed"] td').text()).toBe('—');
    expect(wrapper.get('.run-ally-loadout__header').text()).toContain('Niveau 7');
    expect(wrapper.get('.run-ally-loadout__resources').text()).toContain('136 PV / 176');
    expect(wrapper.get('.run-ally-loadout__resources').text()).toContain('96 mana / 112');
    expect(wrapper.get('.run-ally-loadout__note').text()).toContain('Hors effets temporaires, lois et conditions de salle.');
    wrapper.unmount();
  });

  it('reflows to two independently labelled tables on a low landscape viewport and rejoins them on rotation', async () => {
    const mediaQuery = new EventTarget() as MediaQueryList & { matches: boolean };
    Object.defineProperty(mediaQuery, 'matches', { value: true, writable: true });
    const removeListener = vi.spyOn(mediaQuery, 'removeEventListener');
    const matchMedia = vi.fn(() => mediaQuery);
    vi.stubGlobal('matchMedia', matchMedia);
    const wrapper = mount(RunAllyLoadout, { props: { member: makeMember() } });
    await nextTick();

    expect(matchMedia).toHaveBeenCalledWith('(max-height: 520px) and (orientation: landscape)');
    const tables = wrapper.findAll('table');
    expect(tables).toHaveLength(2);
    expect(tables.map(table => table.findAll('tbody tr').length)).toEqual([5, 5]);
    expect(tables.map(table => table.findAll('thead th').length)).toEqual([5, 5]);
    expect(tables.map(table => table.get('caption').text())).toEqual([
      'Répartition des statistiques de Le Porteur (1/2)',
      'Répartition des statistiques de Le Porteur (2/2)',
    ]);

    mediaQuery.matches = false;
    mediaQuery.dispatchEvent(new Event('change'));
    await nextTick();
    expect(wrapper.findAll('table')).toHaveLength(1);
    expect(wrapper.findAll('tbody tr')).toHaveLength(10);

    wrapper.unmount();
    expect(removeListener).toHaveBeenCalledWith('change', expect.any(Function));
  });

  it('preserves basic resources when the engine does not send the stat breakdown', () => {
    const member = { ...makeMember(), displayName: 'Mina', combatStats: undefined };
    const wrapper = mount(RunAllyLoadout, { props: { member } });
    expect(wrapper.find('table').exists()).toBe(false);
    expect(wrapper.get('dl').text()).toContain('Vitalité136 / 176');
    expect(wrapper.get('dl').text()).toContain('Mana96');
    expect(wrapper.get('dl').text()).toContain('Garde10');
    wrapper.unmount();
  });
});
