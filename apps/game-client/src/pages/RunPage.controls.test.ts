// @vitest-environment jsdom
import { DOMWrapper, flushPromises, mount } from '@vue/test-utils';
import { createPinia, setActivePinia } from 'pinia';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import RunPage from './RunPage.vue';
import { hallSpiralCoverMs, returnCoverMs, returnRevealMs } from '../features/infinite-way/hallCombatSpiralTiming';
import { useTacticalCombatStore } from '../features/combat/stores/useTacticalCombatStore';
import type { TacticalCombatRuntimeDto } from '../features/combat/types/combatContracts';
import { getAccessToken } from '../features/account/authSession';
import { playerApi } from '../shared/api/playerApi';
import { useRunStore } from '../features/runs/stores/runStore';
import { runApi } from '../features/runs/api/runApi';
import { hallRestDialogue } from '../features/runs/components/cinematicDialogue';
import type { RunDto, RunPartyMemberDto, RunTalentTreeDto } from '../features/runs/types/runTypes';

vi.mock('../features/account/authSession', async (importOriginal) => ({
  ...await importOriginal<typeof import('../features/account/authSession')>(),
  getAccessToken: vi.fn(),
}));
vi.mock('../shared/api/playerApi', async (importOriginal) => {
  const { playerApi, ...exports } = await importOriginal<typeof import('../shared/api/playerApi')>();
  return { ...exports, playerApi: { ...playerApi, getAccount: vi.fn() } };
});
const getAvailability = vi.hoisted(() => vi.fn());
vi.mock('../features/runs/api/traversalAvailability', () => ({ getTraversalAvailability: getAvailability }));
const router = vi.hoisted(() => ({ replace: vi.fn(), params: {} as { runId?: string } }));
vi.mock('vue-router', () => ({ useRoute: () => ({ params: router.params }), useRouter: () => router }));
vi.mock('../features/side-battle/HallSideBattle.vue', () => ({
  __esModule: true,
  default: { template: '<div class="battle-controls"><button data-test="battle-mounted" @click="$emit(\'scene-ready\')">Prêt</button><button data-test="scripted-defeat" @click="$emit(\'scripted-defeat\')">Fin du duel</button><button data-test="battle-finished" @click="$emit(\'finished\', \'Completed\')">Continuer</button><slot name="scene-handoff" /><slot name="session" /><slot name="developer-tools" /><slot name="room-modifiers" /></div>' },
}));

const currentRoom = {
  id: 'room',
  catalogRoomKey: 'room.halldentree',
  catalogName: 'Le Hall',
  state: 'Active',
  nodes: [],
  availableNodes: [],
  groundItems: [],
};
const session = 'button[aria-label="Ouvrir le menu de session"]';
const developer = 'button[title="DevTools"]';
const testBranches = ['world', 'diamond', 'queen'].map(name => ({
  name,
  talents: Array.from({ length: 5 }, (_, i) => ({
    key: `${name}.${i + 1}`, name: `${name} ${i + 1}`, description: 'Effet exact du talent.',
  })),
}));
const mina = {
  id: 'hero-mina', definitionKey: 'mina', displayName: 'Mina', isActive: true, isDefeated: false,
  guard: 0, mana: 100, charge: 0, maxVitality: 100, currentVitality: 100, skills: [], talentKeys: [],
  talentTree: {
    innate: { key: 'stand', name: 'Rémanence', description: 'Invoque un compagnon pour frapper une cible.' },
    rings: Array.from({ length: 5 }, (_, i) => testBranches.map(branch => ({
      family: branch.name, talent: branch.talents[i]!, requires: i === 4 && branch.name === 'diamond' ? ['diamond.4'] : [],
    }))),
    capstone: { key: 'gold', name: 'Sillage d’or', description: 'Applique un effet persistant.' },
  } satisfies RunTalentTreeDto,
} satisfies RunPartyMemberDto;
const thomas = { ...mina, id: 'hero-thomas', displayName: 'Thomas', talentTree: null } satisfies RunPartyMemberDto;

function account(role: string) {
  vi.mocked(getAccessToken).mockReturnValue('account-token');
  vi.mocked(playerApi.getAccount).mockResolvedValue(
    { role } as Awaited<ReturnType<typeof playerApi.getAccount>>,
  );
}

function mountRun(mode: RunDto['mode'], { combat = false, journalEnabled = false, party = [] as RunPartyMemberDto[], realTeleport = false, explorationMode = 'legacyNode' as RunDto['explorationMode'] } = {}) {
  useRunStore().currentRun = {
    id: 'run-1', mode, explorationMode, currentRoom, status: 'Active', journalEnabled, inventoryItems: [], activeModifiers: [], activePalaceLaws: [], activeCombatId: combat ? 'combat' : null,
    party: { members: party },
  } as RunDto;
  if (combat) useTacticalCombatStore().combat = { id: 'combat' } as TacticalCombatRuntimeDto;

  return mount(RunPage, {
    global: {
      stubs: {
        InfiniteWayRunBoard: { template: '<div class="map-controls"><button data-test="claim-treasure" @click="$emit(\'claim-treasure\', \'site\')">Ramasser</button><button data-test="exit-camp" @click="$emit(\'rest-at-exit\')">Halte du seuil</button><button data-test="rest-node" @click="$emit(\'enter\', \'campfire\')">Repos</button><button data-test="combat-node" @click="$emit(\'enter\', \'combat-node\')">Combat</button><slot name="session-controls" /><slot name="room-modifiers" /><button data-test="room-exit" @click="$emit(\'exit\', \'out\')">Sortir</button><button data-test="disable-motion" @click="$emit(\'motion\', false)">Sans animation</button></div>' },
        PalierArrivalCinematic: { template: '<div data-palier-arrival-cinematic><button data-palier-test-finish @click="$emit(\'complete\')">Continuer</button></div>' },
        LivingWalls: true,
        RoomClimateEffects: true,
        RouterLink: true,
        teleport: !realTeleport,
      },
    },
  });
}

async function openTeamAtlas(view: ReturnType<typeof mountRun>) {
  await view.get('[aria-label="Carnet de la traversée"] [data-run-chapter="party"]').trigger('click');
  await view.get('[data-carnet-page="talents"]').trigger('click');
}

describe('RunPage session and test controls', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.resetAllMocks();
    delete router.params.runId;
    account('Player');
    getAvailability.mockResolvedValue({ enabled: true, developerTrainingEnabled: true });
    vi.stubEnv('DEV', true);
    vi.stubEnv('VITE_GAME_CLIENT_DEVTOOLS_ENABLED', 'true');
  });
  afterEach(() => vi.unstubAllEnvs());

  it('redirects an old direct link to the saved spatial Hall without a frame of the old map', async () => {
    router.params.runId = 'run-1';
    const previews = vi.spyOn(runApi, 'getHallEncounterPreviews');
    const view = mountRun('Normal', { explorationMode: 'spatial' });
    try {
      expect(view.find('.map-controls').exists()).toBe(false);
      await flushPromises();
      expect(router.replace).toHaveBeenCalledExactlyOnceWith('/run/run-1/hall');
      expect(previews).not.toHaveBeenCalled();
      expect(view.find('.map-controls').exists()).toBe(false);
    } finally { view.unmount(); previews.mockRestore(); }
  });

  it('fetches the server bestiary previews when entering the Palier', async () => {
    const previews = vi.spyOn(runApi, 'getHallEncounterPreviews')
      .mockResolvedValue({ roomId: 'palier-room', previews: [] });
    const view = mountRun('Normal');
    try {
      const store = useRunStore();
      store.currentRun = { ...store.currentRun!, currentRoom: {
        ...store.currentRun!.currentRoom, id: 'palier-room', catalogRoomKey: 'room.palier',
      } };
      await flushPromises();
      expect(previews).toHaveBeenLastCalledWith('run-1', 'palier-room');
    } finally { view.unmount(); previews.mockRestore(); }
  });

  it.each([false, true])('shows the server’s room scaling and no manual candle button (combat: %s)', async (combat) => {
    const view = mountRun('Normal', { combat });
    const store = useRunStore();
    store.currentRun = { ...store.currentRun!, currentRoomIndex: 9, currentRoomNumber: 10, enemyRoomStatBonusPercent: 18 };
    await flushPromises();

    const modifiers = view.get('[aria-label="Modificateurs"]');
    expect(modifiers.text()).toContain('Progression des salles');
    expect(modifiers.text()).toContain('Caractéristiques ennemies après talents et rareté');
    expect(modifiers.get('dd').text()).toMatch(/^\+18\s*%$/);
    expect(view.text()).not.toContain('Éteindre les bougies');

    for (const [index, bonus] of [[0, 0], [1, 2], [2, 4]] as const) {
      store.currentRun = { ...store.currentRun!, currentRoomIndex: index, currentRoomNumber: index + 1, enemyRoomStatBonusPercent: bonus };
      await flushPromises();
      expect(modifiers.get('dd').text()).toBe(`+${bonus} %`);
    }
    view.unmount();
  });

  it.each([
    { motion: true, reward: false, roomKey: 'room.halldentree' },
    { motion: true, reward: true, roomKey: 'room.halldentree' },
    { motion: false, reward: true, roomKey: 'room.halldentree' },
    { motion: true, reward: false, roomKey: 'room.palier' },
  ])('returns from a combat in $roomKey (motion: $motion, reward: $reward)', async ({ motion, reward, roomKey }) => {
    const view = mountRun('Normal');
    const store = useRunStore();
    const tactical = useTacticalCombatStore();
    const node = { id: 'combat-node', type: 'Combat', row: 1, state: 'Available' } as RunDto['currentRoom']['nodes'][number];
    store.currentRun!.currentRoom = { ...currentRoom, catalogRoomKey: roomKey, nodes: [node], availableNodes: [node] };
    const battle = { id: 'combat' } as TacticalCombatRuntimeDto;
    let proceed!: () => void;
    vi.spyOn(store, 'enterNode').mockImplementation(async () => {
      await new Promise<void>(resolve => { proceed = resolve; });
      tactical.combat = battle;
      store.currentRun = { ...store.currentRun!, activeCombatId: battle.id,
        currentRoom: { ...store.currentRoom!, nodes: [{ ...node, state: 'Selected' }], availableNodes: [] } };
    });
    let conclude!: () => void;
    vi.spyOn(store, 'handleCombatCompleted').mockImplementation(async () => {
      await new Promise<void>(resolve => { conclude = resolve; });
      tactical.combat = null;
      if (reward) store.pendingRewardOffer = { id: 'real-reward', title: 'Butin du Veilleur', choices: [] };
      store.currentRun = { ...store.currentRun!, activeCombatId: null,
        currentRoom: { ...store.currentRoom!, hallSconcesExtinguished: true, nodes: [{ ...node, state: 'Resolved' }] } };
    });
    try {
      if (motion) vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
      if (!motion) await view.get('[data-test="disable-motion"]').trigger('click');
      await view.get('[data-test="combat-node"]').trigger('click');
      expect(store.enterNode).toHaveBeenCalledExactlyOnceWith('combat-node');
      if (motion) expect(view.get('[data-combat-handoff="entry"]').attributes('data-handoff-frame')).toBe('cover');
      else expect(view.find('[data-combat-handoff]').exists()).toBe(false);
      proceed();
      await flushPromises();
      if (motion) {
        expect(view.get('.phase-map').classes()).toContain('phase-map--spiral');
        expect(view.find('.map-controls').exists()).toBe(true);
        expect(view.find('.battle-controls').exists()).toBe(false);
      }
      expect(store.enterNode).toHaveBeenCalledTimes(1);
      if (motion) {
        await vi.advanceTimersByTimeAsync(hallSpiralCoverMs);
        await flushPromises();
      }
      expect(view.find('.map-controls').exists()).toBe(false);
      // The old veil covers the async component boundary, until the native
      // dialog is actually mounted and can reveal its own scene.
      if (motion) expect(view.get('.game-shell__main > [data-combat-handoff="entry"]').attributes('data-handoff-frame')).toBe('cover');
      await view.get('[data-test="battle-mounted"]').trigger('click');
      if (motion) expect(view.get('.battle-controls [data-combat-handoff="entry"]').attributes('data-handoff-frame')).toBe('reveal');
      else expect(view.find('[data-combat-handoff]').exists()).toBe(false);
      await view.get('[data-test="battle-finished"]').trigger('click');
      if (motion) expect(view.get('.battle-controls [data-combat-handoff="return"]').attributes('data-handoff-frame')).toBe('cover');
      else expect(view.find('[data-combat-handoff]').exists()).toBe(false);
      if (motion) {
        expect(store.handleCombatCompleted).not.toHaveBeenCalled();
        await vi.advanceTimersByTimeAsync(returnCoverMs);
      }
      expect(store.handleCombatCompleted).toHaveBeenCalledTimes(1);
      conclude();
      await flushPromises();
      if (motion) {
        const veil = () => view.get('[data-combat-handoff="return"]').attributes('data-handoff-frame');
        expect(veil()).toBe('cover');
        const board = view.getComponent({ ref: 'board' });
        board.vm.$emit('map-presented', 'stale-room');
        await flushPromises();
        expect(veil()).toBe('cover');
        board.vm.$emit('map-presented', store.currentRoom!.id);
        await flushPromises();
        expect(veil()).toBe('reveal');
        await vi.advanceTimersByTimeAsync(returnRevealMs + 24);
      }
      expect(view.find('[data-combat-handoff]').exists()).toBe(false);
      expect(view.find('.battle-controls').exists()).toBe(false);
      expect(store.currentRoom?.hallSconcesExtinguished).toBe(true);
      expect(view.find('[aria-label="Butin du combat"]').exists()).toBe(reward);
      expect(store.gameplayPhase).toBe(reward ? 'Reward' : 'Map');
    } finally { view.unmount(); vi.useRealTimers(); }
  });

  it.each([true, false])('uses the outside camp without entering a node or progressing (motion=%s)', async (motion) => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const pause = vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
    const view = mountRun('Normal');
    const store = useRunStore();
    const initial = { ...store.currentRun!, currentRoom: { ...currentRoom, canUseHallExitRest: true } };
    store.currentRun = initial;
    const rest = vi.spyOn(runApi, 'useHallExitRest').mockResolvedValue(
      { ...initial, currentRoom: { ...initial.currentRoom, canUseHallExitRest: false } },
    );
    const advance = vi.spyOn(runApi, 'progressRun');
    const enter = vi.spyOn(runApi, 'enterNode');
    try {
      if (motion) vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
      else await view.get('[data-test="disable-motion"]').trigger('click');
      await view.get('[data-test="exit-camp"]').trigger('click');
      await flushPromises();

      expect(view.find('[data-rest-fade]').exists()).toBe(motion);
      expect(view.find('[aria-label="Halte au feu du Hall"]').exists()).toBe(false);
      if (motion) {
        await vi.advanceTimersByTimeAsync(339);
        expect(view.find('[aria-label="Halte au feu du Hall"]').exists()).toBe(false);
        await vi.advanceTimersByTimeAsync(1);
        expect(view.find('[data-rest-fade]').exists()).toBe(false);
        await view.get('[aria-label="Halte au feu du Hall"]').trigger('cancel');
      }
      await flushPromises();
      expect(view.find('[aria-label="Halte au feu du Hall"]').exists()).toBe(false);
      expect(view.find('[data-test="room-exit"]').exists()).toBe(true);
      expect(store.gameplayPhase).toBe('Map');
      expect(store.currentRoom?.id).toBe(currentRoom.id);
      expect(rest).toHaveBeenCalledExactlyOnceWith(initial.id, currentRoom.id);
      expect(advance).not.toHaveBeenCalled();
      expect(enter).not.toHaveBeenCalled();
      await view.get('[data-test="exit-camp"]').trigger('click');
      expect(rest).toHaveBeenCalledTimes(1);
    } finally { view.unmount(); vi.useRealTimers(); play.mockRestore(); pause.mockRestore(); }
  });

  it.each([
    { mode: 'ended', plays: true, roomKey: 'room.halldentree' },
    { mode: 'ended', plays: true, roomKey: 'room.palier' },
    { mode: 'cancel', plays: true },
    { mode: 'error', plays: true },
    { mode: 'disabled', plays: false },
    { mode: 'refused', plays: false },
    { mode: 'mina-ko', plays: false },
    { mode: 'thomas-ko', plays: false },
    { mode: 'mina-absent', plays: false },
  ] as const)(
    'presents a confirmed treasure pickup and returns to the same map ($mode, $roomKey)', async ({ mode, plays, ...scene }) => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
      const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
      const pause = vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
      const porteur = { ...mina, id: 'hero-porteur', definitionKey: 'character.player.self', displayName: 'Un Porteur renommé' };
      const party = [porteur,
        { ...mina, definitionKey: 'character.mina', isActive: false },
        { ...thomas, definitionKey: 'character.thomas', isActive: false },
        { ...mina, id: 'hero-mane', definitionKey: 'character.mane', displayName: 'Mané', isActive: false },
      ].map(hero => ({
        ...hero,
        isDefeated: (mode === 'mina-ko' && hero.definitionKey === 'character.mina')
          || (mode === 'thomas-ko' && hero.definitionKey === 'character.thomas'),
      })).filter(hero => mode !== 'mina-absent' || hero.definitionKey !== 'character.mina');
      const view = mountRun('Normal', { party });
      const store = useRunStore();
      const initial = { ...store.currentRun!, currentRoom: {
        ...currentRoom, ...('roomKey' in scene && { catalogRoomKey: scene.roomKey }), hallTreasures: [{ nodeId: 'site', canClaim: true }, { nodeId: 'later', canClaim: false }],
      } };
      store.currentRun = initial;
      let complete!: () => void;
      const claim = vi.spyOn(runApi, 'claimHallTreasure').mockImplementation(async () => {
        await new Promise<void>(resolve => { complete = resolve; });
        if (mode === 'refused') throw new Error('Ce trésor n’est plus disponible.');
        return { run: { ...initial, currentRoom: {
          ...initial.currentRoom, hallTreasures: [{ nodeId: 'later', canClaim: false }],
        } }, palaceShardsAwarded: 15 };
      });
      const advance = vi.spyOn(runApi, 'progressRun');
      const enter = vi.spyOn(runApi, 'enterNode');
      const clip = '[data-treasure-scene]';
      try {
        if (mode === 'disabled') await view.get('[data-test="disable-motion"]').trigger('click');
        await view.get('[data-test="claim-treasure"]').trigger('click');
        await view.get('[data-test="claim-treasure"]').trigger('click');
        expect(claim).toHaveBeenCalledExactlyOnceWith(initial.id, initial.currentRoom.id, 'site');
        expect(view.find('[data-rest-fade]').exists()).toBe(mode !== 'disabled');
        await vi.advanceTimersByTimeAsync(500);
        expect(view.find(clip).exists()).toBe(false); // The film waits for the server.
        complete();
        await flushPromises();

        if (!plays) expect(play).not.toHaveBeenCalled();
        else {
          const video = view.get(`${clip} video`);
          expect(video.attributes('src')).toContain('palace-treasure-mina-v2.mp4');
          expect(view.find('[data-rest-fade]').exists()).toBe(false);
          expect(view.find('.ground-pickup-notice').exists()).toBe(false);
          await video.trigger('playing');
          if (mode === 'cancel') await view.get(clip).trigger('cancel');
          else await video.trigger(mode === 'error' ? 'error' : 'ended');
        }

        await flushPromises();
        expect(view.find(clip).exists()).toBe(false);
        expect(view.get('.phase-map').attributes('inert')).toBeUndefined();
        if (mode === 'refused') {
          expect(view.get('.map-action-error').text()).toContain('Ce trésor n’est plus disponible.');
          expect(store.currentRoom?.hallTreasures).toEqual(initial.currentRoom.hallTreasures);
        } else {
          expect(view.get('.ground-pickup-notice').text()).toContain('+15 Éclats du Palais');
          expect(store.currentRoom?.hallTreasures).toEqual([{ nodeId: 'later', canClaim: false }]);
        }
        expect(store.currentRoom?.id).toBe(initial.currentRoom.id);
        expect(advance).not.toHaveBeenCalled();
        expect(enter).not.toHaveBeenCalled();
      } finally {
        view.unmount(); vi.useRealTimers(); play.mockRestore(); pause.mockRestore(); claim.mockRestore();
      }
    },
  );

  it('reveals the map again instead of opening a film if the exit camp is refused', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    const view = mountRun('Normal');
    const store = useRunStore();
    store.currentRun = { ...store.currentRun!, currentRoom: { ...currentRoom, canUseHallExitRest: true } };
    const rest = vi.spyOn(runApi, 'useHallExitRest').mockRejectedValue(new Error('Le feu n’est plus disponible.'));
    try {
      await view.get('[data-test="exit-camp"]').trigger('click');
      await flushPromises();
      expect(view.find('[data-rest-fade]').exists()).toBe(true);
      await vi.advanceTimersByTimeAsync(340);
      expect(view.find('[data-rest-fade]').exists()).toBe(false);
      expect(view.find('.room-passage').exists()).toBe(false);
      expect(view.get('.map-action-error').text()).toContain('Le feu n’est plus disponible.');
      expect(view.get('.phase-map').attributes('inert')).toBeUndefined();
      expect(rest).toHaveBeenCalledTimes(1);
    } finally { view.unmount(); vi.useRealTimers(); rest.mockRestore(); }
  });

  it.each([
    ...(['ended', 'cancel', 'error', 'disabled', 'resume', 'progress-fails'] as const).map(mode =>
      ({ mode, roomKey: 'room.halldentree' })),
    { mode: 'ended' as const, roomKey: 'room.palier' },
  ])('validates a rest in $roomKey without duplicate recovery ($mode)', async ({ mode, roomKey }) => {
      const random = vi.spyOn(Math, 'random').mockReturnValue(0.94);
      const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
      const pause = vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
      const view = mountRun('Normal');
      const store = useRunStore();
      const node = { id: 'campfire', type: 'Rest', row: 1, state: 'Available' } as RunDto['currentRoom']['nodes'][number];
      const initial = { ...store.currentRun!, currentRoom: { ...currentRoom, catalogRoomKey: roomKey, nodes: [node], availableNodes: [node] } };
      store.currentRun = initial;
      const selected = { ...initial, currentRoom: { ...initial.currentRoom, state: 'NodeSelected' } };
      const resolved = { ...selected, currentRoom: {
        ...selected.currentRoom, state: 'NodeResolved', currentNodeDepth: 1, nodes: [{ ...node, state: 'Resolved' }],
      } };
      const enter = vi.spyOn(runApi, 'enterNode').mockResolvedValue({ run: selected } as Awaited<ReturnType<typeof runApi.enterNode>>);
      const resolve = vi.spyOn(runApi, 'resolveCurrentEvent').mockResolvedValue({
        run: resolved, outcome: {
          nodeId: node.id, primaryEventType: 'Rest', resolutionKind: 'RestResolved', requiresPlayerChoice: false,
        },
      } as Awaited<ReturnType<typeof runApi.resolveCurrentEvent>>);
      const progress = vi.spyOn(runApi, 'progressRun').mockResolvedValue({
        run: { ...resolved, currentRoom: { ...resolved.currentRoom, state: 'Active' } },
      } as Awaited<ReturnType<typeof runApi.progressRun>>);
      let finishProgress: (() => void) | undefined;
      if (mode === 'ended') {
        progress.mockImplementationOnce(() => new Promise(resolve => {
          finishProgress = () => resolve({
            run: { ...resolved, currentRoom: { ...resolved.currentRoom, state: 'Active' } },
          } as Awaited<ReturnType<typeof runApi.progressRun>>);
        }));
      }
      if (mode === 'progress-fails') progress.mockRejectedValueOnce(new Error('Traversée indisponible'));
      const get = vi.spyOn(runApi, 'getRun').mockResolvedValue({ run: resolved } as Awaited<ReturnType<typeof runApi.getRun>>);
      try {
        vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
        if (mode === 'disabled') await view.get('[data-test="disable-motion"]').trigger('click');
        if (mode === 'resume') await store.loadRun(initial.id);
        else await view.get('[data-test="rest-node"]').trigger('click');
        await flushPromises();

        if (mode !== 'disabled' && mode !== 'resume') {
          expect(view.find('[data-rest-fade]').exists()).toBe(true);
          expect(view.find('[aria-label="Halte au feu du Hall"]').exists()).toBe(false);
          await vi.advanceTimersByTimeAsync(340);
          const dialogue = view.get('[aria-label="Halte au feu du Hall"]');
          expect(dialogue.get('video').attributes('src')).toContain('hall-rest-common.mp4');
          expect(dialogue.attributes('data-rest-scene')).toBe('solo-mane');
          expect(progress).not.toHaveBeenCalled();
          const movie = dialogue.get('video');
          expect(movie.classes()).toContain('rest-video');
          expect(movie.classes()).not.toContain('rest-video--ready');
          await movie.trigger('playing');
          expect(movie.classes()).toContain('rest-video--ready');
          if (mode === 'cancel') await dialogue.trigger('cancel');
          else {
            if (mode === 'error') {
              await movie.trigger('error');
              expect(movie.attributes('hidden')).toBeDefined();
            } else {
              movie.element.currentTime = hallRestDialogue['solo-mane'][0]!.atSeconds + 0.1;
              await movie.trigger('timeupdate');
            }
            expect(dialogue.get('[data-dialogue-active]').text()).toContain('PLACEHOLDER');
            expect(dialogue.find('[data-dialogue-previous]').exists()).toBe(false);
            expect(progress).not.toHaveBeenCalled();
            await dialogue.get('[data-dialogue-advance]').trigger('click');
            expect(dialogue.get('[data-dialogue-text]').text()).toBe('PLACEHOLDER');
            expect(dialogue.find('[data-dialogue-previous]').exists()).toBe(false);
            await dialogue.get('[data-dialogue-advance]').trigger('click');
            expect(dialogue.get('[data-dialogue-previous]').text()).toContain('Mané');
            expect(progress).not.toHaveBeenCalled();
            await dialogue.get('[data-dialogue-advance]').trigger('click');
            await dialogue.get('[data-dialogue-advance]').trigger('click');
            if (mode !== 'error') {
              expect(progress).not.toHaveBeenCalled();
              await movie.trigger('ended');
              if (mode === 'ended') {
                expect(view.find('.room-passage').exists()).toBe(false);
                expect(view.find('[data-rest-exit-fade]').exists()).toBe(true);
                finishProgress?.();
              }
            }
          }
          await flushPromises();
        }
        if (mode === 'progress-fails') {
          expect(view.find('.room-passage').exists()).toBe(false);
          expect(view.get('[data-rest-return] [role="alert"]').text()).toContain('Traversée indisponible');
          await view.get('[data-rest-return] button').trigger('click');
          await flushPromises();
        }
        expect(view.find('[data-rest-exit-fade]').exists()).toBe(false);
        expect(progress).toHaveBeenCalledTimes(mode === 'progress-fails' ? 2 : 1);
        expect(resolve).toHaveBeenCalledTimes(mode === 'resume' ? 0 : 1);
        expect(enter).toHaveBeenCalledTimes(mode === 'resume' ? 0 : 1);
        expect(play).toHaveBeenCalledTimes(
          mode === 'disabled' || mode === 'resume' ? 0 : mode === 'ended' || mode === 'progress-fails' ? 2 : 1,
        );
        expect(store.gameplayPhase).toBe('Map');
        expect(store.currentRoom?.nodes[0]?.state).toBe('Resolved');
        expect(view.find('.room-passage').exists()).toBe(false);
      } finally {
        view.unmount();
        vi.useRealTimers();
        [random, play, pause, enter, resolve, progress, get].forEach(mock => mock.mockRestore());
      }
    },
  );

  it.each([
    ['DeveloperCombatTraining', 'room.halldentree', false],
    ['Normal', 'room.galerie', false],
    ['Normal', 'room.halldentree', true],
  ] as const)('leaves other rest outcomes interactive (%s, %s, choice: %s)', async (mode, roomKey, choice) => {
    const view = mountRun(mode);
    const store = useRunStore();
    const progress = vi.spyOn(runApi, 'progressRun');
    try {
      await view.get('[data-test="disable-motion"]').trigger('click');
      store.currentRun = { ...store.currentRun!, currentRoom: { ...currentRoom, catalogRoomKey: roomKey, state: 'NodeResolved' } };
      store.lastOutcome = {
        nodeId: 'other-rest', primaryEventType: 'Rest', resolutionKind: 'RestResolved',
        title: 'Une autre halte', description: 'Le groupe reprend son souffle.', requiresPlayerChoice: choice,
      } as NonNullable<typeof store.lastOutcome>;
      await flushPromises();

      expect(view.find('.room-passage').exists()).toBe(false);
      expect(view.text()).toContain('Une autre halte');
      expect(progress).not.toHaveBeenCalled();
      expect(store.gameplayPhase).toBe('EventOutcome');
    } finally { view.unmount(); progress.mockRestore(); }
  });

  it.each([true, false])('opens the exit guard once and gates the arena only for his fresh introduction (started=%s)', async (guardStarted) => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const pause = vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
    const view = mountRun('Normal');
    const store = useRunStore();
    const combatStore = useTacticalCombatStore();
    const exit = vi.spyOn(runApi, 'confirmRoomExit');
    const progress = vi.spyOn(runApi, 'progressRun');
    try {
      const room = { ...store.currentRun!.currentRoom, hallExitGuard: 'Waiting' as const };
      store.currentRun = { ...store.currentRun!, currentRoom: room };
      const pending = Promise.withResolvers<Awaited<ReturnType<typeof runApi.confirmRoomExit>>>();
      exit.mockReturnValueOnce(pending.promise);
      await view.get('[data-test="room-exit"]').trigger('click');
      await view.get('[data-test="room-exit"]').trigger('click');
      expect(exit).toHaveBeenCalledExactlyOnceWith('run-1', 'out');
      expect(view.find('[data-hall-himlit-intro]').exists()).toBe(false);
      pending.resolve({ run: { ...store.currentRun!, activeCombatId: 'hall-guard' },
        tacticalCombat: { id: 'hall-guard', status: 'Active' } as TacticalCombatRuntimeDto,
        tacticalEvents: [], hallExitGuardStarted: guardStarted });
      await flushPromises();

      if (guardStarted) {
        expect(view.find('[data-test="battle-mounted"]').exists()).toBe(false);
        const passage = view.get('[data-hall-himlit-intro]');
        expect(passage.get('video').attributes('src')).toContain('hall-himlit-intro.mp4');
        expect(combatStore.sidePlaybackBatch?.after.id).toBe('hall-guard');
        await passage.trigger('cancel');
        await flushPromises();
      } else expect(combatStore.sidePlaybackBatch).toBeNull();

      expect(view.find('[data-test="battle-mounted"]').exists()).toBe(true);
      expect(view.find('[data-hall-himlit-intro]').exists()).toBe(false);
      expect(progress).not.toHaveBeenCalled();
    } finally { view.unmount(); exit.mockRestore(); progress.mockRestore(); play.mockRestore(); pause.mockRestore(); }
  });

  it.each([false, true])('hands off the scripted defeat exactly once, with a retry after failure (%s)', async (shouldRetry) => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const pause = vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
    const view = mountRun('Normal', { combat: true });
    const store = useRunStore();
    const combatStore = useTacticalCombatStore();
    const exit = vi.spyOn(runApi, 'confirmRoomExit');
    const nextHall = shouldRetry ? 'retry-next-hall' : 'next-hall';
    try {
      const room = { ...currentRoom, hallExitGuard: 'Waiting' as const,
        nodes: [{ id: 'out', type: 'Exit', state: 'Selected' }] };
      store.currentRun = { ...store.currentRun!, currentRoomIndex: 0, currentRoomNumber: 1,
        currentRoom: room as RunDto['currentRoom'] };
      combatStore.setCombat({ id: 'combat', status: 'ScriptedDefeat' } as TacticalCombatRuntimeDto);
      await flushPromises();
      if (shouldRetry) exit.mockRejectedValueOnce(new Error('Réseau coupé'));
      exit.mockResolvedValueOnce({ run: {
        ...store.currentRun, activeCombatId: null, currentRoomIndex: 1, currentRoomNumber: 2,
        currentRoom: { ...currentRoom, id: nextHall, activeClimate: 'Rain' },
      } } as Awaited<ReturnType<typeof runApi.confirmRoomExit>>);

      await view.get('[data-test="scripted-defeat"]').trigger('click');
      const film = view.get('[data-hall-himlit-outro]');
      expect(film.get('video').attributes('src')).toContain('hall-himlit-outro.mp4');
      expect(view.find('[data-test="battle-mounted"]').exists()).toBe(false);
      expect(exit).not.toHaveBeenCalled();
      expect(store.currentRun.currentRoom.id).toBe('room');

      await film.trigger('cancel');
      await flushPromises();
      expect(exit).toHaveBeenNthCalledWith(1, 'run-1', 'out', 'combat');
      expect(view.find('[data-hall-himlit-outro]').exists()).toBe(false);
      if (shouldRetry) {
        expect(view.get('[data-hall-duel-retry]').text()).toContain('Réseau coupé');
        expect(store.currentRun.currentRoom.id).toBe('room');
        await view.get('[data-hall-duel-retry] button').trigger('click');
        await flushPromises();
        expect(exit).toHaveBeenNthCalledWith(2, 'run-1', 'out', 'combat');
      }
      expect(exit).toHaveBeenCalledTimes(shouldRetry ? 2 : 1);
      expect(store.currentRun.currentRoom.id).toBe(nextHall);
      expect(combatStore.combat).toBeNull();
      const passage = view.get('.room-passage');
      const doorVideo = passage.get('video');
      expect(doorVideo.attributes('src')).toContain('room-passage.mp4');
      doorVideo.element.currentTime = 2.2;
      await doorVideo.trigger('timeupdate');
      expect(passage.find('[data-dialogue-active]').exists()).toBe(false);
      expect(view.find('.law-arrival').exists()).toBe(false);
      await doorVideo.trigger('ended');
      expect(view.find('.room-passage').exists()).toBe(false);
      expect(view.find('.law-arrival').exists()).toBe(true);
    } finally { view.unmount(); exit.mockRestore(); play.mockRestore(); pause.mockRestore(); }
  });

  it.each([true, false])('stages the Palier arrival and its five lines before handing back the map (motion=%s)', async (motion) => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const pause = vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
    if (!motion) localStorage.setItem('leds.infinite-way.hall.motion', 'off');
    const view = mountRun('Normal', { combat: true });
    const store = useRunStore();
    const combatStore = useTacticalCombatStore();
    const exit = vi.spyOn(runApi, 'confirmRoomExit');
    const storageKey = 'palace:dialogues:v1:run-1';
    sessionStorage.removeItem(storageKey);
    try {
      store.currentRun = { ...store.currentRun!, currentRoomIndex: 0, currentRoomNumber: 1,
        currentRoom: { ...currentRoom, hallExitGuard: 'Waiting', nodes: [{ id: 'out', type: 'Exit', state: 'Selected' }] } } as RunDto;
      combatStore.setCombat({ id: 'combat', status: 'ScriptedDefeat' } as TacticalCombatRuntimeDto);
      exit.mockResolvedValueOnce({ run: {
        ...store.currentRun, activeCombatId: null, currentRoomIndex: 1, currentRoomNumber: 2,
        currentRoom: { ...currentRoom, id: motion ? 'fresh-palier-motion' : 'fresh-palier-static', catalogRoomKey: 'room.palier', activeClimate: 'Rain' },
      } } as Awaited<ReturnType<typeof runApi.confirmRoomExit>>);
      await flushPromises();
      await view.get('[data-test="scripted-defeat"]').trigger('click');
      await view.get('[data-hall-himlit-outro]').trigger('cancel');
      await flushPromises();
      expect(exit).toHaveBeenCalledExactlyOnceWith('run-1', 'out', 'combat');
      expect(view.find('[data-palier-arrival-dialogue]').exists()).toBe(false);
      if (motion) {
        expect(view.find('[data-palier-arrival-cinematic]').exists()).toBe(false);
        await view.get('.room-passage').trigger('cancel');
      } else {
        expect(view.find('.room-passage').exists()).toBe(false);
      }
      await flushPromises();
      expect(view.find('[data-palier-arrival-cinematic]').exists()).toBe(true);
      expect(view.get('.phase-map').attributes('inert')).toBeDefined();
      expect(view.find('.law-arrival').exists()).toBe(false);
      await view.get('[data-palier-test-finish]').trigger('click');
      await flushPromises();

      const talk = () => view.get('[data-palier-arrival-dialogue]');
      expect(talk().find('[data-dialogue-previous]').exists()).toBe(false);
      for (const name of ['Le Porteur', 'Mina', 'Thomas', 'Mané', 'Le Porteur']) {
        expect(talk().get('[data-dialogue-active]').text()).toContain(name);
        expect(talk().get('[data-dialogue-active]').text()).toContain('PLACEHOLDER');
        const button = talk().get('[data-dialogue-advance]');
        if (button.text() === 'Afficher la réplique') await button.trigger('click');
        await button.trigger('click');
        await flushPromises();
      }
      expect(view.find('[data-palier-arrival-dialogue]').exists()).toBe(false);
      expect(view.get('.phase-map').attributes('inert')).toBeUndefined();
      expect(view.find('.law-arrival').exists()).toBe(true);
      expect(JSON.parse(sessionStorage.getItem(storageKey) ?? '[]').at(-1)?.lines.map(
        (line: { speakerId: string }) => line.speakerId,
      )).toEqual(['porteur', 'mina', 'thomas', 'mane-canon', 'porteur']);
      expect(exit).toHaveBeenCalledTimes(1);
    } finally { view.unmount(); sessionStorage.removeItem(storageKey); localStorage.removeItem('leds.infinite-way.hall.motion'); exit.mockRestore(); play.mockRestore(); pause.mockRestore(); }
  });

  it('does not replay the arrival just because a saved Palier is loaded', async () => {
    const view = mountRun('Normal');
    const store = useRunStore();
    const exit = vi.spyOn(runApi, 'confirmRoomExit');
    try {
      store.currentRun = { ...store.currentRun!, currentRoomIndex: 1, currentRoomNumber: 2,
        currentRoom: { ...store.currentRun!.currentRoom, id: 'saved-palier', catalogRoomKey: 'room.palier' } };
      await flushPromises();
      expect(view.find('[data-palier-arrival-cinematic]').exists()).toBe(false);
      expect(view.find('[data-palier-arrival-dialogue]').exists()).toBe(false);
      expect(exit).not.toHaveBeenCalled();
    } finally { view.unmount(); exit.mockRestore(); }
  });

  it('plays each confirmed room passage (also Hall to Hall) before the weather announcement', async () => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const pause = vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
    const view = mountRun('Normal');
    const store = useRunStore();
    const exit = vi.spyOn(runApi, 'confirmRoomExit');
    try {
      expect(view.find('.room-passage').exists()).toBe(false);
      for (const [id, event] of [['cinema-next-hall', 'ended'], ['cinema-third-hall', 'cancel']]) {
        exit.mockResolvedValueOnce({ run: {
          ...store.currentRun!, currentRoom: { ...currentRoom, id, activeClimate: 'Rain' },
        } } as Awaited<ReturnType<typeof runApi.confirmRoomExit>>);
        await view.get('[data-test="room-exit"]').trigger('click');
        await flushPromises();
        expect(view.find('.room-passage video').exists()).toBe(true);
        expect(view.find('.law-arrival').exists()).toBe(false);
        const passage = view.get('.room-passage');
        const movie = passage.get('video');
        movie.element.currentTime = 2.2;
        await movie.trigger('timeupdate');
        expect(passage.get('[data-dialogue-active]').text()).toContain('PLACEHOLDER');
        expect(view.find('.law-arrival').exists()).toBe(false);
        if (event === 'ended') {
          for (let click = 0; click < 4; click++) await passage.get('[data-dialogue-advance]').trigger('click');
          expect(view.find('.law-arrival').exists()).toBe(false);
          await movie.trigger('ended');
        } else await passage.trigger('cancel');
        expect(view.find('.room-passage').exists()).toBe(false);
        expect(view.get('.law-arrival').text()).toContain('Météo du Palais');
        await view.get('.law-arrival').trigger('cancel');
      }
      expect(exit).toHaveBeenCalledTimes(2);
      expect(play).toHaveBeenCalledTimes(3);
    } finally { view.unmount(); exit.mockRestore(); play.mockRestore(); pause.mockRestore(); }
  });

  it('does not play when the server rejects the exit or when animations are off', async () => {
    const view = mountRun('Normal');
    const store = useRunStore();
    const exit = vi.spyOn(runApi, 'confirmRoomExit');
    try {
      exit.mockRejectedValueOnce(new Error('Sortie indisponible'));
      await view.get('[data-test="room-exit"]').trigger('click');
      await flushPromises();
      expect(view.find('.room-passage').exists()).toBe(false);
      expect(store.error).toBe('Sortie indisponible');
      expect(view.get('.map-action-error').text()).toContain('Sortie indisponible');
      await view.get('[data-test="disable-motion"]').trigger('click');
      exit.mockResolvedValueOnce({ run: {
        ...store.currentRun!, currentRoom: { ...currentRoom, id: 'cinema-no-motion', activeClimate: 'Rain' },
      } } as Awaited<ReturnType<typeof runApi.confirmRoomExit>>);
      await view.get('[data-test="room-exit"]').trigger('click');
      await flushPromises();
      expect(view.find('.room-passage').exists()).toBe(false);
      expect(view.find('.law-arrival').exists()).toBe(true);
    } finally { view.unmount(); exit.mockRestore(); }
  });

  it('announces new laws on arrival, not a carried law or a refresh of the same room', async () => {
    const view = mountRun('Normal');
    const store = useRunStore();
    const law = {
      key: 'law.duel', displayName: 'Loi du Duel', description: '+20 % de puissance en monocible ; −20 % pour tout un camp.',
      duration: 'UntilRoomEnds',
      rarity: 'Rare', polarity: 'DoubleTranchant', domains: ['Combat'], version: '1',
    };
    const arrival = (roomId: string, laws = [law]) => {
      store.currentRun = {
        ...store.currentRun!, currentRoom: { ...currentRoom, id: roomId }, activePalaceLaws: laws,
      };
    };
    try {
      expect(view.find('.law-arrival').exists()).toBe(false);
      arrival('law-controls-room-2');
      await flushPromises();
      expect(view.get('.law-arrival').text()).toContain(law.description);
      expect(view.get('.law-arrival').text()).toContain('Loi du Duel');
      expect(view.get('.law-arrival').text()).toContain('Dure jusqu’à la sortie de cette salle.');
      await view.get('.law-arrival').trigger('cancel');
      expect(view.find('.law-arrival').exists()).toBe(false);
      arrival('law-controls-room-2');
      await flushPromises();
      expect(view.find('.law-arrival').exists()).toBe(false);
      arrival('law-controls-room-3');
      await flushPromises();
      expect(view.find('.law-arrival').exists()).toBe(false);
      arrival('law-controls-room-4', [law, { ...law, key: 'law.tapis-propre', displayName: 'Loi du Tapis Propre' }]);
      await flushPromises();
      expect(view.get('.law-arrival').text()).toContain('Loi du Tapis Propre');
      expect(view.get('.law-arrival').text()).not.toContain('Loi du Duel');
    } finally {
      view.unmount();
      sessionStorage.clear();
    }
  });

  it('announces a reapplied room-scoped law even when the previous room had the same key', async () => {
    const view = mountRun('Normal');
    const store = useRunStore();
    const law = {
      key: 'law.duel', displayName: 'Loi du Duel', description: 'Puissance modifiée.',
      rarity: 'Commun', polarity: 'DoubleTranchant', domains: ['Combat'], version: '1',
      duration: 'UntilRoomEnds',
    };
    const arrival = (roomId: string) => {
      store.currentRun = {
        ...store.currentRun!, currentRoom: { ...currentRoom, id: roomId },
        activePalaceLaws: [{ ...law, expiresAtRoomId: roomId }],
      };
    };
    try {
      arrival('law-repeat-first');
      await flushPromises();
      expect(view.get('.law-arrival').text()).toContain('Loi du Duel');
      await view.get('.law-arrival').trigger('cancel');
      arrival('law-repeat-second');
      await flushPromises();
      expect(view.get('.law-arrival').text()).toContain('Loi du Duel');
    } finally {
      view.unmount();
      sessionStorage.clear();
    }
  });

  it('shows a single entrance card with law and weather, and announces the same weather in a new room', async () => {
    const view = mountRun('Normal');
    const store = useRunStore();
    const law = {
      key: 'law.duel', displayName: 'Loi du Duel', description: 'Puissance modifiée.',
      rarity: 'Commun', polarity: 'DoubleTranchant', domains: ['Combat'], version: '1',
    };
    const arrival = (roomId: string, activePalaceLaws = [law]) => {
      store.currentRun = {
        ...store.currentRun!, currentRoom: { ...currentRoom, id: roomId, activeClimate: 'Rain' }, activePalaceLaws,
      };
    };
    try {
      arrival('weather-entry-2');
      await flushPromises();
      expect(view.findAll('dialog.law-arrival')).toHaveLength(1);
      expect(view.get('.law-arrival').text()).toContain('Loi du Duel');
      expect(view.get('.law-arrival').text()).toContain('Pluie');
      await view.get('.law-arrival').trigger('cancel');
      arrival('weather-entry-2');
      await flushPromises();
      expect(view.find('dialog.law-arrival').exists()).toBe(false);
      arrival('weather-entry-3', []);
      await flushPromises();
      expect(view.get('.law-arrival').text()).toContain('Météo du Palais');
      expect(view.get('.law-arrival').text()).toContain('Pluie');
      expect(view.get('.law-arrival').text()).not.toContain('Loi du Duel');
    } finally {
      view.unmount();
      sessionStorage.clear();
    }
  });

  it('does not interrupt a resumed traversal that has already played in this room', async () => {
    const view = mountRun('Normal');
    const store = useRunStore();
    store.currentRun = {
      ...store.currentRun!,
      currentRoom: { ...currentRoom, id: 'ongoing', nodes: [{ id: 'played', state: 'Resolved', isInitial: false }] } as RunDto['currentRoom'],
      activePalaceLaws: [{
        key: 'law.duel', displayName: 'Loi du Duel', description: 'Effet', rarity: 'Rare',
        polarity: 'DoubleTranchant', version: '1', domains: ['Combat'],
      }],
    };
    await flushPromises();
    expect(view.find('.law-arrival').exists()).toBe(false);
    view.unmount();
    sessionStorage.clear();
  });

  it('keeps only the session control without the old status bar on a normal run', async () => {
    const view = mountRun('Normal');
    await view.get('.map-controls ' + session).trigger('click');
    expect(view.get('.session-menu__logout').text()).toBe('Se déconnecter');
    expect(view.findAll(session)).toHaveLength(1);
    expect(view.find('.es-runbar-tab, .es-runbar, .es-runbar__ref-link').exists()).toBe(false);
    expect(view.find(developer).exists()).toBe(false);
    view.unmount();
  });

  it('presents the full-bag dialogue with only unequipped items and swaps the selected item', async () => {
    const gear = { ...mina, equipmentLoadout: [{ itemId: 'worn', definitionKey: 'vest', position: 'Cape', isProfileItem: false }] };
    const view = mountRun('Normal', { party: [gear], realTeleport: true });
    const store = useRunStore();
    const held = { id: 'held', definitionKey: 'tea', displayName: 'Reste de thé', type: 'Consumable',
      quantity: 2, rarity: 'Rare', description: '', effectType: 'Heal', effectAmount: 35 };
    store.currentRun!.inventoryItems = [held, { ...held, id: 'worn', displayName: 'Cape équipée' }];
    store.currentRun!.currentRoom.groundItems = [
      { id: 'crystal', definitionKey: 'shard', displayName: 'Éclat de forge du Palais', rarity: 'Common', quantity: 1 },
    ];
    const swap = vi.spyOn(runApi, 'swapGroundItem').mockResolvedValue({
      run: { ...store.currentRun!, currentRoom: { ...store.currentRun!.currentRoom, groundItems: [] } },
    });
    try {
      store.inspectInfiniteWayGroundItem('crystal');
      await flushPromises();
      const dialog = new DOMWrapper(document.body).get('dialog.ground-choice');
      expect(dialog.findAll('.ground-choice__item')).toHaveLength(1);
      expect(dialog.text()).not.toContain('Cape équipée');
      await dialog.get('.ground-choice__item').trigger('click');
      await flushPromises();
      expect(swap).toHaveBeenCalledWith('run-1', 'crystal', 'held');
      expect(new DOMWrapper(document.body).find('dialog.ground-choice').exists()).toBe(false);
    } finally {
      store.currentRun!.currentRoom.groundItems = [];
      view.unmount();
    }
  });

  it.each(['return button', 'Escape'] as const)('returns directly to exploration from Talents using %s', async (exit) => {
    const view = mountRun('Normal', { party: [mina] });
    const mapDock = view.get('[aria-label="Carnet de la traversée"]');
    expect(mapDock.findAll('button').map(button => button.attributes('data-run-chapter')))
      .toEqual(['hall', 'party', 'talents', 'besace', 'laws', 'journal']);
    await mapDock.get('[data-run-chapter="party"]').trigger('click');
    await view.get('[data-carnet-page="talents"]').trigger('click');
    const atlas = view.get('dialog[data-talent-atlas="hero"]');
    expect(atlas.get('[aria-label="Chapitres du carnet"]').findAll('button').map(button => button.attributes('data-run-chapter')))
      .toEqual(['hall', 'party', 'talents', 'besace', 'laws', 'journal', 'pause']);
    const back = atlas.get('button[autofocus]');
    expect(back.text()).toContain('Retour à la traversée');
    if (exit === 'return button') await back.trigger('click');
    else await atlas.trigger('keydown', { key: 'Escape' });
    expect(view.find('dialog.palace-screen').exists()).toBe(false);
    expect(mapDock.isVisible()).toBe(true);
    view.unmount();
  });

  it('uses one full-screen surface with distinct pages and no stale content', async () => {
    const view = mountRun('Normal');
    const dock = view.get('[aria-label="Carnet de la traversée"]');
    expect(dock.findAll('button').map(button => button.attributes('data-run-chapter'))).toEqual(['hall', 'party', 'talents', 'besace', 'laws', 'journal']);
    await dock.get('[data-run-chapter="laws"]').trigger('click');
    const screen = () => view.get('dialog[data-run-menu]');
    expect(screen().get('h2').text()).toBe('Lois & climat');
    const reveal = screen().get('[data-menu-reveal="laws"]').element;
    const tabs = view.get('[aria-label="Chapitres du carnet"]');
    await tabs.get('[data-run-chapter="journal"]').trigger('click');
    expect(screen().get('h2').text()).toBe('Aide & références');
    expect(screen().get('[data-menu-reveal="aide"]').element).not.toBe(reveal);
    expect(screen().attributes('data-run-menu')).toBe('aide');
    expect(view.get('[aria-label="Références"]').text()).not.toContain('Réputation');
    expect(view.get('[aria-label="Pages du chapitre"] button:first-child').attributes('disabled')).toBeDefined();
    await view.get('[aria-label="Chapitres du carnet"] [data-run-chapter="pause"]').trigger('click');
    expect(screen().get('h2').text()).toBe('Pause');
    await screen().get('button[autofocus]').trigger('click');
    expect(view.find('dialog').exists()).toBe(false);
    expect(view.get('.map-controls').exists()).toBe(true);
    view.unmount();
  });

  it('changes team and pause subpages full-screen and suppresses transitions when animations are off', async () => {
    const view = mountRun('Normal');
    const dock = view.get('.carnet-dock');
    await dock.get('[data-run-chapter="party"]').trigger('click');
    const screen = () => view.get('dialog[data-run-menu]');
    for (const [page, label] of [['statistiques', 'Statistiques'], ['equipement', 'Équipement']]) {
      await screen().get(`[data-carnet-page="${page}"]`).trigger('click');
      expect(screen().attributes('data-run-menu')).toBe(page);
      expect(screen().get('h2').text()).toBe(label);
      expect(screen().find(`[data-menu-reveal="${page}"]`).exists()).toBe(true);
    }
    await screen().trigger('keydown', { key: 'Escape' });
    await view.get('[data-test="disable-motion"]').trigger('click');
    await view.get('[data-map-pause]').trigger('click');
    await view.get('[data-carnet-page="options"]').trigger('click');
    expect(view.get('dialog[data-run-menu="options"] h2').text()).toBe('Options');
    expect(view.find('[data-menu-reveal]').exists()).toBe(false);
    view.unmount();
  });

  it('keeps the dock floating inside a single screen when switching to and from the Atlas', async () => {
    const view = mountRun('Normal', { party: [mina] });
    await view.get('[aria-label="Carnet de la traversée"] [data-run-chapter="party"]').trigger('click');
    await view.get('[data-carnet-page="statistiques"]').trigger('click');
    const screen = view.get('dialog[data-run-menu="statistiques"]');
    expect(screen.get('[data-floating-menu-dock]').find('.carnet-dock').exists()).toBe(true);
    await screen.get('[data-carnet-page="talents"]').trigger('click');
    expect(view.findAll('dialog.palace-screen')).toHaveLength(1);
    const atlas = view.get('dialog[data-talent-atlas="hero"]');
    expect(atlas.get('[data-carnet-page="talents"]').attributes('aria-current')).toBe('page');
    await atlas.get('[data-floating-menu-dock] [data-run-chapter="besace"]').trigger('click');
    expect(view.findAll('dialog.palace-screen')).toHaveLength(1);
    await view.get('dialog[data-run-menu="besace"]').trigger('keydown', { key: 'Escape' });
    expect(view.find('dialog.palace-screen').exists()).toBe(false);
    view.unmount();
  });

  it('keeps the Équipe subpages in the Atlas and opens the equipment directly', async () => {
    const view = mountRun('Normal', { party: [mina] });
    await flushPromises();
    await openTeamAtlas(view);
    const atlas = view.get('dialog[data-talent-atlas="hero"]');
    const subpages = atlas.get('[aria-label="Pages du chapitre"]');
    expect(subpages.isVisible()).toBe(true);
    expect(subpages.findAll('button').map(button => button.text()))
      .toEqual(['État de l’équipe', 'Statistiques', 'Équipement', 'Talents']);
    expect(subpages.get('[aria-current="page"]').text()).toBe('Talents');
    expect(atlas.get('[data-run-chapter="talents"]').attributes('aria-current')).toBe('page');
    expect(atlas.classes()).toContain('palace-screen--stacked-dock');
    await subpages.get('[data-carnet-page="equipement"]').trigger('click');
    const equipment = view.get('dialog[data-run-menu="equipement"]');
    expect(view.findAll('dialog.palace-screen')).toHaveLength(1);
    expect(equipment.get('[data-carnet-page="equipement"]').attributes('aria-current')).toBe('page');
    await equipment.get('[data-carnet-page="talents"]').trigger('click');
    await view.get('[data-talent-atlas="hero"]').trigger('keydown', { key: 'Escape' });
    expect(view.find('dialog.palace-screen').exists()).toBe(false);
    view.unmount();
  });

  it('embeds the unlocked journal without creating a nested dialog', async () => {
    const view = mountRun('Normal', { journalEnabled: true });
    await view.get('[aria-label="Carnet de la traversée"] [data-run-chapter="journal"]').trigger('click');
    expect(view.findAll('dialog')).toHaveLength(1);
    expect(view.get('.jm-embedded').exists()).toBe(true);
    await view.get('dialog').trigger('cancel');
    expect(view.find('dialog').exists()).toBe(false);
    view.unmount();
  });

  it('opens the Nocturne Atlas with a separate inspector and lets the player show and hide talent details', async () => {
    const view = mountRun('Normal', { party: [mina] });
    await openTeamAtlas(view);
    const atlas = view.get('[data-talent-atlas="hero"]');
    expect(view.find('.carnet-spread').exists()).toBe(false);
    expect(atlas.get('.rings-detail').text()).toContain('Choisir un astre');
    await atlas.get('[data-talent-innate]').trigger('click');
    const detail = atlas.get('.rings-detail');
    expect(detail.element.tagName).toBe('ASIDE');
    expect(detail.text()).toContain('Rémanence');
    expect(detail.element.parentElement).toBe(atlas.get('.atlas-scroll').element.parentElement);
    await atlas.get('[aria-label="Fermer le détail du talent"]').trigger('click');
    expect(atlas.get('.rings-detail').text()).toContain('Choisir un astre');
    await atlas.trigger('keydown', { key: 'Escape' });
    expect(view.find('[data-talent-atlas]').exists()).toBe(false);
    expect(view.get('[aria-label="Carnet de la traversée"]').isVisible()).toBe(true);
    view.unmount();
  });

  it('moves a keyboard inspection without editing, compares a replacement, then cancels its proposed selection', async () => {
    const view = mountRun('Normal', { party: [{ ...mina, talentKeys: ['world.1'] }] });
    await openTeamAtlas(view);
    const atlas = view.get('[data-talent-atlas="hero"]');
    const world = atlas.get('[data-talent-star="world.1"]');
    const diamond = atlas.get('[data-talent-star="diamond.1"]');
    expect(world.attributes('tabindex')).toBe('0');
    await world.trigger('keydown', { key: 'ArrowDown' });
    expect(diamond.attributes('tabindex')).toBe('0');
    expect(diamond.attributes('data-state')).toBe('available');
    expect(atlas.get('.rings-detail h4').text()).toBe('diamond 1');
    expect(atlas.get('.rings-comparison').text()).toContain('Remplaceworld 1');
    expect(atlas.get('.rings-comparison .rings-effect').text()).toBe('Effet exact du talent.');
    expect(atlas.get('[data-talent-save]').attributes('disabled')).toBeDefined();
    await atlas.get('[data-talent-equip]').trigger('click');
    expect(diamond.attributes('data-state')).toBe('draft');
    expect(world.attributes('data-state')).toBe('removed');
    await atlas.get('button[type="button"].talent-cancel').trigger('click');
    expect(diamond.attributes('data-state')).toBe('available');
    expect(world.attributes('data-state')).toBe('equipped');
    view.unmount();
  });

  it('retains the independent inspected nodes and the draft across both modes', async () => {
    const talentTree = {
      ...mina.talentTree,
      heroic: { key: 'heroic.1', name: 'Héroïque 1', description: 'Effet héroïque.' },
    };
    const talentKeys = ['world.1', 'world.2', 'world.3', 'world.4', 'world.5', 'gold'];
    const view = mountRun('Normal', { party: [{ ...mina, talentTree, talentKeys }] });
    await openTeamAtlas(view);
    const atlas = view.get('[data-talent-atlas="hero"]');
    const [classic, heroic] = atlas.findAll('.rings-tabs button');
    await atlas.get('[data-talent-star="queen.1"]').trigger('click');
    await heroic!.trigger('click');
    expect(atlas.findAll('[data-talent-empty-slot]')).toHaveLength(9);
    await atlas.get('[data-talent-star="heroic.1"]').trigger('click');
    await atlas.get('[data-talent-equip]').trigger('click');
    await classic!.trigger('click');
    expect(atlas.get('.rings-detail h4').text()).toBe('queen 1');
    await heroic!.trigger('click');
    expect(atlas.get('.rings-detail h4').text()).toBe('Héroïque 1');
    expect(atlas.get('[data-talent-star="heroic.1"]').attributes('data-state')).toBe('draft');
    expect(heroic!.find('[aria-label="Modifications en attente"]').exists()).toBe(true);
    expect(classic!.find('[aria-label="Modifications en attente"]').exists()).toBe(false);
    expect(useRunStore().currentRun?.party?.members[0]?.talentKeys).toEqual(talentKeys);
    view.unmount();
  });

  it('keeps unsaved choices per hero when the Atlas closes, without applying them', async () => {
    const view = mountRun('Normal', { party: [thomas, mina] });
    await openTeamAtlas(view);
    await view.get('[data-talent-star="world.1"]').trigger('click');
    await view.get('[data-talent-equip]').trigger('click');
    await view.get('[data-talent-member="hero-thomas"]').trigger('click');
    await view.get('[data-talent-atlas]').trigger('keydown', { key: 'Escape' });
    expect(useRunStore().currentRun?.party?.members.find(unit => unit.id === mina.id)?.talentKeys).toEqual([]);
    await openTeamAtlas(view);
    await view.get('[data-talent-member="hero-mina"]').trigger('click');
    expect(view.get('[data-talent-star="world.1"]').attributes('data-state')).toBe('draft');
    view.unmount();
  });

  it('mixes one talent per ring, applies the final and preserves independent later choices', async () => {
    const view = mountRun('Normal', { party: [thomas, mina] });
    const store = useRunStore();
    const update = vi.spyOn(runApi, 'updatePartyTalents').mockImplementation(async (_runId, heroId, talentKeys) => ({
      ...store.currentRun!,
      party: { members: store.currentRun!.party!.members
        .map(member => member.id === heroId ? { ...member, talentKeys } : member) },
    }));
    const inspect = (key: string) => view.get(`[data-talent-star="${key}"]`).trigger('click');
    const equip = () => view.get('[data-talent-equip]').trigger('click');
    await view.get('[aria-label="Carnet de la traversée"] [data-run-chapter="party"]').trigger('click');
    await view.get('[data-carnet-page="talents"]').trigger('click');
    expect(view.findAll('dialog.palace-screen')).toHaveLength(1);
    expect(view.get('[data-talent-atlas="hero"]').text()).toContain('L’Atlas des Veilles');
    await view.get('[data-talent-innate]').trigger('click');
    expect(view.get('[data-talent-innate]').attributes('aria-label')).toContain('Rémanence');
    expect(view.text()).toContain('Invoque un compagnon pour frapper une cible.');
    expect(view.findAll('[data-talent-column]')).toHaveLength(10);
    expect(view.findAll('[data-talent-lane]')).toHaveLength(5);
    expect(view.findAll('[data-talent-empty-slot]')).toHaveLength(35);
    expect(view.findAll('button[data-talent-empty-slot]')).toHaveLength(0);
    expect(view.findAll('[data-talent-empty-slot][data-major]')).toHaveLength(7);
    await view.get('[data-talent-final]').trigger('click');
    expect(view.find('[data-talent-equip]').exists()).toBe(false);
    for (const key of ['world.1', 'diamond.2', 'queen.3', 'world.4']) {
      await inspect(key);
      await equip();
    }
    await inspect('diamond.5');
    expect(view.text()).toContain('Requiert diamond 4');
    expect(view.get('[data-talent-star="diamond.5"]').attributes('data-locked')).toBe('true');
    expect(view.findAll('[data-atlas-prerequisite]')).toHaveLength(1);
    expect(view.get('[data-talent-star="queen.3"]').attributes('data-state')).toBe('draft');
    expect(view.get('[data-talent-equip]').attributes('disabled')).toBeDefined();
    await inspect('queen.5');
    await equip();
    expect(view.get('[data-talent-final]').attributes('data-state')).toBe('draft');
    expect(view.find('[data-talent-star="gold"]').exists()).toBe(false);
    expect(update).not.toHaveBeenCalled();
    await view.get('form.talent-loadout').trigger('submit');
    await flushPromises();
    expect(update).toHaveBeenLastCalledWith('run-1', 'hero-mina', ['world.1', 'diamond.2', 'queen.3', 'world.4', 'queen.5', 'gold']);
    await view.get('[data-talent-member="hero-thomas"]').trigger('click');
    expect(view.text()).toContain('Aucun arbre de talents');
    await view.get('[data-talent-member="hero-mina"]').trigger('click');
    await inspect('world.2');
    await equip();
    await view.get('form.talent-loadout').trigger('submit');
    await flushPromises();
    expect(update).toHaveBeenLastCalledWith('run-1', 'hero-mina', ['world.1', 'world.2', 'queen.3', 'world.4', 'queen.5', 'gold']);
    await view.get('[data-talent-clear]').trigger('click');
    await view.get('form.talent-loadout').trigger('submit');
    await flushPromises();
    expect(update).toHaveBeenLastCalledWith('run-1', 'hero-mina', []);
    update.mockRestore();
    view.unmount();
  });

  it.each([
    { name: 'Mané', definitionKey: 'character.mane', families: 3, capstone: true, reserves: 35 },
    { name: 'Thomas', definitionKey: 'character.thomas', families: 3, capstone: true, reserves: 35 },
  ])('shows the common classic Atlas for $name without inventing options', async (hero) => {
    const member = {
      ...mina, displayName: hero.name, definitionKey: hero.definitionKey,
      talentTree: {
        ...mina.talentTree,
        rings: mina.talentTree.rings.map(ring => ring.slice(0, hero.families)),
        capstone: hero.capstone ? mina.talentTree.capstone : null,
      },
    };
    const view = mountRun('Normal', { party: [member] });
    await view.get('[aria-label="Carnet de la traversée"] [data-run-chapter="party"]').trigger('click');
    await view.get('[data-carnet-page="talents"]').trigger('click');
    expect(view.findAll('[data-talent-column]')).toHaveLength(10);
    expect(view.findAll('[data-talent-lane]')).toHaveLength(5);
    expect(view.findAll('[data-talent-empty-slot]')).toHaveLength(hero.reserves);
    expect(view.findAll('[data-talent-final]')).toHaveLength(hero.capstone ? 1 : 0);
    view.unmount();
  });

  it('shows all reserved Porteur slots without adding new choices or delaying the final', async () => {
    const chosen = ['world.1', 'diamond.2', 'queen.3', 'world.4', 'queen.5', 'gold'];
    const porteur = {
      ...mina, id: 'hero-porteur', displayName: 'Le Porteur', definitionKey: 'character.player.self',
      talentKeys: chosen,
      talentTree: {
        ...mina.talentTree,
        innate: { key: 'skill.porteur.counter-guard', name: 'Contre-garde', description: 'Intercepte un coup.' },
        rings: mina.talentTree.rings.map(ring => ring.map(slot => ({ ...slot, requires: [] }))),
      },
    };
    const view = mountRun('Normal', { party: [porteur] });
    await view.get('[aria-label="Carnet de la traversée"] [data-run-chapter="party"]').trigger('click');
    await view.get('[data-carnet-page="talents"]').trigger('click');
    expect(view.findAll('[data-talent-column]')).toHaveLength(10);
    expect(view.findAll('[data-talent-lane]')).toHaveLength(5);
    expect(view.findAll('[data-talent-empty-slot]')).toHaveLength(35);
    expect(view.findAll('[data-talent-empty-slot][data-major]')).toHaveLength(7);
    expect(view.findAll('button[data-talent-empty-slot]')).toHaveLength(0);
    expect(view.get('.rings-index strong').text()).toMatch(/5\s*\/\s*5/);
    expect(view.text()).not.toContain('Un choix par rang');
    expect(view.text()).not.toContain('Voir les réserves');
    expect(view.findAll('.atlas-major-node')).toHaveLength(3);
    const major = view.get('[data-talent-star="queen.5"]');
    await major.trigger('click');
    expect(view.get('.rings-detail').text()).toContain('Rang 5');
    expect(view.get('.rings-detail').text()).not.toContain('Talent majeur');
    await view.get('[data-talent-star="queen.2"]').trigger('click');
    expect(view.get('.rings-detail').text()).toContain('Rang 2');
    expect(view.get('.rings-detail').text()).not.toContain('Talent mineur');
    await view.get('[data-talent-equip]').trigger('click');
    expect(major.attributes('data-state')).toBe('equipped');
    expect(view.get('[data-talent-final]').attributes('data-state')).toBe('equipped');
    await major.trigger('click');
    await view.get('[data-talent-equip]').trigger('click');
    expect(view.get('[data-talent-final]').attributes('data-state')).toBe('removed');
    view.unmount();
  });

  it('shows a talent save error without replacing the equipped configuration', async () => {
    const view = mountRun('Normal', { party: [mina], realTeleport: true });
    const update = vi.spyOn(runApi, 'updatePartyTalents').mockRejectedValue(new Error('Modification refusée.'));
    await view.get('[aria-label="Carnet de la traversée"] [data-run-chapter="party"]').trigger('click');
    const carnet = new DOMWrapper(document.querySelector('dialog[data-run-menu]')!);
    await carnet.get('[data-carnet-page="talents"]').trigger('click');
    const dialog = new DOMWrapper(document.querySelector('[data-talent-atlas="hero"]')!);
    await dialog.get('[data-talent-star="world.1"]').trigger('click');
    await dialog.get('[data-talent-equip]').trigger('click');
    expect(dialog.get('[data-talent-star="world.1"]').attributes('data-state')).toBe('draft');
    await dialog.get('form.talent-loadout').trigger('submit');
    await flushPromises();
    expect(update).toHaveBeenCalledOnce();
    expect(useRunStore().error).toBe('Modification refusée.');
    expect(dialog.get('[data-talent-star="world.1"]').attributes('data-state')).toBe('draft');
    expect(dialog.get('[data-talent-alert]').text()).toBe('Modification refusée.');
    expect(useRunStore().currentRun?.party?.members[0]?.talentKeys).toEqual([]);
    expect(dialog.get('[data-talent-save]').attributes('disabled')).toBeUndefined();
    update.mockRestore();
    view.unmount();
  });

  it.each(['DeveloperSandbox', 'Normal'] as const)('puts one DevTools button beside Session in %s exploration', async (mode) => {
    account('Developer');
    const view = mountRun(mode);
    await flushPromises();
    expect(view.find('.map-controls ' + session).exists()).toBe(true);
    expect(view.get('.map-controls ' + developer).attributes('aria-haspopup')).toBe('dialog');
    expect(view.findAll(developer)).toHaveLength(1);
    view.unmount();
  });

  it.each(['DeveloperSandbox', 'Normal'] as const)('makes Session and DevTools available in %s combat', async (mode) => {
    account('Administrator');
    const view = mountRun(mode, { combat: true });
    await vi.dynamicImportSettled();
    await flushPromises();
    expect(view.get('.battle-controls ' + session).exists()).toBe(true);
    expect(view.get('.battle-controls ' + developer).attributes('aria-haspopup')).toBe('dialog');
    expect(view.findAll(session)).toHaveLength(1);
    expect(view.find('[data-carnet-page="talents"]').exists()).toBe(false);
    view.unmount();
  });

  it.each([
    ['DeveloperSandbox', 'developer-island'],
    ['Normal', 'threshold'],
  ] as const)('returns to the right entry after saving %s', async (mode, name) => {
    const view = mountRun(mode);
    const store = useRunStore();
    vi.spyOn(store, 'saveAndExitCurrentRun').mockImplementation(async () => {
      store.currentRun = null;
      return true;
    });

    await view.get(mode === 'Normal' ? '[data-map-pause]' : '[aria-label="Carnet de la traversée"] button:nth-child(5)').trigger('click');
    const save = view.findAll('button').find(button => button.text() === 'Sauvegarder et quitter');
    expect(save).toBeDefined();
    await save!.trigger('click');
    await flushPromises();
    expect(router.replace).toHaveBeenCalledWith({ name });
    view.unmount();
  });

  it.each([
    ['Developer', true, true, 'Normal', 'room.halldentree', false, true],
    ['Player', true, true, 'Normal', 'room.halldentree', false, false],
    ['Developer', false, true, 'Normal', 'room.halldentree', false, false],
    ['Developer', true, false, 'Normal', 'room.halldentree', false, false],
    ['Developer', true, true, 'Normal', 'room.later', false, false],
    ['Developer', true, true, 'Normal', 'room.halldentree', true, false],
    ['Developer', true, true, 'DeveloperCombatTraining', 'room.halldentree', false, false],
  ] as const)('shows the linked Island only in authorized Hall exploration (%s %s %s %s %s %s)', async (role, flag, server, mode, key, combat, visible) => {
    account(role);
    vi.stubEnv('VITE_GAME_CLIENT_DEVTOOLS_ENABLED', String(flag));
    getAvailability.mockResolvedValue({ developerTrainingEnabled: server });
    const view = mountRun(mode, { combat, party: [mina] });
    const store = useRunStore();
    store.currentRun = { ...store.currentRun!, currentRoom: { ...store.currentRun!.currentRoom, catalogRoomKey: key } };
    await vi.dynamicImportSettled();
    await flushPromises();
    expect(view.find('[data-hall-workshop]').exists()).toBe(visible);
    view.unmount();
  });

  it('returns to the exact source Hall without abandoning or saving it', async () => {
    account('Developer');
    const view = mountRun('DeveloperCombatTraining', { combat: true });
    const store = useRunStore();
    store.currentRun = { ...store.currentRun!, developerSourceRunId: 'original-run' };
    const abandon = vi.spyOn(store, 'abandonCurrentRun');
    const save = vi.spyOn(store, 'saveAndExitCurrentRun');
    await vi.dynamicImportSettled();
    await flushPromises();
    await view.findAll('button').find(button => button.text() === 'Retour au Hall')!.trigger('click');
    expect(router.replace).toHaveBeenCalledWith({ name: 'run', params: { runId: 'original-run' } });
    expect(abandon).not.toHaveBeenCalled();
    expect(save).not.toHaveBeenCalled();
    view.unmount();
  });

  it('does not trust sandbox mode as proof of developer role', async () => {
    const view = mountRun('DeveloperSandbox');
    await flushPromises();
    expect(view.find(developer).exists()).toBe(false);
    view.unmount();
  });

  it('keeps test controls hidden when the account cannot be checked', async () => {
    vi.mocked(playerApi.getAccount).mockRejectedValue(new Error('Failed to verify role'));
    const view = mountRun('Normal');
    await flushPromises();
    expect(view.find(developer).exists()).toBe(false);
    view.unmount();
  });

  it('does not check for test controls when the frontend flag is off', async () => {
    account('Developer');
    vi.stubEnv('VITE_GAME_CLIENT_DEVTOOLS_ENABLED', 'false');
    const view = mountRun('Normal');
    await flushPromises();
    expect(view.find(session).exists()).toBe(true);
    expect(view.find(developer).exists()).toBe(false);
    expect(playerApi.getAccount).not.toHaveBeenCalled();
    view.unmount();
  });
});
