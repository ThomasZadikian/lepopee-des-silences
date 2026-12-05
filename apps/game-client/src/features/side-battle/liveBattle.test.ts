import { effectScope, nextTick } from 'vue';
import { createPinia, setActivePinia } from 'pinia';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { combatApi } from '../combat/api/combatApi';
import { useTacticalCombatStore } from '../combat/stores/useTacticalCombatStore';
import type {
  CombatUsableItemDto,
  CombatantSkillRuntimeDto,
  TacticalCombatantRuntimeDto,
  TacticalCombatEventDto,
  TacticalCombatResponse,
  TacticalCombatRuntimeDto,
} from '../combat/types/combatContracts';
import { liveCommands, useLiveSideBattle } from './liveBattle';

const attack: CombatantSkillRuntimeDto = {
  key: 'strike', displayName: 'Frappe', skillType: 'Damage', targetingType: 'SingleEnemy',
  effectType: 'Damage', manaCost: 0, chargeCost: 0, basePower: 5, tags: [], category: 'Physical',
  emotionalRegister: 'Neutral', tacticalRange: 1, tacticalAreaShape: 'Single', requiresLineOfSight: true,
  cooldown: 0, isUltimate: false, legalTargetIds: ['e1'],
};
const surge: CombatantSkillRuntimeDto = {
  ...attack, key: 'surge', displayName: 'Élan', category: 'Magic', effectiveManaCost: 6, legalTargetIds: ['e1', 'e2'],
};
const potion: CombatUsableItemDto = {
  itemId: 'vial', definitionKey: 'restore', displayName: 'Fiole', effectType: 'Heal', effectAmount: 4, quantity: 1,
  targetingType: 'DefeatedAlly', tacticalRange: 1, tacticalAreaShape: 'Single', requiresLineOfSight: false,
  legalTargetIds: ['ally2'],
};

function unit(id: string, side: 'Player' | 'Enemy', rank: NonNullable<TacticalCombatantRuntimeDto['rank']>, slot: number, x: number, hp = 10): TacticalCombatantRuntimeDto {
  return {
    combatant: {
      id, sourceKey: id, displayName: id, archetype: 'fixture', side,
      maxVitality: 10, currentVitality: hp, status: hp > 0 ? 'Active' : 'Defeated',
      guard: 0, mana: 2, maxMana: 4, charge: 0, naturalEmotionalRegister: 'Neutral',
      effectiveAttackRegister: 'Neutral', incomingAffinities: [], skills: id === 'ally1' ? [attack, surge] : [],
    },
    rank, slot, x, y: slot, hasMoved: false, hasActed: false, movementBudget: 0,
    facing: side === 'Player' ? 'East' : 'West', skillCooldowns: {},
  };
}
function state(status: TacticalCombatRuntimeDto['status'] = 'Active'): TacticalCombatRuntimeDto {
  return {
    id: 'fight', mode: 'side', status, activeCombatantId: status === 'Active' ? 'ally1' : null,
    roundNumber: 1, initiativeOrder: ['ally1', 'e1', 'ally2', 'e2'],
    battlefield: { width: 7, height: 4, elevation: [], walkable: [], floor: [] },
    allies: [unit('ally1', 'Player', 'back', 0, 1), unit('ally2', 'Player', 'middle', 1, 2, 0)],
    enemies: [unit('e1', 'Enemy', 'front', 0, 4), unit('e2', 'Enemy', 'back', 1, 6)],
    escape: { x: 0, y: 0 }, usableBattleItems: [potion], usedOnceSkillKeys: [],
    riskTier: 'Tendu',
  };
}
const response = (combat: TacticalCombatRuntimeDto, events: TacticalCombatEventDto[] = []): TacticalCombatResponse =>
  ({ run: {}, combat, logEntries: [], events });
const event = (changes: Partial<TacticalCombatEventDto>): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'e1', actorName: 'e1', path: [],
  skillKey: 'claw', skillName: 'Griffe', targetX: 1, targetY: 0, impacts: [], telegraphCells: null, ...changes,
});

describe('adaptateur du combat de profil en jeu', () => {
  let scope: ReturnType<typeof effectScope>;

  beforeEach(() => {
    setActivePinia(createPinia());
    scope = effectScope();
  });
  afterEach(() => {
    scope.stop();
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it('uses the server target list, resource costs and KO revive targets', () => {
    const commands = liveCommands(state());
    expect(commands.find(c => c.key === 'skill:strike')).toMatchObject({
      targetIds: ['e1'], unavailableTargetIds: ['e2'], needsTarget: true,
    });
    expect(commands.find(c => c.key === 'skill:surge')).toMatchObject({
      targetIds: ['e1', 'e2'], requiresVitalityConfirmation: true, vitalitySacrifice: 8,
    });
    expect(commands.find(c => c.key === 'item:vial')).toMatchObject({ targetIds: ['ally2'] });
  });

  it('passes through server targeting estimates without replacing the real impact', () => {
    const snapshot = state();
    const targetPreviews = [{ targetId: 'e1', kind: 'Damage' as const, amount: 3, guardAbsorbed: 2 }];
    const healingPreviews = [{ targetId: 'ally2', kind: 'Heal' as const, amount: 4 }];
    snapshot.allies[0]!.combatant.skills = [{ ...attack, targetPreviews }];
    snapshot.usableBattleItems = [{ ...potion, targetPreviews: healingPreviews }];
    expect(liveCommands(snapshot).find(command => command.key === 'skill:strike')?.targetPreviews).toBe(targetPreviews);
    expect(liveCommands(snapshot).find(command => command.key === 'item:vial')?.targetPreviews).toBe(healingPreviews);
  });

  it('submits the real actor and chosen rank, never a prototype outcome', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    const after = { ...before, allies: [{ ...before.allies[0]!, rank: 'front' as const }, before.allies[1]!] };
    const handler = vi.spyOn(combatApi, 'moveTacticalRank').mockResolvedValue(response(after));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('move', 'back');
    expect(handler).not.toHaveBeenCalled();
    await ui.apply('move', 'front');
    expect(handler).toHaveBeenCalledWith('run', 'front', 'ally1');
    expect(ui.battle.value.fighters[0]).toMatchObject({ id: 'ally1', hp: 10, rank: 'front', slot: 0 });
  });

  it('never sends illegal targets or confirms a sacrifice implicitly', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    const skill = vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(before));
    const item = vi.spyOn(combatApi, 'useTacticalItem').mockResolvedValue(response(before));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('skill:strike', 'e2');
    await ui.apply('skill:surge', 'e2');
    expect(skill).not.toHaveBeenCalled();
    await ui.apply('skill:surge', 'e2', true);
    expect(skill).toHaveBeenCalledWith('run', 'surge', 6, 1, true, 'ally1');
    await ui.apply('item:vial', 'ally2');
    expect(item).toHaveBeenCalledWith('run', 'vial', 2, 1, 'ally2', 'ally1');
  });

  it('replays the announced server attack and only then exposes defeat', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const after = state('Failed');
    after.allies[0] = unit('ally1', 'Player', 'back', 0, 1, 0);
    const skill = event({ impacts: [{ combatantId: 'ally1', x: 1, y: 0, vitalityDelta: 10, defeated: true, missed: false }] });
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [skill]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('pass');
    expect(ui.terminal.value).toBeNull();
    expect(ui.battle.value.fighters[0]!.hp).toBe(10);
    expect(ui.enemyPreview.value).toMatchObject({
      actorId: 'e1', label: 'Griffe', phase: 'menu', category: 'Compétences',
    });
    await vi.advanceTimersByTimeAsync(600);
    expect(ui.enemyPreview.value).toMatchObject({ phase: 'browse', options: ['Griffe'], cursor: 0 });
    await vi.advanceTimersByTimeAsync(650);
    expect(ui.enemyPreview.value).toMatchObject({ phase: 'locked', targetId: 'ally1' });
    await vi.advanceTimersByTimeAsync(900);
    expect(ui.enemyPreview.value?.phase).toBe('cast');
    await vi.advanceTimersByTimeAsync(259);
    expect(ui.battle.value.fighters[0]!.hp).toBe(10);
    expect(ui.impactFeedback.value).toBeNull();
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.enemyPreview.value?.phase).toBe('impact');
    expect(ui.battle.value.fighters[0]!.hp).toBe(0);
    expect(ui.terminal.value).toBeNull();
    expect(ui.impactFeedback.value?.targets).toEqual([{ targetId: 'ally1', labels: [{ kind: 'damage', text: '−10 PV' }] }]);
    await vi.advanceTimersByTimeAsync(1400);
    expect(ui.terminal.value).toBe('Failed');
    expect(ui.battle.value.outcome).toBe('defeat');
    expect(ui.battle.value.fighters[0]!.hp).toBe(0);
  });

  it('casts map-wide and self skills at the actor without arming a false single target', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    const hero = before.allies[0]!;
    hero.combatant.skills = [
      { ...attack, key: 'map', tacticalAreaShape: 'Map', targetingType: 'AllEnemies', legalTargetIds: ['ally1'] },
      { ...attack, key: 'self', skillType: 'Guard', targetingType: 'Self', legalTargetIds: ['ally1'] },
    ];
    const skill = vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(before));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    expect(ui.commands.value.find(c => c.key === 'skill:map')).toMatchObject({
      needsTarget: false, unavailableTargetIds: [],
    });
    await ui.apply('skill:map');
    await ui.apply('skill:self');
    expect(skill.mock.calls).toEqual([
      ['run', 'map', 1, 0, false, 'ally1'], ['run', 'self', 1, 0, false, 'ally1'],
    ]);
  });

  it('replays consecutive opening actions using the announced center rather than a collateral impact', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    const target = saved.allies[0]!;
    const enemy = saved.enemies[1]!;
    target.combatant.currentVitality = 6;
    enemy.x = 5;
    enemy.rank = 'middle';
    store.setCombat(saved);
    const events = [
      event({ kind: 'Move', actorId: 'e2', path: [{x: 6, y: 1}, {x: 5, y: 1}], rank: 'middle' }),
      event({ impacts: [
        { combatantId: 'e1', x: 4, y: 0, vitalityDelta: 0, defeated: false, missed: false },
        { combatantId: 'ally1', x: 1, y: 0, vitalityDelta: 4, defeated: false, missed: false },
      ] }),
    ];
    await store.playOpening(events, saved);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', label: 'Se déplace : Milieu', phase: 'locked' });
    expect(ui.battle.value.fighters.find(f => f.id === 'e2')?.rank).toBe('back');
    expect(ui.battle.value.fighters.find(f => f.id === 'ally1')?.hp).toBe(10);
    await vi.advanceTimersByTimeAsync(900 + 260 + 480);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'menu' });
    await vi.advanceTimersByTimeAsync(600 + 650);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', label: 'Griffe', targetId: 'ally1', phase: 'locked' });
    expect(ui.battle.value.fighters.find(f => f.id === 'e2')?.rank).toBe('middle');
    await vi.advanceTimersByTimeAsync(900 + 260);
    expect(ui.battle.value.fighters.find(f => f.id === 'ally1')?.hp).toBe(6);
    expect(ui.busy.value).toBe(true);
    await vi.advanceTimersByTimeAsync(1400);
    expect(ui.busy.value).toBe(false);
  });

  it('browses only real enemy options and retains the deliberate choice without motion', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    const hit = event({ options: ['Griffe', 'Rugissement', 'Morsure', 'Rugissement'] });
    store.setCombat(saved);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await store.playOpening([hit], saved);
    await nextTick();
    expect(ui.enemyPreview.value?.phase).toBe('menu');
    await vi.advanceTimersByTimeAsync(600);
    expect(ui.enemyPreview.value).toMatchObject({
      options: ['Rugissement', 'Morsure', 'Griffe'], cursor: 0, phase: 'browse',
    });
    expect(ui.enemyPreview.value?.targetId).toBeUndefined();
    await vi.advanceTimersByTimeAsync(650);
    expect(ui.enemyPreview.value).toMatchObject({ cursor: 1, phase: 'browse' });
    await vi.advanceTimersByTimeAsync(650);
    expect(ui.enemyPreview.value).toMatchObject({ cursor: 2, phase: 'browse' });
    await vi.advanceTimersByTimeAsync(650);
    expect(ui.enemyPreview.value).toMatchObject({ cursor: 2, phase: 'locked', targetId: 'ally1' });
    scope.stop();
    scope = effectScope();
    const still = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    expect(still.enemyPreview.value?.phase).toBe('menu');
    await vi.advanceTimersByTimeAsync(600);
    expect(still.enemyPreview.value).toMatchObject({ cursor: 2, phase: 'browse' });
    await vi.advanceTimersByTimeAsync(650);
    expect(still.enemyPreview.value).toMatchObject({ cursor: 2, phase: 'locked' });
    await vi.advanceTimersByTimeAsync(900);
    expect(still.enemyPreview.value?.phase).toBe('cast');
    await vi.advanceTimersByTimeAsync(260 + 480);
    expect(still.enemyPreview.value).toBeNull();
  });

  it.each([true, false])('plays two enemies as separate cast → impact beats (motion %s)', async (motion) => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const after = state();
    after.allies[0]!.combatant.currentVitality = 5;
    const hit = (actorId: string, skillName: string, lost: number) => event({
      actorId, skillName,
      impacts: [{ combatantId: 'ally1', x: 1, y: 0, vitalityDelta: lost, defeated: false, missed: false }],
    });
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [
      hit('e1', 'Griffe', 2), hit('e2', 'Crocs', 3),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    await ui.apply('pass');
    const hp = () => ui.battle.value.fighters.find(unit => unit.id === 'ally1')?.hp;

    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'menu' });
    await vi.advanceTimersByTimeAsync(600 + 650 + 900);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'cast' });
    expect(hp()).toBe(10);
    expect(ui.impactFeedback.value).toBeNull();
    const cast = ui.battle.value.last;
    expect(cast).toMatchObject({ actor: 'e1', target: 'ally1', action: 'enemy' });
    await vi.advanceTimersByTimeAsync(260);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'impact' });
    expect(ui.battle.value.last).toBe(cast);
    expect(hp()).toBe(8);
    expect(ui.impactFeedback.value?.targets[0]?.labels[0]?.text).toBe('−2 PV');

    await vi.advanceTimersByTimeAsync(1399);
    expect(ui.enemyPreview.value?.actorId).toBe('e1');
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.enemyPreview.value).toBeNull();
    await vi.advanceTimersByTimeAsync(160);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'menu' });
    await vi.advanceTimersByTimeAsync(600 + 650 + 900);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'cast' });
    expect(hp()).toBe(8);
    await vi.advanceTimersByTimeAsync(260);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'impact' });
    expect(ui.impactFeedback.value?.targets[0]?.labels[0]?.text).toBe('−3 PV');
    expect(hp()).toBe(5);
    await vi.advanceTimersByTimeAsync(1400);
    expect(ui.busy.value).toBe(false);
  });

  it.each([true, false])('keeps the Sentinel immunity separate from the Carrier’s 12 HP hit (motion %s)', async (motion) => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const after = state();
    for (const [snapshot, hp] of [[before, 30], [after, 18]] as const) {
      snapshot.allies[0]!.combatant.maxVitality = 30;
      snapshot.allies[0]!.combatant.currentVitality = hp;
      snapshot.enemies[0]!.combatant.displayName = 'Sentinelle du Seuil';
      snapshot.enemies[1]!.combatant.displayName = 'Porteur de Plateau';
    }
    const target = { combatantId: 'ally1', x: 1, y: 0, defeated: false, missed: false };
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [
      event({ actorName: 'Sentinelle du Seuil', skillName: 'Injonction du seuil',
        impacts: [{ ...target, vitalityDelta: 0, effectiveness: 'Immune' }] }),
      event({ actorId: 'e2', actorName: 'Porteur de Plateau', skillName: 'Coup de plateau',
        impacts: [{ ...target, vitalityDelta: 12 }] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    await ui.apply('pass');
    const hp = () => ui.battle.value.fighters.find(unit => unit.id === 'ally1')?.hp;
    const feedback = () => ui.impactFeedback.value?.targets[0]?.labels.map(label => label.text);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'menu' });
    await vi.advanceTimersByTimeAsync(599);
    expect(ui.enemyPreview.value?.phase).toBe('menu');
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.enemyPreview.value?.phase).toBe('browse');
    await vi.advanceTimersByTimeAsync(649);
    expect(ui.enemyPreview.value?.phase).toBe('browse');
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.enemyPreview.value?.phase).toBe('locked');
    await vi.advanceTimersByTimeAsync(899);
    expect(ui.enemyPreview.value?.phase).toBe('locked');
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.enemyPreview.value?.phase).toBe('cast');
    await vi.advanceTimersByTimeAsync(260);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'impact' });
    expect(feedback()).toEqual(['Immunisé']);
    expect(ui.impactFeedback.value).toMatchObject({ actorId: 'e1', label: 'Injonction du seuil' });
    expect(hp()).toBe(30);
    await vi.advanceTimersByTimeAsync(1399);
    expect(feedback()).toEqual(['Immunisé']);
    await vi.advanceTimersByTimeAsync(1);
    expect(feedback()).toBeUndefined();
    expect(ui.enemyPreview.value).toBeNull();
    await vi.advanceTimersByTimeAsync(160);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'menu' });
    await vi.advanceTimersByTimeAsync(600 + 650 + 900 + 259);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'cast' });
    expect(feedback()).toBeUndefined();
    expect(hp()).toBe(30);
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'impact' });
    expect(feedback()).toEqual(['−12 PV']);
    expect(ui.impactFeedback.value).toMatchObject({ actorId: 'e2', label: 'Coup de plateau' });
    expect(hp()).toBe(18);
    await vi.advanceTimersByTimeAsync(1399);
    expect(feedback()).toEqual(['−12 PV']);
    await vi.advanceTimersByTimeAsync(1);
    expect(feedback()).toBeUndefined();
    expect(ui.busy.value).toBe(false);
  });

  it('shows authoritative impacts on every affected unit without animations, including guard, misses and immunities', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const after = state();
    after.enemies[0]!.combatant.currentVitality = 6;
    after.allies[1] = unit('ally2', 'Player', 'middle', 1, 2, 4);
    const impacts = [
      { combatantId: 'e1', x: 4, y: 0, vitalityDelta: 4, defeated: false, missed: false, guardAbsorbed: 3 },
      { combatantId: 'e2', x: 6, y: 1, vitalityDelta: 0, defeated: false, missed: true, guardGranted: 8 },
      { combatantId: 'ally2', x: 2, y: 1, vitalityDelta: -4, defeated: false, missed: false,
        appliedEffects: [{ key: 'poison', name: 'Tasse retournée', kind: 'DamageOverTime' }] },
      { combatantId: 'ally1', x: 1, y: 0, vitalityDelta: 0, defeated: false, missed: false, effectiveness: 'Immune' as const },
    ];
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'strike', skillName: 'Frappe', targetX: 4, targetY: 0, impacts }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.poseCue.value).toMatchObject({ actor: 'ally1', target: 'e1', action: 'strike' });
    expect(ui.battle.value.fighters.find(unit => unit.id === 'e1')?.hp).toBe(10);
    expect(ui.impactFeedback.value).toBeNull();
    await vi.advanceTimersByTimeAsync(260);
    expect(ui.impactFeedback.value?.targets).toEqual([
      { targetId: 'e1', labels: [{ kind: 'damage', text: '−4 PV' }, { kind: 'guard', text: '3 absorbés' }] },
      { targetId: 'e2', labels: [{ kind: 'guard', text: '+8 garde' }, { kind: 'miss', text: 'Raté' }] },
      { targetId: 'ally2', labels: [{ kind: 'heal', text: '+4 PV' }, { kind: 'status', text: 'Dégâts sur la durée' }] },
      { targetId: 'ally1', labels: [{ kind: 'immune', text: 'Immunisé' }] },
    ]);
    await vi.advanceTimersByTimeAsync(1399);
    expect(ui.impactFeedback.value).not.toBeNull();
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.battle.value.last?.message).toContain('e1 : −4 PV, 3 absorbés');
    expect(ui.battle.value.last?.message).toContain('ally2 : +4 PV');
    expect(ui.busy.value).toBe(false);
  });

  it('restores tactical initiative and rank after reload without an invented active enemy', async () => {
    const store = useTacticalCombatStore();
    const saved = state();
    saved.activeCombatantId = 'ally2';
    saved.allies[1] = unit('ally2', 'Player', 'middle', 1, 2, 7);
    store.setCombat(saved);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    const restored = ui.battle.value;
    expect(restored.fighters[restored.cursor]).toMatchObject({ id: 'ally2', slot: 1, rank: 'middle', hp: 7 });
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.busy.value).toBe(false);
    store.clearCombat();
    await nextTick();
    expect(ui.battle.value.fighters).toHaveLength(0);
  });
});
