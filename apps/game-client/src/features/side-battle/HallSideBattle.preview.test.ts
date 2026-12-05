// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { ref } from 'vue';
import { expect, it, vi } from 'vitest';
import HallSideBattle from './HallSideBattle.vue';
import { makeBattleFixture } from './battle.fixture';
import type { LiveCommand } from './liveBattle';

const bindings = vi.hoisted(() => ({ use: vi.fn(), apply: vi.fn() }));
vi.mock('./liveBattle', () => ({ useLiveSideBattle: bindings.use }));
vi.mock('./scene', () => ({ createSideBattleScene: () => { throw new Error('test fallback'); } }));

it('previews eligible targets before applying a live action, on both the choice row and the hovered unit', async () => {
  const b = makeBattleFixture();
  const [actor, enemy, outside] = [b.fighters[0]!, b.fighters[4]!, b.fighters[5]!];
  const strike: LiveCommand = {
    key: 'skill:hit', label: 'Assaut', description: 'Physique', action: 'strike',
    needsTarget: true, disabled: false, targetIds: [enemy.id], unavailableTargetIds: [outside.id],
    targetPreviews: [
      { targetId: enemy.id, kind: 'Damage', amount: 0, effectiveness: 'Immune' },
      { targetId: outside.id, kind: 'Damage', amount: 99, effectiveness: 'Weak' },
    ],
  };
  const heal: LiveCommand = {
    key: 'skill:heal', label: 'Soin', description: 'Restaure des PV', action: 'cover',
    needsTarget: true, disabled: false, targetIds: [actor.id], unavailableTargetIds: [],
    targetPreviews: [{ targetId: actor.id, kind: 'Heal', amount: 15 }],
  };
  Object.defineProperty(HTMLDialogElement.prototype, 'showModal', { configurable: true, value: vi.fn() });
  bindings.apply.mockResolvedValue(undefined);
  bindings.use.mockReturnValue({
    battle: ref({ ...b, fighters: [actor, enemy, outside], cursor: 0 }),
    commands: ref([strike, heal]), busy: ref(false), entranceStartedAt: ref(null), terminal: ref(null), error: ref(null),
    enemyPreview: ref(null), impactFeedback: ref(null), poseCue: ref(null), journal: ref([]), apply: bindings.apply,
  });
  const view = mount(HallSideBattle, { props: { runId: 'live', motion: false } });
  const action = (label: string) => view.findAll('button').find(button => button.text() === label)!;
  await action('Assaut').trigger('click');
  expect(view.get('.target-estimate').text()).toBe('Immunisé');
  expect(view.text()).not.toContain('99 PV');
  await view.get(`[data-stage-target="${enemy.id}"]`).trigger('pointerenter');
  expect(view.get('.target-glance').text()).toBe('Immunisé');
  expect(bindings.apply).not.toHaveBeenCalled();
  await action('Soin').trigger('click');
  expect(view.get('.target-estimate').text()).toBe('≈ +15 PV');
  expect(bindings.apply).not.toHaveBeenCalled();
  await view.get(`[data-stage-target="${actor.id}"]`).trigger('click');
  expect(bindings.apply).toHaveBeenCalledWith('skill:heal', actor.id, false);
  view.unmount();
});
