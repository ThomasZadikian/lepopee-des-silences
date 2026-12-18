// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { NodeDto, RoomDto } from '../runs/types/runTypes';
import InfiniteWayRunBoard from './InfiniteWayRunBoard.vue';
import { HALL_ADVANCE_MS } from './hallPerspective';

const update = vi.fn();
const dispose = vi.fn();
let loseContext: () => void;
vi.mock('./hallBoard', () => ({
  createHallBoard: (_host: HTMLElement, _positions: unknown, fallback: () => void) => {
    loseContext = fallback;
    return { update, dispose };
  },
}));

vi.mock('./palierDioramaArt', () => ({
  loadPalierDioramaArt: () => Promise.reject(new Error('WebGL art unavailable in this fallback test')),
}));

function node(id: string, type: string, row: number, parents: string[]): NodeDto {
  return { id, type, row, lane: 0, parentNodeIds: parents, riskLevel: 0, rewardProfile: 'standard',
    state: 'Available', isBoss: false, isInitial: row === 0, hasChosenEventOption: false };
}
const memory = node('m', 'Memory', 0, []);
const exit = { ...node('end', 'Exit', 1, ['m']), exitDestinationDisplayName: 'Couloirs' };
function room(availableNodes: NodeDto[], nodes: NodeDto[] = [memory, exit]): RoomDto {
  return { id: 'room', catalogName: 'Le Hall', catalogRoomKey: 'room.halldentree', depth: 0, theme: 'seuil',
    roomType: 'Threshold', state: 'Active', currentNodeDepth: 0, maxNodeDepth: 1, totalNodeCount: 2,
    bossPreview: null, nodes, availableNodes,
    groundItems: [] };
}
describe('Infinite Way run board', () => {
  beforeEach(() => {
    localStorage.clear(); vi.clearAllMocks();
    vi.stubGlobal('matchMedia', vi.fn(() => ({ matches: true, addEventListener: vi.fn(), removeEventListener: vi.fn() })));
  });
  afterEach(() => { vi.unstubAllGlobals(); vi.useRealTimers(); });

  it('hides the old layout through a delayed first render and dismisses it on context loss', async () => {
    let present!: () => void;
    let lost!: () => void;
    vi.doMock('./hallDioramaBoard', () => ({
      createHallDioramaBoard: (...args: unknown[]) => {
        present = args[8] as () => void;
        lost = args[5] as () => void;
        return { update, dispose };
      },
    }));
    const view = mount(InfiniteWayRunBoard, { props:{ room: room([memory]), nocturne:true, busy:false } });
    try {
      await vi.waitFor(() => expect(present).toBeTypeOf('function'));
      expect(view.get('.graph').attributes('data-renderer')).toBe('loading');
      expect(view.classes()).toContain('palace-sky');
      expect(view.emitted('mapPresented')).toBeUndefined();
      present();
      await vi.waitFor(() => expect(view.emitted('mapPresented')).toEqual([['room']]));
      expect(view.get('.graph').attributes('data-renderer')).toBe('diorama');
      lost();
      present();
      await vi.waitFor(() => expect(view.get('.graph').attributes('data-renderer')).toBe('flat'));
    } finally {
      view.unmount();
      vi.doUnmock('./hallDioramaBoard');
    }
  });

  it('previews all six authoritative Nocturne routes and enters a stage once at the map marker', async () => {
    const url = window.location.href;
    history.replaceState(null, '', '?hall=classique');
    const choices = Array.from({length:6}, (_, i) => ({...node('choice-' + i, 'Combat', 0, []), lane:i}));
    const view = mount(InfiniteWayRunBoard, { props:{ room: room(choices, choices), nocturne:true, busy:false } });
    try {
      await flushPromises();
      expect(view.findAll('[data-route-option]')).toHaveLength(6);
      expect(view.find('[data-confirm-step]').exists()).toBe(false);
      const marker = view.get('[data-map-node="choice-5"]');
      await marker.trigger('pointerenter');
      expect(view.get('.route-caption').text()).toContain('Une rencontre hostile');
      await marker.trigger('focus');
      expect(view.emitted('enter')).toBeUndefined();
      await view.get('.run-way').trigger('keydown', { key:'Escape' });
      expect(view.get('.route-caption').text()).toContain('Survole');
      await Promise.all([marker.trigger('click'), marker.trigger('click')]);
      expect(view.emitted('enter')).toEqual([['choice-5']]);
      await view.setProps({ room:room([choices[0]!], choices), busy:true });
      expect(view.find('[data-map-node="choice-5"]').exists()).toBe(false);
      expect(view.get('[data-map-node="choice-0"]').attributes('disabled')).toBeDefined();
    } finally { view.unmount(); history.replaceState(null, '', url); }
  });

  it('preserves actual Palier exits and actionable nodes in the illustrated fallback', async () => {
    const fight = node('a', 'Combat', 0, []);
    const left = { ...exit, id: 'to-couloirs', parentNodeIds: [fight.id], exitDestinationRoomKey: 'room.couloirs' };
    const right = { ...exit, id: 'to-meditation', parentNodeIds: [fight.id], exitDestinationRoomKey: 'room.meditation',
      exitDestinationDisplayName: 'Méditation', state: 'Locked' };
    const palier = { ...room([fight], [fight, left, right]), catalogRoomKey: 'room.palier', catalogName: 'Le Palier' };
    const view = mount(InfiniteWayRunBoard, { props: { room: palier, busy: false, nocturne: true } });
    try {
      await vi.waitFor(() => expect(view.get('.graph').attributes('data-renderer')).toBe('flat'));
      expect(view.get('.palier-fallback').attributes('alt')).toBe('');
      expect(view.get('.route-overlay').classes()).toContain('hall-floor-routes');
      expect(view.get('[data-map-node="a"]').element.parentElement?.querySelector('.floor-seal')).not.toBeNull();
      expect(view.find('[data-map-node="to-meditation"]').exists()).toBe(false);
      expect(view.find('[data-map-node="to-couloirs"]').exists()).toBe(false);
      await view.get('[data-map-exit-preview="to-couloirs"]').trigger('click');
      expect(view.findAll('.exit-survey-line').map(edge => edge.attributes('data-route'))).toEqual(['start:a', 'a:to-couloirs']);
      expect(view.emitted('enter')).toBeUndefined();
      expect(view.emitted('exit')).toBeUndefined();
      await view.get('[data-map-node="a"]').trigger('pointerenter');
      expect(view.get('.route-caption').text()).toContain('dans les archives');
      await view.get('[data-map-node="a"]').trigger('click');
      expect(view.emitted('enter')).toEqual([[fight.id]]);
      await view.setProps({ room: { ...palier, availableNodes: [left], nodes: [{ ...fight, state: 'Resolved' }, left, right] } });
      await view.get('[data-map-exit-preview="to-meditation"]').trigger('click');
      expect(view.get('[role="tooltip"]').text()).toBe('Aucun trajet disponible');
      await view.get('[data-map-exit-preview="to-couloirs"]').trigger('click');
      expect(view.find('[role="tooltip"]').exists()).toBe(false);
      expect(view.emitted('exit')).toBeUndefined();
      await view.get('[data-map-node="to-couloirs"]').trigger('click');
      expect(view.emitted('exit')).toEqual([[left.id]]);
      expect(view.find('[data-map-node="to-meditation"]').exists()).toBe(false);
    } finally { view.unmount(); }
  });

  it.each([['room.halldentree', 'end'], ['room.palier', 'end']])(
    'dismisses a surveyed door only on a blank map click in %s',
    async (catalogRoomKey, exitId) => {
      const door = { ...exit, exitDestinationRoomKey: catalogRoomKey === 'room.palier' ? 'room.couloirs' : 'room.palier' };
      const view = mount(InfiniteWayRunBoard, { props: {
        room: { ...room([memory], [memory, door]), catalogRoomKey }, busy: false, nocturne: true,
      } });
      try {
        await vi.waitFor(() => expect(view.get('.graph').attributes('data-renderer')).not.toBe('loading'));
        const graph = view.get('.graph');
        const selector = `[data-map-exit-preview="${exitId}"]`;
        const select = () => view.get(selector).trigger('click');
        await select();
        expect(view.get(selector).attributes('aria-pressed')).toBe('true');
        expect(view.find('.exit-map-note').exists()).toBe(true);
        await view.get('.exit-map-note').trigger('click');
        expect(view.get(selector).attributes('aria-pressed')).toBe('true');

        const pointer = (kind: string, x: number) => {
          const event = new MouseEvent(kind, { bubbles: true, clientX: x, clientY: 10, button: 0 });
          Object.defineProperty(event, 'pointerId', { value: 1 });
          return event;
        };
        const down = () => graph.element.dispatchEvent(pointer('pointerdown', 10));
        const click = async () => {
          graph.element.dispatchEvent(new MouseEvent('click', { bubbles: true, detail: 1 }));
          await view.vm.$nextTick();
        };
        down();
        window.dispatchEvent(pointer('pointermove', 21));
        // A gesture returning to its starting point is still a drag.
        window.dispatchEvent(pointer('pointermove', 10));
        await click();
        expect(view.get(selector).attributes('aria-pressed')).toBe('true');

        down();
        await click();
        expect(view.get(selector).attributes('aria-pressed')).toBe('false');
        expect(view.find('.exit-map-note').exists()).toBe(false);
        expect(view.findAll('.exit-survey-line')).toHaveLength(0);
        expect(view.emitted('enter')).toBeUndefined();
        expect(view.emitted('exit')).toBeUndefined();
      } finally { view.unmount(); }
    },
  );

  it('activates the accessible steps directly by means of their native buttons', async () => {
    const url = window.location.href;
    history.replaceState(null, '', '?hall=classique');
    const view = mount(InfiniteWayRunBoard, { props:{ room: room([memory]), nocturne:true, busy:false } });
    try {
      const shortcut = view.get('[data-route-option="m"]');
      await shortcut.trigger('focus');
      expect(view.emitted('enter')).toBeUndefined();
      shortcut.element.dispatchEvent(new MouseEvent('click', { bubbles: true, detail: 0 }));
      expect(view.emitted('enter')).toEqual([['m']]);
    } finally { view.unmount(); history.replaceState(null, '', url); }
  });

  it('keeps the portrait marker beside the last confirmed stop without intercepting choices', async () => {
    const startRoom = room([memory]);
    const view = mount(InfiniteWayRunBoard, { props: { room: startRoom, busy: false } });
    try {
      await flushPromises();
      loseContext();
      await view.vm.$nextTick();
      const marker = () => view.get('.hall-porteur-fallback[data-character-sprite="porteur"]');
      const start = marker().attributes('style');
      expect(marker().attributes('viewBox')).toBe('64 0 64 64');
      await view.get('.reachable button').trigger('click');
      expect(view.emitted('enter')).toEqual([[memory.id]]);
      expect(marker().attributes('style')).toBe(start);
      await view.setProps({ room: room([exit], [{ ...memory, state: 'Resolved' }, exit]) });
      expect(marker().attributes('style')).not.toBe(start);
    } finally { view.unmount(); }
  });

  it('lets players inspect all Hall doors without stepping through decorative doors or finding Him’Lit at a side exit', async () => {
    const url = window.location.href;
    history.replaceState(null, '', '?hall=classique');
    const left = { ...exit, id: 'sous-sol', lane: 1, exitDestinationDisplayName: 'Sous-sol' };
    const middle = { ...exit, id: 'palier', lane: 5, exitDestinationDisplayName: 'Palier' };
    const hall = { ...room([left], [memory, left, middle]), hallExitGuard: 'Waiting' as const };
    const view = mount(InfiniteWayRunBoard, { props: { room: hall, nocturne: true, busy: false } });
    try {
      await flushPromises();
      loseContext();
      await view.vm.$nextTick();
      expect(view.findAll('[data-hall-door-slot]')).toHaveLength(4);
      expect(view.get('[data-hall-door-slot="9"]').attributes('data-hall-door-active')).toBe('false');
      expect(view.get('[data-hall-door-slot="1"]').attributes('data-hall-door-active')).toBe('true');
      expect(view.get('[data-hall-exit-guard]').find('button').exists()).toBe(false);
      expect(view.get('[data-route-option="sous-sol"]').text()).not.toContain('Him’Lit');
      await view.get('[data-map-exit-preview="hall-architecture-9"]').trigger('click');
      expect(view.get('[role="tooltip"]').text()).toBe('Aucun trajet disponible');
      expect(view.emitted('exit')).toBeUndefined();
      await view.get('[data-map-exit-preview="sous-sol"]').trigger('click');
      expect(view.emitted('exit')).toBeUndefined();
      await view.get('[data-map-node="sous-sol"]').trigger('click');
      expect(view.emitted('exit')).toEqual([['sous-sol']]);
    } finally { view.unmount(); history.replaceState(null, '', url); }
  });

  it('shows Élise beside Him’Lit without adding a choice, and clears both after the duel', async () => {
    const hall = { ...room([memory]), hallExitGuard: 'Waiting' as const };
    const view = mount(InfiniteWayRunBoard, { props: { room: hall, busy: false } });
    try {
      const marker = '[data-hall-exit-guard]';
      const elise = '[data-hall-elise]';
      expect(view.findAll(elise)).toHaveLength(1);
      expect(view.get(elise).attributes('alt')).toBe('Élise');
      expect(view.get(elise).element.closest('button')).toBeNull();
      expect(view.get(marker).find('button').exists()).toBe(false);
      expect(view.get(marker).find('[aria-label="Him’Lit garde la sortie"]').exists()).toBe(true);
      await view.setProps({ room: { ...hall, availableNodes: [exit] } });
      await view.get(marker).get('button').trigger('click');
      expect(view.emitted('exit')).toBeUndefined();
      expect(view.get('[data-map-node="end"]').text()).toBe('Affronter Him’Lit');
      await view.get('[data-map-node="end"]').trigger('click');
      expect(view.emitted('exit')).toEqual([[exit.id]]);
      expect(view.emitted('enter')).toBeUndefined();
      await view.setProps({ room: { ...hall, availableNodes: [exit], hallExitGuard: 'Defeated' } });
      expect(view.find(marker).exists()).toBe(false);
      expect(view.find(elise).exists()).toBe(false);
      await view.get('[data-map-exit-preview="end"]').trigger('click');
      expect(view.get('[data-map-node="end"]').text()).toBe('Franchir la porte');
      await view.get('[data-map-node="end"]').trigger('click');
      expect(view.emitted('exit')).toEqual([[exit.id], [exit.id]]);
    } finally { view.unmount(); }
  });

  it('shows the server’s rarest enemy, including the real Butler model in the SVG fallback', async () => {
    const fight = node('special', 'Combat', 0, []);
    const view = mount(InfiniteWayRunBoard, { props: { room: room([fight], [fight]), busy: false } });
    await flushPromises();
    expect(view.find('[data-encounter-enemy]').exists()).toBe(false);
    await view.setProps({ encounterPreviews: [
      { nodeId: 'special', enemyKey: 'canon.enemy.majordome', displayName: 'Le Majordome', rarity: 'Rare' },
    ] });
    await flushPromises();
    loseContext();
    await view.vm.$nextTick();
    const marker = view.get('[data-encounter-enemy="canon.enemy.majordome"]');
    expect(marker.attributes('data-encounter-rarity')).toBe('Rare');
    expect(marker.get('button').attributes('aria-label')).toBe('Combat : Le Majordome');
    expect(marker.get('svg.encounter-miniature[data-character-sprite="majordome"]').attributes('viewBox')).toBe('64 64 64 64');
    view.unmount();
  });

  it('shows the authoritative weather inside the map while keeping node choices usable', async () => {
    const currentRoom = { ...room([memory]), activeClimate: 'Brume', climate: 'Rain' };
    const view = mount(InfiniteWayRunBoard, { props: { room: currentRoom, busy: false } });
    await flushPromises();
    const overlay = view.get('.graph [data-weather-layer="exploration"]');
    expect(overlay.attributes('data-climate-effect')).toBe('Brume');
    expect(overlay.classes()).toContain('rce-root--still');
    await view.get('.reachable button').trigger('click');
    expect(view.emitted('enter')).toEqual([['m']]);

    await view.setProps({ room: { ...currentRoom, id: 'next', activeClimate: 'Orage' } });
    expect(view.get('.graph [data-weather-layer="exploration"]').attributes('data-climate-effect')).toBe('Orage');
    view.unmount();
  });

  it('opens the optional carriole without choosing a node and hides it away from the entrance', async () => {
    const entrance = { ...room([memory]), canOpenEntranceMerchant: true };
    const view = mount(InfiniteWayRunBoard, { props: { room: entrance, busy: false } });
    const cart = '[aria-label="Ouvrir le Comptoir du marchand"]';
    await view.get(cart).trigger('click');
    expect(view.emitted('openMerchant')).toHaveLength(1);
    expect(view.emitted('enter')).toBeUndefined();
    expect(view.findAll('.reachable button')).toHaveLength(1);
    await view.setProps({ busy: true });
    expect(view.get(cart).attributes('disabled')).toBeDefined();
    await view.setProps({ room: room([exit], [{ ...memory, state: 'Resolved' }, exit]), busy: false });
    expect(view.find(cart).exists()).toBe(false);
    view.unmount();
  });

  it('projects optional Palace treasures for rooms without an authored diorama', async () => {
    const event = node('treasure-rest', 'Rest', 0, []);
    const newRoom = { ...room([event], [event]), catalogRoomKey: 'room.couloirs', catalogName: 'Couloirs',
      hallTreasures: [{ nodeId: event.id, canClaim: true }] };
    const view = mount(InfiniteWayRunBoard, { props: { room: newRoom, busy: false } });
    try {
      await flushPromises();
      const treasure = view.get('[data-hall-treasure="treasure-rest"]');
      expect(treasure.find('.treasure-art').exists()).toBe(true);
      await treasure.get('button').trigger('click');
      expect(view.emitted('claimTreasure')).toEqual([[event.id]]);
      expect(view.emitted('enter')).toBeUndefined();
    } finally { view.unmount(); }
  });

  it('shows multiple optional treasures, with only the treasure of the cleared combat claimable', async () => {
    const fight = node('treasure-fight', 'Combat', 1, ['m']);
    const later = { ...node('later-fight', 'Combat', 2, [fight.id]), lane: 8 };
    const locked = [{ nodeId: fight.id, canClaim: false }, { nodeId: later.id, canClaim: false }];
    const entrance = { ...room([memory], [memory, fight, later]), hallTreasures: locked };
    const view = mount(InfiniteWayRunBoard, { props: { room: entrance, busy: false } });
    const treasure = '[data-hall-treasure]';
    expect(view.findAll(treasure)).toHaveLength(2);
    expect(view.findAll(treasure + ' button')).toHaveLength(0);
    await flushPromises();
    expect(view.findAll(treasure + ' .treasure-art')).toHaveLength(0); // painted in the world, not in the overlay
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({
      treasures: [expect.objectContaining({nodeId: fight.id}), expect.objectContaining({nodeId: later.id})],
    }));
    loseContext();
    await view.vm.$nextTick();
    expect(view.findAll(treasure + ' .treasure-art')).toHaveLength(2); // SVG fallback below the enemy figures

    expect(view.findAll('.reachable button')).toHaveLength(1);
    expect(view.findAll(treasure).map(marker => marker.attributes('style'))).not.toEqual([
      view.get(treasure).attributes('style'), view.get(treasure).attributes('style'),
    ]);
    await view.setProps({ room: { ...entrance, hallTreasures: [{ ...locked[0]!, canClaim: true }, locked[1]!] } });
    expect(view.findAll(treasure + ' button')).toHaveLength(1);
    await view.get(treasure + ' button').trigger('click');
    expect(view.emitted('claimTreasure')).toEqual([[fight.id]]);
    expect(view.emitted('enter')).toBeUndefined();
    await view.setProps({ busy: true });
    expect(view.get(treasure + ' button').attributes('disabled')).toBeDefined();
    await view.setProps({ room: { ...entrance, hallTreasures: [locked[1]!] } });
    expect(view.findAll(treasure)).toHaveLength(1);
    expect(view.find(treasure + ' button').exists()).toBe(false);
    view.unmount();
  });

  it('shows a faraway Hall rest without making it clickable, then opens it when reachable', async () => {
    const rest = node('camp', 'Rest', 2, ['m']);
    const hall = room([memory], [memory, rest, exit]);
    const view = mount(InfiniteWayRunBoard, { props: { room: hall, busy: false } });
    await flushPromises();
    loseContext();
    await view.vm.$nextTick();
    const marker = view.get('[data-hall-rest="camp"]');
    expect(marker.find('.hall-camp-marker').exists()).toBe(true);
    expect(marker.find('button').exists()).toBe(false);
    expect(marker.get('[role="img"]').attributes('aria-label')).toBe('Feu de camp à venir');
    expect(view.emitted('enter')).toBeUndefined();

    await view.setProps({ room: { ...hall, availableNodes: [rest] } });
    const button = marker.get('button[aria-label="Repos"]');
    await button.trigger('focus');
    expect(view.get('#hall-route-preview').text()).toContain('25 %');
    await button.trigger('click');
    expect(view.emitted('enter')).toEqual([[rest.id]]);
    view.unmount();
  });

  it('places the Hall choices on the scene and previews exactly two legal continuations without moving', async () => {
    const fight = node('fight', 'Combat', 0, []);
    const left = node('left', 'Combat', 1, ['fight']);
    const right = { ...left, id: 'right', lane: 2 };
    const final = { ...exit, row: 2, parentNodeIds: ['left', 'right'] };
    const view = mount(InfiniteWayRunBoard, { props: { room: room([fight], [fight, left, right, final]), busy: false } });
    await flushPromises();
    expect(view.find('.route-carnet').exists()).toBe(false);
    const button = view.get('.graph .reachable button');
    await button.trigger('focus');
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({
      reachable: ['fight'], preview: ['left', 'right'], hovered: 'fight',
    }));
    expect(view.emitted('enter')).toBeUndefined();
    await button.trigger('click');
    expect(view.emitted('enter')).toEqual([['fight']]);
    view.unmount();
  });

  it('only emits a visit for an available event and uses the exit command for an open door', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await flushPromises();
    expect(view.get('.reachable button').text()).toContain('Mémoire');
    expect(view.findAll('.reachable button')).toHaveLength(1);
    await view.get('.reachable button').trigger('click');
    expect(view.emitted('enter')).toEqual([['m']]);
    await view.setProps({ room: room([exit], [{ ...memory, state: 'Resolved' }, exit]) });
    expect(view.get('[data-map-exit-preview="end"]').attributes('aria-label')).toContain('Couloirs');
    expect(view.findAll('.point.visited').map(point => point.text())).toEqual(['◇ Entrée', '▤ Mémoire']);
    await view.get('[data-map-exit-preview="end"]').trigger('click');
    expect(view.emitted('exit')).toBeUndefined();
    await view.get('[data-map-node="end"]').trigger('click');
    expect(view.emitted('exit')).toEqual([['end']]);
    view.unmount();
  });

  it('does not expose the risk annotation of a previously generated combat', () => {
    const combat = { ...node('old-combat', 'Combat', 0, []), combatRiskTier: 'Perilleux' };
    const view = mount(InfiniteWayRunBoard, { props: { room: room([combat], [combat]), busy: false } });
    expect(view.get('.reachable button').text()).toBe('✷Combat');
    expect(view.find('.lantern-button').exists()).toBe(false);
    expect(view.text()).not.toContain('Perilleux');
    view.unmount();
  });

  it('offers the current room’s loot without depending on an exploration grid', async () => {
    const currentRoom = { ...room([memory]), groundItems: [
      { id: 'loot', definitionKey: 'item.loot', displayName: 'Relique', rarity: 'Rare', quantity: 1 },
      { id: 'combat-reward', definitionKey: 'item.combat-reward', displayName: 'Épée', rarity: 'Common', quantity: 1 },
    ] };
    const view = mount(InfiniteWayRunBoard, { props: { room: currentRoom, busy: false } });
    const loot = view.findAll('.tools button').find(button => button.text() === 'Comparer : Épée')!;
    await loot.trigger('click');
    expect(view.emitted('compareLoot')).toEqual([['combat-reward']]);
    await view.setProps({ busy: true });
    expect(loot.attributes()).toHaveProperty('disabled');
    view.unmount();
  });

  it('uses the normal event action for a reachable Hall combat', async () => {
    const combat = node('hall-combat', 'Combat', 0, []);
    const view = mount(InfiniteWayRunBoard, { props: { room: room([combat], [combat]), busy: false } });
    const button = view.get('.reachable button');
    expect(button.text()).toContain('Combat');
    await button.trigger('click');
    expect(view.emitted('enter')).toEqual([['hall-combat']]);
    expect(view.findAll('.tools button')).toHaveLength(2); // Laws and animations, no combat bypass.
    view.unmount();
  });

  it('traces an available node and exactly its two direct continuations without unlocking them', async () => {
    const rest = node('rest', 'Rest', 0, []);
    const object = node('object', 'Item', 1, ['rest']);
    const combat = { ...node('combat', 'Combat', 1, ['rest', 'm']), lane: 2 };
    const decoy = { ...node('decoy', 'Merchant', 1, ['m']), lane: 4 };
    const door = { ...exit, row: 2, parentNodeIds: ['object', 'combat', 'decoy'] };
    const nodes = [memory, rest, object, combat, decoy, door];
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory, rest], nodes), busy: false } });
    await flushPromises();
    loseContext();
    await view.vm.$nextTick();
    expect(view.get('.route-preview').text()).toContain('2 choix accessibles');
    expect(view.findAll('.previewed')).toHaveLength(0);
    const restButton = view.findAll('.reachable button')[1]!;
    await restButton.trigger('pointerenter');
    expect(view.findAll('.previewed').map(link => link.attributes('data-route'))).toEqual([
      'start:rest', 'rest:object', 'rest:combat',
    ]);
    expect(view.findAll('.route-chip').map(chip => chip.text())).toEqual(['✦ Objet', '✷ Combat']);
    expect(view.findAll('.foreshadowed button')).toHaveLength(0);
    expect(view.findAll('.reachable button')).toHaveLength(2);
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({ preview: ['object', 'combat'], hovered: 'rest' }));
    expect(view.emitted('enter')).toBeUndefined();
    await restButton.trigger('pointerleave');
    expect(view.findAll('.previewed')).toHaveLength(0);

    const memoryButton = view.findAll('.reachable button')[0]!;
    await memoryButton.trigger('focus');
    expect(memoryButton.attributes('aria-describedby')).toBe('hall-route-preview');
    expect(view.findAll('.route-chip').map(chip => chip.text())).toEqual(['✷ Combat', '¤ Marchand']);
    expect(view.findAll('.previewed').map(link => link.attributes('data-route'))).toEqual([
      'start:m', 'm:combat', 'm:decoy',
    ]);
    await view.setProps({ busy: true });
    expect(view.findAll('.previewed')).toHaveLength(0);
    await memoryButton.trigger('click');
    expect(view.emitted('enter')).toBeUndefined();
    view.unmount();
  });

  it('projects Island choices and exits onto the coastal scene in reduced motion and SVG fallback', async () => {
    const training = node('training', 'Combat', 0, []);
    const gate = { ...exit, parentNodeIds: [training.id], exitDestinationDisplayName: 'Retour au quai' };
    const island = { ...room([training], [training, gate]), catalogRoomKey: 'room.developer-island.hub',
      catalogName: 'Île des développeurs' };
    const view = mount(InfiniteWayRunBoard, { props: { room: island, busy: false } });
    await vi.dynamicImportSettled();
    expect(view.get('.route-caption').text()).toContain('Terrasse des essais');
    expect(view.find('.hall-way').exists()).toBe(false);
    loseContext();
    await flushPromises();
    expect(view.get('.island-scenery').attributes('data-view')).toBe('route');
    expect(view.get('.island-arch').attributes('transform')).toBe('translate(50, 41)');
    expect(view.find('.comfort-motes').exists()).toBe(false);

    const button = view.get('.reachable button');
    await button.trigger('focus');
    expect(button.attributes('aria-describedby')).toBe('island-route-preview');
    expect(view.get('.route-caption').text()).toContain('Un combat d’essai');
    expect(view.get('.route-chip').text()).toContain('Retour au quai');
    expect(view.findAll('.reachable button')).toHaveLength(1);
    await button.trigger('click');
    expect(view.emitted('enter')).toEqual([['training']]);
    await view.setProps({ room: { ...island, nodes: [{ ...training, state: 'Resolved' }, gate], availableNodes: [gate] } });
    expect(view.get('.door-point').attributes('style')).toContain('top: 41%');
    await view.get('.door-point button').trigger('click');
    expect(view.emitted('exit')).toEqual([['end']]);
    view.unmount();
  });

  it('leaves other rooms on their existing map presentation', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: { ...room([memory]), catalogRoomKey: 'room.autre' }, busy: false } });
    await flushPromises();
    await view.get('.reachable button').trigger('pointerenter');
    expect(view.find('.route-preview').exists()).toBe(false);
    expect(view.findAll('.locked').some(point => point.text().includes('Couloirs'))).toBe(true);
    expect(view.findAll('.previewed')).toHaveLength(0);
    view.unmount();
  });

  it('moves the Hall projection on selection and commits once when the camera transition ends', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await vi.dynamicImportSettled();
    await view.get('.tools button[aria-pressed]').trigger('click');
    const button = view.get('.reachable button');
    await button.trigger('click');
    expect(view.get('.graph').classes()).toContain('advancing');
    expect(button.attributes('aria-disabled')).toBe('true');
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({ suspend: true }));
    expect(view.findAll('.point.foreshadowed')).toHaveLength(1);
    expect(view.emitted('enter')).toBeUndefined();
    await button.trigger('click');
    await view.get('.advance-scene').trigger('transitionend', { propertyName: 'transform' });
    await view.get('.advance-scene').trigger('transitionend', { propertyName: 'transform' });
    expect(view.emitted('enter')).toEqual([['m']]);
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({ suspend: false }));
    view.unmount();
  });

  it('does not send a delayed visit into a replacement room', async () => {
    vi.useFakeTimers();
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await view.get('.tools button[aria-pressed]').trigger('click');
    await view.get('.reachable button').trigger('click');
    await view.setProps({ room: { ...room([memory]), id: 'another-room' } });
    await vi.advanceTimersByTimeAsync(HALL_ADVANCE_MS + 200);
    expect(view.emitted('enter')).toBeUndefined();
    expect(view.get('.graph').classes()).not.toContain('advancing');
    view.unmount();
  });

  it('falls back to the timer for leaving the room, or skips the wait if animations are disabled', async () => {
    vi.useFakeTimers();
    const view = mount(InfiniteWayRunBoard, { props: { room: room([exit]), busy: false } });
    const toggle = view.get('.tools button[aria-pressed]');
    expect(view.get('.graph .door-point').attributes('style')).toContain('top: 41%');
    await toggle.trigger('click');
    await view.get('[data-map-exit-preview="end"]').trigger('click');
    await view.get('[data-map-node="end"]').trigger('click');
    await vi.advanceTimersByTimeAsync(HALL_ADVANCE_MS + 80);
    expect(view.emitted('exit')).toEqual([['end']]);
    await toggle.trigger('click');
    await view.get('[data-map-exit-preview="end"]').trigger('click');
    await view.get('[data-map-node="end"]').trigger('click');
    expect(view.get('.graph').classes()).not.toContain('advancing');
    expect(view.emitted('exit')).toEqual([['end'], ['end']]);
    view.unmount();
  });

  it('holds the same viewpoint through a slow response, then restores it from the resolved node', async () => {
    vi.useFakeTimers();
    const checked = { ...memory, state: 'Resolved' };
    const next = { ...exit, type: 'Item' };
    const view = mount(InfiniteWayRunBoard, {
      props: { room: room([memory], [memory, next]), busy: false,
        onEnter: () => { void view.setProps({ busy: true }); } },
    });
    const scale = () => view.get('.graph').element.style.getPropertyValue('--camera-scale');
    expect(scale()).toBe('1');
    await view.get('.tools button[aria-pressed]').trigger('click');
    await view.get('.reachable button').trigger('click');
    expect(scale()).toBe('1.12');
    await vi.advanceTimersByTimeAsync(300);
    expect(view.emitted('enter')).toBeUndefined();
    await view.get('.advance-scene').trigger('transitionend', { propertyName: 'transform' });
    await vi.advanceTimersByTimeAsync(2200);
    expect(scale()).toBe('1.12');
    expect(view.get('.graph').classes()).toContain('advancing');
    const reached = room([next], [checked, next]);
    await view.setProps({ room: reached, busy: true });
    expect(scale()).toBe('1.12');
    expect(view.get('.graph').classes()).not.toContain('advancing');
    await view.setProps({ busy: false });
    expect(scale()).toBe('1.12');
    await view.get('.reachable button').trigger('click');
    expect(scale()).toBe('1.25');
    view.unmount();

    const reopened = mount(InfiniteWayRunBoard, { props: { room: reached, busy: false } });
    expect(reopened.get('.graph').element.style.getPropertyValue('--camera-scale')).toBe('1.12');
    reopened.unmount();
  });

  it('releases the choice after a refused request without advancing the confirmed viewpoint', async () => {
    const view = mount(InfiniteWayRunBoard, {
      props: { room: room([memory]), busy: false, onEnter: () => { void view.setProps({ busy: true }); } },
    });
    await view.get('.tools button[aria-pressed]').trigger('click');
    await view.get('.reachable button').trigger('click');
    await view.get('.advance-scene').trigger('transitionend', { propertyName: 'transform' });
    expect(view.get('.graph').classes()).toContain('advancing');
    await view.setProps({ busy: false });
    expect(view.get('.graph').classes()).not.toContain('advancing');
    expect(view.get('.graph').element.style.getPropertyValue('--camera-scale')).toBe('1');
    await view.get('.reachable button').trigger('click');
    expect(view.get('.graph').classes()).toContain('advancing');
    view.unmount();
  });

  it('keeps soft motes in the SVG fallback only while motion is enabled', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await vi.dynamicImportSettled();
    expect(view.get('.graph').attributes('data-renderer')).toBe('three');
    expect(view.find('.comfort-motes').exists()).toBe(false);
    loseContext();
    await flushPromises();
    expect(view.find('.depth-fallback').exists()).toBe(true);
    expect(view.find('.comfort-motes').exists()).toBe(false); // OS reduced motion
    await view.get('.tools button[aria-pressed]').trigger('click');
    const particles = view.get('.comfort-motes');
    expect(particles.attributes('aria-hidden')).toBe('true');
    expect(particles.findAll('circle')).toHaveLength(23);
    await view.setProps({ busy: true });
    expect(view.find('.comfort-motes').exists()).toBe(false);
    await view.setProps({ busy: false });
    expect(view.find('.comfort-motes').exists()).toBe(true);
    await view.get('.tools button[aria-pressed]').trigger('click');
    expect(view.find('.comfort-motes').exists()).toBe(false);
    view.unmount();
  });

  it('initializes without animation from the OS and applies the saved override', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await vi.dynamicImportSettled();
    expect(view.classes()).toContain('still');
    await view.get('.tools button[aria-pressed]').trigger('click');
    expect(view.classes()).not.toContain('still');
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({ motion: true }));
    expect(localStorage.getItem('leds.infinite-way.hall.motion')).toBe('on');
    view.unmount();
  });
});
