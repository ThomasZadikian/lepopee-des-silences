// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { ref, shallowRef } from 'vue';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import HallSideBattle from './HallSideBattle.vue';
import type { BattlePose } from './battle';
import type { OpeningPhase } from './battleEntrance';
import type { TalentStageCue } from './talentStageEffects';
import { makeBattleFixture } from './battle.fixture';
import type { ImpactQuality } from './battleImpactPresentation';
import { PALIER_ROOM_KEY, TOME_FIGURE } from './palierCombatArt';
import type { RoomDto } from '../runs/types/runTypes';
import type { LiveCommand } from './liveBattle';
import type { SideCombatRank, TacticalCombatantRuntimeDto, TacticalCombatRuntimeDto } from '../combat/types/combatContracts';

const mock = vi.hoisted(() => ({ live: vi.fn(), apply: vi.fn(), skip: vi.fn() }));
vi.mock('./liveBattle', () => ({ useLiveSideBattle: mock.live }));
vi.mock('./scene', () => ({ createSideBattleScene: () => { throw new Error('test fallback'); } }));

const atk: LiveCommand = {
  key: 'skill:skill.basic.strike', label: 'Attaque', description: 'Un coup', action: 'strike',
  needsTarget: true, disabled: false, unavailableTargetIds: ['mask'], targetIds: ['watcher', 'clay'],
  targetPreviews: [{ targetId: 'watcher', kind: 'Damage', amount: 4, effectiveness: 'Weak' }],
};
const heal: LiveCommand = {
  key: 'skill:heal', label: 'Soin', description: 'Soin ciblé', action: 'cover',
  needsTarget: true, disabled: false, targetIds: ['guardian'], unavailableTargetIds: [],
};
const palierRoom: RoomDto = {
  id: 'palier', depth: 2, roomType: 'Main', theme: 'Memory', state: 'Active',
  currentNodeDepth: 1, maxNodeDepth: 5, totalNodeCount: 0, bossPreview: null,
  nodes: [], availableNodes: [], groundItems: [], catalogRoomKey: PALIER_ROOM_KEY,
};

const hallRoom: RoomDto = { ...palierRoom, id: 'hall', depth: 0, roomType: 'Threshold',
  theme: 'seuil', catalogRoomKey: 'room.halldentree' };
type TestEnemyCue = {
  actorId: string; label: string; phase: 'menu' | 'browse' | 'locked' | 'cast' | 'impact';
  category: 'Compétences'; skillKey?: string; options: string[];
};

const enemy = (id: string, name: string) => ({
  rank: 'back', slot: 0, skillCooldowns: {}, hasActed: false, canInspect: true,
  combatant: {
    id, displayName: name, sourceKey: id, side: 'Enemy', archetype: 'guard', maxVitality: 30,
    currentVitality: 25, guard: 2, mana: 5, maxMana: 5, charge: 0, status: 'Active',
    naturalEmotionalRegister: 'Neutral', effectiveAttackRegister: 'Neutral', incomingAffinities: [], skills: [],
  },
}) satisfies TacticalCombatantRuntimeDto;

function sceneFixture(commands: LiveCommand[] = [atk, heal], room?: RoomDto, motion = false) {
  const battle = shallowRef(makeBattleFixture());
  const presenting = ref(false);
  const openingPhase = ref<OpeningPhase>('faceoff');
  const koHandoff = ref<TacticalCombatantRuntimeDto['combatant'] | null>(null);
  const poseCue = ref<BattlePose | null>(null);
  const talentStageCues = ref<TalentStageCue[]>([]);
  const enemyPreview = ref<TestEnemyCue | null>(null);
  const enemyThreats = ref<{ actorId: string; targetIds: string[] } | null>(null);
  const sentinelSeals = ref<TacticalCombatRuntimeDto['sentinelSeals']>([]);
  const sentinelFracture = ref<{ id: number; ranks: SideCombatRank[] } | null>(null);
  const impactFeedback = ref<{ id: number; actorId: string; label: string; periodic: boolean; targets: {
    targetId: string; quality?: ImpactQuality; labels: { kind: string; text: string }[];
  }[] } | null>(null);
  const enemyRoster = ref([enemy('watcher', 'Le Veilleur'), enemy('clay', 'Éclat d’argile')]);
  mock.live.mockReturnValue({
    battle, commands: shallowRef(commands), busy: ref(false), entranceStartedAt: ref(null), presenting, openingPhase,
    terminal: ref(null), error: ref(null), enemyPreview, enemyThreats, impactFeedback, poseCue, talentStageCues, journal: ref([]),
    apply: mock.apply, enemyRoster,
    koHandoff, sentinelSeals, sentinelFracture, skipKnockedOut: mock.skip,
  });
  const view = mount(HallSideBattle, {
    props: { runId: 'active', motion, room }, attachTo: document.body,
    slots: { session: '<button>Session</button>', 'developer-tools': '<button>DevTools</button>' },
    global: { stubs: { EnemyBattleDossier: {
      props: ['enemy'],
      template: '<article><button @click="$emit(\'close\')">Fermer le dossier ennemi</button><h3>{{ enemy.combatant.displayName }}</h3></article>',
    } } },
  });
  return { view, battle, presenting, openingPhase, koHandoff, enemyPreview, enemyThreats, sentinelSeals, sentinelFracture, poseCue, talentStageCues, impactFeedback, enemyRoster };
}

beforeEach(() => {
  vi.clearAllMocks();
  Object.defineProperties(HTMLDialogElement.prototype, {
    showModal: { configurable: true, value: vi.fn() },
    close: { configurable: true, value: vi.fn() },
  });
});

describe('combat illustré, repli SVG', () => {
  it.each([hallRoom, palierRoom])('montre les deux camps sans imposer des cartes aux figures inconnues dans $id', async room => {
    const { battle, view } = sceneFixture(undefined, room);
    const roster = ['porteur', 'mane-canon', 'thomas', 'mina', 'veilleur-tapis', 'copiste-aveugle', 'personne-inconnue'];
    battle.value = { ...battle.value, fighters: battle.value.fighters.map((fighter, index) => ({ ...fighter, figure: roster[index]! })) };
    await flushPromises();

    expect(view.get('.stage').attributes('data-illustrated-room')).toBe('true');
    const alliedCards = view.findAll('.silhouette.ally image[data-combat-figure]');
    expect(alliedCards.map(card => card.attributes('data-combat-figure'))).toEqual(roster.slice(0, 4));
    expect(alliedCards.every(card => card.attributes('href')?.includes('combat-illustre'))).toBe(true);
    expect(view.get('.silhouette.watcher image').attributes('href')).toContain('combat-illustre');
    expect(view.get('.silhouette.mask').find('image').exists()).toBe(false);
    expect(view.get('.silhouette.mask').findAll('path').length).toBeGreaterThan(1);
    expect(view.findAll('[data-palier-foe]').map(card => card.attributes('data-palier-foe')))
      .toEqual(room.id === 'palier' ? ['copiste-aveugle'] : []);
    view.unmount();
  });

  it('surligne la silhouette de la seule cible légale pointée, focalisée puis choisie', async () => {
    let finish!: () => void;
    mock.apply.mockImplementationOnce(() => new Promise<void>(resolve => { finish = resolve; }));
    const { view, battle } = sceneFixture(undefined, hallRoom);
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter =>
      fighter.id === 'clay' ? { ...fighter, figure: 'sentinelle-seuil' } : fighter) };
    await flushPromises();
    await view.get('[data-action-key="skill:skill.basic.strike"]').trigger('click');
    const first = view.get('[data-stage-target=watcher]');
    const second = view.get('[data-stage-target=clay]');
    expect(first.attributes('data-illustrated-target')).toBe('true');
    expect(second.attributes('data-illustrated-target')).toBe('true');
    expect(view.find('[data-stage-target=mask]').exists()).toBe(false);
    expect(view.findAll('[data-target-halo="enemy"]')).toHaveLength(2);
    expect(view.findAll('[data-target-halo="ally"]')).toHaveLength(0);
    expect(view.findAll('[data-target-halo-pulse]')).toHaveLength(0);


    await first.trigger('pointerenter');
    expect(view.get('.silhouette.watcher image').attributes('data-illustrated-highlight')).toBe('true');
    expect(view.get('.silhouette.clay image').attributes('data-illustrated-highlight')).toBeUndefined();
    await first.trigger('pointerleave');
    const matches = vi.spyOn(second.element, 'matches').mockReturnValue(true);
    await second.trigger('focus');
    expect(view.get('.silhouette.clay image').attributes('data-illustrated-highlight')).toBe('true');
    matches.mockRestore();
    await second.trigger('click');
    await second.trigger('blur');
    expect(view.get('.silhouette.clay image').attributes('data-illustrated-highlight')).toBe('true');
    expect(mock.apply).toHaveBeenLastCalledWith('skill:skill.basic.strike', 'clay', false);
    finish();
    await flushPromises();
    expect(view.get('.silhouette.clay image').attributes('data-illustrated-highlight')).toBeUndefined();
    view.unmount();
  });

  it('pulse en vert toutes les cibles de soins vivantes et retire le halo en annulant', async () => {
    const {view, battle} = sceneFixture([atk, {...heal, targetIds:['pilgrim','guardian','scribe']}], hallRoom, true);
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => fighter.id === 'scribe'
      ? { ...fighter, hp:0 } : fighter) };
    await flushPromises();

    await view.get('[data-action-page=spells]').trigger('click');
    await view.get('[data-action-key="skill:heal"]').trigger('click');
    expect(view.findAll('[data-target-halo="ally"][data-target-halo-pulse]')).toHaveLength(2);
    expect(view.findAll('[data-target-halo="enemy"]')).toHaveLength(0);
    expect(view.find('.silhouette.scribe[data-target-halo]').exists()).toBe(false);
    await view.get('.cancel-target').trigger('click');
    expect(view.findAll('[data-target-halo]')).toHaveLength(0);
    view.unmount();
  });

  it('change la pose du Majordome uniquement au signal exact de Révérence et rétablit la carte', async () => {
    const { view, battle, enemyPreview, poseCue } = sceneFixture(undefined, hallRoom);
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter =>
      fighter.id === 'watcher' ? { ...fighter, figure: 'majordome' } : fighter) };
    const bow: TestEnemyCue = { actorId: 'watcher', label: 'Révérence', options: [], category: 'Compétences',
      phase: 'locked', skillKey: 'skill.hall.butler.bow-fear' };
    enemyPreview.value = bow;
    poseCue.value = { actor: 'watcher', target: 'clay', action: 'enemy', message: '' };
    await flushPromises();
    const card = () => view.get('.silhouette.watcher image');
    expect(card().attributes('href')).toMatch(/majordome\.webp/);
    const pivot = () => view.get<SVGSVGElement>('.silhouette.watcher').element.style.top;
    const before = pivot();
    enemyPreview.value = { ...bow, phase: 'cast' };
    await flushPromises();
    expect(card().attributes('href')).toMatch(/majordome-reverence\.webp/);
    expect(pivot()).toBe(before);
    poseCue.value = null;
    await flushPromises();
    expect(card().attributes('href')).toMatch(/majordome\.webp/);
    view.unmount();
  });
});

describe('Palier, scène de profil', () => {
  it('uses the 2:1 archives and creature alpha cards without adding a boss to an ordinary fight', async () => {
    const { view, battle } = sceneFixture(undefined, palierRoom);
    const art = ['copiste-aveugle', 'page-inachevee', 'echo-politesse'];
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => fighter.side === 'enemy'
      ? { ...fighter, figure: art.shift()! } : fighter) };
    await flushPromises();

    const backdrop = view.get('[data-room-art="palier-archives"] [data-palier-combat-backdrop]');
    expect(Number(backdrop.attributes('width')) / Number(backdrop.attributes('height'))).toBe(2);
    expect(view.find('[data-hall-combat-backdrop]').exists()).toBe(false);
    expect(view.findAll('[data-palier-foe]').map(card => card.attributes('data-palier-foe')).sort())
      .toEqual(['copiste-aveugle', 'echo-politesse', 'page-inachevee']);
    expect(view.find('[data-palier-tome]').exists()).toBe(false);
    view.unmount();
  });

  it('renders the book on its own stand in the boss encounter and restores its pose after a cue', async () => {
    const { view, battle, poseCue } = sceneFixture(undefined, palierRoom, true);
    const allies = battle.value.fighters.filter(fighter => fighter.side === 'ally');
    const boss = { ...battle.value.fighters.find(fighter => fighter.side === 'enemy')!, figure: TOME_FIGURE, isBoss: true };
    battle.value = { ...battle.value, fighters: [...allies, boss] };
    await flushPromises();
    expect(view.get('[data-palier-tome="face"]').findAll('image')).toHaveLength(2);
    expect(view.find('[data-palier-foe]').exists()).toBe(false);

    poseCue.value = { actor: boss.id, target: allies[0]!.id, action: 'enemy', message: '', tomeAction: 'raturer' };
    await flushPromises();
    expect(view.get('[data-palier-tome="raturer"]').find('.tome-strike').exists()).toBe(true);
    poseCue.value = null;
    await flushPromises();
    expect(view.get('[data-palier-tome="face"]').find('.tome-strike').exists()).toBe(false);
    view.unmount();
  });
});

describe('ciblage et inspection directement dans la scène', () => {
  it.each([
    ['Uncommon', 'uncommon', 'Non commun'],
    ['Rare', 'rare', 'Rare'],
    ['Epic', 'epic', 'Épique'],
    ['Legendary', 'legendary', 'Légendaire'],
    ['Chromatic', 'chromatic', 'Chromatique'],
  ])('announces %s once and presents a static screen warning with animations disabled', async (rarity, code, label) => {
    const { view, battle, presenting, openingPhase } = sceneFixture();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter =>
      fighter.id === 'watcher' ? { ...fighter, rarity } : fighter) };
    presenting.value = true;
    await flushPromises();

    const alert = view.get('.encounter-intro');
    expect(alert.attributes('data-opening-phase')).toBe('faceoff');
    expect(alert.findAll('[data-opening-unit]')).toHaveLength(7);
    expect(alert.find('.encounter-rarity-warning').exists()).toBe(false);
    openingPhase.value = 'rarity';
    await flushPromises();

    expect(alert.attributes('data-featured')).toBe(code);
    expect(alert.get('[role="status"]').text()).toContain(label.toLowerCase());
    expect(alert.get('.encounter-rarity-warning').attributes('aria-hidden')).toBe('true');
    expect(alert.classes()).toContain('still');
    expect(alert.get('.opening-focus-portrait').find('svg, img').exists()).toBe(true);
    expect(alert.findAll('.opening-focus-portrait')).toHaveLength(1);

    presenting.value = false;
    await flushPromises();
    expect(view.find('.encounter-rarity-warning').exists()).toBe(false);
    view.unmount();
  });

  it('keeps the chromatic name marker without drawing an aura around the living enemy', async () => {
    const { battle, view } = sceneFixture();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter =>
      ['watcher', 'pilgrim'].includes(fighter.id) ? { ...fighter, rarity: 'Chromatic' } : fighter) };
    await flushPromises();

    expect(view.get('[data-fighter-id="watcher"] [data-enemy-rarity="chromatic"]').text()).toContain('Veilleur');
    expect(view.find('[data-fighter-id="pilgrim"] [data-enemy-rarity="chromatic"]').exists()).toBe(false);
    expect(view.find('[data-chromatic-aura]').exists()).toBe(false);
    view.unmount();
  });

  it('keeps hero portraits at the same scale opposite one or three high-level enemies', async () => {
    const { battle, view, presenting } = sceneFixture();
    const portraits = { pilgrim: 'porteur', guardian: 'mane-canon', scribe: 'thomas', wayfinder: 'mina',
      watcher: 'sentinelle-seuil', clay: 'veilleur-tapis', mask: 'porteur-plateau' };
    const roster = battle.value.fighters.map(fighter => ({
      ...fighter, figure: portraits[fighter.id as keyof typeof portraits] ?? fighter.figure,
    }));
    battle.value = { ...battle.value, fighters: roster.filter(f => f.side === 'ally' || f.id === 'watcher') };
    presenting.value = true;
    await flushPromises();

    const faceoff = view.get('.opening-faceoff');
    const allyLineup = faceoff.get<HTMLElement>('[data-side="ally"] .opening-roster');
    const foeLineup = faceoff.get<HTMLElement>('[data-side="enemy"] .opening-roster');
    const hero = allyLineup.get<HTMLElement>('[data-opening-unit="pilgrim"]');
    const sentinel = foeLineup.get<HTMLElement>('[data-opening-unit="watcher"]');
    const height = (el: HTMLElement) => Number(el.style.getPropertyValue('--portrait-height'));
    expect(height(sentinel.element)).toBeGreaterThan(1.15 * height(hero.element));
    expect(sentinel.get('img').attributes('src')).toContain('sentinelle-figure');
    const fit = (el: HTMLElement) => ['--tallest-portrait', '--widest-roster'].map(k => Number(el.style.getPropertyValue(k)));
    const allyFit = fit(allyLineup.element);
    const foeFit = fit(foeLineup.element);
    expect(allyFit).toEqual(foeFit);
    expect(allyFit[0]).toBeGreaterThan(0);

    battle.value = { ...battle.value, fighters: roster.map(f => f.side === 'enemy' ? { ...f, level: 7 } : f) };
    await flushPromises();
    expect(fit(allyLineup.element)).toEqual(allyFit);
    expect(fit(foeLineup.element)[0]).toBe(foeFit[0]);
    expect(fit(foeLineup.element)[1]).toBeGreaterThan(foeFit[1]!);
    view.unmount();
  });

  it('uses the ordinary introduction without a warning for common enemies', async () => {
    const { view, presenting } = sceneFixture();
    presenting.value = true;
    await flushPromises();
    expect(view.get('.encounter-intro [role="status"]').text()).toContain('Début du combat');
    expect(view.find('.encounter-rarity-warning').exists()).toBe(false);
    view.unmount();
  });

  it('shows the room weather inside the battle stage even with animations off', async () => {
    const { view } = sceneFixture();
    await view.setProps({ room: {
      id: 'hall', catalogRoomKey: 'room.halldentree', depth: 0, theme: 'seuil',
      roomType: 'Threshold', state: 'Active', currentNodeDepth: 0, maxNodeDepth: 0, totalNodeCount: 0,
      bossPreview: null, nodes: [], availableNodes: [], activeClimate: 'Brume', climate: 'Rain',
    } });
    const layer = view.get('.stage [data-weather-layer="combat"]');
    expect(layer.attributes('data-climate-effect')).toBe('Brume');
    expect(layer.attributes('aria-hidden')).toBe('true');
    expect(layer.classes()).toContain('rce-root--still');
    expect(view.get('[aria-label="Ordre des tours"]').exists()).toBe(true);
    view.unmount();
  });

  it('places static noninteractive markers on every unit targeted by an automatic enemy action', async () => {
    const { view, enemyThreats } = sceneFixture();
    enemyThreats.value = { actorId: 'watcher', targetIds: ['pilgrim', 'guardian', 'watcher'] };
    await flushPromises();

    const markers = view.findAll('[data-enemy-threat]');
    expect(markers.map(marker => marker.attributes('data-enemy-threat')).sort()).toEqual(['guardian', 'pilgrim', 'watcher']);
    expect(markers.every(marker => marker.attributes('aria-hidden') === 'true' && marker.element.tagName === 'SPAN')).toBe(true);
    expect(view.get('.side-battle').classes()).toContain('still');
    expect(view.find('.trajectory').exists()).toBe(false);

    enemyThreats.value = null;
    await flushPromises();
    expect(view.findAll('[data-enemy-threat]')).toHaveLength(0);
    view.unmount();
  });

  it('mounts a noninteractive static projection with animations off and removes it when the cue ends', async () => {
    const { view, poseCue } = sceneFixture();
    const slots = view.get('[aria-label="Ordre des tours"]').findAll('li').length;
    const source = view.get('.silhouette.pilgrim').attributes('style');
    poseCue.value = { actor: 'pilgrim', target: 'watcher', action: 'strike', message: '',
      motion: 'fist', standProud: 'strike' };
    await flushPromises();

    const stand = view.get('[data-stand-proud="strike"]');
    expect(stand.attributes('aria-hidden')).toBe('true');
    expect(stand.classes()).not.toContain('animated');
    expect(stand.findAll('svg path').length).toBeGreaterThan(7);
    expect(view.get('.silhouette.pilgrim').attributes('style')).toBe(source);
    expect(view.get('[aria-label="Ordre des tours"]').findAll('li')).toHaveLength(slots);

    poseCue.value = null;
    await flushPromises();
    expect(view.find('[data-stand-proud]').exists()).toBe(false);
    view.unmount();
  });

  it('uses the Watcher’s confirmed target for the lantern and shows blue ember only during the live burn', async () => {
    const { battle, view, poseCue } = sceneFixture();
    poseCue.value = { actor: 'watcher', target: 'guardian', action: 'enemy', message: '',
      motion: 'magic', watcherLantern: true };
    await flushPromises();

    const flight = view.get('[data-watcher-lantern="flight"]');
    expect(flight.get('.lantern-still').exists()).toBe(true);
    expect(flight.find('animateMotion').exists()).toBe(false);
    expect(view.find('[data-watcher-burn]').exists()).toBe(false);
    expect(view.find('.motion-trace[data-motion="magic"]').exists()).toBe(false);

    const fighter = battle.value.fighters.find(unit => unit.id === 'guardian')!;
    const burn = { key: 'hall.watcher.blue-fire', kind: 'DamageOverTime', ticksRemaining: 3 } as NonNullable<typeof fighter.periodicEffects>[number];
    function state(hp: number, periodicEffects: typeof fighter.periodicEffects) {
      battle.value = { ...battle.value, fighters: battle.value.fighters.map(unit => unit.id === fighter.id
        ? { ...unit, hp, periodicEffects } : unit) };
    }
    poseCue.value = null;
    state(fighter.hp, [{ ...burn, key: 'unrelated.burn' }]);
    await flushPromises();
    expect(view.find('[data-watcher-lantern="flight"]').exists()).toBe(false);
    expect(view.find('[data-watcher-burn]').exists()).toBe(false);

    state(fighter.hp, [burn]);
    await flushPromises();
    expect(view.get('[data-watcher-burn="guardian"][data-watcher-lantern="burn"]').exists()).toBe(true);
    state(fighter.hp, []);
    await flushPromises();
    expect(view.find('[data-watcher-burn]').exists()).toBe(false);
    state(0, [burn]);
    await flushPromises();
    expect(view.find('[data-watcher-burn]').exists()).toBe(false);
    view.unmount();
  });

  it('keeps the golden protector beside the summoner even with animations on', async () => {
    const { view, poseCue } = sceneFixture();
    await view.setProps({ motion: true });
    const guard = { actor: 'pilgrim', target: 'pilgrim', action: 'cover', message: '',
      motion: 'guard', standProud: 'gold-guard' } as const;
    poseCue.value = guard;
    await flushPromises();

    const stand = view.get('[data-stand-proud="gold-guard"]');
    expect(stand.classes()).not.toContain('animated');
    expect(stand.find('.ward').exists()).toBe(true);
    expect(view.get('.silhouette.pilgrim').classes()).not.toContain('pose-active');
    view.unmount();
  });

  it('layers static spell effects on projected ground anchors with no extra actor', async () => {
    const { view, talentStageCues } = sceneFixture();
    const actors = view.get('[aria-label="Ordre des tours"]').findAll('li').length;
    talentStageCues.value = [
      { id: 1, kind: 'judgement', anchorId: 'guardian' },
      { id: 2, kind: 'the-world', anchorId: 'pilgrim' },
      { id: 3, kind: 'restoration', anchorId: 'watcher' },
      { id: 4, kind: 'bomb', anchorId: 'clay', variant: 'spread' },
      { id: 5, kind: 'bomb', anchorId: 'absent', variant: 'primary' },
    ];
    await flushPromises();

    const effects = view.findAll('.stage [data-talent-fx]');
    expect(effects).toHaveLength(4);
    expect(effects.every(element => !element.classes().includes('animated') && element.attributes('aria-hidden') === 'true')).toBe(true);
    const wave = view.get('[data-talent-fx="judgement"] [data-spell-ground-wave]');
    expect(wave.get('.wave-still .wave-crest').attributes('d')).toMatch(/^M.*Z$/);
    expect(wave.find('animate').exists()).toBe(false);
    expect(view.get('[data-talent-fx="the-world"]').find('.time-dial').exists()).toBe(true);
    expect(view.get('[data-talent-fx="restoration"]').findAll('.restore-slab')).toHaveLength(11);
    expect(view.get('[data-talent-fx="bomb"]').attributes('data-fx-variant')).toBe('spread');
    expect(view.get('[aria-label="Ordre des tours"]').findAll('li')).toHaveLength(actors);
    view.unmount();
  });

  it('renders the Last Oath sweep separately from individual confirmed contacts', async () => {
    const { view, talentStageCues } = sceneFixture();
    talentStageCues.value = [
      { id: 1, kind: 'last-oath', anchorId: 'watcher', rowIds: ['watcher', 'clay'] },
      { id: 2, kind: 'oath-contact', anchorId: 'clay' },
    ];
    await flushPromises();

    expect(view.get('[data-talent-fx="last-oath"] .oath-reflection').attributes('d')).toMatch(/^M.*Z$/);
    expect(view.findAll('[data-talent-fx="oath-contact"]')).toHaveLength(1);
    expect(view.get('[data-talent-fx="oath-contact"]').attributes('data-fx-anchor')).toBe('clay');
    expect(view.get('[data-talent-fx="oath-contact"]').classes()).not.toContain('animated');
    view.unmount();
  });

  it('uses the camera plane for casting and confirmed contact, but does not stamp a miss', async () => {
    const { view, poseCue, impactFeedback } = sceneFixture();
    poseCue.value = { actor: 'pilgrim', target: 'watcher', action: 'strike', message: '',
      motion: 'grimoire', spellFootprint: 'scan' };
    await flushPromises();
    const cast = view.get('[data-spell-footprint="cast"][data-spell-tone="scan"]');
    expect(cast.findAll('.spell-dust')).toHaveLength(6);
    expect(view.find('[data-spell-footprint="contact"]').exists()).toBe(false);

    impactFeedback.value = { id: 2, actorId: 'pilgrim', label: 'Analyste',
      targets: [{ targetId: 'watcher', labels: [{ kind: 'miss', text: 'Raté' }] }] };
    await flushPromises();
    expect(view.find('[data-spell-footprint="contact"]').exists()).toBe(false);

    impactFeedback.value = { id: 3, actorId: 'pilgrim', label: 'Analyste',
      targets: [{ targetId: 'clay', labels: [{ kind: 'damage', text: '−18 PV' }] }] };
    await flushPromises();
    const contact = view.get('[data-spell-footprint="contact"][data-spell-tone="scan"]');
    expect(contact.get('.spell-rim').attributes('d')).not.toBe(cast.get('.spell-rim').attributes('d'));
    expect(view.findAll('[data-spell-footprint="contact"]')).toHaveLength(1);
    expect(contact.classes()).not.toContain('spell-footprint--animated');
    view.unmount();
  });

  it('shows both affinity and critical text, including with animations off', async () => {
    const { view, impactFeedback } = sceneFixture();
    impactFeedback.value = { id: 1, actorId: 'pilgrim', label: 'Frappe', periodic: false, targets: [
      { targetId: 'watcher', quality: { affinity: 'Weak', critical: true }, labels: [{ kind: 'damage', text: '−18 PV' }] },
      { targetId: 'clay', quality: { affinity: 'Resistant', critical: false }, labels: [{ kind: 'guard', text: '4 absorbés' }] },
    ] };
    await flushPromises();

    const weak = view.get('[data-impact-target="watcher"][data-affinity="Weak"][data-critical]');
    expect(weak.get('.damage').text()).toBe('−18 PV');
    expect(weak.get('.affinity-tag').text()).toBe('Super efficace');
    expect(weak.get('.critical-tag').text()).toContain('Coup critique');
    const resisted = view.get('[data-impact-target="clay"][data-affinity="Resistant"]');
    expect(resisted.get('.affinity-tag').text()).toBe('Peu efficace');
    expect(resisted.get('.guard').text()).toBe('4 absorbés');
    expect(resisted.find('.critical-tag').exists()).toBe(false);
    view.unmount();
  });

  it('keeps the marked and fractured floor ranks separate and limits marks to the allied side', async () => {
    const { view, sentinelSeals, sentinelFracture } = sceneFixture();
    sentinelSeals.value = [{ casterId: 'watcher', ranks: ['front'], safeRank: 'middle' }];
    await flushPromises();

    const pending = view.findAll('.rank-lanes [data-phase="pending"]');
    expect(pending.map(mark => mark.attributes('data-seal-rank'))).toEqual(['front']);
    expect(view.find('.seal-announcement').exists()).toBe(false);
    expect(view.get('.visually-hidden[data-seal-status]').text()).toBe('Sceau de la Sentinelle : Avant. Rang sûr : Milieu.');
    expect(view.find('.rank-lanes [data-phase="fracture"]').exists()).toBe(false);

    // One cast can crack an empty rank while another caster's seal is still waiting.
    sentinelFracture.value = { id: 1, ranks: ['middle', 'back'] };
    await flushPromises();

    const fractures = view.findAll('.rank-lanes [data-phase="fracture"]');
    expect(fractures.map(mark => mark.attributes('data-seal-rank'))).toEqual(['middle', 'back']);
    expect(fractures.every(mark => mark.attributes('data-motion') === 'false')).toBe(true);
    expect(view.find('[data-phase="pending"][data-seal-rank="front"]').exists()).toBe(true);

    sentinelFracture.value = null;
    await flushPromises();
    expect(view.find('.rank-lanes [data-phase="fracture"]').exists()).toBe(false);
    expect(view.find('[data-phase="pending"][data-seal-rank="front"]').exists()).toBe(true);
    view.unmount();
  });

  it('places initiative portraits, the journal and the folded utility menu in separate regions', async () => {
    const { view, battle } = sceneFixture();
    const rail = view.get('[aria-label="Ordre des tours"]');
    expect(rail.findAll('li')).toHaveLength(7);
    expect(rail.get('[aria-current="step"] img').attributes('src')).toContain('porteur-face');
    expect(rail.get('[aria-current="step"]').text()).toContain('Le Pèlerin');
    battle.value = { ...battle.value, cursor: 1, fighters: battle.value.fighters.map(fighter =>
      fighter.id === 'pilgrim' ? { ...fighter, hp: 0 } : fighter) };
    await flushPromises();
    expect(rail.findAll('li')).toHaveLength(6);
    expect(rail.get('[aria-current="step"]').text()).toContain('La Sentinelle');
    expect(rail.get('[aria-current="step"] svg path').exists()).toBe(true);
    expect(view.get('.hud .battle-journal').exists()).toBe(true);
    expect(view.text()).not.toContain('Combat de profil');
    const toggle = view.get('.top button[aria-controls]');
    expect(toggle.text()).toContain('Menu');
    expect(toggle.attributes('aria-expanded')).toBe('false');
    expect(view.find('.top-controls button').exists()).toBe(false);
    await toggle.trigger('click');
    expect(toggle.attributes('aria-expanded')).toBe('true');
    expect(view.get('.top-controls').text()).toContain('Session');
    expect(view.get('.top-controls').text()).toContain('DevTools');
    expect(view.get('.top-controls button[aria-pressed]').text()).toContain('Animations : non');
    await view.get('.top-controls').trigger('keydown', { key: 'Escape' });
    expect(toggle.attributes('aria-expanded')).toBe('false');
    view.unmount();
  });

  it('uses the rarity to color enemy names without adding a badge or a tooltip', async () => {
    const { view, battle } = sceneFixture();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => fighter.id === 'watcher'
      ? { ...fighter, isBoss: true, rarity: 'Epic', level: 7, rarityStatBonusPercent: 125 }
      : fighter.id === 'clay' ? { ...fighter, rarity: 'Rare' } : fighter) };
    await flushPromises();
    const card = view.get('[data-fighter-id="watcher"]');
    expect(card.get('.fighter-name').attributes('data-enemy-rarity')).toBe('epic');
    expect(card.get('.fighter-name').text()).toContain('Veilleur');
    expect(card.find('.fighter-rarity').exists()).toBe(false);
    expect(card.find('[role="tooltip"]').exists()).toBe(false);
    expect(card.find('.fighter-level').exists()).toBe(false);
    expect(view.get('[data-fighter-id="clay"] .fighter-name').attributes('data-enemy-rarity')).toBe('rare');
    expect(view.find('.battle-history').exists()).toBe(false);
    expect(view.find('.rank-guides').exists()).toBe(false);
    view.unmount();
  });

  it('marks a living Grand mannequin with the boss aura, not a regular enemy', async () => {
    const { view, battle } = sceneFixture();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter =>
      fighter.id === 'watcher' ? { ...fighter, figure: 'grand-mannequin', rarity: 'Epic' } : fighter) };
    await flushPromises();
    expect(view.findAll('[data-boss="true"]')).toHaveLength(1);
    expect(view.findAll('.boss-aura')).toHaveLength(1);
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter =>
      fighter.id === 'watcher' ? { ...fighter, hp: 0 } : fighter) };
    await flushPromises();
    expect(view.find('.boss-aura').exists()).toBe(false);
    view.unmount();
  });

  it('clears K.O. enemies from the arena before and after the slot is reused', async () => {
    const { view, battle } = sceneFixture();
    const roster = battle.value.fighters.map(fighter => fighter.id === 'watcher'
      ? { ...fighter, hp: 0, slot: 0 } : fighter.side === 'enemy' ? { ...fighter, slot: fighter.id === 'clay' ? 1 : 2 } : fighter);
    battle.value = { ...battle.value, fighters: roster };
    await flushPromises();
    expect(view.find('[data-fighter-id="watcher"]').exists()).toBe(false);
    expect(view.find('.silhouette.watcher').exists()).toBe(false);
    const reserve = { ...roster.find(unit => unit.id === 'watcher')!, id: 'reserve', name: 'Renfort', hp: 10 };
    battle.value = { ...battle.value, fighters: [...roster, reserve] };
    await flushPromises();
    expect(view.find('[data-fighter-id="watcher"]').exists()).toBe(false);
    expect(view.find('[data-inspect-enemy="watcher"]').exists()).toBe(false);
    expect(view.find('.silhouette.watcher').exists()).toBe(false);
    expect(view.get('[data-fighter-id="reserve"]').text()).toContain('Renfort');
    battle.value = { ...battle.value, fighters: [...roster, { ...reserve, hp: 0 }] };
    await flushPromises();
    expect(view.find('[data-fighter-id="watcher"]').exists()).toBe(false);
    expect(view.find('[data-fighter-id="reserve"]').exists()).toBe(false);
    view.unmount();
  });

  it('masks dossier controls until the server permits inspection', async () => {
    const { view, enemyRoster } = sceneFixture();
    enemyRoster.value = [{ ...enemy('watcher', 'Le Veilleur'), canInspect: false }];
    await flushPromises();
    expect(view.find('[data-inspect-enemy="watcher"]').exists()).toBe(false);
    expect(view.get('[data-fighter-id="watcher"]').text()).toContain('Veilleur');
    enemyRoster.value = [enemy('watcher', 'Le Veilleur')];
    await flushPromises();
    await view.get('[data-inspect-enemy="watcher"]').trigger('click');
    expect(view.get('.battle-inspection').text()).toContain('Le Veilleur');
    view.unmount();
  });

  it('chooses a register before enabling the scene targets for Altération', async () => {
    const alter: LiveCommand = { ...atk, key: 'skill:skill.thomas.alteration', label: 'Altération',
      registerChoices: ['effroi', 'deni'] };
    const { view } = sceneFixture([atk, alter]);
    await view.get('[data-action-page="spells"]').trigger('click');
    await view.get('[data-action-key="skill:skill.thomas.alteration"]').trigger('click');
    expect(view.find('[data-stage-target="watcher"]').exists()).toBe(false);
    await view.get('.register-choice select').setValue('deni');
    await view.get('[data-stage-target="watcher"]').trigger('click');
    expect(mock.apply).toHaveBeenLastCalledWith('skill:skill.thomas.alteration', 'watcher', false, 'deni');
    view.unmount();
  });

  it('distinguishes inspection from target clicks and exposes only legal zones', async () => {
    const {view} = sceneFixture();
    await view.get('[data-inspect-enemy=watcher]').trigger('click');
    expect(view.get('.battle-inspection').text()).toContain('Le Veilleur');
    expect(mock.apply).not.toHaveBeenCalled();
    await view.get('[data-inspect-enemy=clay]').trigger('click');
    expect(view.get('.battle-inspection').text()).toContain('Éclat d’argile');
    await view.get('.battle-inspection button').trigger('click');
    expect(view.find('.battle-inspection').exists()).toBe(false);

    await view.get('[data-action-key="skill:skill.basic.strike"]').trigger('click');
    const watch = view.get('[data-stage-target=watcher]');
    expect(watch.attributes('aria-label')).toContain('Super efficace');
    expect(watch.attributes('data-side')).toBe('enemy');
    expect(view.find('[data-inspect-enemy=watcher]').exists()).toBe(false);
    expect(view.find('[data-stage-target=mask]').exists()).toBe(false);
    await watch.trigger('pointerenter');
    expect(watch.classes()).toContain('aiming');
    expect(view.get('.silhouette.watcher').classes()).toContain('target-hover');
    await watch.trigger('click');
    expect(mock.apply).toHaveBeenLastCalledWith('skill:skill.basic.strike', 'watcher', false);
    await flushPromises();
    view.unmount();
  });

  it('shows all legal members of the selected Bond rank, not other ranks', async () => {
    const bond: LiveCommand = { ...atk, key: 'skill:skill.porteur.bond', label: 'Bond',
      unavailableTargetIds: [], targetIds: ['watcher', 'clay', 'mask'],
      targetPreviews: ['watcher', 'clay', 'mask'].map(targetId => ({
        targetId, kind: 'Damage', amount: 4, isLeapingStrike: true,
      })) };
    const {view, battle} = sceneFixture([atk, bond]);
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter =>
      fighter.id === 'clay' ? { ...fighter, rank: 'back' } : fighter) };
    await view.get('[data-action-page=spells]').trigger('click');
    await view.get('[data-action-key="skill:skill.porteur.bond"]').trigger('click');
    await view.get('[data-stage-target=watcher]').trigger('pointerenter');
    expect(view.findAll('[data-bond-rank]').map(el => el.attributes('data-stage-target'))).toEqual(['watcher', 'clay']);
    expect(view.findAll('.target-glance')).toHaveLength(2);
    await view.get('[data-stage-target=mask]').trigger('click');
    expect(mock.apply).toHaveBeenLastCalledWith('skill:skill.porteur.bond', 'mask', false);
    await flushPromises();
    view.unmount();
  });

  it('uses the allied green cue and keeps buttons reachable without a target list', async () => {
    const {view} = sceneFixture();
    await view.get('[data-action-page=spells]').trigger('click');
    await view.get('[data-action-key="skill:heal"]').trigger('click');
    const ally = view.get('[data-stage-target=guardian]');
    expect(ally.attributes('tabindex')).toBeUndefined();
    expect(ally.attributes('data-side')).toBe('ally');
    expect(view.findAll('[data-stage-target]')).toHaveLength(1);
    expect(view.text()).not.toContain('Cibler :');
    await ally.trigger('pointerenter');
    expect(view.get('.silhouette.guardian').classes()).toContain('target-hover');
    await ally.trigger('pointerleave');
    expect(view.get('.silhouette.guardian').classes()).not.toContain('target-hover');
    view.unmount();
  });

  it('shows a static green protection outline only on living allies marked by the simulation', async () => {
    const {view, battle} = sceneFixture();
    const original = battle.value.fighters;
    const update = (hp: number, protectedByPorteur: boolean) => {
      battle.value = { ...battle.value, fighters: original.map(fighter => {
        if (fighter.id === 'guardian') return { ...fighter, hp, isRearProtected: protectedByPorteur };
        if (fighter.id === 'watcher') return { ...fighter, isRearProtected: true };
        return fighter;
      }) };
    };
    update(10, true);
    await flushPromises();
    expect(view.get('.side-battle').classes()).toContain('still');
    expect(view.get('.silhouette.guardian').attributes('data-rear-protected')).toBe('true');
    expect(view.get('[data-fighter-id=guardian] .rear-protection-label').text()).toContain('Protection arrière');
    expect(view.find('.silhouette.watcher[data-rear-protected]').exists()).toBe(false);
    update(0, true);
    await flushPromises();
    expect(view.find('.silhouette[data-rear-protected]').exists()).toBe(false);
    expect(view.find('.rear-protection-label').exists()).toBe(false);
    update(10, false);
    await flushPromises();
    expect(view.find('.rear-protection-label').exists()).toBe(false);
    view.unmount();
  });

  it('shows preparation and Seconde ouverture only on the Porteur and retains the rear protection aura', async () => {
    const {view, battle} = sceneFixture();
    const fighters = battle.value.fighters;
    const apply = (marks: { counterGuardPrimed?: boolean; secondOpeningReady?: boolean; counterGuardFirm?: boolean }) => {
      battle.value = { ...battle.value, fighters: fighters.map(fighter => {
        if (fighter.id === 'pilgrim') return { ...fighter, ...marks };
        return fighter.id === 'guardian' ? { ...fighter, isRearProtected: true } : fighter;
      }) };
    };
    apply({ counterGuardPrimed: true, counterGuardFirm: true });
    await flushPromises();
    expect(view.get('.side-battle').classes()).toContain('still');
    expect(view.findAll('.silhouette[data-protection-aura=true]')).toHaveLength(2);
    const frame = view.get('[data-fighter-id=pilgrim]');
    const companion = view.get('[data-fighter-id=guardian]');
    expect(companion.find('.counter-guard-ready-label').exists()).toBe(false);
    expect(companion.find('.second-opening-label').exists()).toBe(false);
    expect(companion.get('.rear-protection-label').text()).toContain('Protection arrière');
    const ready = frame.get('.counter-guard-ready-label button');
    await ready.trigger('focus');
    const tip = frame.get('.counter-guard-ready-label [role=tooltip]');
    expect(tip.text()).toContain('−5 % de dégâts sur le coup intercepté');
    expect(tip.text()).toContain('coup physique ou magique direct et monocible');
    await ready.trigger('keydown', { key: 'Escape' });
    expect(frame.find('.counter-guard-ready-label [role=tooltip]').exists()).toBe(false);
    apply({ secondOpeningReady: true });
    await flushPromises();
    expect(frame.find('.counter-guard-ready-label').exists()).toBe(false);
    expect(frame.get('.second-opening-label').text()).toContain('Seconde ouverture');
    await frame.get('.second-opening-label').trigger('pointerenter');
    const delayedTip = frame.get('.second-opening-label [role=tooltip]');
    expect(delayedTip.text()).toContain('avant le tour du Porteur');
    expect(delayedTip.text()).toContain('50 % des dégâts normaux, sans intercepter');
    apply({});
    await flushPromises();
    expect(view.findAll('.silhouette[data-protection-aura=true]')).toHaveLength(1);
    expect(frame.find('.second-opening-label').exists()).toBe(false);
    view.unmount();
  });

  it('uses the single rear aura and accessible badge for Garde collective, including the Porteur himself', async () => {
    const {view, battle} = sceneFixture();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => fighter.id === 'pilgrim'
      ? { ...fighter, isRearProtected: true, otherEffects: [{ key: 'talent.porteur.garde-collective',
        displayName: 'Protection arrière', kind: 'StatModifier', stat: 'IncomingDamageReductionPercent',
        magnitude: 10, stacks: 1, isMagnitudePercentOfBaseStat: false, perTickAmount: 0,
        ticksRemaining: 5001, isPermanent: false }] } : fighter) };
    await flushPromises();
    expect(view.findAll('.silhouette[data-protection-aura=true]')).toHaveLength(1);
    expect(view.get('.silhouette.pilgrim').attributes('data-rear-protected')).toBe('true');
    const frame = view.get('[data-fighter-id=pilgrim]');
    expect(frame.findAll('.rear-protection-label')).toHaveLength(1);
    expect(frame.find('.battle-conditions').exists()).toBe(false);
    await frame.get('.rear-protection-label button').trigger('focus');
    expect(frame.get('[role=tooltip]').text()).toContain('Garde collective : −10 % de dégâts subis');
    expect(frame.get('[role=tooltip]').text()).toContain('2 tours restants');
    expect(frame.get('.rear-protection-label .condition-countdown').text()).toBe('2 t');
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => fighter.id === 'pilgrim'
      ? { ...fighter, otherEffects: fighter.otherEffects?.map(effect => ({ ...effect, ticksRemaining: 2501 })) }
      : fighter) };
    await flushPromises();
    expect(frame.get('.rear-protection-label .condition-countdown').text()).toBe('1 t');
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => fighter.id === 'pilgrim'
      ? { ...fighter, otherEffects: [] } : fighter) };
    await flushPromises();
    expect(frame.get('.rear-protection-label').text()).toContain('Protection arrière');
    expect(frame.find('.rear-protection-label .condition-countdown').exists()).toBe(false);
    view.unmount();
  });

  it('does not render a turn menu for a KO actor and offers only initiative handoff', async () => {
    const {view, battle, koHandoff} = sceneFixture();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map((fighter, i) => i === 0 ? { ...fighter, hp: 0 } : fighter) };
    koHandoff.value = { ...enemy('pilgrim', 'Mina').combatant, side: 'Player', status: 'Defeated', currentVitality: 0 };
    await flushPromises();
    expect(view.find('.turn-menu').exists()).toBe(false);
    expect(view.text()).toContain('Mina est K.O.');
    const next = view.findAll('button').find(button => button.text() === 'Passer au combattant suivant');
    await next!.trigger('click');
    expect(mock.skip).toHaveBeenCalledOnce();
    expect(mock.apply).not.toHaveBeenCalled();
    view.unmount();
  });
});
