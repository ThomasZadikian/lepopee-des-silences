import { effectScope, nextTick, ref, watch } from 'vue';
import { createPinia, setActivePinia } from 'pinia';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { HttpError } from '../../shared/api/httpClient';
import { combatApi } from '../combat/api/combatApi';
import { useTacticalCombatStore } from '../combat/stores/useTacticalCombatStore';
import type {
  CombatUsableItemDto,
  CombatantSkillRuntimeDto,
  CombatantStatusEffectDto,
  TacticalCombatantRuntimeDto,
  TacticalCombatEventDto,
  TacticalCombatResponse,
  TacticalCombatRuntimeDto,
} from '../combat/types/combatContracts';
import { liveCommands, multiTargetReadMs, openingSnapshot, settleEvent, useLiveSideBattle } from './liveBattle';
import { combatHudLeadMs, combatHudTailMs } from './combatHudTiming';
import { commandVitalityCost } from './targetPreview';
import { faceoffDuration, rarityDuration } from './battleEntrance';
import { impactTalentEffects, talentStageImpactHold, talentStageLead } from './talentStageEffects';
import { actionDuration, castLeadMs, defeatDuration, motionContactMs, motionDuration, motionTiming } from './poses';

const attack: CombatantSkillRuntimeDto = {
  key: 'strike', displayName: 'Frappe', skillType: 'Damage', targetingType: 'SingleEnemy',
  effectType: 'Damage', manaCost: 0, chargeCost: 0, basePower: 5, tags: [], category: 'Physical',
  emotionalRegister: 'Neutral', tacticalAreaShape: 'Single',
  cooldown: 0, isUltimate: false, legalTargetIds: ['e1'],
};
const surge: CombatantSkillRuntimeDto = {
  ...attack, key: 'surge', displayName: 'Élan', category: 'Magic', effectiveManaCost: 6, legalTargetIds: ['e1', 'e2'],
};
const potion: CombatUsableItemDto = {
  itemId: 'vial', definitionKey: 'restore', displayName: 'Fiole', effectType: 'Heal', effectAmount: 4, quantity: 1,
  targetingType: 'DefeatedAlly', tacticalAreaShape: 'Single',
  legalTargetIds: ['ally2'],
};

function unit(id: string, side: 'Player' | 'Enemy', rank: NonNullable<TacticalCombatantRuntimeDto['rank']>, slot: number, hp = 10): TacticalCombatantRuntimeDto {
  return {
    combatant: {
      id, sourceKey: id, displayName: id, archetype: 'fixture', side,
      maxVitality: 10, currentVitality: hp, status: hp > 0 ? 'Active' : 'Defeated',
      guard: 0, mana: 2, maxMana: 4, charge: 0, naturalEmotionalRegister: 'Neutral',
      effectiveAttackRegister: 'Neutral', incomingAffinities: [], skills: id === 'ally1' ? [attack, surge] : [],
    },
    rank, slot, hasActed: false, skillCooldowns: {},
  };
}
function state(status: TacticalCombatRuntimeDto['status'] = 'Active'): TacticalCombatRuntimeDto {
  return {
    id: 'fight', status, activeCombatantId: status === 'Active' ? 'ally1' : null,
    roundNumber: 1, initiativeOrder: ['ally1', 'e1', 'ally2', 'e2'],
    allies: [unit('ally1', 'Player', 'back', 0), unit('ally2', 'Player', 'middle', 1, 0)],
    enemies: [unit('e1', 'Enemy', 'front', 0), unit('e2', 'Enemy', 'back', 1)],
    canFlee: true, usableBattleItems: [potion], usedOnceSkillKeys: [],
  };
}
const response = (combat: TacticalCombatRuntimeDto, events: TacticalCombatEventDto[] = []): TacticalCombatResponse =>
  ({ run: {}, combat, logEntries: [], events });
const event = (changes: Partial<TacticalCombatEventDto>): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'e1', actorName: 'e1',
  skillKey: 'claw', skillName: 'Griffe', targetId: 'ally1', impacts: [], ...changes,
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

  it.each([true, false])('keeps Hall candles lit until the Veilleur’s recorded impact is displayed (motion=%s)', async (motion) => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = { ...state(), hallSconcesExtinguished: false };
    const after = { ...before, hallSconcesExtinguished: true };
    const hit = (combatantId: string) => ({ combatantId, vitalityDelta: 1, defeated: false });
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [
      event({ skillName: 'Auparavant', impacts: [hit('ally1')] }),
      event({ actorId: 'ally1', targetId: 'e2', automatic: true, skillName: 'Ricochet',
        impacts: [hit('e2'), hit('e1')], hallSconcesExtinguishedBy: 'e1' }),
      event({ skillName: 'Après', impacts: [hit('ally1')] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    const states: Array<[string, boolean | null | undefined]> = [];
    scope.run(() => watch(ui.impactFeedback, feedback => {
      if (feedback) states.push([feedback.targets[0]!.targetId, ui.hallSconcesExtinguished.value]);
    }));
    await ui.apply('pass');
    expect(store.combat?.hallSconcesExtinguished).toBe(true);
    expect(ui.hallSconcesExtinguished.value).toBe(false);
    await vi.runAllTimersAsync();
    expect(states).toEqual([['ally1', false], ['e2', false], ['e1', true], ['ally1', true]]);
    expect(ui.hallSconcesExtinguished.value).toBe(true);
  });

  it.each([true, false])('waits for the Hall duel dialogue before showing the final wave (motion=%s)', async (motion) => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const initial = state();
    initial.enemies[0]!.combatant.sourceDefinitionKey = 'canon.enemy.himlit.weakened';
    initial.enemies[0]!.combatant.displayName = 'Him’Lit';
    initial.allies[0]!.combatant.maxVitality = initial.allies[0]!.combatant.currentVitality = 100;
    const final = {
      ...initial, status: 'ScriptedDefeat' as const, activeCombatantId: null,
      allies: initial.allies.map((ally, index) => index ? ally
        : { ...ally, rank: 'front' as const, combatant: { ...ally.combatant, currentVitality: 1 } }),
    };
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(final, [
      event({ kind: 'HimlitAnalysisObscured', targetId: null }),
      event({ kind: 'HimlitRewriteStart', targetId: null }),
      event({ kind: 'HimlitRewriteDistortion', impacts: [{ combatantId: 'ally1', vitalityDelta: 90, defeated: false }],
        rankChanges: [{ combatantId: 'ally1', previousRank: 'back', rank: 'front' }] }),
      event({ kind: 'HimlitRewriteDialogue', targetId: null }),
      event({ kind: 'HimlitRewriteWave', impacts: [{ combatantId: 'ally1', vitalityDelta: 9, defeated: false }] }),
      event({ kind: 'HimlitRewriteComplete', targetId: null }),
    ]));
    store.setCombat(initial);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    await ui.apply('pass');
    expect(ui.battleDialogue.value?.line.text).toBe('Je suis au delà de votre compréhension');
    ui.continueDialogue(ui.battleDialogue.value!);
    await vi.runAllTimersAsync();
    expect(ui.battleDialogue.value?.line.text).toBe('PLACEHOLDER');
    const hero = () => ui.battle.value.fighters.find(fighter => fighter.id === 'ally1');
    expect(hero()).toMatchObject({ hp: 10, rank: 'front' });
    expect(ui.terminal.value).toBeNull();
    expect(ui.rewriteEffect.value).toBeNull();
    ui.continueDialogue(ui.battleDialogue.value!);
    await vi.runAllTimersAsync();
    expect(ui.terminal.value).toBe('ScriptedDefeat');
    expect(hero()).toMatchObject({ hp: 1, rank: 'front' });
    expect(ui.battleDialogue.value).toBeNull();
    store.setCombat(final);
    await nextTick();
    expect(ui.terminal.value).toBe('ScriptedDefeat');
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.himlitDuelPose?.phase).toBe('cross');
    expect(ui.battleDialogue.value).toBeNull();
  });

  it('rewinds the lighting in an opening batch with a cue, but preserves an already-dark resumed encounter', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = { ...state(), hallSconcesExtinguished: true };
    store.setCombat(saved);
    store.playOpening([event({ actorId: 'ally1', targetId: 'e1', hallSconcesExtinguishedBy: 'e1',
      impacts: [{ combatantId: 'e1', vitalityDelta: 1, defeated: false }] })], saved);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    expect(ui.presenting.value).toBe(true);
    expect(ui.hallSconcesExtinguished.value).toBe(false);
    await vi.runAllTimersAsync();
    expect(ui.hallSconcesExtinguished.value).toBe(true);

    store.setCombat(saved);
    await nextTick();
    expect(ui.presenting.value).toBe(false);
    expect(ui.hallSconcesExtinguished.value).toBe(true);
  });

  it('holds input and enemy playback during their turn cards, but not for automatic reactions', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const initial = state();
    const after = { ...state(), roundNumber: 2 };
    const acted = vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [
      event({ kind: 'Turn', skillName: null, targetId: null }),
      event({ actorId: 'e2', automatic: true, skillName: 'Réaction' }),
      event({ actorId: 'e1' }),
    ]));
    store.setCombat(initial);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true, true))!;
    expect(ui.turnPresentation.value?.id).toBe('ally1');
    await ui.apply('pass');
    expect(acted).not.toHaveBeenCalled();
    ui.skipTurnPresentation();
    await ui.apply('pass');
    await nextTick();
    expect(ui.turnPresentation.value?.id).toBe('e1');
    expect(ui.journal.value).toHaveLength(1); // player's pass only
    expect(ui.enemyPreview.value).toBeNull();
    await vi.advanceTimersByTimeAsync(1999);
    expect(ui.turnPresentation.value?.id).toBe('e1');
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.turnPresentation.value).toBeNull();
    await vi.advanceTimersByTimeAsync(12_000);
    expect(ui.journal.value.map(entry => entry.action)).toContain('Réaction');
    expect(ui.turnPresentation.value).toBeNull();
    expect(ui.busy.value).toBe(false);
  });

  it('shows full cards on repeated turns without announcing automatic actions as turns', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const initial = state();
    const after = { ...state(), roundNumber: 2, enemies: [...state().enemies, unit('reinforcement', 'Enemy', 'middle', 2)] };
    const acted = vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [
      event({ kind: 'Turn', skillName: null, targetId: null }),
      event({ actorId: 'e1', automatic: true, spawnedId: 'reinforcement' }),
      event({ kind: 'Turn', actorId: 'e1', skillName: null, targetId: null }),
      event({ actorId: 'e1', automatic: true }),
      event({ kind: 'Turn', actorId: 'reinforcement', skillName: null, targetId: null }),
    ]));
    store.setCombat(initial);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true, true))!;
    const seen: string[] = [];
    scope.run(() => {
      watch(ui.turnPresentation, unit => { if (unit) seen.push(unit.id); }, { immediate: true });
    });
    ui.skipTurnPresentation();
    await ui.apply('pass');
    await vi.advanceTimersByTimeAsync(16_000);
    expect(seen).toEqual(['ally1', 'e1', 'e1', 'reinforcement', 'ally1']);
    expect(ui.turnPresentation.value).toBeNull();
    expect(ui.busy.value).toBe(false);
    await ui.apply('pass');
    expect(acted).toHaveBeenCalledTimes(2);
  });

  it('keeps the portrait at the current turn even when resuming later in the fight', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    store.setCombat({ ...state(), roundNumber: 3 });
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true, true))!;
    expect(ui.turnPresentation.value?.id).toBe('ally1');
    expect(ui.busy.value).toBe(true);
    ui.skipTurnPresentation();
    await nextTick();
    expect(ui.turnPresentation.value).toBeNull();
    expect(ui.busy.value).toBe(false);
  });

  it('offers the universal Attaque without a spell and follows only server-provided legal targets', async () => {
    const snapshot = state();
    const hero = snapshot.allies[0]!;
    hero.combatant.skills = [{ ...attack, key: 'skill.basic.strike' }];
    hero.basicAttack = { damage: 12, legalTargetIds: ['e1'], targetPreviews: [
      { targetId: 'e1', kind: 'Damage', amount: 8, guardAbsorbed: 4 },
    ] };
    const command = liveCommands(snapshot).find(candidate => candidate.key === 'action.basic.attack');
    expect(command).toMatchObject({ label: 'Attaque', disabled: false, targetIds: ['e1'], unavailableTargetIds: ['e2'] });
    expect(command?.description).toContain('12 dégâts bruts');
    expect(command?.targetPreviews).toBe(hero.basicAttack.targetPreviews);
    expect(liveCommands(snapshot)).not.toContainEqual(expect.objectContaining({ key: 'skill:skill.basic.strike' }));

    const api = vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(snapshot));
    useTacticalCombatStore().setCombat(snapshot);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('action.basic.attack', 'e2');
    expect(api).not.toHaveBeenCalled();
    await ui.apply('action.basic.attack', 'e1');
    expect(api).toHaveBeenCalledWith('run', 'action.basic.attack', 'e1', false, 'ally1');
  });

  it('offers the Butler’s tea as one action for every living ally without a target prompt', () => {
    const snapshot = state();
    snapshot.usableBattleItems = [{
      ...potion, itemId: 'tea', definitionKey: 'item.hall.butler-tea', displayName: 'Reste de thé',
      effectType: 'HealAndManaRestorePercent', effectAmount: 35, targetingType: 'AllAllies',
      tacticalAreaShape: 'Map', legalTargetIds: ['ally1'],
    }];
    const tea = liveCommands(snapshot).find(command => command.key === 'item:tea');
    expect(tea).toMatchObject({ needsTarget: false, disabled: false, targetIds: ['ally1'] });
    expect(tea?.description).toContain('35 % des PV et du mana max de chaque allié vivant');
  });

  it('describes native magical Attaque with its server-provided damage channel', () => {
    const snapshot = state();
    snapshot.allies[0]!.basicAttack = { damage: 31, category: 'Magic', legalTargetIds: ['e1'] };
    const command = liveCommands(snapshot).find(candidate => candidate.key === 'action.basic.attack');
    expect(command?.description).toContain('31 dégâts bruts. Attaque magique gratuite');
    expect(command?.description).not.toContain('physique');
  });

  it('offers native Garde at zero mana, with no picker and no duplicate learned version', async () => {
    const snapshot = state();
    const hero = snapshot.allies[0]!;
    hero.combatant.mana = 0;
    hero.basicGuard = {
      ...attack, key: 'action.basic.guard', displayName: 'Garde', skillType: 'Guard', effectType: 'Guard',
      targetingType: 'Self', effectiveManaCost: 0, legalTargetIds: ['ally1'],
    };
    hero.combatant.skills = [{ ...hero.basicGuard, key: 'skill.basic.guard' }];
    const guards = liveCommands(snapshot).filter(command => command.label === 'Garde');
    expect(guards).toHaveLength(1);
    expect(guards[0]).toMatchObject({
      key: 'skill:action.basic.guard', needsTarget: false, manaCost: 0, disabled: false,
      requiresVitalityConfirmation: false, targetIds: ['ally1'],
    });

    const api = vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(snapshot));
    useTacticalCombatStore().setCombat(snapshot);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('skill:action.basic.guard');
    expect(api).toHaveBeenCalledWith('run', 'action.basic.guard', 'ally1', false, 'ally1');
  });

  it('publishes the two legal sides of Compassion and grays out enemies beyond its actual range', async () => {
    const snapshot = state();
    snapshot.allies[0]!.combatant.skills = [{
      ...attack, key: 'skill.mane.compassion', displayName: 'Compassion', targetingType: 'AllyOrEnemy',
      legalTargetIds: ['ally1', 'e1'],
      targetPreviews: [{ targetId: 'ally1', kind: 'Heal', amount: 2 },
        { targetId: 'e1', kind: 'Damage', amount: 3 }],
    }];
    const command = liveCommands(snapshot).find(candidate => candidate.key === 'skill:skill.mane.compassion');
    expect(command).toMatchObject({
      needsTarget: true, targetIds: ['ally1', 'e1'], unavailableTargetIds: ['e2'],
      targetPreviews: [{ targetId: 'ally1', kind: 'Heal', amount: 2 },
        { targetId: 'e1', kind: 'Damage', amount: 3 }],
    });
    const api = vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(snapshot));
    useTacticalCombatStore().setCombat(snapshot);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('skill:skill.mane.compassion', 'e2');
    expect(api).not.toHaveBeenCalled();
    await ui.apply('skill:skill.mane.compassion', 'ally1');
    expect(api).toHaveBeenCalledWith('run', 'skill.mane.compassion', 'ally1', false, 'ally1');
  });

  it('keeps the Mannequin’s full learned repertoire on the frame before any enemy choice', () => {
    const snapshot = state();
    const dummy = snapshot.enemies[0]!.combatant;
    dummy.enemyTalents = { level: 7, branchName: 'Déni', branchRank: 5, branchSize: 5, talents: [] };
    dummy.skills = [
      { ...attack, key: 'dummy.spring', displayName: 'Sursaut mécanique', isUltimate: true },
      { ...attack, key: 'dummy.strike', displayName: 'Frappe de bois' },
      { ...attack, key: 'dummy.brace', displayName: 'Arc-bouté' },
    ];
    snapshot.enemies[1]!.combatant.skills = [surge];
    const frame = openingSnapshot({ before: snapshot, after: snapshot, events: [] });
    expect(frame.fighters.find(fighter => fighter.id === 'e1')?.enemyTalentSkillNames)
      .toEqual(['Frappe de bois', 'Arc-bouté', 'Sursaut mécanique']);
    expect(frame.fighters.find(fighter => fighter.id === 'e2')?.enemyTalentSkillNames).toBeUndefined();
  });

  it('introduces the reinforcement only at the summon beat and rewinds later quake damage', () => {
    const after = state();
    after.enemies.push(unit('reinforcement', 'Enemy', 'front', 2, 8));
    const summon = event({ targetId: 'reinforcement', spawnedId: 'reinforcement', automatic: true });
    const quake = event({ visual: 'quake', impacts: [{ combatantId: 'reinforcement', vitalityDelta: 2, defeated: false }] });
    const before = openingSnapshot({ before: null, after, events: [summon, quake] });
    expect(before.fighters.some(fighter => fighter.id === 'reinforcement')).toBe(false);
    const summoned = settleEvent(before, summon, after, [quake]);
    expect(summoned.fighters.find(fighter => fighter.id === 'reinforcement')).toMatchObject({ hp: 10, rank: 'front' });
    expect(settleEvent(summoned, quake, after).fighters.find(fighter => fighter.id === 'reinforcement')?.hp).toBe(8);
  });

  it('keeps the summon announcement visible through the spawn, even with motion disabled', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    before.enemies[0]!.combatant.sourceDefinitionKey = 'developer.enemy.grand-mannequin';
    before.enemies[1] = unit('e2', 'Enemy', 'front', 1, 0);
    const after = { ...before, enemies: [...before.enemies, unit('reinforcement', 'Enemy', 'front', 1)] };
    store.setCombat(before);
    const live = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    store.playOpening([event({ targetId: 'reinforcement', spawnedId: 'reinforcement', automatic: true })], after);
    await nextTick();
    expect(live.presenting.value).toBe(true);
    live.skipPresentation();
    await nextTick();
    expect(live.summonCue.value).toBe('Le mannequin invoque un allié');
    expect(live.battle.value.fighters.some(f => f.id === 'reinforcement')).toBe(false);
    await vi.advanceTimersByTimeAsync(castLeadMs);
    expect(live.battle.value.fighters.some(f => f.id === 'reinforcement')).toBe(true);
    expect(live.summonCue.value).toBe('Le mannequin invoque un allié');
    await vi.runAllTimersAsync();
    expect(live.summonCue.value).toBeNull();
  });

  it.each([true, false])('greets only after the opening and the Majordome’s first turn card (motion=%s)', async (motion) => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    saved.enemies[0]!.combatant.sourceDefinitionKey = 'canon.enemy.majordome';
    saved.enemies[0]!.combatant.displayName = 'Le Majordome';
    saved.enemies[0]!.combatant.rarity = 'Rare';
    const acted = vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(saved, [
      event({ kind: 'Turn', actorId: 'e2' }),
      event({ kind: 'Tick', actorId: 'e1', automatic: true }),
      event({ kind: 'Turn', actorId: 'e1' }),
      event({ kind: 'Skill', actorId: 'e1' }),
      event({ kind: 'Turn', actorId: 'e1' }),
    ]));
    store.setCombat(saved);
    store.playOpening([], saved);

    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion, true))!;
    const seen: Array<[string, boolean, string | undefined, string | undefined]> = [];
    scope.run(() => watch(ui.battleDialogue, speech => {
      if (speech) seen.push([speech.line.text, ui.presenting.value, ui.turnPresentation.value?.id,
        ui.battle.value.fighters[ui.battle.value.cursor]?.id]);
    }, { immediate: true, flush: 'sync' }));

    expect(ui.presenting.value).toBe(true);
    expect(ui.battleDialogue.value).toBeNull();
    await vi.advanceTimersByTimeAsync(faceoffDuration(motion));
    expect(ui.openingPhase.value).toBe('rarity');
    expect(ui.battleDialogue.value).toBeNull();
    await vi.advanceTimersByTimeAsync(rarityDuration(motion, 'rare'));
    expect(ui.presenting.value).toBe(false);
    expect(ui.battleDialogue.value).toBeNull();
    if (motion) expect(ui.turnPresentation.value?.id).toBe('ally1');
    ui.skipTurnPresentation();
    await ui.apply('pass');
    expect(acted).toHaveBeenCalledOnce();
    if (motion) {
      expect(ui.turnPresentation.value?.id).toBe('e2');
      expect(ui.battleDialogue.value).toBeNull();
      await vi.advanceTimersByTimeAsync(2000);
      expect(ui.turnPresentation.value?.id).toBe('e1');
      expect(ui.battleDialogue.value).toBeNull();
    }
    await vi.advanceTimersByTimeAsync(motion ? 2000 : 1);
    expect(ui.battleDialogue.value?.line.text).toBe('Bienvenu chez moi !');
    expect(ui.enemyPreview.value).toBeNull(); // he greets before opening the action menu
    expect(seen).toEqual([['Bienvenu chez moi !', false, undefined, 'e1']]);
    await vi.advanceTimersByTimeAsync(60_000);
    const speech = ui.battleDialogue.value!;
    expect(speech.line.text).toBe('Bienvenu chez moi !');
    expect(ui.busy.value).toBe(true);
    expect(ui.enemyPreview.value).toBeNull();
    await ui.apply('pass');
    expect(acted).toHaveBeenCalledOnce();
    ui.continueDialogue(speech);
    await vi.runAllTimersAsync();
    expect(seen).toHaveLength(1);
    expect(ui.battleDialogue.value).toBeNull();
    expect(ui.busy.value).toBe(false);

    store.setCombat(saved);
    scope.stop();
    scope = effectScope();
    const reopened = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    scope.run(() => watch(reopened.battleDialogue, speech => {
      if (speech) seen.push([speech.line.text, false, undefined, undefined]);
    }, { flush: 'sync' }));
    await reopened.apply('pass');
    await vi.runAllTimersAsync();
    expect(seen).toHaveLength(1);
    expect(reopened.battleDialogue.value).toBeNull();
    expect(reopened.presenting.value).toBe(false);
  });

  it('still queues the welcome after a skipped entrance when the Majordome acts first', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    saved.enemies[0]!.combatant.sourceDefinitionKey = 'canon.enemy.majordome';
    store.setCombat(saved);
    store.playOpening([event({ kind: 'Turn', actorId: 'e1' }), event({ kind: 'Skill', actorId: 'e1' })], saved);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true, true))!;
    ui.skipPresentation();
    await nextTick();
    expect(ui.presenting.value).toBe(false);
    expect(ui.turnPresentation.value?.id).toBe('e1');
    expect(ui.battleDialogue.value).toBeNull();
    ui.skipTurnPresentation();
    await nextTick();
    expect(ui.battleDialogue.value?.line.text).toBe('Bienvenu chez moi !');
    expect(ui.enemyPreview.value).toBeNull();
    ui.continueDialogue(ui.battleDialogue.value!);
    await vi.runAllTimersAsync();
    expect(ui.battleDialogue.value).toBeNull();
  });

  it('only lets the real Majordome announce confirmed reinforcements, once for each cast, echoing the previous line', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    before.enemies[0]!.combatant.sourceDefinitionKey = 'canon.enemy.majordome';
    before.enemies[0]!.combatant.displayName = 'Le Majordome';
    before.enemies[1]!.combatant.displayName = 'Le Majordome'; // name alone is not identity
    const after = { ...before, enemies: [...before.enemies, unit('servant-1', 'Enemy', 'front', 2),
      unit('servant-2', 'Enemy', 'front', 3), unit('servant-3', 'Enemy', 'front', 4),
      unit('impostor-servant', 'Enemy', 'front', 1)] };
    const call = (details: Partial<TacticalCombatEventDto> = {}) => event({ skillKey: 'skill.hall.butler.call', ...details });
    const spawn = (id: string, details: Partial<TacticalCombatEventDto> = {}) =>
      call({ spawnedId: id, targetId: id, automatic: true, ...details });
    const acted = vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [
      call(), // no vacant slot, so no confirmed reinforcement
      event({ kind: 'Turn', actorId: 'e2' }),
      spawn('impostor-servant', { actorId: 'e2' }), // impostor, even with the same skill key
      event({ kind: 'Turn', actorId: 'e1' }),
      call(), spawn('servant-1'), spawn('servant-2'),
      event({ kind: 'Turn', actorId: 'e1' }),
      call(), spawn('servant-3'), spawn('servant-3'),
    ]));
    store.setCombat(before);
    store.playOpening([], before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    const seen: NonNullable<typeof ui.battleDialogue.value>[] = [];
    scope.run(() => watch(ui.battleDialogue, dialogue => { if (dialogue) seen.push(dialogue); }, { immediate: true }));
    await vi.runAllTimersAsync();
    await ui.apply('pass');
    await vi.runAllTimersAsync();
    const greeting = ui.battleDialogue.value!;
    expect(greeting.line.expression).toBe('welcoming');
    ui.continueDialogue(greeting);
    await vi.runAllTimersAsync();
    const firstCall = ui.battleDialogue.value!;
    expect(firstCall.line.expression).toBe('calling');
    expect(ui.battle.value.fighters.map(fighter => fighter.id)).not.toContain('servant-1');
    ui.continueDialogue(greeting); // an obsolete button/ack cannot release another line
    await vi.advanceTimersByTimeAsync(60_000);
    expect(ui.battleDialogue.value).toBe(firstCall);
    expect(ui.battle.value.fighters.map(fighter => fighter.id)).not.toContain('servant-1');
    ui.continueDialogue(firstCall);
    await vi.runAllTimersAsync();
    expect(ui.battle.value.fighters.map(fighter => fighter.id)).toContain('servant-2');
    const secondCall = ui.battleDialogue.value!;
    expect(secondCall.line.expression).toBe('calling');
    ui.continueDialogue(secondCall);
    await vi.runAllTimersAsync();
    expect(acted).toHaveBeenCalledOnce();
    expect(seen.map(dialogue => [dialogue.line.text, dialogue.previous?.text])).toEqual([
      ['Bienvenu chez moi !', undefined],
      ['Venez m’aider, mes amis !', 'Bienvenu chez moi !'],
      ['Venez m’aider, mes amis !', 'Venez m’aider, mes amis !'],
    ]);
    expect(ui.battleDialogue.value).toBeNull();
    expect(ui.busy.value).toBe(false);
  });

  it('cancels a pending line on a run change without resuming obsolete combat effects', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    saved.enemies[0]!.combatant.sourceDefinitionKey = 'canon.enemy.majordome';
    store.setCombat(saved);
    store.playOpening([event({ kind: 'Turn', actorId: 'e1' }), event({ kind: 'Skill', actorId: 'e1' })], saved);
    const run = ref<string | undefined>('run');
    const ui = scope.run(() => useLiveSideBattle(() => run.value, () => false))!;
    await vi.runAllTimersAsync();
    const speech = ui.battleDialogue.value!;
    expect(speech.line.expression).toBe('welcoming');
    run.value = undefined;
    await nextTick();
    ui.continueDialogue(speech);
    await vi.runAllTimersAsync();
    expect(ui.battleDialogue.value).toBeNull();
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.journal.value).toEqual([]);
  });

  it('replays the rear protection aura when ranks change and removes it when the Porteur falls', () => {
    const snapshot = state();
    snapshot.counterGuard = { porteurId: 'ally1', active: false, available: true, rearProtection: true };
    snapshot.allies = [unit('ally1', 'Player', 'front', 0), { ...unit('ally2', 'Player', 'middle', 1), isRearProtected: true }];
    const opening = openingSnapshot({ before: snapshot, after: snapshot, events: [] });
    const allyIsProtected = (frame: typeof opening) => frame.fighters.find(fighter => fighter.id === 'ally2')?.isRearProtected;
    expect(allyIsProtected(opening)).toBe(true);
    const move = event({ kind: 'Move', actorId: 'ally1', previousRank: 'front', rank: 'middle' });
    const sameRank = settleEvent(opening, move, snapshot);
    expect(allyIsProtected(sameRank)).toBe(false);
    const returnToFront = { ...move, previousRank: 'middle' as const, rank: 'front' as const };
    const again = settleEvent(sameRank, returnToFront, snapshot);
    expect(allyIsProtected(again)).toBe(true);
    const ko = event({ targetId: 'ally1', impacts: [{ combatantId: 'ally1', vitalityDelta: 10, defeated: true, missed: false }] });
    expect(allyIsProtected(settleEvent(again, ko, snapshot))).toBe(false);
  });

  it('replays collective protection on the living party independently from rank and retains the native aura after expiration', () => {
    const before = state();
    before.counterGuard = { porteurId: 'ally1', active: false, available: true, rearProtection: true };
    before.allies = [unit('ally1', 'Player', 'middle', 0), unit('ally2', 'Player', 'front', 1),
      { ...unit('ally3', 'Player', 'back', 2), isRearProtected: true }, unit('ally4', 'Player', 'back', 3, 0)];
    const after = { ...before, allies: before.allies.map(u => ({ ...u, isRearProtected: u.combatant.status !== 'Defeated' })) };
    const effect: CombatantStatusEffectDto = {
      key: 'talent.porteur.garde-collective', displayName: 'Protection arrière', kind: 'StatModifier',
      stat: 'IncomingDamageReductionPercent', magnitude: 10, stacks: 1, perTickAmount: 0,
      isMagnitudePercentOfBaseStat: false, ticksRemaining: 5001, isPermanent: false,
    };
    const start = openingSnapshot({ before, after, events: [] });
    const protectedIds = (frame: typeof start) => frame.fighters.filter(f => f.isRearProtected).map(f => f.id);
    expect(protectedIds(start)).toEqual(['ally3']);
    const riposte = event({ actorId: 'ally1', skillKey: 'skill.porteur.counter-guard.delayed-riposte', targetId: 'e1',
      impacts: ['ally1', 'ally2', 'ally3'].map(combatantId => ({
        combatantId, vitalityDelta: 0, defeated: false, missed: false, nonVitalityEffectsBefore: [], nonVitalityEffectsAfter: [effect],
      })) });
    const collective = settleEvent(start, riposte, after);
    expect(protectedIds(collective)).toEqual(['ally1', 'ally2', 'ally3']);
    const ko = settleEvent(collective, event({ targetId: 'ally2', impacts: [
      { combatantId: 'ally2', vitalityDelta: 10, defeated: true, missed: false },
    ] }), after);
    expect(protectedIds(ko)).toEqual(['ally1', 'ally3']);
    const expire = settleEvent(collective, event({ kind: 'Tick',
      impacts: ['ally1', 'ally2', 'ally3'].map(combatantId => ({
        combatantId, vitalityDelta: 0, defeated: false, missed: false, nonVitalityEffectsAfter: [],
      })) }), after);
    expect(protectedIds(expire)).toEqual(['ally3']);
  });

  it('projects Seconde ouverture onto the Porteur on interception or resume, and clears it when a different ally triggers it', () => {
    const before = state();
    before.allies = [unit('ally1', 'Player', 'front', 0), unit('ally2', 'Player', 'back', 1), unit('ally3', 'Player', 'middle', 2)];
    before.counterGuard = { porteurId: 'ally1', active: true, available: false, firmGuard: true, delayedRiposte: true };
    const after = { ...before, counterGuard: { ...before.counterGuard, active: false,
      delayedRiposteTargets: [{ protectedId: 'ally1', triggerRound: 2 }] } };
    const guarded = openingSnapshot({ before, after, events: [] });
    const ally = (frame: typeof guarded, id = 'ally1') => frame.fighters.find(fighter => fighter.id === id);
    expect(ally(guarded)).toMatchObject({ counterGuardPrimed: true, secondOpeningReady: undefined });
    const hit = event({ targetId: 'ally2', allyRedirects: [{
      protectedId: 'ally2', protectorId: 'ally1', kind: 'CounterGuard', delayedRiposteTriggerRound: 2,
    }] });
    const delayed = settleEvent(guarded, hit, after);
    expect(ally(delayed)).toMatchObject({ counterGuardPrimed: undefined, secondOpeningReady: true });
    expect(ally(delayed, 'ally2')?.secondOpeningReady).toBeUndefined();
    expect(ally(openingSnapshot({ before: after, after, events: [] }))?.secondOpeningReady).toBe(true);
    const spent = settleEvent(delayed, event({ actorId: 'ally1', targetId: 'e1', skillKey: 'skill.porteur.counter-guard.delayed-riposte',
      delayedRiposteProtectedId: 'ally3' }), { ...after, counterGuard: { ...after.counterGuard, delayedRiposteTargets: [] } });
    expect(ally(spent)?.secondOpeningReady).toBeUndefined();
  });

  it('clears Seconde ouverture on expiry and keeps its awarded Élan on the Porteur', () => {
    const before = state();
    before.counterGuard = { porteurId: 'ally1', active: false, available: false, delayedRiposte: true,
      delayedRiposteTargets: [{ protectedId: 'ally1', triggerRound: 2 }] };
    const resolve: CombatantStatusEffectDto = {
      key: 'porteur.counter-guard.resolve', displayName: 'Élan de garde', stat: 'IncreaseDirectDamage', kind: 'StatModifier',
      magnitude: 10, stacks: 1, ticksRemaining: null, isPermanent: true, perTickAmount: 0,
      isMagnitudePercentOfBaseStat: false, modifiers: [{ label: 'Dégâts du premier impact direct', value: 10, unit: 'Percent' }],
    };
    const expiry = event({ kind: 'Tick', actorId: 'ally1', secondOpeningExpired: true, impacts: [{
      combatantId: 'ally1', vitalityDelta: 0, defeated: false, missed: false,
      nonVitalityEffectsBefore: [], nonVitalityEffectsAfter: [resolve],
    }] });
    const opening = openingSnapshot({ before, after: before, events: [] });
    expect(opening.fighters[0]?.secondOpeningReady).toBe(true);
    const settled = settleEvent(opening, expiry, before);
    expect(settled.fighters[0]?.secondOpeningReady).toBeUndefined();
    expect(settled.fighters[0]?.otherEffects).toEqual([resolve]);
  });

  it('only shows preparation after its action and replaces it at impact with the Porteur’s general opening', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    before.allies = [unit('ally1', 'Player', 'front', 0), unit('ally2', 'Player', 'back', 1)];
    before.counterGuard = { porteurId: 'ally1', active: false, available: true, firmGuard: true, delayedRiposte: true };
    const after = { ...before, counterGuard: { ...before.counterGuard, active: false, available: false,
      delayedRiposteTargets: [{ protectedId: 'ally1', triggerRound: 2 }] } };
    vi.spyOn(combatApi, 'armCounterGuard').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'skill.porteur.counter-guard', skillName: 'Contre-garde', targetId: 'ally1' }),
      event({ targetId: 'ally2', allyRedirects: [{ protectedId: 'ally2', protectorId: 'ally1', kind: 'CounterGuard', delayedRiposteTriggerRound: 2 }],
        impacts: [{ combatantId: 'ally1', vitalityDelta: 3, defeated: false, missed: false }] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    const actor = (id = 'ally1') => ui.battle.value.fighters.find(fighter => fighter.id === id);
    await ui.apply('counter-guard');
    expect(actor()).toMatchObject({ counterGuardPrimed: undefined, secondOpeningReady: undefined });
    await vi.advanceTimersByTimeAsync(castLeadMs);
    expect(actor()).toMatchObject({ counterGuardPrimed: true, secondOpeningReady: undefined });
    await vi.advanceTimersByTimeAsync(600 + 650 + 900 + castLeadMs);
    expect(actor()).toMatchObject({ counterGuardPrimed: undefined, secondOpeningReady: true });
    expect(actor('ally2')?.secondOpeningReady).toBeUndefined();
    await vi.runAllTimersAsync();
    expect(actor()?.secondOpeningReady).toBe(true);
  });

  it('cannot issue a normal command for an obsolete active KO slot, but can hand it off', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    // The old engine could return an Active status beside an invalid zero Vitality.
    before.allies[0]!.combatant.currentVitality = 0;
    const after = state();
    after.activeCombatantId = 'e1';
    const end = vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after));
    const attackAction = vi.spyOn(combatApi, 'useTacticalSkill');
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    expect(ui.commands.value).toEqual([]);
    expect(ui.koHandoff.value?.id).toBe('ally1');
    await ui.apply('skill:strike', 'e1');
    await ui.apply('pass');
    expect(attackAction).not.toHaveBeenCalled();
    expect(end).not.toHaveBeenCalled();
    await ui.skipKnockedOut();
    expect(end).toHaveBeenCalledWith('run', 'ally1');
    expect(ui.koHandoff.value).toBeNull();
  });

  it('only offers Contre-garde to the server-designated hero and submits without target selection', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    before.counterGuard = { porteurId: 'ally2', active: false, available: true };
    expect(liveCommands(before).some(command => command.key === 'counter-guard')).toBe(false);
    before.counterGuard = { porteurId: 'ally1', active: false, available: false, unavailableReason: 'Aucun autre allié.' };
    expect(liveCommands(before).find(command => command.key === 'counter-guard')).toMatchObject({
      disabled: true, needsTarget: false, unavailableReason: 'Aucun autre allié.',
    });
    before.counterGuard = { porteurId: 'ally1', active: false, available: true };
    const after = { ...before, counterGuard: { ...before.counterGuard, active: true, available: false } };
    expect(liveCommands(before).find(command => command.key === 'counter-guard')).toMatchObject({
      label: 'Contre-garde', disabled: false, needsTarget: false,
    });
    const handler = vi.spyOn(combatApi, 'armCounterGuard').mockResolvedValue(response(after));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('counter-guard');
    expect(handler).toHaveBeenCalledOnce();
    expect(handler).toHaveBeenCalledWith('run', 'ally1');
    expect(ui.activeCounterGuard.value).toBe('ally1');
  });

  it('keeps Garde ferme available without a target and describes its two modifiers', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    before.allies[1] = unit('ally2', 'Player', 'middle', 1);
    before.counterGuard = { porteurId: 'ally1', active: false, available: true, firmGuard: true };
    const after = { ...before, counterGuard: { ...before.counterGuard, active: true } };
    const guard = liveCommands(before).find(command => command.key === 'counter-guard');
    expect(guard).toMatchObject({ key: 'counter-guard', label: 'Contre-garde', spellKind: 'Protection réactive',
      targetIds: [], needsTarget: false, disabled: false });
    expect(guard?.description).toContain('−5 % de dégâts sur le coup intercepté');
    expect(guard?.description).toContain('+5 % sur la riposte immédiate');
    const handler = vi.spyOn(combatApi, 'armCounterGuard').mockResolvedValue(response(after));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('counter-guard');
    expect(handler).toHaveBeenCalledWith('run', 'ally1');
    expect(ui.battle.value.fighters[0]?.counterGuardFirm).toBe(true);
  });

  it('replays both server-assigned ranks on interception, not in advance', () => {
    const after = state();
    after.allies[0]!.rank = 'middle';
    after.allies[1]!.rank = 'back';
    const hit = event({ targetId: 'ally2', allyRedirects: [{
      kind: 'CounterGuard', protectedId: 'ally2', protectorId: 'ally1', rankChanges: [
        { combatantId: 'ally1', previousRank: 'front', rank: 'middle' },
        { combatantId: 'ally2', previousRank: 'middle', rank: 'back' },
      ],
    }] });
    const opening = openingSnapshot({ after, before: null, events: [hit] });
    expect(opening.fighters.filter(unit => unit.side === 'ally').map(unit => unit.rank)).toEqual(['front', 'middle']);
    const resolved = settleEvent(opening, hit, after);
    expect(resolved.fighters.filter(unit => unit.side === 'ally').map(unit => unit.rank)).toEqual(['middle', 'back']);
  });

  it('shows and confirms the Compassion mana sacrifice for the chosen side only', async () => {
    const initial = state();
    initial.allies[0]!.combatant.mana = 15;
    initial.allies[0]!.combatant.skills = [{
      ...attack, key: 'skill.mane.compassion', displayName: 'Compassion', manaCost: 14, effectiveManaCost: 14,
      targetingType: 'AllyOrEnemy', legalTargetIds: ['ally1', 'e1'],
      targetPreviews: [
        { targetId: 'ally1', kind: 'Heal', amount: 5, effectiveManaCost: 17, vitalitySacrifice: 4 },
        { targetId: 'e1', kind: 'Damage', amount: 12, effectiveManaCost: 14, vitalitySacrifice: 0 },
      ],
    }];
    const command = liveCommands(initial).find(entry => entry.key === 'skill:skill.mane.compassion')!;
    expect(command.manaRange).toEqual([14, 17]);
    expect(commandVitalityCost(command, 'ally1')).toBe(4);
    expect(commandVitalityCost(command, 'e1')).toBe(0);
    useTacticalCombatStore().setCombat(initial);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    const useSkill = vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(initial));
    await ui.apply(command.key, 'ally1', false);
    expect(useSkill).not.toHaveBeenCalled();
    await ui.apply(command.key, 'e1', false);
    expect(useSkill).toHaveBeenCalledWith('run', 'skill.mane.compassion', 'e1', false, 'ally1');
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

  it('does not present a law-blocked attack as enemies out of reach', () => {
    const snapshot = state();
    const unavailableReason = 'Loi du Tapis Propre : pas d’attaque au premier tour.';
    snapshot.allies[0]!.rank = 'front';
    snapshot.allies[0]!.combatant.skills = [{ ...attack, legalTargetIds: [], unavailableReason }];
    expect(liveCommands(snapshot).find(command => command.key === 'skill:strike')).toMatchObject({
      targetIds: [], unavailableTargetIds: [], disabled: true, unavailableReason,
    });
    expect(liveCommands(snapshot).find(command => command.key === 'pass')?.disabled).toBe(false);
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

  it('disables a stock item with no authoritative targets and explains why', () => {
    const snapshot = state();
    const unavailableReason = 'Aucun allié K.O. ne peut être réanimé.';
    snapshot.usableBattleItems = [{ ...potion, legalTargetIds: [], unavailableReason }];
    expect(liveCommands(snapshot).find(command => command.key === 'item:vial')).toMatchObject({
      disabled: true, targetIds: [], unavailableReason,
    });

    snapshot.usableBattleItems = [{ ...potion, targetingType: 'Self', legalTargetIds: undefined }];
    expect(liveCommands(snapshot).find(command => command.key === 'item:vial')).toMatchObject({
      disabled: true, targetIds: [],
    });
  });

  it('submits the real actor and chosen rank, never a prototype outcome', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    before.allies[0]!.legalMoveRanks = ['front'];
    const after = { ...before, allies: [{ ...before.allies[0]!, rank: 'front' as const }, before.allies[1]!] };
    const handler = vi.spyOn(combatApi, 'moveTacticalRank').mockResolvedValue(response(after));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('move', 'back');
    await ui.apply('move', 'middle');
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
    expect(skill).toHaveBeenCalledWith('run', 'surge', 'e2', true, 'ally1');
    await ui.apply('item:vial', 'ally2');
    expect(item).toHaveBeenCalledWith('run', 'vial', 'ally2', 'ally1');
  });

  it('blocks unavailable commands without calling the game API', async () => {
    const store = useTacticalCombatStore();
    const snapshot = state();
    const actor = snapshot.allies[0]!;
    actor.combatant.skills = [
      { ...attack, key: 'cooldown', cooldown: 4 }, { ...attack, key: 'once' },
      { ...attack, key: 'charge', chargeCost: 1 }, { ...attack, key: 'unlisted', legalTargetIds: null },
    ];
    actor.skillCooldowns = { cooldown: 2 };
    actor.hasActed = true;
    snapshot.usedOnceSkillKeys = ['once'];
    snapshot.usableBattleItems = [{ ...potion, quantity: 0 }];
    snapshot.canFlee = false;
    store.setCombat(snapshot);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    const skill = vi.spyOn(combatApi, 'useTacticalSkill');
    const item = vi.spyOn(combatApi, 'useTacticalItem');
    const move = vi.spyOn(combatApi, 'moveTacticalRank');
    const escape = vi.spyOn(combatApi, 'flee');
    const commands = Object.fromEntries(ui.commands.value.map(command => [command.key, command]));
    for (const key of ['skill:cooldown', 'skill:once', 'skill:charge', 'item:vial', 'move']) {
      expect(commands[key]).toMatchObject({ disabled: true });
      await ui.apply(key, key === 'move' ? 'front' : key === 'item:vial' ? 'ally2' : 'e1');
    }
    expect(commands['skill:cooldown']).toMatchObject({ cooldown: { remaining: 2, total: 4 } });
    expect(commands['skill:cooldown'].description).toContain('Recharge : 2 tours');
    expect(commands['skill:once'].cooldown).toBeUndefined();
    expect(commands['skill:unlisted']).toMatchObject({ targetIds: [], unavailableTargetIds: ['e1', 'e2'] });
    expect(commands.flee).toBeUndefined();
    await ui.apply('skill:unlisted', 'e1');
    await ui.apply('flee');
    expect(skill).not.toHaveBeenCalled();
    expect(item).not.toHaveBeenCalled();
    expect(move).not.toHaveBeenCalled();
    expect(escape).not.toHaveBeenCalled();
  });

  it('preserves the unspent turn after an API refusal and allows a legal retry', async () => {
    const store = useTacticalCombatStore();
    const snapshot = state();
    const next = { ...state(), roundNumber: 2 };
    const handler = vi.spyOn(combatApi, 'useTacticalSkill')
      .mockRejectedValueOnce(new HttpError('Cette cible a changé de rang.', 409, null))
      .mockResolvedValueOnce(response(next));
    store.setCombat(snapshot);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.error.value).toBe('[409] Cette cible a changé de rang.');
    expect(ui.battle.value).toMatchObject({ round: 1, cursor: 0, last: null });
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.busy.value).toBe(false);
    await ui.apply('skill:strike', 'e1');
    expect(handler).toHaveBeenNthCalledWith(2, 'run', 'strike', 'e1', false, 'ally1');
    expect(ui.error.value).toBeNull();
    expect(ui.battle.value.round).toBe(2);
  });

  it('settles an escape with no playback events, without leaving the battle busy or actionable', async () => {
    const store = useTacticalCombatStore();
    const escaped = state('Escaped');
    const handler = vi.spyOn(combatApi, 'flee').mockResolvedValue({
      ...response(escaped),
      logEntries: [{
        occurredAtUtc: '2026-07-14T12:00:00Z', type: 'ActionAccepted', message: 'Le groupe se retire du combat.',
        actorId: 'ally1', skillKey: null, targetIds: [],
      }],
    });
    const pass = vi.spyOn(combatApi, 'endTacticalTurn');
    store.setCombat(state());
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('flee');
    expect(handler).toHaveBeenCalledWith('run', 'ally1');
    expect(ui.terminal.value).toBe('Escaped');
    expect(ui.commands.value).toEqual([]);
    expect(ui.battle.value.last?.message).toContain('se retire du combat');
    expect(ui.busy.value).toBe(false);
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.impactFeedback.value).toBeNull();
    await ui.apply('pass');
    expect(pass).not.toHaveBeenCalled();
  });

  it('clears periodic badges without announcing an empty tick in the journal', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    before.allies[0]!.combatant.statusEffects = [{
      key: 'h', displayName: 'Régénération', kind: 'HealOverTime', stat: 'None',
      magnitude: 2, stacks: 1, perTickAmount: 2, isMagnitudePercentOfBaseStat: false,
      ticksRemaining: 1, isPermanent: false,
    }];
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(state(), [event({
      kind: 'Tick', actorId: 'ally1', skillKey: null, skillName: null,
      impacts: [{ combatantId: 'ally1', vitalityDelta: 0, defeated: false, missed: false, periodicEffectsAfter: [] }],
    })]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('pass');
    expect(ui.battle.value.fighters[0]!.periodicEffects).toEqual([]);
    expect(ui.journal.value.map(entry => entry.action)).toEqual(['Passe son tour']);
    expect(ui.impactFeedback.value).toBeNull();
  });

  it('reports an unused Contre-garde expiring on handoff without animating an attack', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    before.counterGuard = { porteurId: 'ally1', active: true, available: false };
    const after = state();
    after.counterGuard = { porteurId: 'ally1', active: false, available: true };
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [event({
      kind: 'Tick', actorId: 'ally1', skillKey: null, skillName: null, counterGuardExpired: true, impacts: [],
    })]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('pass');
    expect(ui.journal.value.map(entry => entry.action)).toEqual([
      'Passe son tour', 'Contre-garde expire sans intercepter',
    ]);
    expect(ui.battle.value.fighters[0]!.counterGuardPrimed).toBeFalsy();
    expect(ui.impactFeedback.value).toBeNull();
  });

  it('replays the announced server attack and only then exposes defeat', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const after = state('Failed');
    after.allies[0] = unit('ally1', 'Player', 'back', 0, 0);
    const skill = event({ impacts: [{ combatantId: 'ally1', vitalityDelta: 10, defeated: true, missed: false }] });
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
    expect(ui.journal.value.map(entry => entry.action)).toEqual(['Passe son tour']);
    await vi.advanceTimersByTimeAsync(castLeadMs - 1);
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
    expect(ui.journal.value.at(-1)).toMatchObject({ actor: 'e1', action: 'Griffe', target: 'ally1',
      results: [{ target: 'ally1', effects: [{ text: '−10 PV' }, { text: 'K.-O.' }] }] });
    store.setCombat({ ...state(), id: 'next' });
    await nextTick();
    expect(ui.journal.value).toEqual([]);
  });

  it('marks every intended enemy target at lock until contact, including a dodge, with motion disabled', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    before.allies[1] = unit('ally2', 'Player', 'front', 1, 10);
    const after = state();
    after.allies[1] = unit('ally2', 'Player', 'front', 1, 5);
    const skill = event({ threatenedTargetIds: ['ally1', 'ally2'], impacts: [
      { combatantId: 'ally1', vitalityDelta: 0, defeated: false, missed: false, dodged: true },
      { combatantId: 'ally2', vitalityDelta: 5, defeated: false, missed: false },
      { combatantId: 'e1', vitalityDelta: 2, defeated: false, missed: false },
    ] });
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [skill]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('pass');
    expect(ui.enemyThreats.value).toBeNull();
    await vi.advanceTimersByTimeAsync(1250);
    expect(ui.enemyThreats.value).toEqual({ actorId: 'e1', targetIds: ['ally1', 'ally2'] });
    await vi.advanceTimersByTimeAsync(900 + castLeadMs - 1);
    expect(ui.enemyThreats.value?.targetIds).toEqual(['ally1', 'ally2']);
    expect(ui.impactFeedback.value).toBeNull();
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.enemyThreats.value).toBeNull();
    expect(ui.impactFeedback.value?.targets).toContainEqual({ targetId: 'ally1', labels: [{ kind: 'dodge', text: 'Esquivé' }] });
  });

  it('marks a released enemy seal only during its automatic cast, without another menu', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const release = event({
      automatic: true, skillKey: 'skill.hall.sentinel.seal.release',
      groundRanks: ['back'], threatenedTargetIds: ['ally1'],
    });
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(before, [release]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('pass');
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.enemyThreats.value?.targetIds).toEqual(['ally1']);
    await vi.advanceTimersByTimeAsync(castLeadMs);
    expect(ui.enemyThreats.value).toBeNull();
    expect(ui.sentinelFracture.value?.ranks).toEqual(['back']);
  });

  it('announces the intended ally, then shows interception and riposte as separate impacts', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    before.allies[1] = unit('ally2', 'Player', 'front', 1);
    before.counterGuard = { porteurId: 'ally1', active: false, available: true };
    const after = state();
    after.allies = [unit('ally1', 'Player', 'back', 0, 7), before.allies[1]!];
    after.enemies[0] = unit('e1', 'Enemy', 'front', 0, 8);
    after.activeCombatantId = 'ally2';
    vi.spyOn(combatApi, 'armCounterGuard').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'skill.porteur.counter-guard', skillName: 'Contre-garde', targetId: 'ally1' }),
      event({ targetId: 'ally2', threatenedTargetIds: ['ally2'], visual: 'sword', allyRedirects: [{ protectedId: 'ally2', protectorId: 'ally1', kind: 'CounterGuard' }],
        impacts: [{ combatantId: 'ally1', vitalityDelta: 3, defeated: false, missed: false }] }),
      event({ actorId: 'ally1', skillKey: 'skill.porteur.counter-guard.riposte', skillName: 'Riposte', visual: 'riposte', targetId: 'e1',
        impacts: [{ combatantId: 'e1', vitalityDelta: 2, defeated: false, missed: false }] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('counter-guard');

    await vi.advanceTimersByTimeAsync(castLeadMs + 600 + 650);
    expect(ui.enemyPreview.value).toMatchObject({ phase: 'locked', targetId: 'ally2' });
    expect(ui.enemyThreats.value?.targetIds).toEqual(['ally2']);
    await vi.advanceTimersByTimeAsync(900);
    expect(ui.poseCue.value).toMatchObject({
      actor: 'e1', target: 'ally1', motion: 'sword', interpose: { protectorId: 'ally1', protectedId: 'ally2' },
    });
    expect(ui.impactFeedback.value).toBeNull();
    await vi.advanceTimersByTimeAsync(castLeadMs);
    expect(ui.impactFeedback.value?.targets).toEqual([{ targetId: 'ally1', labels: [
      { kind: 'status', text: 'Interception' }, { kind: 'damage', text: '−3 PV' },
    ] }]);
    expect(ui.talentStageCues.value).toMatchObject([
      { kind: 'guard-signature', variant: 'interpose', anchorId: 'ally1', sourceId: 'e1' },
    ]);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'ally2')?.hp).toBe(10);
    await vi.advanceTimersByTimeAsync(700);
    expect(ui.poseCue.value).toMatchObject({
      actor: 'ally1', target: 'e1', motion: 'riposte', interpose: { protectorId: 'ally1', protectedId: 'ally2' },
    });
    await vi.advanceTimersByTimeAsync(castLeadMs);
    expect(ui.impactFeedback.value).toMatchObject({ actorId: 'ally1', label: 'Riposte', targets: [{ targetId: 'e1' }] });
    expect(ui.talentStageCues.value.some(cue => cue.kind === 'guard-signature')).toBe(false);
    expect(ui.journal.value.map(entry => entry.action)).toEqual(['Contre-garde', 'Griffe', 'Riposte']);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'ally1')?.rank).toBe('back');
    await vi.advanceTimersByTimeAsync(1400);
    expect(ui.busy.value).toBe(false);
  });

  it.each([['riposte', true, true], ['delayed-riposte', true, true], ['riposte', false, true], ['riposte', true, false]] as const)(
    'chains %s without clearing its pose (motion: %s; second damage: %s)', async (mode, motion, secondDamage) => {
      vi.useFakeTimers();
      const store = useTacticalCombatStore();
      const before = state();
      const after = state();
      after.enemies[0] = unit('e1', 'Enemy', 'front', 0, secondDamage ? 7 : 8);
      const riposte = event({ actorId: 'ally1', skillKey: `skill.porteur.counter-guard.${mode}`,
        skillName: 'Riposte', targetId: 'e1',
        impacts: [{ combatantId: 'e1', vitalityDelta: 2, defeated: false, missed: false }] });
      const second = event({ actorId: 'ally1', skillKey: 'skill.porteur.counter-guard.second-riposte',
        skillName: 'Seconde riposte', targetId: 'e1',
        impacts: secondDamage ? [{ combatantId: 'e1', vitalityDelta: 1, defeated: false, missed: false }] : [] });
      vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [riposte, second]));
      store.setCombat(before);
      const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
      const pattern: Array<string | undefined> = [];
      scope.run(() => watch(ui.poseCue, cue => pattern.push(cue?.riposteChain), { flush: 'sync' }));
      await ui.apply('skill:strike', 'e1');
      expect(ui.poseCue.value).toMatchObject({ riposteChain: 'opening', motion: 'riposte' });
      await vi.advanceTimersByTimeAsync(motionTiming('riposte', motion).contactMs);
      expect(ui.impactFeedback.value?.label).toBe(mode === 'delayed-riposte' ? 'Seconde ouverture' : 'Riposte');
      expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(8);
      await vi.advanceTimersByTimeAsync(motion ? motionTiming('riposte', true).durationMs - motionTiming('riposte', true).contactMs : 700);
      expect(ui.poseCue.value).toMatchObject({ riposteChain: 'closing', motion: 'riposte', action: 'strike' });
      expect(pattern).toEqual(['opening', 'closing']);
      await vi.advanceTimersByTimeAsync(motionTiming('riposte', motion).contactMs);
      expect(ui.impactFeedback.value?.label).toBe(secondDamage ? 'Seconde riposte' : undefined);
      expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(secondDamage ? 7 : 8);
      expect(ui.battle.value.fighters.find(fighter => fighter.id === 'ally1')?.rank).toBe('back');
    },
  );

  it.each([true, false])('delays Bond impact until actual arrival when motion is enabled (%s)', async motion => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state(), after = state();
    after.enemies[0] = unit('e1', 'Enemy', 'front', 0, 9);
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'strike', skillName: 'Attaque', targetId: 'e1', visual: 'leap',
        impacts: [{ combatantId: 'e1', vitalityDelta: 1, defeated: false, missed: false }] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.poseCue.value?.motion).toBe('leap');
    const contact = motion ? motionTiming('leap', true).contactMs : castLeadMs;
    await vi.advanceTimersByTimeAsync(contact - 1);
    expect(ui.impactFeedback.value).toBeNull();
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.impactFeedback.value?.targets[0]?.targetId).toBe('e1');
    expect(motionDuration('leap')).toBeGreaterThan(actionDuration * 2);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'ally1')?.rank).toBe('back');
  });

  it.each([
    ['action.basic.attack', true, 736, 397],
    ['skill.basic.strike', true, 736, 397],
    ['skill.mina.stand-proud', true, 960, 518],
    ['skill.mina.stand-proud', false, 960, 346],
  ] as const)('uses the expected timeline for %s (animated %s)', async (skillKey, animate, durationMs, expectedLead) => {
    vi.useFakeTimers();
    const before = state(), after = state();
    after.enemies[0] = unit('e1', 'Enemy', 'front', 0, 7);
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey, targetId: 'e1', visual: 'fist',
        impacts: [{ combatantId: 'e1', vitalityDelta: 3, defeated: false, missed: false }] }),
    ]));
    useTacticalCombatStore().setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => animate))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.poseCue.value?.timing).toEqual({ durationMs, contactMs: Math.round(durationMs * .54) });
    await vi.advanceTimersByTimeAsync(expectedLead - 1);
    expect(ui.impactFeedback.value).toBeNull();
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.impactFeedback.value?.targets).toMatchObject([{ targetId: 'e1', labels: [{ text: '−3 PV' }] }]);
  });

  it.each([
    ['character.thomas','action.basic.attack','thomas'],
    ['character.mina','skill.basic.strike','mina'],
  ] as const)('selects the %s illustration in replay for %s', async (sourceKey,skillKey,figure) => {
    vi.useFakeTimers();
    const before = state(), after = state();
    before.allies[0]!.combatant.sourceKey = after.allies[0]!.combatant.sourceKey = sourceKey;
    after.enemies[0] = unit('e1', 'Enemy', 'front', 0, 7);
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId:'ally1', skillKey, targetId:'e1', visual:'fist',
        impacts:[{ combatantId:'e1', vitalityDelta:3, defeated:false, missed:false }] }),
    ]));
    useTacticalCombatStore().setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.paintedBeat.value?.pose.basicSignature).toBe(figure);
    expect(ui.paintedBeat.value?.impact).toBeUndefined();
    await vi.advanceTimersByTimeAsync(397);
    expect(ui.paintedBeat.value?.impact?.targetId).toBe('e1');
  });

  it('reveals lethal damage immediately but releases the enemy slot only after the whole action and fade', async () => {
    vi.useFakeTimers();
    const before = state(), after = state();
    before.allies[0]!.combatant.sourceKey = 'character.player.self';
    before.enemies[1]!.rank = after.enemies[1]!.rank = 'front';
    after.enemies[0] = unit('e1', 'Enemy', 'front', 0, 0);
    after.enemies[1]!.combatant.currentVitality = 6;
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'action.basic.attack', targetId: 'e1', visual: 'sword', impacts: [
        { combatantId: 'e1', vitalityDelta: 10, defeated: true, missed: false },
        { combatantId: 'e2', vitalityDelta: 4, defeated: false, missed: false },
      ] }),
    ]));
    useTacticalCombatStore().setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    const staged = () => ui.stageBattle.value.fighters.find(unit => unit.id === 'e1')!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.poseCue.value?.lanternStrike).toBe(true);
    await vi.advanceTimersByTimeAsync(397);
    expect(ui.battle.value.fighters.find(unit => unit.id === 'e1')!.hp).toBe(0);
    expect(staged().hp).toBe(10);
    await vi.advanceTimersByTimeAsync(multiTargetReadMs(true));
    expect(ui.paintedBeat.value?.impact?.targetId).toBe('e2');
    expect(staged().defeatAt).toBeUndefined();
    await vi.advanceTimersByTimeAsync(1400);
    expect(ui.poseCue.value).toBeNull();
    expect(ui.paintedBeat.value).toBeNull();
    expect(staged().defeatAt).toBeTypeOf('number');
    await vi.advanceTimersByTimeAsync(defeatDuration - 1);
    expect(staged().hp).toBe(10);
    await vi.advanceTimersByTimeAsync(1);
    expect(staged().hp).toBe(0);
    expect(ui.stageBattle.value).toBe(ui.battle.value);
  });

  it.each([true, false])('keeps Rémanence as one cast by Mina with one impact (motion: %s)', async motion => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state(), after = state();
    after.enemies[0] = unit('e1', 'Enemy', 'front', 0, 7);
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'skill.mina.stand-proud', skillName: 'Rémanence',
        targetId: 'e1', impacts: [{ combatantId: 'e1', vitalityDelta: 3, defeated: false, missed: false }] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    await ui.apply('skill:strike', 'e1');
    const pose = ui.poseCue.value;
    expect(pose).toMatchObject({ actor: 'ally1', target: 'e1', action: 'strike', standProud: 'strike' });
    const lead = motionTiming('fist', motion).contactMs;
    await vi.advanceTimersByTimeAsync(lead - 1);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(10);
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.poseCue.value).toBe(pose);
    expect(ui.impactFeedback.value?.targets).toHaveLength(1);
    expect(ui.battle.value.fighters.map(fighter => [fighter.id, fighter.rank]))
      .toEqual([['ally1', 'back'], ['e1', 'front'], ['ally2', 'middle'], ['e2', 'back']]);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(7);
    expect(ui.journal.value.filter(row => row.action === 'Rémanence')).toHaveLength(1);
    await vi.advanceTimersByTimeAsync(1800);
    expect(ui.poseCue.value).toBeNull();
  });

  it('uses the same Rémanence apparition for an ally without a strike cue', async () => {
    vi.useFakeTimers();
    const snapshot = state();
    const after = state();
    snapshot.allies[1] = unit('ally2', 'Player', 'middle', 1, 5);
    after.allies[1] = unit('ally2', 'Player', 'middle', 1, 6);
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'skill.mina.stand-proud', skillName: 'Rémanence',
        targetId: 'ally2', impacts: [{ combatantId: 'ally2', vitalityDelta: -1, defeated: false, missed: false }] }),
    ]));
    useTacticalCombatStore().setCombat(snapshot);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.poseCue.value).toMatchObject({ actor: 'ally1', target: 'ally2', action: 'cover', standProud: 'heal' });
    await vi.advanceTimersByTimeAsync(motionTiming('staff', true).contactMs);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'ally2')?.hp).toBe(6);
  });

  it.each([
    ['skill.mina.restoration', 'e1', 'restoration', 'strike', 'e1', null],
    ['skill.mina.gold-experience', 'e1', 'gold-strike', 'interrupt', 'e1', 'mina.gold.damage'],
    ['skill.mina.gold-experience', 'ally1', 'gold-heal', 'cover', 'ally1', 'mina.gold.heal'],
    ['skill.mina.gold-experience', 'e1', 'gold-guard', 'cover', 'ally1', 'mina.gold.guard'],
  ] as const)('shows %s on %s using the resolved %s projection', async (key, selected, variant, action, target, effect) => {
    vi.useFakeTimers();
    const snapshot = state();
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(snapshot, [
      event({ actorId: 'ally1', skillKey: key, targetId: selected, impacts: [{
        combatantId: target, vitalityDelta: 0, defeated: false, missed: false,
        ...(effect && { appliedEffects: [{ key: effect, name: 'Effet', kind: 'Buff' }] }),
      }] }),
    ]));
    useTacticalCombatStore().setCombat(snapshot);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.poseCue.value).toMatchObject({ actor: 'ally1', target, action, standProud: variant });
    await vi.advanceTimersByTimeAsync(2000);
    expect(ui.poseCue.value).toBeNull();
  });

  it('replays group Compassion as one allied cast with all actual heal targets', async () => {
    vi.useFakeTimers();
    const before = state(), after = state();
    before.allies = [unit('ally1', 'Player', 'back', 0, 7), unit('ally2', 'Player', 'middle', 1, 5)];
    before.allies[0]!.combatant.skills.push({
      ...attack, key: 'skill.mane.compassion', displayName: 'Compassion', targetingType: 'AllyOrEnemy',
      legalTargetIds: ['ally1', 'ally2', 'e1', 'e2'],
    });
    after.allies = [unit('ally1', 'Player', 'back', 0, 8), unit('ally2', 'Player', 'middle', 1, 6)];
    const compassion = event({ actorId: 'ally1', skillKey: 'skill.mane.compassion', skillName: 'Compassion', targetId: 'ally2', visual: 'staff',
      impacts: [{ combatantId: 'ally2', vitalityDelta: -1, defeated: false, missed: false },
        { combatantId: 'ally1', vitalityDelta: -1, defeated: false, missed: false }] });
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [compassion]));
    useTacticalCombatStore().setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await ui.apply('skill:skill.mane.compassion', 'ally2');
    expect(ui.poseCue.value).toMatchObject({ actor: 'ally1', target: 'ally2', action: 'cover' });
    await vi.advanceTimersByTimeAsync(motionTiming('staff', true).contactMs);
    expect(ui.impactFeedback.value?.targets).toMatchObject([{ targetId: 'ally2', labels: [{ kind: 'heal', text: '+1 PV' }] }]);
    expect(ui.talentStageCues.value.filter(cue => cue.anchorId === 'ally1')).toHaveLength(0);
    expect(ui.battle.value.fighters.filter(fighter => fighter.side === 'ally').map(f => f.hp)).toEqual([7, 6]);
    const hold = Math.max(multiTargetReadMs(true), ...impactTalentEffects(compassion)
      .filter(cue => cue.anchorId === 'ally2').map(cue => Math.min(1150, talentStageImpactHold(cue, true))));
    await vi.advanceTimersByTimeAsync(hold - 1);
    expect(ui.impactFeedback.value?.targets[0]?.targetId).toBe('ally2');
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.impactFeedback.value?.targets).toMatchObject([{ targetId: 'ally1', labels: [{ kind: 'heal', text: '+1 PV' }] }]);
    expect(ui.talentStageCues.value.some(cue => cue.anchorId === 'ally2')).toBe(false);
    expect(ui.journal.value.filter(row => row.action === 'Compassion')).toHaveLength(1);
    expect(ui.battle.value.fighters.filter(fighter => fighter.side === 'ally').map(f => f.hp)).toEqual([8, 6]);
  });

  it.each([
    ['skill.mane.judgement', 'judgement', true],
    ['skill.mina.the-world', 'the-world', true],
    ['skill.mane.judgement', 'judgement', false],
  ] as const)('starts %s at the caster before resolving feedback (motion: %s)', async (key, kind, animate) => {
    vi.useFakeTimers();
    const before = state(), after = state();
    after.enemies[0] = unit('e1', 'Enemy', 'front', 0, 7);
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: key, targetId: 'ally1',
        impacts: [{ combatantId: 'e1', vitalityDelta: 3, defeated: false, missed: false }] }),
    ]));
    const store = useTacticalCombatStore();
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => animate))!;
    await ui.apply('skill:strike', 'e1');
    const cue = { kind, anchorId: 'ally1' };
    expect(ui.talentStageCues.value).toMatchObject([cue]);
    const lead = animate ? talentStageLead(cue) : castLeadMs;
    await vi.advanceTimersByTimeAsync(lead - 1);
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(10);
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.impactFeedback.value?.targets).toHaveLength(1);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(7);
    await vi.advanceTimersByTimeAsync(1800);
    expect(ui.talentStageCues.value).toEqual([]);
  });

  it.each(['primary', 'spread', 'miniature'] as const)('shows a %s explosion on the authoritative target only at its impact', async variant => {
    vi.useFakeTimers();
    const before = state(), after = state();
    after.enemies[1] = unit('e2', 'Enemy', 'back', 1, 7);
    const explosion = event({
      kind: variant === 'miniature' ? 'Skill' : 'Tick',
      automatic: true,
      actorId: 'e1', targetId: 'ally1',
      minaDetonations: [{ targetId: 'e2', kind: variant }, { targetId: 'e2', kind: variant }],
      impacts: [{ combatantId: 'e2', vitalityDelta: 3, defeated: false, missed: false }],
    });
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [explosion]));
    const store = useTacticalCombatStore();
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await ui.apply('skill:strike', 'e1');
    if (variant === 'miniature') {
      expect(ui.talentStageCues.value).toEqual([]);
      expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e2')?.hp).toBe(10);
      await vi.advanceTimersByTimeAsync(motionTiming(undefined, true).contactMs);
    }
    expect(ui.talentStageCues.value).toMatchObject([{ kind: 'bomb', anchorId: 'e2', variant }]);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e2')?.hp).toBe(7);
    expect(ui.impactFeedback.value?.targets).toHaveLength(1);
    store.setCombat({ ...after, id: 'next' });
    await nextTick();
    expect(ui.talentStageCues.value).toEqual([]);
  });

  it.each([true, false])('builds a restoration frame only after immobilization (%s)', async success => {
    vi.useFakeTimers();
    const before = state(), after = state();
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'skill.mina.restoration', targetId: 'e1',
        impacts: [{ combatantId: 'e1', vitalityDelta: 0, defeated: false, missed: !success,
          ...(success && { appliedEffects: [{ key: 'mina.diamond.immobile', name: 'Immobilisé', kind: 'StatModifier' }] }) }] }),
    ]));
    useTacticalCombatStore().setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.talentStageCues.value).toEqual([]);
    await vi.advanceTimersByTimeAsync(motionTiming('fist', true).contactMs);
    expect(ui.talentStageCues.value).toMatchObject(success ? [{ kind: 'restoration', anchorId: 'e1' }] : []);
  });

  it('does not make a newly applied bomb or the periodic miniature trace explode', async () => {
    vi.useFakeTimers();
    const before = state();
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(before, [
      event({ actorId: 'ally1', skillKey: 'skill.mina.stand-proud', targetId: 'e1',
        impacts: [{ combatantId: 'e1', vitalityDelta: 0, defeated: false, missed: false,
          appliedEffects: [{ key: 'mina.bomb', name: 'Bombe d’écho', kind: 'DamageOverTime' }] }] }),
      event({ kind: 'Tick', actorId: 'e1', skillKey: null, targetId: 'e1',
        impacts: [{ combatantId: 'e1', vitalityDelta: 1, defeated: false, missed: false,
          periodicEffect: { name: 'Trace de l’Écho sentinelle', sourceIds: ['ally1'] } }] }),
    ]));
    useTacticalCombatStore().setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await ui.apply('skill:strike', 'e1');
    await vi.advanceTimersByTimeAsync(motionTiming('fist', true).contactMs);
    expect(ui.talentStageCues.value).toEqual([]);
    await vi.advanceTimersByTimeAsync(1560);
    expect(ui.impactFeedback.value?.targets[0]?.targetId).toBe('e1');
    expect(ui.talentStageCues.value).toEqual([]);
  });

  it('replays the capacity increase and expiry of Dernier rempart without losing the HP delta', () => {
    const before = state();
    before.allies[0]!.combatant.maxVitality = before.allies[0]!.combatant.currentVitality = 100;
    const gain = event({
      actorId: 'ally1', skillKey: 'skill.porteur.dernier-rempart', targetId: 'ally1',
      impacts: [{ combatantId: 'ally1', vitalityDelta: -25, missed: false, defeated: false, vitalityCapacityOnly: true,
        maxVitalityBefore: 100, maxVitalityAfter: 125 }],
    });
    const restore = event({
      kind: 'Tick', actorId: 'ally1', skillKey: null, targetId: 'ally1',
      impacts: [{ combatantId: 'ally1', vitalityDelta: 25, missed: false, defeated: false, vitalityCapacityOnly: true,
        maxVitalityBefore: 125, maxVitalityAfter: 100 }],
    });
    const after = { ...before, allies: [{ ...before.allies[0]!, combatant: {
      ...before.allies[0]!.combatant, maxVitality: 125, currentVitality: 125,
    } }] };
    const getHero = (snap: ReturnType<typeof openingSnapshot>) => snap.fighters.find(fighter => fighter.id === 'ally1');
    const withoutBefore = openingSnapshot({ after, events: [gain] });
    expect(getHero(withoutBefore)).toMatchObject({ hp: 100, maxHp: 100 });
    const buffed = settleEvent(withoutBefore, gain, after);
    expect(getHero(buffed)).toMatchObject({ hp: 125, maxHp: 125 });
    expect(getHero(settleEvent(buffed, restore, before))).toMatchObject({ hp: 100, maxHp: 100 });
    expect(getHero(openingSnapshot({ after: before, events: [restore] }))).toMatchObject({ hp: 125, maxHp: 125 });
  });

  it.each([true, false])('replays the three Rafale strikes one by one with motion %s', async motion => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state(), after = state();
    const key = 'skill.porteur.rafale';
    before.allies[0]!.combatant.skills = [{ ...attack, key, displayName: 'Rafale', cooldown: 1 }];
    after.enemies[0] = unit('e1', 'Enemy', 'front', 0, 4);
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [1, 2, 3].map(damage =>
      event({ actorId: 'ally1', skillKey: key, skillName: 'Rafale', visual: 'sword', targetId: 'e1',
        impacts: [{ combatantId: 'e1', vitalityDelta: damage, defeated: false, missed: false }] }))));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion, false, () => motion))!;
    await ui.apply('skill:' + key, 'e1');
    if (motion) {
      expect(ui.poseCue.value).toBeNull();
      await vi.advanceTimersByTimeAsync(combatHudLeadMs);
    }
    expect(ui.poseCue.value?.motion).toBe('flurry');
    const timing = motionTiming('flurry', motion);
    const lead = timing.contactMs;
    const dwell = motion ? timing.durationMs - lead : 450;
    for (const [index, hp] of [9, 7, 4].entries()) {
      if (index > 0) await vi.advanceTimersByTimeAsync(dwell);
      expect(ui.resolvingAction.value).toBe(true);
      expect(ui.poseCue.value?.flurryChain).toBe(['opening', 'middle', 'closing'][index]);
      await vi.advanceTimersByTimeAsync(lead);
      expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(hp);
      expect(ui.journal.value.filter(entry => entry.action === 'Rafale')).toHaveLength(index + 1);
      expect(ui.resolvingAction.value).toBe(true);
    }
    await vi.advanceTimersByTimeAsync(1400);
    if (motion) {
      expect(ui.impactFeedback.value).toBeNull();
      expect(ui.resolvingAction.value).toBe(true);
      await vi.advanceTimersByTimeAsync(combatHudTailMs);
    }
    expect(ui.resolvingAction.value).toBe(false);
  });

  it('adds the active Frénésie rules to Contre-garde instead of hiding them in the talent tree', () => {
    const combat = state();
    combat.counterGuard = { porteurId: 'ally1', active: false, available: true };
    combat.allies[0]!.combatant.statusEffects = [{
      key: 'talent.porteur.frenesie', displayName: 'En frénésie', kind: 'StatModifier', stat: 'AttackPower',
      magnitude: 25, stacks: 1, perTickAmount: 0, ticksRemaining: 5001, isPermanent: false, isMagnitudePercentOfBaseStat: true,
    }];
    expect(liveCommands(combat).find(command => command.key === 'counter-guard')?.description)
      .toContain('Contre-garde annule le coup physique intercepté');
    expect(liveCommands(combat).find(command => command.key === 'counter-guard')?.description)
      .toContain('Les coups magiques sont interceptés normalement');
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
      ['run', 'map', 'ally1', false, 'ally1'], ['run', 'self', 'ally1', false, 'ally1'],
    ]);
  });

  it('places a newly started lineup once, even without enemy opening actions, and never on resume', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    saved.allies[0]!.rank = 'front';
    saved.allies[0]!.combatant.skills = [{ ...attack, legalTargetIds: ['e1', 'e2'] }];
    const strike = vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(saved));
    const move = vi.spyOn(combatApi, 'moveTacticalRank');
    store.setCombat(saved);
    store.playOpening([], saved);

    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    expect(ui.entranceStartedAt.value).not.toBeNull();
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.busy.value).toBe(true);
    await ui.apply('skill:strike', 'e2');
    expect(strike).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(faceoffDuration(true));
    expect(ui.entranceStartedAt.value).toBeNull();
    expect(ui.busy.value).toBe(false);
    await ui.apply('skill:strike', 'e2');
    expect(strike).toHaveBeenCalledExactlyOnceWith('run', 'strike', 'e2', false, 'ally1');
    expect(move).not.toHaveBeenCalled();
    expect(ui.entranceStartedAt.value).toBeNull();

    store.setCombat(saved); // same server snapshot used by reopening a saved active fight
    await nextTick();
    scope.stop();
    scope = effectScope();
    const reopened = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    expect(reopened.entranceStartedAt.value).toBeNull();
    expect(reopened.busy.value).toBe(false);
  });

  it('holds the initial replay and its face-off clock behind the incoming stage', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const after = state();
    after.allies[0]!.combatant.currentVitality = 6;
    store.setCombat(after);
    store.playOpening([event({ impacts: [{ combatantId: 'ally1', vitalityDelta: 4 }] })], after);
    let framePresented!: () => void;
    const frame = new Promise<void>(resolve => { framePresented = resolve; });
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true, true, undefined, undefined, () => frame))!;
    await vi.advanceTimersByTimeAsync(faceoffDuration(true) * 2);
    expect(ui.openingPhase.value).toBeNull();
    expect(ui.turnPresentation.value).toBeNull();
    expect(ui.busy.value).toBe(true);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'ally1')?.hp).toBe(10);

    framePresented();
    await nextTick();
    expect(ui.openingPhase.value).toBe('faceoff');
    expect(ui.entranceStartedAt.value).not.toBeNull();
    await vi.advanceTimersByTimeAsync(faceoffDuration(true) - 1);
    expect(ui.openingPhase.value).toBe('faceoff');
  });

  it('holds a three-second face-off before the rare warning and before the first enemy turn', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const after = state();
    after.enemies[0]!.combatant.rarity = 'Rare';
    after.allies[0]!.combatant.currentVitality = 0;
    after.allies[0]!.combatant.status = 'Defeated';
    after.enemies.push(unit('reinforcement', 'Enemy', 'front', 2));
    store.setCombat(after);
    store.playOpening([
      event({ kind: 'Turn', actorId: 'e1', impacts: [] }),
      event({ actorId: 'e1', targetId: 'ally1', impacts: [{ combatantId: 'ally1', vitalityDelta: 10 }] }),
      event({ actorId: 'e1', spawnedId: 'reinforcement', impacts: [] }),
    ], after);

    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true, true))!;
    expect(ui.openingPhase.value).toBe('faceoff');
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'ally1')?.hp).toBe(10);
    expect(ui.battle.value.fighters.some(fighter => fighter.id === 'reinforcement')).toBe(false);
    await vi.advanceTimersByTimeAsync(faceoffDuration(true) - 1);
    expect(ui.openingPhase.value).toBe('faceoff');
    expect(ui.turnPresentation.value).toBeNull();
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.openingPhase.value).toBe('rarity');
    expect(ui.busy.value).toBe(true);
    expect(ui.enemyPreview.value).toBeNull();

    ui.skipPresentation();
    await nextTick();
    expect(ui.openingPhase.value).toBeNull();
    expect(ui.turnPresentation.value?.id).toBe('e1');
    ui.skipTurnPresentation();
    await nextTick();
    expect(ui.enemyPreview.value?.phase).toBe('menu');
  });

  it('keeps a short, skippable static presentation in reduced motion', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    saved.enemies[0]!.combatant.rarity = 'Legendary';
    const motion = ref(false);
    store.setCombat(saved);
    store.playOpening([], saved);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion.value))!;
    expect(ui.entranceStartedAt.value).toBeNull();
    expect(ui.presenting.value).toBe(true);
    expect(ui.busy.value).toBe(true);
    await vi.advanceTimersByTimeAsync((faceoffDuration(false) + rarityDuration(false, 'legendary')) - 1);
    expect(ui.presenting.value).toBe(true);
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.presenting.value).toBe(false);

    motion.value = true;
    const fresh = { ...saved, id: 'next encounter' };
    store.setCombat(fresh);
    store.playOpening([], fresh);
    await nextTick();
    expect(ui.entranceStartedAt.value).not.toBeNull();
    motion.value = false;
    await nextTick();
    expect(ui.entranceStartedAt.value).toBeNull();
    expect(ui.presenting.value).toBe(true);
    ui.skipPresentation();
    await nextTick();
    expect(ui.presenting.value).toBe(false);
    expect(ui.busy.value).toBe(false);
  });

  it('reveals only the cast seal and fractures only its own marked ranks on release, even if nobody is hit', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    const first = { casterId: 'e1', ranks: ['front' as const] };
    const second = { casterId: 'e2', ranks: ['middle' as const] };
    saved.sentinelSeals = [second];
    store.setCombat(saved);
    store.playOpening([
      event({ skillKey: 'skill.hall.sentinel.seal', skillName: 'Sceau du Seuil', sentinelSeal: first }),
      event({ actorId: 'e2', skillKey: 'skill.hall.sentinel.seal', skillName: 'Sceau du Seuil', sentinelSeal: second }),
      event({ skillKey: 'skill.hall.sentinel.seal.release', skillName: 'Sceau du Seuil', automatic: true, groundRanks: ['front'] }),
    ], saved);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    expect(ui.sentinelSeals.value).toEqual([]);
    ui.skipPresentation();
    await nextTick();
    const cast = 600 + 650 + 900 + castLeadMs;
    await vi.advanceTimersByTimeAsync(cast - 1);
    expect(ui.sentinelSeals.value).toEqual([]);
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.sentinelSeals.value).toEqual([first]);
    await vi.advanceTimersByTimeAsync(actionDuration + cast);
    expect(ui.sentinelSeals.value).toEqual([first, second]);
    await vi.advanceTimersByTimeAsync(actionDuration + castLeadMs);
    expect(ui.sentinelSeals.value).toEqual([second]);
    expect(ui.sentinelFracture.value).toMatchObject({ ranks: ['front'] });
    expect(ui.impactFeedback.value).toBeNull();
    await vi.advanceTimersByTimeAsync(639);
    expect(ui.sentinelFracture.value).not.toBeNull();
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.sentinelFracture.value).toBeNull();
    expect(ui.sentinelSeals.value).toEqual([second]);
  });

  it('saves the actual enemy spell description in its journal entry across command responses', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const after = state();
    before.skillDescriptions = { claw: 'Une attaque de griffe issue du Catalogue.' };
    before.enemies[0]!.combatant.skills = [{ ...attack, key: 'claw', displayName: 'Griffe' }];
    const pass = vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [event({})]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('pass');
    await vi.advanceTimersByTimeAsync(600 + 650 + 900 + castLeadMs);
    expect(pass).toHaveBeenCalledOnce();
    expect(store.combat?.skillDescriptions).toEqual(before.skillDescriptions);
    expect(ui.journal.value.at(-1)).toMatchObject({
      action: 'Griffe', description: 'Une attaque de griffe issue du Catalogue.',
    });
  });

  it('replays consecutive opening actions using the announced center rather than a collateral impact', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const saved = state();
    const target = saved.allies[0]!;
    const enemy = saved.enemies[1]!;
    target.combatant.currentVitality = 6;
    enemy.rank = 'middle';
    store.setCombat(saved);
    const events = [
      event({ kind: 'Move', actorId: 'e2', previousRank: 'back', rank: 'middle' }),
      event({ impacts: [
        { combatantId: 'e1', vitalityDelta: 0, defeated: false, missed: false },
        { combatantId: 'ally1', vitalityDelta: 4, defeated: false, missed: false },
      ] }),
    ];
    await store.playOpening(events, saved);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    expect(ui.enemyPreview.value).toBeNull();
    await vi.advanceTimersByTimeAsync(faceoffDuration(false));
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', label: 'Se déplace : Milieu', phase: 'locked' });
    expect(ui.battle.value.fighters.find(f => f.id === 'e2')?.rank).toBe('back');
    expect(ui.battle.value.fighters.find(f => f.id === 'ally1')?.hp).toBe(10);
    await vi.advanceTimersByTimeAsync(900 + castLeadMs + actionDuration);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'menu' });
    await vi.advanceTimersByTimeAsync(600 + 650);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', label: 'Griffe', targetId: 'ally1', phase: 'locked' });
    expect(ui.battle.value.fighters.find(f => f.id === 'e2')?.rank).toBe('middle');
    await vi.advanceTimersByTimeAsync(900 + castLeadMs);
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
    expect(ui.entranceStartedAt.value).not.toBeNull();
    expect(ui.enemyPreview.value).toBeNull();
    await vi.advanceTimersByTimeAsync(faceoffDuration(true));
    expect(ui.enemyPreview.value?.phase).toBe('menu');
    await vi.advanceTimersByTimeAsync(600);
    expect(ui.enemyPreview.value).toMatchObject({
      options: ['Rugissement', 'Morsure', 'Griffe'], availableOptions: ['Rugissement', 'Morsure', 'Griffe'], cursor: 0, phase: 'browse',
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
    await vi.advanceTimersByTimeAsync(castLeadMs + actionDuration);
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
      impacts: [{ combatantId: 'ally1', vitalityDelta: lost, defeated: false, missed: false }],
    });
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [
      hit('e1', 'Griffe', 2), hit('e2', 'Crocs', 3),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    await ui.apply('pass');
    const lead = motionTiming(undefined, motion).contactMs;
    const hp = () => ui.battle.value.fighters.find(unit => unit.id === 'ally1')?.hp;

    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'menu' });
    expect(ui.resolvingAction.value).toBe(false);
    await vi.advanceTimersByTimeAsync(600 + 650 + 900);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'cast' });
    expect(ui.resolvingAction.value).toBe(true);
    expect(hp()).toBe(10);
    expect(ui.impactFeedback.value).toBeNull();
    const cast = ui.battle.value.last;
    expect(cast).toMatchObject({ actor: 'e1', target: 'ally1', action: 'enemy' });
    await vi.advanceTimersByTimeAsync(lead);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'impact' });
    expect(ui.battle.value.last).toBe(cast);
    expect(hp()).toBe(8);
    expect(ui.impactFeedback.value?.targets[0]?.labels[0]?.text).toBe('−2 PV');

    await vi.advanceTimersByTimeAsync(1399);
    expect(ui.enemyPreview.value?.actorId).toBe('e1');
    expect(ui.resolvingAction.value).toBe(true);
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.resolvingAction.value).toBe(false);
    await vi.advanceTimersByTimeAsync(160);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'menu' });
    await vi.advanceTimersByTimeAsync(600 + 650 + 900);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'cast' });
    expect(hp()).toBe(8);
    await vi.advanceTimersByTimeAsync(lead);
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
    const target = { combatantId: 'ally1', defeated: false, missed: false };
    vi.spyOn(combatApi, 'endTacticalTurn').mockResolvedValue(response(after, [
      event({ actorName: 'Sentinelle du Seuil', skillName: 'Injonction du seuil',
        impacts: [{ ...target, vitalityDelta: 0, effectiveness: 'Immune' }] }),
      event({ actorId: 'e2', actorName: 'Porteur de Plateau', skillName: 'Coup de plateau',
        impacts: [{ ...target, vitalityDelta: 12 }] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion))!;
    await ui.apply('pass');
    const lead = motionTiming(undefined, motion).contactMs;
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
    await vi.advanceTimersByTimeAsync(lead);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e1', phase: 'impact' });
    expect(feedback()).toEqual(['Immunisé']);
    expect(ui.journal.value.at(-1)).toMatchObject({ action: 'Injonction du seuil', results: [{ effects: [{ text: 'Immunisé' }] }] });
    expect(ui.impactFeedback.value).toMatchObject({ actorId: 'e1', label: 'Injonction du seuil' });
    expect(hp()).toBe(30);
    await vi.advanceTimersByTimeAsync(1399);
    expect(feedback()).toEqual(['Immunisé']);
    await vi.advanceTimersByTimeAsync(1);
    expect(feedback()).toBeUndefined();
    expect(ui.enemyPreview.value).toBeNull();
    await vi.advanceTimersByTimeAsync(160);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'menu' });
    await vi.advanceTimersByTimeAsync(600 + 650 + 900 + lead - 1);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'cast' });
    expect(feedback()).toBeUndefined();
    expect(hp()).toBe(30);
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'impact' });
    expect(feedback()).toEqual(['−12 PV']);
    expect(ui.journal.value.slice(-2).map(entry => entry.action)).toEqual(['Injonction du seuil', 'Coup de plateau']);
    expect(ui.journal.value.at(-1)?.results[0]?.effects).toEqual([{ text: '−12 PV', tone: 'damage' }]);
    expect(ui.impactFeedback.value).toMatchObject({ actorId: 'e2', label: 'Coup de plateau' });
    expect(hp()).toBe(18);
    await vi.advanceTimersByTimeAsync(1399);
    expect(feedback()).toEqual(['−12 PV']);
    await vi.advanceTimersByTimeAsync(1);
    expect(feedback()).toBeUndefined();
    expect(ui.busy.value).toBe(false);
  });

  it.each([true, false])('lets the HUD finish fading outside the impact sequence (motion: %s)', async motion => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state(), after = state();
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'strike', targetId: 'e1', impacts: [
        { combatantId: 'e1', vitalityDelta: 2, defeated: false, missed: false },
        { combatantId: 'e2', vitalityDelta: 3, defeated: false, missed: false },
      ] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => motion, false, () => motion))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.resolvingAction.value).toBe(true);
    if (motion) {
      expect(ui.poseCue.value).toBeNull();
      await vi.advanceTimersByTimeAsync(combatHudLeadMs - 1);
      expect(ui.poseCue.value).toBeNull();
      await vi.advanceTimersByTimeAsync(1);
    }
    expect(ui.poseCue.value?.target).toBe('e1');
    await vi.advanceTimersByTimeAsync(motion ? motionTiming(undefined, true).contactMs : castLeadMs);
    expect(ui.impactFeedback.value?.targets[0]?.targetId).toBe('e1');
    await vi.advanceTimersByTimeAsync(multiTargetReadMs(motion));
    expect(ui.impactFeedback.value?.targets[0]?.targetId).toBe('e2');
    expect(ui.resolvingAction.value).toBe(true);
    await vi.advanceTimersByTimeAsync(1400);
    expect(ui.impactFeedback.value).toBeNull();
    if (motion) {
      expect(ui.resolvingAction.value).toBe(true);
      expect(ui.poseCue.value).toBeNull();
      await vi.advanceTimersByTimeAsync(combatHudTailMs - 1);
      expect(ui.resolvingAction.value).toBe(true);
      await vi.advanceTimersByTimeAsync(1);
    }
    expect(ui.resolvingAction.value).toBe(false);
    expect(ui.busy.value).toBe(false);
  });

  it('shows authoritative impacts on every affected unit without animations, including guard, misses, dodges and immunities', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const after = state();
    before.enemies.push(unit('e3', 'Enemy', 'back', 2, 10));
    after.enemies.push(unit('e3', 'Enemy', 'back', 2, 10));
    after.enemies[0]!.combatant.currentVitality = 6;
    after.allies[1] = unit('ally2', 'Player', 'middle', 1, 4);
    const impacts = [
      { combatantId: 'e1', vitalityDelta: 4, defeated: false, missed: false, guardAbsorbed: 3 },
      { combatantId: 'e2', vitalityDelta: 0, defeated: false, missed: true, guardGranted: 8 },
      { combatantId: 'ally2', vitalityDelta: -4, defeated: false, missed: false,
        appliedEffects: [{ key: 'poison', name: 'Tasse retournée', kind: 'DamageOverTime' }] },
      { combatantId: 'ally1', vitalityDelta: 0, defeated: false, missed: false, effectiveness: 'Immune' as const },
      { combatantId: 'e3', vitalityDelta: 0, defeated: false, missed: false, dodged: true },
    ];
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'strike', skillName: 'Frappe', targetId: 'e1', impacts }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('skill:strike', 'e1');
    expect(ui.resolvingAction.value).toBe(true);
    expect(ui.poseCue.value).toMatchObject({ actor: 'ally1', target: 'e1', action: 'strike' });
    expect(ui.battle.value.fighters.find(unit => unit.id === 'e1')?.hp).toBe(10);
    expect(ui.impactFeedback.value).toBeNull();
    await vi.advanceTimersByTimeAsync(castLeadMs);
    const feedback = [
      { targetId: 'e1', labels: [{ kind: 'damage', text: '−4 PV' }, { kind: 'guard', text: '3 absorbés' }] },
      { targetId: 'e2', labels: [{ kind: 'guard', text: '+8 garde' }, { kind: 'miss', text: 'Raté' }] },
      { targetId: 'ally2', labels: [{ kind: 'heal', text: '+4 PV' }, { kind: 'status', text: 'Dégâts sur la durée' }] },
      { targetId: 'ally1', labels: [{ kind: 'immune', text: 'Immunisé' }] },
      { targetId: 'e3', labels: [{ kind: 'dodge', text: 'Esquivé' }] },
    ];
    for (const [index, target] of feedback.entries()) {
      if (index) await vi.advanceTimersByTimeAsync(multiTargetReadMs(false));
      expect(ui.impactFeedback.value?.targets).toEqual([target]);
      expect(ui.busy.value).toBe(true);
      expect(ui.resolvingAction.value).toBe(true);
    }
    await vi.advanceTimersByTimeAsync(1399);
    expect(ui.impactFeedback.value).not.toBeNull();
    await vi.advanceTimersByTimeAsync(1);
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.battle.value.last?.message).toContain('e1 : −4 PV, 3 absorbés');
    expect(ui.battle.value.last?.message).toContain('ally2 : +4 PV');
    expect(ui.busy.value).toBe(false);
    expect(ui.resolvingAction.value).toBe(false);
  });

  it('finishes each target’s feedback before revealing the next and cancelling cannot leak a later hit', async () => {
    vi.useFakeTimers();
    const before = state(), after = state();
    const store = useTacticalCombatStore();
    const base = { defeated: false, missed: false };
    const skill = vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'strike', targetId: 'e1', impacts: [
        { ...base, combatantId: 'e2', vitalityDelta: 2 },
        { ...base, combatantId: 'e1', vitalityDelta: 4 },
        { ...base, combatantId: 'e2', vitalityDelta: 1, guardAbsorbed: 3 },
      ] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => true))!;
    await ui.apply('skill:strike', 'e1');
    await vi.advanceTimersByTimeAsync(motionTiming(undefined, true).contactMs);
    expect(ui.impactFeedback.value?.targets).toEqual([
      { targetId: 'e2', labels: [{ kind: 'damage', text: '−3 PV' }, { kind: 'guard', text: '3 absorbés' }] },
    ]);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e2')?.hp).toBe(7);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(10);
    expect(ui.journal.value).toHaveLength(0);
    await ui.apply('skill:strike', 'e1');
    expect(skill).toHaveBeenCalledOnce();
    store.setCombat({ ...before, id: 'next' });
    await vi.advanceTimersByTimeAsync(5000);
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.resolvingAction.value).toBe(false);
    expect(ui.journal.value).toHaveLength(0);
    expect(ui.battle.value.fighters.find(fighter => fighter.id === 'e1')?.hp).toBe(10);
  });

  it('keeps critical and affinity independent per target and styles damage absorbed by guard', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const before = state();
    const after = state();
    after.enemies[1] = unit('e2', 'Enemy', 'middle', 1);
    const impact = { vitalityDelta: 0, defeated: false, missed: false };
    vi.spyOn(combatApi, 'useTacticalSkill').mockResolvedValue(response(after, [
      event({ actorId: 'ally1', skillKey: 'strike', targetId: 'e1', impacts: [
        { ...impact, combatantId: 'e1', vitalityDelta: 9, effectiveness: 'Weak', critical: true },
        { ...impact, combatantId: 'e2', guardAbsorbed: 4, effectiveness: 'Resistant' },
        { ...impact, combatantId: 'ally1', effectiveness: 'Immune' },
      ] }),
    ]));
    store.setCombat(before);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    await ui.apply('skill:strike', 'e1');
    await vi.advanceTimersByTimeAsync(castLeadMs);
    const feedback = [
      { targetId: 'e1', quality: { critical: true, affinity: 'Weak' }, labels: [{ kind: 'damage', text: '−9 PV' }] },
      { targetId: 'e2', quality: { critical: false, affinity: 'Resistant' }, labels: [{ kind: 'guard', text: '4 absorbés' }] },
      { targetId: 'ally1', labels: [{ kind: 'immune', text: 'Immunisé' }] },
    ];
    for (const [index, target] of feedback.entries()) {
      if (index) await vi.advanceTimersByTimeAsync(multiTargetReadMs(false));
      expect(ui.impactFeedback.value?.targets).toMatchObject([target]);
    }
    expect(ui.impactFeedback.value?.targets[0]?.quality).toBeUndefined();
    expect(ui.journal.value.at(-1)?.results.map(row => row.effects.map(effect => effect.text))).toEqual([
      ['−9 PV', 'Super efficace', 'Coup critique'], ['4 absorbés par la garde', 'Peu efficace'], ['Immunisé'],
    ]);
  });

  it('rehydrates lethal opening playback before presenting the terminal result', async () => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const defeated = state('Failed');
    defeated.allies[0] = unit('ally1', 'Player', 'back', 0, 0);
    store.setCombat(defeated);
    await store.playOpening([event({
      impacts: [{ combatantId: 'ally1', vitalityDelta: 7, defeated: true, missed: false }],
    })], defeated);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    expect(ui.battle.value.fighters[0]?.hp).toBe(7);
    expect(ui.terminal.value).toBeNull();
    expect(ui.commands.value).toEqual([]);
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.presenting.value).toBe(true);
    ui.skipPresentation();
    await nextTick();
    expect(ui.enemyPreview.value?.phase).toBe('menu');
    expect(ui.battle.value.fighters[0]?.hp).toBe(7);
    await vi.advanceTimersByTimeAsync(600 + 650 + 900 + castLeadMs);
    expect(ui.battle.value.fighters[0]?.hp).toBe(0);
    expect(ui.impactFeedback.value?.targets[0]?.labels[0]?.text).toBe('−7 PV');
    expect(ui.terminal.value).toBeNull();
    await vi.advanceTimersByTimeAsync(1400);
    expect(ui.terminal.value).toBe('Failed');
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.busy.value).toBe(false);
  });

  it.each(['clear', 'replace'])('cancels the pending hit in a long opening when the store is reset (%s)', async (mode) => {
    vi.useFakeTimers();
    const store = useTacticalCombatStore();
    const after = state();
    after.enemies[0]!.combatant.currentVitality = 6;
    after.enemies[0]!.combatant.guard = 3;
    after.enemies[1] = unit('e2', 'Enemy', 'middle', 1);
    const impact = { combatantId: 'e1', vitalityDelta: 0, defeated: false, missed: false };
    const events = [
      event({ skillName: 'Garde', targetId: 'e1', impacts: [{ ...impact, guardGranted: 8 }] }),
      event({ kind: 'Tick', skillName: null, targetId: 'e1', impacts: [
        { ...impact, vitalityDelta: 2 }, { ...impact, vitalityDelta: -1 },
      ] }),
      event({ kind: 'Move', actorId: 'e2', previousRank: 'back', rank: 'middle' }),
      event({ actorId: 'e2', skillName: 'Riposte', targetId: 'e1', impacts: [
        { ...impact, vitalityDelta: 3, guardAbsorbed: 5, effectiveness: 'Resistant' },
      ] }),
    ];
    store.setCombat(after);
    await store.playOpening(events, after);
    const ui = scope.run(() => useLiveSideBattle(() => 'run', () => false))!;
    const fighter = (id: string) => ui.battle.value.fighters.find(unit => unit.id === id);
    expect(fighter('e1')).toMatchObject({ hp: 10, guard: 0 });
    expect(fighter('e2')?.rank).toBe('back');
    await vi.advanceTimersByTimeAsync(faceoffDuration(false) + 600 + 650 + 900 + castLeadMs);
    expect(fighter('e1')).toMatchObject({ hp: 10, guard: 8 });
    expect(ui.impactFeedback.value?.targets[0]?.labels).toEqual([{ kind: 'guard', text: '+8 garde' }]);
    await vi.advanceTimersByTimeAsync(1400 + 160);
    expect(fighter('e1')).toMatchObject({ hp: 9, guard: 8 });
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.impactFeedback.value?.periodic).toBe(true);
    expect(ui.impactFeedback.value?.targets[0]?.labels).toEqual([
      { kind: 'damage', text: '−2 PV' }, { kind: 'heal', text: '+1 PV' },
    ]);
    await vi.advanceTimersByTimeAsync(1400 + 160 + 900 + castLeadMs + actionDuration);
    expect(fighter('e2')?.rank).toBe('middle');
    await vi.advanceTimersByTimeAsync(600 + 650 + 900);
    expect(ui.enemyPreview.value).toMatchObject({ actorId: 'e2', phase: 'cast', label: 'Riposte' });
    expect(fighter('e1')).toMatchObject({ hp: 9, guard: 8 });
    expect(ui.impactFeedback.value).toBeNull();

    if (mode === 'clear') store.clearCombat();
    else {
      const replacement = { ...state(), id: 'replacement', roundNumber: 5 };
      replacement.enemies[0]!.combatant.currentVitality = 4;
      replacement.enemies[0]!.combatant.guard = 2;
      store.setCombat(replacement);
    }
    await nextTick();
    await vi.advanceTimersByTimeAsync(20_000);
    expect(ui.enemyPreview.value).toBeNull();
    expect(ui.impactFeedback.value).toBeNull();
    expect(ui.poseCue.value).toBeNull();
    expect(ui.battle.value.last).toBeNull();
    expect(ui.busy.value).toBe(false);
    if (mode === 'clear') expect(ui.battle.value.fighters).toEqual([]);
    else {
      expect(ui.battle.value.round).toBe(5);
      expect(fighter('e1')).toMatchObject({ hp: 4, guard: 2 });
    }
  });

  it('restores tactical initiative and rank after reload without an invented active enemy', async () => {
    const store = useTacticalCombatStore();
    const saved = state();
    saved.activeCombatantId = 'ally2';
    saved.allies[1] = unit('ally2', 'Player', 'middle', 1, 7);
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
