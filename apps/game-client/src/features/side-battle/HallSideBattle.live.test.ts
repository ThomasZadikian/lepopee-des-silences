// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { ref, shallowRef } from 'vue';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import HallSideBattle from './HallSideBattle.vue';
import { makeBattleFixture } from './battle.fixture';
import type { Battle } from './battle';
import type { JournalEntry } from './battleJournal';
import type { LiveCommand, useLiveSideBattle } from './liveBattle';
import type { DamageMeterDto } from '../combat/types/combatContracts';

const bindings = vi.hoisted(() => ({ use: vi.fn(), apply: vi.fn(), skip: vi.fn(), continueDialogue: vi.fn() }));
vi.mock('./liveBattle', () => ({ useLiveSideBattle: bindings.use, turnPresentationMs: 2000 }));
vi.mock('./scene', () => ({ createSideBattleScene: () => { throw new Error('test fallback'); } }));

const ally = '11111111-1111-4111-8111-111111111111';
const front = '22222222-2222-4222-8222-222222222222';
const back = '33333333-3333-4333-8333-333333333333';
const companion = '44444444-4444-4444-8444-444444444444';
const command = (partial: Partial<LiveCommand>): LiveCommand => ({
  key: 'skill:hit', label: 'Assaut', description: 'Une attaque physique', action: 'strike',
  needsTarget: true, disabled: false, targetIds: [front], unavailableTargetIds: [back], ...partial,
});
function liveSetup({ attach = false }: { attach?: boolean } = {}) {
  const b = makeBattleFixture();
  const battle = shallowRef<Battle>({
    ...b, fighters: [
      { ...b.fighters[0]!, id: ally, name: 'Élise', mana: 5, maxMana: 10, guard: 2 },
      { ...b.fighters[5]!, id: front, name: 'Porteur de Plateau' },
      { ...b.fighters[4]!, id: back, name: 'Veilleur du Tapis' },
    ],
  });
  const commands = ref([
    command({ manaCost: 2, chargeCost: 1 }),
    command({ key: 'move', moveRanks: ['back'], label: 'Se déplacer', action: 'move', targetIds: [], unavailableTargetIds: [] }),
    command({ key: 'pass', label: 'Attendre', action: 'pass', needsTarget: false }),
    command({ key: 'item:flask', label: 'Fiole', action: 'cover', quantity: 2, targetIds: [ally], unavailableTargetIds: [] }),
    command({ key: 'skill:sacrifice', label: 'Sacrifice', vitalitySacrifice: 4, requiresVitalityConfirmation: true }),
    command({ key: 'skill:skill.basic.strike', label: 'Attaque — Lame' }),
  ]);
  const entranceStartedAt = ref<number | null>(null);
  const presenting = ref(false);
  const turnPresentation = shallowRef<Battle['fighters'][number] | null>(null);
  const openingPhase = ref<'faceoff' | 'rarity'>('faceoff');
  const resolvingAction = ref(false);
  const busy = ref(false), terminal = ref<'Completed'|'Failed'|'Escaped'|null>(null), error = ref<string|null>(null);
  const enemyPreview = ref<ReturnType<typeof useLiveSideBattle>['enemyPreview']['value']>(null);
  const enemyThreats = ref<ReturnType<typeof useLiveSideBattle>['enemyThreats']['value']>(null);
  const impactFeedback = ref<ReturnType<typeof useLiveSideBattle>['impactFeedback']['value']>(null);
  const poseCue = shallowRef<ReturnType<typeof useLiveSideBattle>['poseCue']['value']>(null);
  const battleDialogue = shallowRef<ReturnType<typeof useLiveSideBattle>['battleDialogue']['value']>(null);
  const journal = ref<JournalEntry[]>([]);
  const damageMeter = ref<DamageMeterDto | null>(null);
  bindings.apply.mockResolvedValue(undefined);
  bindings.use.mockReturnValue({ battle, commands, busy, resolvingAction, entranceStartedAt, presenting, openingPhase, turnPresentation, skipTurnPresentation: bindings.skip, skipPresentation: bindings.skip, battleDialogue, continueDialogue: bindings.continueDialogue, terminal, error, enemyPreview, enemyThreats, impactFeedback, poseCue, journal, damageMeter, apply: bindings.apply });
  const view = mount(HallSideBattle, {
    props: { runId: 'live-run', motion: false, roomName: 'Hall réel' },
    ...(attach && { attachTo: document.body }),
  });
  return { view, battle, commands, busy, resolvingAction, entranceStartedAt, presenting, openingPhase, turnPresentation, battleDialogue, terminal, error, enemyPreview, enemyThreats, impactFeedback, poseCue, journal, damageMeter };
}
const buttons = (view: ReturnType<typeof liveSetup>['view'], label: string) =>
  view.findAll('button').find(button => button.text().startsWith(label))!;

beforeEach(() => {
  vi.clearAllMocks();
  Object.defineProperties(HTMLDialogElement.prototype, {
    showModal: { configurable: true, value: vi.fn() },
    close: { configurable: true, value: vi.fn() },
  });
});

describe('combat de profil dans une traversée', () => {
  it('hides fighter frames and command controls without hiding the in-scene impact', async () => {
    const {view, resolvingAction, impactFeedback} = liveSetup();
    const card = () => view.get(`[data-fighter-id="${ally}"]`);
    const deck = () => view.get('.turn-deck');
    expect(card().attributes('inert')).toBeUndefined();
    expect(deck().attributes('inert')).toBeUndefined();

    resolvingAction.value = true;
    await flushPromises();
    expect(card().attributes('inert')).toBeDefined();
    expect(deck().attributes('inert')).toBeDefined();
    expect(view.get('.side-battle').attributes('data-resolving-action')).toBe('true');

    impactFeedback.value = { id: 1, actorId: ally, label: 'Assaut',
      targets: [{ targetId: front, labels: [{ kind: 'damage', text: '−3 PV' }] }] };
    await flushPromises();
    expect(view.get('[data-impact-target]').text()).toContain('−3 PV');
    expect(view.find('.journal-toggle').exists()).toBe(true);
    expect(card().attributes('inert')).toBeDefined();

    impactFeedback.value = null;
    resolvingAction.value = false;
    await flushPromises();
    expect(view.get('.side-battle').attributes('data-resolving-action')).toBeUndefined();
    expect(card().attributes('inert')).toBeUndefined();
    expect(deck().attributes('inert')).toBeUndefined();
    view.unmount();
  });

  it('uses a nested modal with an explicit advance and no empty previous reply', async () => {
    const {view, battleDialogue, presenting} = liveSetup();
    const line = { speakerId: 'majordome', text: 'Bienvenu chez moi !', expression: 'welcoming' };
    presenting.value = true;
    battleDialogue.value = { line };
    await flushPromises();

    expect(view.get('[data-skip-entrance]').exists()).toBe(true);
    expect(view.find('.combat-dialogue').exists()).toBe(false);
    presenting.value = false;
    await flushPromises();

    const echo = view.get('dialog.side-battle > .combat-dialogue');
    expect(echo.get('[data-dialogue-active]').text()).toContain('Bienvenu chez moi !');
    expect(echo.get('img').attributes('src')).toContain('majordome-welcoming.webp');
    expect(echo.find('[data-dialogue-previous]').exists()).toBe(false);
    const advance = echo.get('[data-dialogue-advance]');
    expect(advance.text()).toBe('Continuer');
    await echo.trigger('cancel');
    await advance.trigger('keydown', { key: 'Escape' });
    expect(bindings.continueDialogue).not.toHaveBeenCalled();
    await advance.trigger('click');
    expect(bindings.continueDialogue).toHaveBeenCalledExactlyOnceWith(battleDialogue.value);
    expect(view.find('[data-skip-entrance]').exists()).toBe(false);

    battleDialogue.value = {
      line: {...line, text: 'Venez m’aider, mes amis !', expression: 'calling'}, previous: line,
    };
    await flushPromises();
    expect(echo.get('[data-dialogue-active]').text()).toContain('Venez m’aider, mes amis !');
    expect(echo.get('img').attributes('src')).toContain('majordome-calling.webp');
    expect(echo.get('[data-dialogue-previous]').text()).toContain('Bienvenu chez moi !');
    battleDialogue.value = null;
    await flushPromises();
    expect(view.find('.combat-dialogue').exists()).toBe(false);
    view.unmount();
  });

  it('keeps combat level out of unit frames but available in the hero dossier', async () => {
    const {view, battle} = liveSetup();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => ({
      ...fighter, level: fighter.id === ally ? 3 : fighter.id === front ? 7 : undefined,
    })) };
    await flushPromises();

    expect(view.find('.fighter-level').exists()).toBe(false);
    expect(view.get(`[data-fighter-id="${ally}"]`).text()).not.toContain('Niv.');
    expect(view.get(`[data-fighter-id="${front}"]`).text()).not.toContain('Niv.');
    expect(view.find('.rank-tag').exists()).toBe(false);
    await view.get(`[data-fighter-id="${ally}"] .party-portrait`).trigger('click');
    expect(view.get('.ally-inspection').text()).toContain('Niveau 3');
    view.unmount();
  });

  it('removes a KO hero from the stage but keeps a server-authorized revival on their portrait', async () => {
    const {view, battle, commands} = liveSetup({attach:true});
    const dead = {...battle.value.fighters[0]!, id: companion, name: 'Mané', slot: 1, hp: 0};
    battle.value = {...battle.value, fighters: [...battle.value.fighters, dead]};
    commands.value.push(command({ key: 'skill:revive', label: 'Réanimation', targetIds: [companion] }));
    await flushPromises();
    const status = view.get(`[data-fighter-id="${companion}"]`);
    expect(status.text()).toContain('K.O.');
    expect(view.find(`.silhouette[class~="${companion}"]`).exists()).toBe(false);
    await buttons(view, 'Techniques').trigger('click');
    await buttons(view, 'Réanimation').trigger('click');
    expect(view.find(`.stage-target[data-stage-target="${companion}"]`).exists()).toBe(false);
    const portrait = status.get('.party-portrait');
    expect(portrait.attributes('data-stage-target')).toBe(companion);
    expect(document.activeElement).toBe(portrait.element);
    await portrait.trigger('click');
    expect(bindings.apply).toHaveBeenLastCalledWith('skill:revive', companion, false);
    battle.value = {...battle.value, fighters: battle.value.fighters.map(f => f.id === companion ? {...f, hp: 12} : f)};
    await flushPromises();
    expect(view.find(`.silhouette[class~="${companion}"]`).exists()).toBe(true);
    view.unmount();
  });

  it('keeps the previous action visible and makes the full journal collapsible even at the verdict', async () => {
    const {view, journal, terminal} = liveSetup();
    journal.value = [
      { id: 1, actor: 'Sentinelle', side: 'enemy', action: 'Étiquette', target: 'Élise',
        results: [{ target: 'Élise', effects: [{ text: 'Immunisé', tone: 'note' }] }] },
      { id: 2, actor: 'Porteur', side: 'enemy', action: 'Charge', target: 'Élise',
        results: [{ target: 'Élise', effects: [{ text: '−12 PV', tone: 'damage' }] }] },
    ];
    await flushPromises();
    expect(view.get('.journal-count').text()).toBe('2 entrées');
    await view.get('.journal-toggle').trigger('click');
    expect(view.findAll('.journal-event').map(entry => entry.text())).toEqual([
      expect.stringMatching(/Sentinelle.*Étiquette.*Élise.*Immunisé/),
      expect.stringMatching(/Porteur.*Charge.*Élise.*−12 PV/),
    ]);
    await view.get('.journal-toggle').trigger('click');
    expect(view.get('.journal-toggle').attributes('aria-expanded')).toBe('false');
    expect(view.find('[role=log]').exists()).toBe(false);
    terminal.value = 'Failed';
    await flushPromises();
    expect(view.get('.battle-verdict').exists()).toBe(true);
    await view.get('.journal-toggle').trigger('click');
    expect(view.findAll('.journal-event')).toHaveLength(2);
    view.unmount();
  });

  it('opens the damage meter beside the journal and from the verdict without spending a turn', async () => {
    const {view, damageMeter, terminal} = liveSetup({ attach:true });
    damageMeter.value = { rounds:2, partial:false, entries:[] };
    await flushPromises();

    const opener = view.get<HTMLButtonElement>('[data-damage-meter-open="journal"]');
    await opener.trigger('click');
    const meter = view.get('[data-damage-meter]');
    expect(meter.text()).toContain('Compteur de dégâts');
    expect(document.activeElement).toBe(meter.get('[data-damage-meter-close]').element);
    await meter.trigger('keydown', { key:'3' });
    expect(bindings.apply).not.toHaveBeenCalled();
    await meter.trigger('keydown', { key:'Escape', repeat:true });
    expect(view.find('[data-damage-meter]').exists()).toBe(true);
    await meter.trigger('keydown', { key:'Escape' });
    expect(view.find('[data-damage-meter]').exists()).toBe(false);
    expect(document.activeElement).toBe(opener.element);

    terminal.value = 'Completed';
    await flushPromises();
    const verdictOpener = view.get('[data-damage-meter-open="verdict"]');
    await verdictOpener.trigger('click');
    await view.get('[data-damage-meter-close]').trigger('click');
    expect(document.activeElement).toBe(verdictOpener.element);
    expect(view.emitted('finished')).toBeUndefined();
    expect(view.get('.battle-verdict').exists()).toBe(true);
    await view.get('.verdict-continue').trigger('click');
    expect(view.emitted('finished')).toEqual([['Completed']]);
    view.unmount();
  });

  it('shows why the initial attacks are blocked without graying out the targets', async () => {
    const {view, commands} = liveSetup();
    const reason = 'Loi du Tapis Propre : pas d’attaque au premier tour.';
    commands.value[0] = command({ disabled: true, targetIds: [], unavailableTargetIds: [], unavailableReason: reason });
    commands.value[4] = command({ key: 'skill:other', disabled: true, unavailableReason: reason });
    commands.value[5] = command({ key: 'skill:skill.basic.strike', label: 'Attaque — Lame', disabled: true, unavailableReason: reason });
    await flushPromises();

    expect(view.findAll('.skill-restriction')).toHaveLength(1);
    expect(view.get('.skill-restriction').text()).toBe(reason);
    await buttons(view, 'Techniques').trigger('click');
    expect(view.findAll('[data-menu-level="spells"] .skill-restriction')).toHaveLength(1);
    expect(buttons(view, 'Assaut').attributes('disabled')).toBeDefined();
    expect(view.find('.silhouette.unreachable').exists()).toBe(false);
    await buttons(view, '‹ Actions').trigger('click');
    await buttons(view, 'Attendre').trigger('click');
    expect(bindings.apply).toHaveBeenLastCalledWith('pass', undefined, false);

    commands.value = [command({ targetIds: [front, back], unavailableTargetIds: [] })];
    await flushPromises();
    expect(view.find('.skill-restriction').exists()).toBe(false);
    await buttons(view, 'Techniques').trigger('click');
    await buttons(view, 'Assaut').trigger('click');
    expect(view.findAll('[data-stage-target]')).toHaveLength(2);
    view.unmount();
  });

  it('lists equipped spells only under Techniques and shows turns remaining from the server', async () => {
    const {view, commands} = liveSetup({ attach:true });
    commands.value = [...commands.value, command({
      key: 'skill:recharge', label: 'Retour de flamme', disabled: true,
      cooldown: { remaining: 2, total: 3 },
    })];
    await flushPromises();

    expect(buttons(view, 'Retour de flamme')).toBeUndefined();
    await buttons(view, 'Techniques').trigger('click');
    expect(document.activeElement).toBe(buttons(view, 'Assaut').element);
    expect(buttons(view, 'Attaque — Lame')).toBeUndefined();
    expect(buttons(view, 'Fiole')).toBeUndefined();
    expect(buttons(view, 'Retour de flamme').attributes('disabled')).toBeDefined();
    expect(view.get('[data-cooling-down] .recharge').attributes('title')).toBe('Recharge : 2 tours restants');
    expect(view.get('.recharge b').text()).toBe('2');
    expect(view.get('.recharge').attributes('style')).toContain('66.666');
    await buttons(view, 'Retour de flamme').trigger('click');
    expect(bindings.apply).not.toHaveBeenCalled();

    const updateCooldown = (remaining: number) => {
      commands.value = commands.value.map(entry => entry.key !== 'skill:recharge' ? entry : {
        ...entry, disabled: remaining > 0, cooldown: remaining > 0 ? { remaining, total: 3 } : undefined,
      });
    };
    updateCooldown(1);
    await flushPromises();
    expect(view.get('.recharge').attributes('title')).toContain('1 tour restant');
    updateCooldown(0);
    await flushPromises();
    expect(view.find('.recharge').exists()).toBe(false);
    expect(buttons(view, 'Retour de flamme').attributes('disabled')).toBeUndefined();

    await view.get('dialog').trigger('keydown', { key: 'Escape' });
    expect(document.activeElement).toBe(buttons(view, 'Techniques').element);
    expect(buttons(view, 'Retour de flamme')).toBeUndefined();
    view.unmount();
  });

  it('replaces each command panel in the dock and restores focus on return', async () => {
    const {view} = liveSetup({ attach:true });
    const deck = () => view.findAll('[data-menu-level]').map(panel => panel.attributes('data-menu-level'));
    expect(deck()).toEqual(['general']);
    await buttons(view, 'Techniques').trigger('click');
    expect(deck()).toEqual(['spells']);
    await view.get('dialog').trigger('keydown', { key:'4' });
    expect(view.find('.rank-menu').exists()).toBe(false);
    await buttons(view, 'Assaut').trigger('click');
    expect(deck()).toEqual(['choice']);
    expect(view.get('.live-targets').findAll('button')).toHaveLength(1);
    expect(view.get('[data-menu-level=choice] .branch-heading').text()).toBe('Assaut');
    await view.get('.live-targets .cancel-target').trigger('click');
    expect(deck()).toEqual(['spells']);
    expect(document.activeElement).toBe(buttons(view, 'Assaut').element);
    await view.get('dialog').trigger('keydown', { key:'Escape' });
    expect(deck()).toEqual(['general']);
    expect(document.activeElement).toBe(buttons(view, 'Techniques').element);
    expect(bindings.apply).not.toHaveBeenCalled();
    view.unmount();
  });

  it('uses the full-body turn card alone and removes the turn headline once play starts', async () => {
    const {view, battle, turnPresentation} = liveSetup();
    turnPresentation.value = battle.value.fighters[0]!;
    await flushPromises();
    expect(view.get('.turn-card__copy').text()).toContain('À toi de jouer');
    expect(view.get('.turn-card__portrait').exists()).toBe(true);
    expect(view.find('.initiative-rail').exists()).toBe(false);
    expect(view.find('.turn-menu').exists()).toBe(false);
    expect(view.get('[data-fighter-id]').attributes('inert')).toBeDefined();
    turnPresentation.value = null;
    await flushPromises();
    expect(view.find('.turn-card').exists()).toBe(false);
    expect(view.find('.action-banner').exists()).toBe(false);
    expect(view.get('.turn-menu').exists()).toBe(true);
    view.unmount();
  });

  it('shows a reversible empty selection without providing invented targets', async () => {
    const {view, commands} = liveSetup();
    commands.value[0] = command({ targetIds: [], unavailableTargetIds: [front, back] });
    await buttons(view, 'Techniques').trigger('click');
    await buttons(view, 'Assaut').trigger('click');
    expect(view.get('.live-targets').text()).toContain('Aucune cible disponible.');
    expect(view.findAll('[data-stage-target]')).toHaveLength(0);
    await view.get('.live-targets .cancel-target').trigger('click');
    expect(view.find('[data-menu-level=choice]').exists()).toBe(false);
    expect(view.find('[data-menu-level=spells]').exists()).toBe(true);
    view.unmount();
  });

  it('hides both native Garde keys without hiding protection techniques', async () => {
    const {view, commands} = liveSetup();
    commands.value = [...commands.value,
      ...['skill:action.basic.guard', 'skill:skill.basic.guard'].map(key => command({
        key, label: 'Garde', description: 'Posture défensive physique',
        action: 'cover', needsTarget: false, targetIds: [ally], unavailableTargetIds: [],
      })),
      command({
        key: 'skill:skill.temp.construction-ephemere', label: 'Construction éphémère',
        description: 'Érige une garde provisoire par la magie.', action: 'cover',
        targetIds: [ally], unavailableTargetIds: [],
      }),
    ];
    await flushPromises();

    expect(buttons(view, 'Garde')).toBeUndefined();
    expect(buttons(view, 'Construction éphémère')).toBeUndefined();

    await buttons(view, 'Techniques').trigger('click');
    expect(buttons(view, 'Garde')).toBeUndefined();
    await buttons(view, 'Construction éphémère').trigger('click');
    expect(view.get('[data-menu-level=choice] .branch-heading').text()).toBe('Construction éphémère');
    view.unmount();
  });

  it('offers the exact eligible ally targets in Objets and uses the selected companion', async () => {
    const {view, battle, commands} = liveSetup();
    battle.value = { ...battle.value, fighters: [
      ...battle.value.fighters,
      { ...battle.value.fighters[0]!, id: companion, name: 'Thomas', slot: 1 },
    ] };
    commands.value = commands.value.map(entry => entry.key === 'item:flask'
      ? { ...entry, targetIds: [ally, companion] } : entry);
    await flushPromises();
    await buttons(view, 'Objets').trigger('click');
    await buttons(view, 'Fiole').trigger('click');
    expect(view.findAll('.live-targets button').map(button => button.text())).toEqual([expect.stringMatching('Annuler')]);
    expect(view.findAll('[data-stage-target]').map(button => button.attributes('data-stage-target'))).toEqual([ally, companion]);
    await view.get(`[data-stage-target="${companion}"]`).trigger('click');
    expect(bindings.apply).toHaveBeenLastCalledWith('item:flask', companion, false);
    view.unmount();
  });

  it('shows the combatants taking their positions before revealing the turn menu', async () => {
    const {view, busy, entranceStartedAt} = liveSetup();
    busy.value = true;
    entranceStartedAt.value = 12;
    await flushPromises();
    expect(view.get('dialog').attributes('data-entering')).toBe('true');
    expect(view.get('.legend').text()).toContain('Hall réel');
    expect(view.get('.encounter-intro').attributes('data-mode')).toBe('ink');
    expect(view.find('.turn-menu').exists()).toBe(false);
    expect(view.findAll('.silhouette.arriving')).toHaveLength(3);
    await view.get('dialog').trigger('keydown', { key: '4' });
    expect(view.find('.rank-menu').exists()).toBe(false);
    busy.value = false;
    entranceStartedAt.value = null;
    await flushPromises();
    expect(view.get('.turn-menu').exists()).toBe(true);
    expect(view.find('.silhouette.arriving').exists()).toBe(false);
    view.unmount();
  });

  it('pairs the highest rarity enemy with the hero in a single face-off', async () => {
    const {view, battle, presenting, openingPhase} = liveSetup();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => ({
      ...fighter, level: 2, rarity: fighter.id === front ? 'Legendary' : 'Common',
    })) };
    presenting.value = true;
    await flushPromises();

    expect(view.get('.encounter-intro').attributes('data-opening-phase')).toBe('faceoff');
    expect(view.findAll('[data-opening-unit]').map(el => el.attributes('data-opening-unit'))).toEqual([ally, front]);
    openingPhase.value = 'rarity';
    await flushPromises();

    expect(view.get('.encounter-intro').attributes('data-featured')).toBe('legendary');
    expect(view.get('.legend').text()).toContain('Légendaire');
    expect(view.findAll('.silhouette.arriving')).toHaveLength(0);
    expect(view.find('.turn-menu').exists()).toBe(false);
    await view.get('[data-skip-entrance]').trigger('click');
    expect(bindings.skip).toHaveBeenCalledOnce();
    expect(bindings.apply).not.toHaveBeenCalled();
    view.unmount();
  });

  it('shows the spell description on pointer hover and focus without hiding the impact history', async () => {
    const {view, journal} = liveSetup({ attach: true });
    journal.value = [
      { id: 1, actor: 'Sentinelle', side: 'enemy', action: 'Chute de marbre', target: 'Élise',
        description: 'La Sentinelle abat son poing de pierre.',
        results: [{ target: 'Élise', effects: [{ text: 'Immunisé', tone: 'note' }] }] },
      { id: 2, actor: 'Élise', side: 'ally', action: 'Attend', results: [] },
    ];
    await flushPromises();
    await view.get('.journal-toggle').trigger('click');
    const spell = view.get('.journal-spell');
    expect(spell.text()).toBe('Chute de marbre');
    expect(view.find('[role=tooltip]').exists()).toBe(false);
    await spell.trigger('pointerenter');
    expect(view.get('[role=tooltip]').text()).toContain('La Sentinelle abat son poing de pierre.');
    expect(view.get('.journal-results').text()).toContain('Immunisé');
    await spell.trigger('pointerleave');
    expect(view.find('[role=tooltip]').exists()).toBe(false);
    await spell.trigger('focus');
    const description = document.getElementById(spell.attributes('aria-describedby'));
    expect(description?.textContent).toBe('La Sentinelle abat son poing de pierre.');
    expect(view.find('[role=tooltip]').exists()).toBe(true);
    await spell.trigger('keydown', { key: 'Escape' });
    expect(view.find('[role=tooltip]').exists()).toBe(false);
    expect(view.findAll('.journal-spell')).toHaveLength(1);
    view.unmount();
  });

  it('consumes Escape without dismissing or acting in an idle or busy battle', async () => {
    const {view, busy} = liveSetup();
    await flushPromises();
    const dialog = view.get('dialog');
    const press = () => {
      const event = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
      dialog.element.dispatchEvent(event);
      return event;
    };

    expect(press().defaultPrevented).toBe(true);
    busy.value = true;
    await flushPromises();
    expect(press().defaultPrevented).toBe(true);

    const nativeDismissal = new Event('cancel', { cancelable: true });
    dialog.element.dispatchEvent(nativeDismissal);
    expect(nativeDismissal.defaultPrevented).toBe(true);
    expect(view.get('.stage').exists()).toBe(true);
    expect(bindings.skip).not.toHaveBeenCalled();
    expect(bindings.apply).not.toHaveBeenCalled();
    expect(view.emitted('finished')).toBeUndefined();
    view.unmount();
  });

  it('backs out one menu layer on Escape but does not collapse another on keyboard repeat', async () => {
    const {view} = liveSetup();
    await flushPromises();
    await buttons(view, 'Techniques').trigger('click');
    await buttons(view, 'Assaut').trigger('click');

    await view.get('dialog').trigger('keydown', { key: 'Escape' });
    expect(view.find('.live-targets').exists()).toBe(false);
    await view.get('dialog').trigger('keydown', { key: 'Escape', repeat: true });
    expect(view.find('[data-menu-level="spells"]').exists()).toBe(true);
    await view.get('dialog').trigger('keydown', { key: 'Escape' });
    expect(view.find('[data-menu-level="spells"]').exists()).toBe(false);
    expect(bindings.apply).not.toHaveBeenCalled();
    view.unmount();
  });

  it('uses the real actors, arms the exact server target list and does not close the run on Escape', async () => {
    const {view} = liveSetup();
    await flushPromises();
    expect(view.get('h2').text()).toBe('Hall réel');
    expect(view.get('[data-fighter-id="' + ally + '"] [data-guard-overlay]').attributes('aria-label')).toBe('Garde : 2 points');
    expect(view.text()).not.toContain('2 garde');
    expect(view.find('.rank-preference').exists()).toBe(false);
    expect(view.get('.initiative-round').text()).toBe('Tour 1');
    expect(view.find('.action-banner').exists()).toBe(false);
    expect(view.find('.battle-atmosphere').exists()).toBe(true);
    expect(view.text()).toContain('5/10 mana');
    expect(buttons(view, 'Assaut')).toBeUndefined();
    expect(buttons(view, 'Attaque — Lame')).toBeDefined();
    await buttons(view, 'Techniques').trigger('click');
    await buttons(view, 'Assaut').trigger('click');
    expect(view.get('.live-targets').text()).toContain('Sélectionne une cible sur la scène.');
    expect(view.get('[data-stage-target]').attributes('data-stage-target')).toBe(front);
    expect(view.get('.silhouette.unreachable').classes()).toContain(back);
    expect(view.find('.live-targets').text()).not.toContain('Veilleur du Tapis');
    await view.get('dialog').trigger('cancel');
    expect(view.find('.live-targets').exists()).toBe(false);
    expect(view.emitted('close')).toBeUndefined();
    await buttons(view, 'Assaut').trigger('click');
    await view.get('[data-stage-target]').trigger('click');
    expect(bindings.apply).toHaveBeenLastCalledWith('skill:hit', front, false);
    view.unmount();
  });

  it('submits a rank and item using the selected real unit, and blocks controls when waiting', async () => {
    const {view, busy, error} = liveSetup();
    await view.get('dialog').trigger('keydown', { key:'4' });
    expect(view.find('.rank-guides').exists()).toBe(false);
    expect(view.find('[data-stage-rank]').exists()).toBe(false);
    const place = view.get('.rank-menu [data-rank-command="back"]');
    await place.trigger('focus');
    expect(bindings.apply).not.toHaveBeenCalled();
    await Promise.all([place.trigger('click'), place.trigger('click')]);
    expect(bindings.apply).toHaveBeenCalledOnce();
    expect(bindings.apply).toHaveBeenLastCalledWith('move', 'back', false);
    await buttons(view, 'Objets').trigger('click');
    expect(buttons(view, 'Fiole').text()).toContain('×2');
    await buttons(view, 'Fiole').trigger('click');
    await view.get('[data-stage-target]').trigger('click');
    expect(bindings.apply).toHaveBeenLastCalledWith('item:flask', ally, false);
    busy.value = true;
    error.value = 'Action refusée';
    await flushPromises();
    expect(buttons(view, 'Techniques').attributes('disabled')).toBeDefined();
    expect(view.get('[role=alert]').text()).toBe('Action refusée');
    view.unmount();
  });

  it('shows every learned Mannequin skill but only highlights playable options', async () => {
    const {view, battle, enemyPreview} = liveSetup();
    battle.value = { ...battle.value, cursor: 1, fighters: battle.value.fighters.map(fighter => fighter.id === front
      ? { ...fighter, enemyTalentSkillNames: ['Frappe de bois', 'Arc-bouté', 'Sursaut mécanique'] }
      : fighter) };
    enemyPreview.value = { actorId: front, label: 'Sursaut mécanique', category: 'Compétences',
      options: ['Frappe de bois', 'Sursaut mécanique'], phase: 'locked', cursor: 1 };
    await flushPromises();

    const rows = () => view.findAll('.enemy-options li');
    expect(rows()).toHaveLength(3);
    expect(rows()[1]!.text()).toContain('Arc-bouté');
    expect(rows()[1]!.attributes('aria-disabled')).toBe('true');
    expect(view.get('.enemy-options .locked').text()).toContain('Sursaut mécanique');

    enemyPreview.value = { ...enemyPreview.value, phase: 'browse', options: ['Frappe de bois'], cursor: 0,
      optionCooldowns: { 'Sursaut mécanique': { remaining: 2, total: 3 } } };
    await flushPromises();
    expect(rows()).toHaveLength(3);
    expect(view.findAll('.enemy-options [aria-disabled=true]')).toHaveLength(2);
    expect(view.get('.enemy-options .scanning').text()).toContain('Frappe de bois');
    expect(rows()[1]!.text()).toContain('Indisponible ce tour');
    expect(rows()[2]!.get('.recharge').attributes('title')).toBe('Recharge : 2 tours restants');
    expect(rows()[2]!.text()).not.toContain('Indisponible ce tour');
    view.unmount();
  });

  it('hides native Garde from enemy menus without hiding other choices', async () => {
    const {view, battle, enemyPreview} = liveSetup();
    battle.value = { ...battle.value, cursor: 1 };
    enemyPreview.value = { actorId: front, label: 'Assise de pierre', category: 'Compétences',
      options: ['Garde', 'Assise de pierre'], phase: 'locked', cursor: 1 };
    await flushPromises();

    expect(view.findAll('.enemy-options li')).toHaveLength(1);
    expect(view.get('.enemy-options .locked').text()).toContain('Assise de pierre');

    enemyPreview.value = { actorId: front, label: 'Garde', category: 'Garde',
      options: [], phase: 'cast' };
    await flushPromises();
    expect(view.get('.turn-menu').text()).not.toContain('Garde');
    view.unmount();
  });

  it('shows the server’s enemy decision and hands a terminal encounter back to the run', async () => {
    const {view, battle, enemyPreview, enemyThreats, terminal} = liveSetup();
    battle.value = { ...battle.value, cursor: 1 };
    enemyPreview.value = { actorId: front, label: 'Charge', category: 'Compétences', options: ['Charge'], phase: 'menu' };
    await flushPromises();
    expect(view.get('.enemy-category.category-active').text()).toContain('Compétences');
    expect(view.find('.enemy-options').exists()).toBe(false);
    enemyPreview.value = { ...enemyPreview.value, phase: 'browse', cursor: 0 };
    await flushPromises();
    expect(view.get('.enemy-options .scanning').text()).toContain('Charge');
    expect(view.find('.enemy-options .locked').exists()).toBe(false);
    enemyPreview.value = { ...enemyPreview.value, phase: 'locked', targetId: ally };
    enemyThreats.value = { actorId: front, targetIds: [ally] };
    await flushPromises();
    expect(view.get('.enemy-choice').text()).toContain('Sort choisi : Charge');
    expect(view.get('.enemy-choice').text()).toContain('Cible : Élise');
    expect(view.get('.side-battle').classes()).toContain('still');
    expect(view.findAll('[data-enemy-threat]').map(marker => marker.attributes('data-enemy-threat'))).toEqual([ally]);
    expect(view.get(`[data-fighter-id="${ally}"]`).classes()).toContain('threatened');
    expect(view.get('.enemy-options [aria-current="true"].locked').text()).toContain('Charge');
    enemyPreview.value = { ...enemyPreview.value, phase: 'cast' };
    await flushPromises();
    expect(view.get('.enemy-choice').text()).toContain('lance : Charge');
    expect(view.find('.trajectory').exists()).toBe(true);
    expect(view.find('.turn-buttons').exists()).toBe(false);
    enemyPreview.value = null;
    enemyThreats.value = null;
    terminal.value = 'Escaped';
    battle.value = { ...battle.value, outcome: 'defeat' };
    await flushPromises();
    expect(view.get('[role=status]').text()).toBe('Fuite réussie');
    expect(view.get('.battle-verdict').attributes('data-verdict')).toBe('escape');
    expect(view.find('.turn-menu').exists()).toBe(false);
    await buttons(view, 'Continuer').trigger('click');
    expect(view.emitted('finished')).toEqual([['Escaped']]);
    view.unmount();
  });

  it.each([
    ['Completed', 'victory', 'Victoire'],
    ['Failed', 'defeat', 'Défaite'],
  ] as const)('shows a %s verdict only after playback, without leaving the combat automatically', async (status, result, title) => {
    const {view, battle, busy, terminal} = liveSetup({ attach: true });
    const stage = view.get('.stage').element;
    busy.value = true;
    terminal.value = status;
    await flushPromises();
    expect(view.find('.battle-verdict').exists()).toBe(false);

    busy.value = false;
    battle.value = { ...battle.value, outcome: result };
    await flushPromises();
    expect(view.get('dialog').attributes('data-result')).toBe(result);
    expect(view.get('.battle-verdict [role=status]').text()).toBe(title);
    expect(view.get('.stage').element).toBe(stage);
    expect(view.find('.turn-menu').exists()).toBe(false);
    expect(view.find('.top-controls').exists()).toBe(false);
    expect(view.emitted('finished')).toBeUndefined();
    const continueButton = view.get('.verdict-continue');
    expect(document.activeElement).toBe(continueButton.element);
    await view.get('dialog').trigger('cancel');
    expect(view.emitted('finished')).toBeUndefined();
    await continueButton.trigger('click');
    expect(view.emitted('finished')).toEqual([[status]]);
    view.unmount();
  });

  it('separates the readable number, its quality, and the light status line on each target', async () => {
    const {view, impactFeedback} = liveSetup();
    impactFeedback.value = { id: 8, actorId: ally, label: 'Assaut', targets: [
      { targetId: front, quality: { critical: true, affinity: 'Weak' }, labels: [
        { kind: 'damage', text: '−24 PV' }, { kind: 'guard', text: '4 absorbés' },
        { kind: 'status', text: 'Ralenti' }, { kind: 'status', text: 'Exposé' },
      ] },
      { targetId: back, labels: [{ kind: 'immune', text: 'Immunisé' }] },
    ] };
    await flushPromises();

    const hit = view.get(`[data-impact-target="${front}"]`);
    expect(hit.get('.impact-amounts').text()).toBe('−24 PV');
    expect(hit.get('.impact-quality').text()).toContain('Coup critique');
    expect(hit.get('.impact-quality').text()).toContain('Super efficace');
    expect(hit.findAll('.impact-notes b').map(note => note.text())).toEqual(['4 absorbés', 'Ralenti', 'Exposé']);
    expect(hit.get('.impact-source').text()).toBe('Assaut');
    expect(hit.findAll('.impact-line').map(line => line.text().replace(/^✦\s*/, ''))).toEqual([
      '−24 PV', 'Coup critique', 'Super efficace', '4 absorbés', 'Ralenti', 'Exposé', 'Assaut',
    ]);
    expect(hit.attributes('aria-hidden')).toBe('true'); // the journal remains the accessible record
    const immune = view.get(`[data-impact-target="${back}"]`);
    expect(immune.get('.impact-amounts').text()).toBe('Immunisé');
    expect(immune.get('.impact-amounts .impact-line').text()).toBe('Immunisé');
    expect(immune.find('.impact-quality').exists()).toBe(false);
    expect(immune.find('.impact-notes').exists()).toBe(false);
    view.unmount();
  });

  it('renders independent damage and healing at their actual targets in reduced motion', async () => {
    const {view, impactFeedback, poseCue} = liveSetup();
    const sprite = view.get(`.silhouette[class*="${ally}"]`);
    const home = sprite.attributes('style');
    poseCue.value = { actor: ally, target: front, action: 'strike', motion: 'fist', message: 'Élise · frappe' };
    await flushPromises();
    expect(sprite.attributes('style')).toBe(home);
    expect(view.get('[data-motion="fist"]').classes()).not.toContain('animated');
    impactFeedback.value = { id: 1, actorId: front, label: 'Charge', targets: [
      { targetId: front, labels: [{ kind: 'damage', text: '−8 PV' }] },
      { targetId: ally, labels: [{ kind: 'heal', text: '+3 PV' }] },
    ] };
    await flushPromises();
    expect(view.get('dialog').classes()).toContain('still');
    expect(view.get(`[data-impact-target="${front}"] .damage`).text()).toBe('−8 PV');
    expect(view.get(`[data-impact-target="${front}"] .impact-source`).text()).toBe('Charge');
    expect(view.get(`[data-impact-target="${front}"]`).attributes('data-impact-actor')).toBe(front);
    expect(sprite.attributes('style')).toBe(home);
    expect(view.get(`[data-impact-target="${ally}"] .heal`).text()).toBe('+3 PV');
    impactFeedback.value = null;
    await flushPromises();
    expect(view.find('.live-impact').exists()).toBe(false);
    view.unmount();
  });

  it('opens only one status or protection detail across the arena', async () => {
    const {view, battle} = liveSetup();
    battle.value = { ...battle.value, fighters: battle.value.fighters.map(fighter => ({
      ...fighter,
      ...(fighter.id === ally && { counterGuardPrimed: true, counterGuardFirm: true }),
      otherEffects: [{
        key: `modifier:${fighter.id}`, displayName: `Effet de ${fighter.name}`, kind: 'StatModifier', stat: 'Defense',
        magnitude: -5, stacks: 1, isMagnitudePercentOfBaseStat: true, perTickAmount: 0, ticksRemaining: 3000,
        isPermanent: false, modifiers: [{ label: 'Défense physique', value: -5, unit: 'Percent' }],
      }],
    })) };
    await flushPromises();
    const onAlly = view.get(`[data-fighter-id="${ally}"] .condition-badge`);
    const onEnemy = view.get(`[data-fighter-id="${front}"] .condition`);
    await onAlly.trigger('focus');
    await onAlly.trigger('click');
    expect(view.get('[role=tooltip]').text()).toContain('Effet de Élise');
    await onEnemy.trigger('pointerenter');
    expect(view.findAll('[role=tooltip]')).toHaveLength(1);
    expect(view.get('[role=tooltip]').text()).toContain('Effet de Porteur de Plateau');
    await view.get('.counter-guard-ready-label button').trigger('focus');
    expect(view.findAll('[role=tooltip]')).toHaveLength(1);
    expect(view.get('[role=tooltip]').text()).toContain('−5 % de dégâts sur le coup intercepté');
    view.unmount();
  });

  it('puts simultaneous periodic damage and healing next to each other without netting them', async () => {
    const {view, impactFeedback} = liveSetup();
    impactFeedback.value = { id: 1, actorId: ally, label: 'Effet en cours', periodic: true,
      targets: [{ targetId: ally, labels: [{ kind: 'damage', text: '−8 PV' }, { kind: 'heal', text: '+3 PV' }] }],
    };
    await flushPromises();
    const tick = view.get(`[data-impact-target="${ally}"][data-periodic="true"]`);
    expect(tick.get('.impact-source').text()).toBe('Sur la durée');
    expect(tick.findAll('.impact-labels b').map(label => label.text())).toEqual(['−8 PV', '+3 PV']);
    view.unmount();
  });

  it('marks a reduced-motion interception on the Porteur, then gives the counter its own cue', async () => {
    const {view, battle, poseCue, impactFeedback} = liveSetup();
    battle.value = { ...battle.value, fighters: [...battle.value.fighters,
      { ...makeBattleFixture().fighters[1]!, id: companion, name: 'Mina', side: 'ally' }] };
    const position = view.get(`.silhouette[class*="${ally}"]`);
    const interpose = { protectorId: ally, protectedId: companion };
    const before = position.attributes('style');
    poseCue.value = { actor: front, target: ally, message: 'Frappe', action: 'enemy', motion: 'sword', interpose };
    impactFeedback.value = { id: 1, actorId: front, label: 'Frappe', targets: [
      { targetId: ally, labels: [{ kind: 'status', text: 'Interception' }] },
    ] };
    await flushPromises();
    expect(view.get('.interposition-trace[data-motion="guard"]').classes()).not.toContain('animated');
    expect(view.get('[data-motion="sword"]').exists()).toBe(true);
    expect(view.get(`[data-impact-target="${ally}"] .status`).text()).toBe('Interception');
    expect(view.find(`[data-impact-target="${companion}"]`).exists()).toBe(false);
    expect(position.attributes('style')).toBe(before);
    poseCue.value = { actor: ally, target: front, message: 'Riposte', action: 'strike', motion: 'riposte', interpose };
    await flushPromises();
    expect(view.find('.interposition-trace').exists()).toBe(false);
    expect(view.get('[data-motion="riposte"]').classes()).not.toContain('animated');
    view.unmount();
  });

  it('requires explicit consent before spending vitality on a skill', async () => {
    const {view} = liveSetup();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    await buttons(view, 'Techniques').trigger('click');
    await buttons(view, 'Sacrifice').trigger('click');
    await view.get('[data-stage-target]').trigger('click');
    expect(confirm).toHaveBeenCalledWith(expect.stringContaining('4 PV'));
    expect(bindings.apply).not.toHaveBeenCalled();
    await view.get('[data-stage-target]').trigger('click');
    expect(bindings.apply).toHaveBeenCalledWith('skill:sacrifice', front, true);
    confirm.mockRestore();
    view.unmount();
  });
});

it('keeps the Gardienne action hidden even if an old combat payload offers it', async () => {
  const { view, commands } = liveSetup();
  commands.value.push(command({
    key: 'ally', label: 'Gardienne du seuil', action: 'cover',
    targetIds: [companion], unavailableTargetIds: [ally],
  }));
  await flushPromises();
  expect(view.find('[data-action-page="ally"]').exists()).toBe(false);
  view.unmount();
});
