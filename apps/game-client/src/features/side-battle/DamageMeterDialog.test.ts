// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { DamageMeterDto } from '../combat/types/combatContracts';
import DamageMeterDialog from './DamageMeterDialog.vue';
import { damageRate, meterSources, meterTotals } from './damageMeterView';

type Entry = DamageMeterDto['entries'][number];
function entry(overrides: Partial<Entry>): Entry {
  return {
    sourceId: 'mina', sourceName: 'Mina', side: 'Player', skillKey: 'skill.mina.stand-proud',
    skillName: 'Stand Proud', normal: 0, critical: 0, periodic: 0, guard: 0, hits: 0, criticalHits: 0,
    periodicHits: 0, misses: 0, dodges: 0, immunities: 0, ...overrides,
  };
}
const report = {
  rounds: 4, partial: false,
  entries: [
    entry({ normal: 20, critical: 40, hits: 2, criticalHits: 1, guard: 12, misses: 1, dodges: 2, immunities: 1 }),
    entry({ skillName: 'Bombe', skillKey: 'bomb', periodic: 20, periodicHits: 2 }),
    entry({ sourceId: 'mane', sourceName: 'Mané', normal: 20, hits: 1, skillName: 'Compassion', skillKey: 'compassion' }),
    entry({ sourceId: 'ennemi1', sourceName: 'Veilleur', side: 'Enemy', normal: 13, skillName: 'Inquisition', skillKey: 'inquisition' }),
    entry({ sourceId: 'ennemi2', sourceName: 'Veilleur', side: 'Enemy', normal: 7, skillName: 'Inquisition', skillKey: 'inquisition' }),
    entry({ sourceId: null, sourceName: 'Effet partagé', side: 'Unattributed', periodic: 5, skillName: 'Brûlure', skillKey: null }),
  ],
} satisfies DamageMeterDto;

describe('DamageMeterDialog', () => {
  afterEach(() => vi.restoreAllMocks());

  it('distinguishes real HP damage from guard and shows per-camp and per-technique readings', async () => {
    const view = mount(DamageMeterDialog, { props: { report } });
    expect(view.get('[data-meter-total]').text()).toBe('100');
    expect(view.find('[data-meter-dps]').exists()).toBe(false);
    expect(view.get('[data-meter-round]').text()).toBe('25');
    expect(view.get('[data-meter-guard]').text()).toBe('12');
    const [stand, bomb] = view.findAll('[data-meter-technique]');
    expect(stand!.findAll('td').map(cell => cell.text())).toEqual(['60', '20', '40', '0', '12']);
    expect(stand!.text()).toMatch(/2 coups touchés.*1 critique.*1 raté.*2 esquives.*1 immunité/);
    expect(bomb!.findAll('td').map(cell => cell.text())).toEqual(['20', '0', '0', '20', '0']);
    expect(bomb!.text()).toContain('2 ticks');

    await view.findAll('[data-meter-source]')[1]!.trigger('click');
    expect(view.get('[data-meter-technique]').text()).toContain('Compassion');
    expect(view.get('[data-meter-total]').text()).toBe('100');

    await view.get('[data-meter-side="Enemy"]').trigger('click');
    expect(view.get('[data-meter-total]').text()).toBe('20');
    expect(view.findAll('[data-meter-source]').map(source => source.get('strong').text())).toEqual(['Veilleur 1', 'Veilleur 2']);
    await view.get('[data-meter-side="Unattributed"]').trigger('click');
    expect(view.get('[data-meter-total]').text()).toBe('5');
    expect(view.get('[data-meter-technique]').text()).toContain('Brûlure');
    view.unmount();
  });

  it('updates measurements from a new server report without losing the source being inspected', async () => {
    const view = mount(DamageMeterDialog, { props: { report } });
    await view.findAll('[data-meter-source]')[1]!.trigger('click');
    await view.setProps({
      report: { ...report, rounds: 5, entries: report.entries.map(line => line.sourceId === 'mane'
        ? { ...line, normal: 45, hits: 2 } : line) },
    });
    expect(view.get('[data-meter-total]').text()).toBe('125');
    expect(view.find('[data-meter-dps]').exists()).toBe(false);
    expect(view.get('[data-meter-round]').text()).toBe('25');
    expect(view.get('[data-meter-technique]').text()).toContain('Compassion');
    expect(view.get('[data-meter-technique]').text()).toContain('2 coups touchés');
    view.unmount();
  });

  it('explains partial reports and never creates infinite rates at zero rounds', () => {
    const view = mount(DamageMeterDialog, { props: { report: { rounds:0, partial:true, entries:[] } } });
    expect(view.get('[role="status"]').text()).toContain('Mesure partielle');
    expect(view.find('[data-meter-dps]').exists()).toBe(false);
    expect(view.get('[data-meter-round]').text()).toBe('—');
    expect(view.text()).toContain('Aucun impact relevé');
    expect(view.find('[data-meter-side="Unattributed"]').exists()).toBe(false);
    expect(damageRate(12, -1)).toBeNull();
    expect(damageRate(12, Infinity)).toBeNull();
    view.unmount();
  });

  it('exports raw values and context without a legacy server duration or leaving combat', async () => {
    const context = { combatId:'demo-1', mode:'DeveloperCombatTraining', party:[{ talentKeys:['mina.killer-queen.1'] }] };
    const blob = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:damage-test');
    const url = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {});
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      expect(this.download).toBe('degats-combat-demo-1.json');
      expect(this.href).toBe('blob:damage-test');
    });
    const legacyReport = { ...report, seconds: 20 };
    const view = mount(DamageMeterDialog, { props: { report: legacyReport, context } });
    await view.get('[data-meter-export]').trigger('click');
    const file = blob.mock.calls[0]![0];
    const reader = new FileReader();
    const raw = await new Promise<string>(resolve => {
      reader.onload = () => resolve(String(reader.result));
      reader.readAsText(file);
    });
    expect(file.type).toBe('application/json');
    const { rounds, partial, entries } = report;
    expect(JSON.parse(raw)).toEqual({ schemaVersion:1, context, report: { rounds, partial, entries } });
    expect(click).toHaveBeenCalledOnce();
    await vi.waitFor(() => expect(url).toHaveBeenCalledWith('blob:damage-test'));
    expect(view.emitted('close')).toBeUndefined();
    view.unmount();
  });

  it('counts attempts with no HP loss as entries but does not count them as damage', () => {
    const blocked = entry({ guard:20, hits:1, immunities:2 });
    expect(meterTotals([blocked])).toMatchObject({ total:0, guard:20, hits:1, immunities:2 });
    expect(meterSources([blocked])).toHaveLength(1);
  });
});
