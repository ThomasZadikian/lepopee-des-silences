// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { ref } from 'vue';
import { expect, it, vi } from 'vitest';
import HallSideBattle from './HallSideBattle.vue';
import { makeBattleFixture } from './battle.fixture';
import type { LiveCommand } from './liveBattle';

const bindings = vi.hoisted(() => ({ use: vi.fn(), apply: vi.fn() }));
vi.mock('./liveBattle', () => ({ useLiveSideBattle: bindings.use }));
vi.mock('./scene', () => ({ createSideBattleScene: () => { throw new Error('test fallback'); } }));

it('previews eligible targets before applying a live action, directly on the hovered unit rather than in a duplicate list', async () => {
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
    enemyPreview: ref(null), enemyThreats: ref(null), impactFeedback: ref(null), poseCue: ref(null), journal: ref([]), apply: bindings.apply,
  });
  const view = mount(HallSideBattle, { props: { runId: 'live', motion: false } });
  expect(view.get('svg.silhouette.ally [data-combat-figure="porteur"]').attributes('href')).toContain('/art/porteur.webp');
  expect(view.find('svg.silhouette.ally [data-character-sprite]').exists()).toBe(false);
  expect(view.find('svg.silhouette.enemy [data-character-sprite="porteur"]').exists()).toBe(false);
  const action = (label: string) => view.findAll('button').find(button => button.text() === label)!;
  await view.get('[data-action-page=spells]').trigger('click');
  await action('Assaut').trigger('click');
  expect(view.find('.target-estimate').exists()).toBe(false);
  expect(view.get('.live-targets').text()).toContain('Sélectionne une cible sur la scène.');
  expect(view.text()).not.toContain('99 PV');
  await view.get(`[data-stage-target="${enemy.id}"]`).trigger('pointerenter');
  expect(view.get('.target-glance').text()).toBe('Immunisé');
  expect(bindings.apply).not.toHaveBeenCalled();
  await view.get('.live-targets .cancel-target').trigger('click');
  await action('Soin').trigger('click');
  await view.get(`[data-stage-target="${actor.id}"]`).trigger('pointerenter');
  expect(view.get('.target-glance').text()).toBe('≈ +15 PV');
  expect(bindings.apply).not.toHaveBeenCalled();
  await view.get(`[data-stage-target="${actor.id}"]`).trigger('click');
  expect(bindings.apply).toHaveBeenCalledWith('skill:heal', actor.id, false);
  view.unmount();
});

it('retains the Island terrace with painted silhouettes when WebGL is unavailable', async () => {
  const b = makeBattleFixture();
  const actor = b.fighters[0]!;
  const enemy = { ...b.fighters[4]!, figure: 'training-warden', name: 'Gardien de l’Île' };
  Object.defineProperty(HTMLDialogElement.prototype, 'showModal', { configurable: true, value: vi.fn() });
  bindings.use.mockReturnValue({
    battle: ref({ ...b, fighters: [actor, enemy], cursor: 0 }),
    commands: ref([]), busy: ref(false), entranceStartedAt: ref(null), terminal: ref(null), error: ref(null),
    enemyPreview: ref(null), enemyThreats: ref(null), impactFeedback: ref(null), poseCue: ref(null), journal: ref([]), apply: bindings.apply,
  });
  const view = mount(HallSideBattle, { props: {
    runId: 'live', motion: false, roomName: 'Île des développeurs',
    room: { id: 'island', catalogRoomKey: 'room.developer-island.hub', depth: 0, theme: 'Peace',
      roomType: 'Memory', state: 'Active', currentNodeDepth: 0, maxNodeDepth: 0, totalNodeCount: 0,
      bossPreview: null, nodes: [], groundItems: [], availableNodes: [] },
  } });
  await flushPromises();
  expect(view.get('.stage').attributes('data-room-art')).toBe('shared-island');
  expect(view.get('.stage').attributes('data-renderer')).toBe('flat');
  expect(view.get('.island-scenery').attributes('data-view')).toBe('battle');
  expect(view.find('svg.silhouette.enemy [data-character-sprite]').exists()).toBe(false);
  expect(view.get('svg.silhouette.enemy [data-combat-figure="training-warden"]').attributes('href')).toContain('/art/training-warden.webp');
  expect(view.get('svg.silhouette.enemy').find('path').exists()).toBe(false);
  expect(view.get('[data-fighter-id="' + enemy.id + '"]').exists()).toBe(true);
  view.unmount();
});

it('prepares Garde ferme directly from the one innate technique without targeting', async () => {
  const b = makeBattleFixture();
  const [actor, ally, enemy] = [b.fighters[0]!, b.fighters[1]!, b.fighters[4]!];
  const counter: LiveCommand = {
    key: 'counter-guard', label: 'Contre-garde', spellKind: 'Protection réactive',
    description: 'Garde ferme : −5 % de dégâts sur le coup intercepté.', action: 'cover',
    needsTarget: false, disabled: false, targetIds: [], unavailableTargetIds: [],
  };
  Object.defineProperty(HTMLDialogElement.prototype, 'showModal', { configurable: true, value: vi.fn() });
  bindings.apply.mockResolvedValue(undefined);
  bindings.use.mockReturnValue({
    battle: ref({ ...b, fighters: [actor, ally, enemy], cursor: 0 }),
    commands: ref([counter]), busy: ref(false), entranceStartedAt: ref(null), terminal: ref(null), error: ref(null),
    enemyPreview: ref(null), enemyThreats: ref(null), impactFeedback: ref(null), poseCue: ref(null), journal: ref([]), apply: bindings.apply,
  });
  const view = mount(HallSideBattle, { props: { runId: 'live', motion: false } });
  expect(view.find('[data-action-key=counter-guard]').exists()).toBe(false);
  await view.get('[data-action-page=spells]').trigger('click');
  const menu = view.get('[data-menu-level=spells]');
  expect(menu.findAll('[data-action-key]')).toHaveLength(1);
  const spell = menu.get('[data-action-key=counter-guard]');
  expect(spell.text()).toContain('Protection réactive');
  await spell.trigger('click');
  expect(view.find(`[data-stage-target="${enemy.id}"]`).exists()).toBe(false);
  expect(view.find(`[data-stage-target="${ally.id}"]`).exists()).toBe(false);
  expect(bindings.apply).toHaveBeenLastCalledWith('counter-guard', undefined, false);
  view.unmount();
});
