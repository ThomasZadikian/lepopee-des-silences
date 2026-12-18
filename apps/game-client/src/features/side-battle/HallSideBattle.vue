<script setup lang="ts">
import PaintedFxLayer from './PaintedFxLayer.vue';
import MinaSuspendedTargets from './MinaSuspendedTargets.vue';
import { isTimeSuspended } from './minaTimeSuspension';
import PaintedPorteurTrace from './PaintedPorteurTrace.vue';
import { targetHaloColors, targetHaloPeriodMs } from './targetHalo';
import { sentinelFloorPhase } from './paintedGroundFx';
import { porteurFlow } from './paintedPorteurFlow';
import { palaceInk } from './palaceInk';
import { usePaintedBattleFx } from './usePaintedBattleFx';
import { followsInterposingGuard } from './guardSignature';
import { computed, nextTick, onBeforeUnmount, onMounted, provide, ref, shallowRef, useId, watch } from 'vue';
import { currentActor, hasAllyProtectionAura, hasRearProtectionAura, type Fighter } from './battle';
import BattleConditionStrip from './BattleConditionStrip.vue';
import { battleStatusTooltipOwner } from './battleStatusTooltipOwner';
import ProtectionBadge from './ProtectionBadge.vue';
import { collectiveGuardEffectKey, counterGuardDescription, firmGuardDescription, frenzyCounterGuardDescription, frenzyEffectKey, secondOpeningDescription, gardeDuration, rankWideBondSkillKey, remainingEffectTurns } from './porteurTalentEffects';
import EnemyBattleDossier from './EnemyBattleDossier.vue';
import { useEmotionalRegisterCatalog } from '../emotional-registers/store';
import BattleVerdict from './BattleVerdict.vue';
import BattleJournal from './BattleJournal.vue';
import DamageMeterDialog from './DamageMeterDialog.vue';
import BattleTurnCard from './BattleTurnCard.vue';
import BattleOpeningCard from './BattleOpeningCard.vue';
import HimlitRewriteEffect from './HimlitRewriteEffect.vue';
import { rewriteCrossMs } from './himlitDuel';
import ImportantBattleDialogue from './ImportantBattleDialogue.vue';
import { preloadDialogueExpressions } from '../dialogue/dialoguePortraitPreload';
import { usePalaceDialogueHistory } from '../dialogue/dialogueHistory';
import BattleAtmosphere from './BattleAtmosphere.vue';
import BattleResourceBars from './BattleResourceBars.vue';
import { battleEnemyRarity, enemyNameRarityAttrs } from './battleRarity';
import './battlePalette.css';
import { formationKey, formationMotion, sampleFormationMotion } from './tacticalFormation';
import { rankSlideMs } from './rankBoard';
import { heroPortrait } from './heroPortraits';
import BattleInitiative from './BattleInitiative.vue';
import BattleActionButton from './BattleActionButton.vue';
import BattleSkillCooldown from './BattleSkillCooldown.vue';
import PorteurSpellArtwork from './PorteurSpellArtwork.vue';
import NativeStrikeVfx from './NativeStrikeVfx.vue';
import MannequinSpellVfx from './MannequinSpellVfx.vue';
import PlateauSignatureVfx from './PlateauSignatureVfx.vue';
import WatcherLanternVfx from './WatcherLanternVfx.vue';
import { hasWatcherBlueFire } from './watcherLantern';
import CombatMotionTrace from './CombatMotionTrace.vue';
import StandProudApparition from './StandProudApparition.vue';
import BattleTalentStageEffect from './BattleTalentStageEffect.vue';
import BattleSpellFootprint from './BattleSpellFootprint.vue';
import { watcherSignatureFootprint } from './watcherSignatureEffects';
import { supportSignatureFootprint } from './supportSignatures';
import { hallSignatureFootprint } from './hallEnemyEffects';
import { spellArtFootprint, spellContactFootprint, spellFootprintStyle, type SpellFootprintTone } from './spellFootprint';
import SentinelGroundEffect from './SentinelGroundEffect.vue';
import { journalFighterName } from './battleJournal';
import { entranceHighlight } from './battleEntrance';
import CharacterSpriteFrame from './CharacterSpriteFrame.vue';
import { characterSpriteFor, characterSpritesEnabled, combatSpriteView, spriteBody, spriteCell, spriteFoot } from './characterSprites';
import { asSvgPath, profileDesigns } from './figureProfiles';
import { placeFighterFrames } from './fighterFramePlacement';
import { projectActionFrame, projectFormation, projectRankLanes, projectSpellFootprint, projectSpellGroundWave, type BattleAnchors } from './formation';
import { defeatDuration, motionCueDuration, motionCueProgress, motionContactMs, createInterposeTracker, entranceDelay, entranceTravelDuration, foregroundFighterIds, motionForCue, reliefRig } from './poses';
import BattleImpactReadout from './BattleImpactReadout.vue';
import { rankLabels, type CombatRank } from './ranks';
import { combatHudFadeMs } from './combatHudTiming';
import { useLiveSideBattle, turnPresentationMs, type LiveCommand } from './liveBattle';
import { commandVitalityCost, targetPreviewLabel } from './targetPreview';
import type { TacticalTargetPreviewDto } from '../combat/types/combatContracts';
import { HALL_ROOM_KEY, hallDoorAnchors } from '../infinite-way/hallDecor';
import { hallDioramaEnabled } from '../infinite-way/hallDioramaFlag';
import { isDeveloperIslandRoom } from '../infinite-way/islandDecor';
import IslandScenerySvg from '../infinite-way/IslandScenerySvg.vue';
import HallCombatBackdrop from './HallCombatBackdrop.vue';
import PalierTomeFrame from './PalierTomeFrame.vue';
import { PALIER_ROOM_KEY, palierCombatBackdropUrl, palierEnemyVisual, TOME_FIGURE } from './palierCombatArt';
import { battleArtMissing, fighterIllustration, illustratedCombat, type BattleIllustrationPose } from './illustratedCombat';
import RoomClimateEffects from '../room-climate/RoomClimateEffects.vue';
import type { RoomDto } from '../runs/types/runTypes';
import type { createSideBattleScene } from './scene';

const props = defineProps<{ motion: boolean; runId: string; roomName?: string; room?: RoomDto }>();
const sharedHall = computed(() => props.room?.catalogRoomKey === HALL_ROOM_KEY);
const illustratedHall = ref(false);
watch(sharedHall, () => { illustratedHall.value = false; });
const sharedDiorama = computed(() => sharedHall.value && hallDioramaEnabled());
const sharedPalier = computed(() => props.room?.catalogRoomKey === PALIER_ROOM_KEY);
// The cast is shared by every stage; room keys select only the scenery.
const illustratedRoom = true;
const sharedIsland = computed(() => isDeveloperIslandRoom(props.room?.catalogRoomKey));
const stageDoors = computed(() => hallDoorAnchors(props.room?.nodes ?? []));
const emit = defineEmits<{ finished: [status: 'Completed' | 'Failed' | 'Escaped']; sceneReady: []; scriptedDefeat: [] }>();
const dialog = ref<HTMLDialogElement>();
const stage = ref<HTMLDivElement>();
const controlMenu = ref<HTMLElement>();
const controlToggle = ref<HTMLButtonElement>();
const controlsOpen = ref(false);
const controlsId = useId();
function danger(fighter: Fighter) {
  const rarity = fighter.side === 'enemy' ? battleEnemyRarity(fighter.rarity) : undefined;
  return rarity?.code !== 'common' ? rarity : undefined;
}
function closeControls(restoreFocus = false) {
  controlsOpen.value = false;
  if (restoreFocus) controlToggle.value?.focus();
}
function dismissOutsideControls(event: PointerEvent) {
  if (controlsOpen.value && event.target instanceof Node && !controlMenu.value?.contains(event.target))
    closeControls();
}
const actionBar = ref<HTMLElement>();
const submenuBar = ref<HTMLElement>();
const targetBar = ref<HTMLElement>();
const hasScene = ref(false);
const liveKey = ref<string | null>(null);
type ActionPage = 'general' | 'spells' | 'items' | 'ally';
const actionPage = ref<ActionPage>('general');
const hovered = ref<string | null>(null);
const pointerTarget = ref<string | null>(null);
const keyboardTarget = ref<string | null>(null);
const pickedEnemy = ref<string | null>(null);
const inspectedHover = ref<string | null>(null);
const unavailableArt = shallowRef(new Set<string>());
const inspectionId = ref<string | null>(null);
const inspection = ref<HTMLElement>();
const anchors = shallowRef<BattleAnchors>({});
const aspect = ref(16 / 9);
const motionOverride = ref<boolean>();
const reduceMotion = typeof window !== 'undefined' ? window.matchMedia?.('(prefers-reduced-motion: reduce)') : undefined;
const motionReduced = ref(reduceMotion?.matches ?? false);
const syncReducedMotion = (event: MediaQueryListEvent) => { motionReduced.value = event.matches; };
const motionEnabled = computed(() => !motionReduced.value && (motionOverride.value ?? props.motion));
const motionKey = 'leds.infinite-way.hall.motion';
if (typeof window !== 'undefined') {
  try {
    const saved = window.localStorage.getItem(motionKey);
    if (saved === 'on' || saved === 'off') motionOverride.value = saved === 'on';
    else if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) motionOverride.value = false;
  } catch { /* local storage can be disabled */ }
}
let prepareAnimation: ReturnType<typeof usePaintedBattleFx>['prepare'] | undefined;
const live = useLiveSideBattle(() => props.runId, () => motionEnabled.value, true,
  () => motionEnabled.value && (typeof window === 'undefined' || !window.matchMedia?.('(prefers-reduced-motion: reduce)').matches),
  event => prepareAnimation?.(event));
const sconcesExtinguished = computed(() => live.hallSconcesExtinguished?.value ?? !!props.room?.hallSconcesExtinguished);
const battle = live.battle;
const stageBattle = live.stageBattle ?? battle;
const dialogueCast = computed(() => [...new Set(battle.value.fighters.map(fighter => fighter.figure))].sort().join(','));
watch(dialogueCast, cast => {
  if (cast) preloadDialogueExpressions(cast.split(','));
}, { immediate: true });
const damageMeter = computed(() => live.damageMeter?.value ?? null);
const damageMeterContext = computed(() => live.damageMeterContext?.value ?? undefined);
const damageMeterOpen = ref(false);
watch(() => damageMeterContext.value?.combatId, () => { damageMeterOpen.value = false; });
function openDamageMeter(event: MouseEvent) {
  if (!damageMeter.value || live.busy.value) return;
  if (event.currentTarget instanceof HTMLButtonElement) event.currentTarget.focus({ preventScroll: true });
  damageMeterOpen.value = true;
}
const turnCard = computed(() => live.turnPresentation?.value ?? null);
watch(turnCard, (next, previous) => {
  if (next) closeControls();
  else if (previous && !live.busy.value && actor.value?.side === 'ally') focusAction();
  else if (previous) dialog.value?.focus();
});
const allyInspection = ref<string | null>(null);
const moveSubmitting = ref(false);
const resolvingAction = computed(() => live.resolvingAction?.value === true);
const entering = computed(() => live.presenting?.value === true || live.entranceStartedAt.value !== null);
const openingPhase = computed(() => live.openingPhase?.value ?? 'faceoff');
const openingHighlight = computed(() => entering.value ? entranceHighlight(battle.value.fighters) : null);
const openingFeatured = computed(() => {
  const highlight = openingHighlight.value;
  const fighter = battle.value.fighters.find(unit => unit.id === highlight?.id);
  if (!fighter || !highlight) return undefined;
  const label = danger(fighter)?.label;
  if (!label) return undefined;
  return { fighter, rarity: highlight.rarity, label, name: journalFighterName(battle.value.fighters, fighter.id) ?? fighter.name };
});
function skipEntrance() {
  const skipFocused = document.activeElement?.hasAttribute('data-skip-entrance');
  live.skipPresentation?.();
  if (skipFocused) void nextTick(() => {
    if (actor.value?.side === 'ally' && !live.busy.value) focusAction();
    else dialog.value?.focus();
  });
}
const verdict = computed(() => {
  if (live.busy.value) return null;
  if (live.terminal.value === 'Completed') return 'victory';
  if (live.terminal.value === 'Failed') return 'defeat';
  if (live.terminal.value === 'Escaped') return 'escape';
  return null;
});
const visibleBattleDialogue = computed(() => entering.value || turnCard.value || verdict.value
  ? null : live.battleDialogue?.value);
const remember = usePalaceDialogueHistory()?.conversation(() => `Combat · ${props.roomName || 'Le Palais'}`);
const transcribedSpeech = new WeakSet();
watch(visibleBattleDialogue, (speech) => {
  if (!speech || transcribedSpeech.has(speech)) return;
  transcribedSpeech.add(speech);
  remember?.(speech.line);
}, { immediate: true, flush: 'post' });
// The native guard still exists in the engine and replay, not in the action bars.
const nativeGuardCommands = new Set(['skill:action.basic.guard', 'skill:skill.basic.guard']);
const visibleCommands = computed(() => live.commands.value.filter(command => !nativeGuardCommands.has(command.key)));
const selectedLive = computed(() => visibleCommands.value.find(command => command.key === liveKey.value));
const choiceOpen = computed(() => Boolean(selectedLive.value && (liveKey.value === 'move' || selectedLive.value.formationChoices?.length || selectedLive.value.needsTarget)));
const rootInactive = computed(() => actionPage.value !== 'general' || choiceOpen.value);
const basicActionKeys = ['action.basic.attack', 'skill:skill.basic.strike'];
const isBasicAction = (command: LiveCommand) => basicActionKeys.includes(command.key);
function commandPage(command: LiveCommand): ActionPage {
  if (command.key === 'ally') return 'ally';
  if (command.key === 'counter-guard') return 'spells';
  if (command.key.startsWith('item:')) return 'items';
  if (command.key.startsWith('skill:') && !isBasicAction(command)) return 'spells';
  return 'general';
}
const generalCommands = computed(() => visibleCommands.value.filter(command => commandPage(command) === 'general'));
const actionPageTitle = computed(() => actionPage.value === 'spells' ? 'Techniques'
  : actionPage.value === 'items' ? 'Objets' : 'Allié');
const basicActions = computed(() => basicActionKeys.flatMap(key =>
  generalCommands.value.filter(command => command.key === key),
));
const generalActions = computed(() => generalCommands.value.filter(command => !isBasicAction(command)));
const submenuCommands = computed(() => actionPage.value === 'general'
  ? [] : visibleCommands.value.filter(command => commandPage(command) === actionPage.value));
const restrictions = (commands: LiveCommand[]) => [...new Set(
  commands.flatMap(command => command.unavailableReason ? [command.unavailableReason] : []),
)];
const generalRestrictions = computed(() => restrictions(generalCommands.value));
const submenuRestrictions = computed(() => restrictions(submenuCommands.value));
const announcement = computed(() => live.enemyPreview.value ?? null);
const enemyThreats = computed(() => live.enemyThreats.value);
const enemyThreatLabels = computed(() => (enemyThreats.value?.targetIds ?? [])
  .map(id => journalFighterName(battle.value.fighters, id)).filter(Boolean));
const livePose = computed(() => live.poseCue.value ?? null);
const rewrite = computed(() => live.rewriteEffect?.value ?? null);
const duelEnded = computed(() => live.terminal.value === 'ScriptedDefeat');
watch(duelEnded, (ended) => { if (ended) emit('scriptedDefeat'); }, { immediate: true, flush: 'post' });
const rewritePose = computed(() => battle.value.fighters.find(fighter => fighter.himlitDuelPose)?.himlitDuelPose);
const registers = useEmotionalRegisterCatalog();
const registerChoice = ref('');
watch(liveKey, () => { registerChoice.value = ''; }, { flush: 'sync' });
const chosenRegister = computed(() => registers.definitionOf(registerChoice.value || selectedLive.value?.register));
function registerLabel(code: string) {
  const fallbacks: Record<string, string> = { neutral: 'Neutre', deni: 'Déni', melancolie: 'Mélancolie', memoire: 'Mémoire' };
  return registers.definitionOf(code)?.displayName ?? fallbacks[code] ?? code.charAt(0).toUpperCase() + code.slice(1);
}
const enemyMenuRows = computed(() => {
  const cue = announcement.value;
  if (!cue?.options.length) return [];
  const roster = cue.category === 'Attaque' || cue.category === 'Garde' ? undefined
    : battle.value.fighters.find(fighter => fighter.id === cue.actorId)?.enemyTalentSkillNames;
  const labels = [...new Set([...(roster ?? []), ...cue.options, ...Object.keys(cue.optionCooldowns ?? {})])];
  const available = new Set(cue.availableOptions ?? cue.options);
  const selected = cue.cursor === undefined ? undefined : cue.options[cue.cursor];
  return labels.filter(label => label.trim().toLowerCase() !== 'garde').map(label => ({
    label, unavailable: !available.has(label), highlighted: label === selected,
    cooldown: available.has(label) ? undefined : cue.optionCooldowns?.[label],
  }));
});
function enemyOptionRegister(option: string) {
  return registers.definitionOf(actor.value?.spellRegistersByName?.[option]);
}
provide(battleStatusTooltipOwner, ref<string>());
const frameConditions = computed(() => Object.fromEntries(battle.value.fighters.map(fighter => [
  fighter.id, [...(fighter.periodicEffects ?? []), ...(fighter.otherEffects ?? []).filter(effect => effect.key !== collectiveGuardEffectKey)],
])));
const collectiveGuard = computed(() => Object.fromEntries(battle.value.fighters.flatMap(fighter => {
  const effect = fighter.otherEffects?.find(effect => effect.key === collectiveGuardEffectKey);
  if (!effect) return [];
  return [[fighter.id, {
    turns: effect.isPermanent ? undefined : remainingEffectTurns(effect.ticksRemaining, true),
    detail: ['Garde collective : −10 % de dégâts subis, quel que soit le rang.',
      gardeDuration(effect.ticksRemaining), 'Ne se cumule pas avec la réduction de Protection arrière liée au rang.'].filter(Boolean).join(' '),
  }] as const];
})));

function frameRegister(fighter: Fighter) {
  const cue = announcement.value;
  const enemySkill = cue && cue.actorId === fighter.id && ['locked', 'cast', 'impact'].includes(cue.phase)
    ? cue.skillKey : null;
  const allySkill = actor.value?.id === fighter.id && fighter.side === 'ally'
    && selectedLive.value?.key.startsWith('skill:') ? selectedLive.value.key.slice('skill:'.length) : null;
  const key = allySkill ?? enemySkill;
  return registers.definitionOf((key ? fighter.spellRegisters?.[key] : null) || fighter.attackRegister);
}
function tooltipSide(id: string) {
  const x = points.value[id]?.x ?? 50;
  return x < 22 ? 'left' : x > 78 ? 'right' : 'center';
}

// Keep the full replay roster for impact coordinates and rules; only living units have a world figure.
const sceneFighters = computed(() => stageBattle.value.fighters.filter(unit => unit.hp > 0));
const warnedArt = new Set<string>();
watch(sceneFighters, fighters => {
  for (const fighter of fighters) {
    if (!fighter.sourceKey || !battleArtMissing(fighter) || warnedArt.has(fighter.sourceKey)) continue;
    warnedArt.add(fighter.sourceKey);
    console.warn('[Combat illustré] Illustration manquante :', fighter.sourceKey, fighter.side, fighter.figure);
  }
}, { immediate: true });
// Warm SVG variant images along with their owners regardless of the scenery.
const warmedPoses = new Set<string>();
watch(sceneFighters, fighters => {
  if (typeof Image === 'undefined') return;
  for (const [figure, pose] of [['majordome', 'majordome-reverence'], ['himlit', 'himlit-accueil']] as const) {
    if (!fighters.some(fighter => fighter.figure === figure && fighter.side === 'enemy')) continue;
    const url = illustratedCombat(figure, 'enemy', pose)?.combatUrl;
    if (!url || warmedPoses.has(url)) continue;
    warmedPoses.add(url);
    const image = new Image();
    image.src = url;
    void image.decode?.().catch(() => {});
  }
}, { immediate: true });
const visibleFrames = computed(() => battle.value.fighters.filter(unit => unit.side === 'ally' || unit.hp > 0));
const fallback = computed(() => projectFormation(stageBattle.value.fighters, aspect.value, undefined, undefined, illustratedRoom));
const lanes = computed(() => projectRankLanes(aspect.value, battle.value.fighters, illustratedRoom));
const sentinelFracture = computed(() => live.sentinelFracture?.value ?? null);
const markedRanks = computed(() => new Set((live.sentinelSeals?.value ?? []).flatMap(seal => seal.ranks)));
const safeRanks = computed(() => new Set((live.sentinelSeals?.value ?? []).flatMap(seal => seal.safeRank ? [seal.safeRank] : [])));
const markedSealLanes = computed(() => lanes.value.filter(lane => lane.side === 'ally' && markedRanks.value.has(lane.rank)));
const fractureLanes = computed(() =>
  lanes.value.filter(lane => lane.side === 'ally' && sentinelFracture.value?.ranks.includes(lane.rank)));
const sealAnnouncement = computed(() => {
  const ranks = [...markedRanks.value].map(rank => rankLabels[rank]).join(', ');
  const safe = [...safeRanks.value].filter(rank => !markedRanks.value.has(rank)).map(rank => rankLabels[rank]).join(', ');
  return ranks ? `Sceau de la Sentinelle : ${ranks}.${safe ? ` Rang sûr : ${safe}.` : ''}` : '';
});
const poseSerial = ref(0);
const sprites = characterSpritesEnabled();
const spriteKey = (fighter: Fighter) => characterSpriteFor(fighter, sprites);
const palierTome = (fighter: Fighter) => fighter.side === 'enemy' && fighter.figure === TOME_FIGURE;
const palierCreature = (fighter: Fighter) => sharedPalier.value && fighter.side === 'enemy' && !!palierEnemyVisual(fighter.figure);
const illustrationPose = computed<{ id: string; pose: BattleIllustrationPose } | null>(() => {
  const cue = announcement.value;
  if (!cue || livePose.value?.actor !== cue.actorId || !(cue.phase === 'cast' || cue.phase === 'impact'))
    return null;
  const source = battle.value.fighters.find(fighter => fighter.id === cue.actorId);
  if (source?.figure === 'majordome' && source.side === 'enemy'
    && (cue.skillKey === 'skill.hall.butler.bow' || cue.skillKey === 'skill.hall.butler.bow-fear')) {
    return { id: cue.actorId, pose: 'majordome-reverence' };
  }
  // Him'Lit welcomes the heroes in the existing cutscene, not in a reliable
  // on-stage battle cue. Keep his neutral card during the actual fight.
  return null;
});
const illustrationCards = computed(() => {
  const pose = illustrationPose.value;
  return new Map(sceneFighters.value.flatMap(fighter => {
    const variant = pose?.id === fighter.id ? fighterIllustration(fighter, pose.pose) : undefined;
    const base = fighterIllustration(fighter);
    const card = [variant, base].find(value => value && !unavailableArt.value.has(value.combatUrl));
    return card ? [[fighter.id, card] as const] : [];
  }));
});
const illustratedCard = (fighter: Fighter) => illustrationCards.value.get(fighter.id);
const hasIllustratedTarget = (fighter: Fighter) => palierTome(fighter) || !!illustratedCard(fighter);
const isIllustratedEnemy = (fighter: Fighter) => fighter.side === 'enemy' && hasIllustratedTarget(fighter);
function failIllustration(event: Event) {
  const url = (event.currentTarget as SVGImageElement | null)?.getAttribute('href');
  if (url && !unavailableArt.value.has(url)) unavailableArt.value = new Set([...unavailableArt.value, url]);
}
function silhouetteViewBox(fighter: Fighter) {
  if (palierTome(fighter)) return '0 0 1000 1280';
  const visual = illustratedCard(fighter);
  if (visual) return `0 0 ${100 * visual.aspect} 100`;
  if (spriteKey(fighter)) return `0 0 ${spriteCell} ${spriteFoot}`;
  return profileDesigns[fighter.figure]?.viewBox.join(' ') ?? '0 0 85 115';
}
const svgCounterGuard = createInterposeTracker();
const svgClock = ref<number>(0);
let beganAt = 0;
let svgFormation: ReturnType<typeof formationMotion>;
const formationRoster = computed(() => stageBattle.value.fighters);
watch(() => formationKey(formationRoster.value), (_, previous) => {
  const next = formationRoster.value;
  const now = performance.now();
  svgFormation = !previous || !motionEnabled.value || hasScene.value || entering.value
    ? undefined : formationMotion(formerRoster, next, now, svgFormation);
  formerRoster = next;
  if (svgFormation) { stopSvgFrames(); updateSvgFrame(now); }
});
let formerRoster = formationRoster.value;
let svgFrame = 0;
function stopSvgFrames() {
  if (svgFrame && typeof cancelAnimationFrame !== 'undefined') cancelAnimationFrame(svgFrame);
  svgFrame = 0;
}
function updateSvgFrame(now: number) {
  svgFrame = 0;
  svgClock.value = now;
  const attackMoving = Boolean(livePose.value && now - beganAt < motionCueDuration(livePose.value));
  if (!hasScene.value && motionEnabled.value && (attackMoving || (svgFormation && now - svgFormation.start < rankSlideMs) || svgCounterGuard.moving(now) || (rewritePose.value?.startedAt != null
      && now - rewritePose.value.startedAt < rewriteCrossMs))
    && typeof requestAnimationFrame !== 'undefined') svgFrame = requestAnimationFrame(updateSvgFrame);
}
watch(livePose, () => { poseSerial.value++; });
watch([livePose, motionEnabled, hasScene, rewritePose], ([cue, motion, three]) => {
  stopSvgFrames();
  const now = performance.now();
  if (!motion || three) svgFormation = undefined;
  svgCounterGuard.update(cue, now, motion && !three);
  beganAt = now;
  updateSvgFrame(now);
});
const svgPose = computed(() => {
  const now = svgClock.value;
  return hasScene.value || !motionEnabled.value || !now ? undefined
    : projectActionFrame(stageBattle.value.fighters, aspect.value, livePose.value,
      motionCueProgress(livePose.value, now - beganAt), svgCounterGuard.sample(now), now, sampleFormationMotion(svgFormation, now), illustratedRoom);
});
const svgForeground = computed(() => {
  if (!svgPose.value) return [];
  const interpose = svgCounterGuard.sample(svgClock.value);
  return foregroundFighterIds(svgPose.value.pose ? livePose.value : null,
    interpose && interpose.factor > 0 ? interpose.protectorId : undefined);
});
const points = computed(() => hasScene.value && Object.keys(anchors.value).length ? anchors.value : svgPose.value?.points ?? fallback.value);
const painted = usePaintedBattleFx({
  beat: live.paintedBeat,
  fighters: () => battle.value.fighters,
  defeats: () => stageBattle.value.fighters.filter(unit => unit.defeatAt != null),
  cues: () => live.talentStageCues?.value ?? [],
  lanes: () => lanes.value,
  seals: () => live.sentinelSeals?.value ?? [],
  rewrite: () => live.paintedRewrite?.value ?? rewrite.value,
  motion: () => motionEnabled.value,
  canPaint: () => !entering.value && !verdict.value,
});
prepareAnimation = painted.prepare;
const paintedPorteur = computed(() => {
  if (!motionEnabled.value || !resolvingAction.value || entering.value || verdict.value) return;
  const flow = porteurFlow(live.paintedBeat?.value);
  return flow && painted.assetsReady([flow.asset]) ? flow : undefined;
});
const paintedPorteurTracks = computed(() => painted.motes.value.filter(track =>
  !(paintedPorteur.value && track.module === 'jump' && track.source === paintedPorteur.value.actor)));
const paintedOnFloor = computed(() => hasScene.value && (sharedPalier.value || illustratedHall.value));
const paintedPendingRanks = computed(() => new Set(painted.ready.value.filter(track => track.loop && track.rank)
  .flatMap(track => track.rank ? [track.rank] : [])));
const visiblePendingRanks = computed(() => new Set([...markedRanks.value].filter(rank => !paintedPendingRanks.value.has(rank))));
const paintedFractureRanks = computed(() => new Set(painted.ready.value.filter(track => track.module === 'quake' && track.rank)
  .flatMap(track => track.rank ? [track.rank] : [])));
const paintedApparition = computed(() => painted.replaces('cast', undefined, ['bear','help','goldbear']));
const ink = computed(() => {
  const beat = live.paintedBeat?.value;
  return beat && painted.enabled && motionEnabled.value && !entering.value && !verdict.value
    ? palaceInk(beat, painted.visible.value) : [];
});
const paintedGate = computed(() => {
  const event = live.paintedBeat?.value?.event;
  return event && !!sentinelFloorPhase(event.skillKey)
    && painted.ready.value.some(track => track.gate && track.source === event.actorId);
});
const paintedCast = computed(() => paintedGate.value || painted.replaces('cast') || ink.value.some(stroke =>
  ['lantern','embrace','compass','bastion','echo-jab','index-prism'].includes(stroke.motif)));
const paintedOrdinaryContact = (id: string) => painted.replaces('impact', id, [
  'blade','staff','arc','back','finish','thorn','claws','punch','hit','wood','heavy','brass','trayarc','revers','pink','spark','ruby','bluehit',
  'inkhit','paperdust','ghost','cut','cloth','pulse','lens','ward','lantern','stone','catch',
]);
const trace = computed(() => {
  const cue = livePose.value;
  const motion = motionForCue(cue);
  if (paintedPorteur.value || paintedCast.value || !cue || !motion || cue.reading || cue.porteurArt || cue.plateauArt || cue.mannequinArt || cue.nativeStrikeArt || cue.watcherLantern || live.talentStageCues?.value?.some(effect => effect.kind === 'judgement' || effect.kind === 'the-world' || effect.kind === 'last-oath' || effect.kind === 'sentinel-windup')) return;
  // Service and the bow belong to the caster; only the recorded impact draws a motif on a recipient.
  const sourceGesture = motion === 'guard' || motion === 'butler-bow' || motion === 'butler-tea';
  const source = points.value[cue.actor], target = points.value[sourceGesture ? cue.actor : cue.target];
  if (!source || !target) return;
  return { motion, durationMs: motionCueDuration(cue), source: { x: source.x, y: (source.y + source.feet) / 2 },
    target: { x: target.x, y: (target.y + target.feet) / 2 },
    side: battle.value.fighters.find(fighter => fighter.id === cue.actor)?.side ?? 'ally' };
});
const porteurArt = computed(() => {
  const cue = livePose.value;
  if (!cue?.porteurArt) return;
  const source = fallback.value[cue.actor], point = fallback.value[cue.target];
  if (!source || !point) return;
  return { source, point, variant: cue.porteurArt.variant,
    contacts: cue.porteurArt.variant === 'rank-bond' ? []
      : cue.porteurArt.contactIds.flatMap(id => fallback.value[id] ? [fallback.value[id]] : []),
    beat: cue.porteurArt.beat,
    duration: motionCueDuration(cue), contact: cue.timing?.contactMs ?? motionContactMs(cue.motion) };
});
const porteurRankContacts = computed(() => {
  const cue = livePose.value;
  const feedback = live.impactFeedback.value;
  const art = cue?.porteurArt;
  if (art?.variant !== 'rank-bond' || !feedback || feedback.periodic || feedback.actorId !== cue?.actor) return [];
  // The travelling pose starts once. The blade accents follow the same target
  // beat as the numbers, including a skipped accent for an empty/missed hit.
  return feedback.targets.flatMap(impact => {
    const point = fallback.value[impact.targetId];
    return point && art.contactIds.includes(impact.targetId)
      ? [{ point, key: `${feedback.id}:${impact.targetId}` }] : [];
  });
});
const watcherLantern = computed(() => {
  const cue = livePose.value;
  if (!cue?.watcherLantern) return;
  const source = fallback.value[cue.actor], target = fallback.value[cue.target];
  if (!source || !target) return;
  return { source, target, contact: cue.timing?.contactMs ?? motionContactMs(cue.motion) };
});
const plateauFlight = computed(() => {
  const cue = livePose.value;
  const art = cue?.plateauArt;
  if (!cue || !art) return;
  const source = fallback.value[cue.actor], target = fallback.value[art.primaryId];
  if (!source || !target) return;
  return { source, target, variant: art.variant, duration: cue.timing?.contactMs ?? motionContactMs(cue.motion) };
});
const plateauRebound = computed(() => {
  const cue = live.paintedBeat?.value?.trayRebound;
  if (!cue || !motionEnabled.value || painted.replaces('cast', cue.to, ['tray'])) return;
  const source = fallback.value[cue.from], target = fallback.value[cue.to];
  if (!source || !target) return;
  return { source, target, delay: cue.delay, duration: cue.duration, shorten: cue.shorten };
});
const plateauContacts = computed(() => {
  const cue = livePose.value;
  const art = cue?.plateauArt;
  const feedback = live.impactFeedback.value;
  if (!cue || !art || !feedback || feedback.periodic || cue.actor !== feedback.actorId) return [];
  return feedback.targets.flatMap(impact => {
    const target = fallback.value[impact.targetId];
    if (!target) return [];
    const landed = art.contactIds.includes(impact.targetId);
    if (!landed) return [];
    return [{ key: `${feedback.id}:${impact.targetId}`, props: { landed, target, variant: art.variant, duration: 620 } }];
  });
});
const nativeWindup = computed(() => {
  const cue = livePose.value;
  const art = cue?.nativeStrikeArt;
  if (!cue || !art) return;
  const point = points.value[cue.actor], origin = fallback.value[cue.actor], target = fallback.value[cue.target];
  return point && origin && target ? { point, origin, target, variant: art.variant,
    contactOnTarget: art.contacts.includes(cue.target),
    duration: cue.timing?.contactMs ?? motionContactMs(cue.motion) } : undefined;
});
const nativeContacts = computed(() => {
  const cue = livePose.value;
  if (cue?.basicSignature && paintedCast.value) return [];
  const art = cue?.nativeStrikeArt;
  const feedback = live.impactFeedback.value;
  if (!cue || !art || !feedback || feedback.periodic || cue.actor !== feedback.actorId) return [];
  return feedback.targets.flatMap(impact => {
    const point = fallback.value[impact.targetId];
    return point && art.contacts.includes(impact.targetId)
      ? [{ key: `${feedback.id}:${impact.targetId}`, props: { point, origin: fallback.value[cue.actor],
        target: point, variant: art.variant, duration: 540 } }] : [];
  });
});
const mannequinWindup = computed(() => {
  const cue = livePose.value;
  const art = cue?.mannequinArt;
  if (!cue || !art || art.variant === 'rotation-slow') return;
  // Unlike dust at a target, the sweep follows the actual moving/rotating rig.
  const point = points.value[cue.actor];
  return point ? { point, variant: art.variant, beat: art.beat,
    duration: art.variant === 'rotation' ? motionCueDuration(cue) : cue.timing?.contactMs ?? motionContactMs(cue.motion) } : undefined;
});
const mannequinContacts = computed(() => {
  const cue = livePose.value;
  const art = cue?.mannequinArt;
  const feedback = live.impactFeedback.value;
  if (!cue || !art || !feedback || feedback.periodic || cue.actor !== feedback.actorId) return [];
  const duration = art.variant === 'rotation'
    ? Math.max(130, Math.min(405, motionCueDuration(cue) - (cue.timing?.contactMs ?? motionContactMs(cue.motion))))
    : 640;
  return feedback.targets.flatMap(impact => {
    const point = fallback.value[impact.targetId];
    return point && art.contacts.includes(impact.targetId)
      ? [{ key: `${feedback.id}:${impact.targetId}`, props: { point, variant: art.variant, beat: art.beat, duration } }] : [];
  });
});
const watcherBurns = computed(() => sceneFighters.value.flatMap(fighter => {
  const target = points.value[fighter.id];
  return target && hasWatcherBlueFire(fighter) ? [{ id: fighter.id, target }] : [];
}));
const standProud = computed(() => {
  const cue = livePose.value;
  if (!cue?.standProud) return;
  // Unmoved floor anchors are shared by both render paths. Neither the target’s
  // recoil nor a different renderer shifts the apparition mid-gesture.
  const source = fallback.value[cue.actor], target = fallback.value[cue.target];
  if (!source || !target) return;
  return { source, target, variant: cue.standProud, duration: motionCueDuration(cue) };
});
const tamedFrenzy = (fighter: Fighter) => fighter.side === 'ally' && (fighter.level ?? 0) >= 13
  && fighter.counterGuardPrimed && fighter.otherEffects?.some(effect => effect.key === frenzyEffectKey);
const talentStageEffects = computed(() => (live.talentStageCues?.value ?? []).flatMap(cue => {
  if (painted.replacesCue(cue)) return [];
  // Keep the existing readout dwell, but do not superimpose a generic cage on
  // Mina's range buff or on the target-specific stopped clock motifs.
  if (cue.kind === 'skill-art' && live.talentStageCues?.value?.some(effect => effect.kind === 'the-world')) return [];
  // Keep the generic cue's existing replay hold and ground footprint, but don't
  // draw its tray icon on top of the authored, target-synced artwork.
  if (livePose.value?.plateauArt && cue.kind === 'skill-art' && cue.variant === 'tray') return [];
  if (livePose.value?.mannequinArt?.variant === 'rotation-slow' && cue.kind === 'skill-art') return [];
  // A survival cue follows the Porteur while he is between his rank and the protected ally.
  const followsFighter = (cue.kind === 'guard-signature' && followsInterposingGuard(cue.variant))
    || (cue.kind === 'heroic-accent' && (cue.variant === 'HeroicLastBreath' || cue.variant === 'HeroicSecondWind'));
  const point = cue.kind === 'watcher-pull' ? points.value[cue.anchorId] : followsFighter ? points.value[cue.anchorId] : fallback.value[cue.anchorId];
  const row = cue.kind === 'last-oath' ? cue.rowIds.flatMap(id => fallback.value[id] ? [fallback.value[id]] : []) : undefined;
  const sourceId = 'sourceId' in cue ? cue.sourceId : undefined;
  const previousRank = cue.kind === 'heroic-accent' ? cue.previousRank : undefined;
  const trailFrom = sourceId ? fallback.value[sourceId]
    : previousRank ? projectFormation(battle.value.fighters.map(unit => unit.id === cue.anchorId
      ? { ...unit, rank: previousRank } : unit), aspect.value, undefined, undefined, illustratedRoom)[cue.anchorId] : undefined;
  const groundWave = cue.kind === 'judgement' ? projectSpellGroundWave(battle.value.fighters, aspect.value, cue.anchorId, illustratedRoom) : undefined;
  const reader = cue.kind === 'analyst-reading' ? fallback.value[cue.readerId] : undefined;
  return point ? [{ cue, point, row, trailFrom, groundWave, reader }] : [];
}));
const castFootprint = computed(() => {
  const cue = livePose.value;
  if (paintedCast.value || !cue?.spellFootprint || cue.flurryChain === 'middle' || cue.flurryChain === 'closing' || cue.riposteChain === 'closing') return;
  if (live.talentStageCues?.value?.some(effect => effect.kind === 'judgement' || effect.kind === 'the-world')) return;
  if (painted.replaces('ground', cue.actor, ['base','readfloor','ash','violet','bloom','sweep'])) return;
  const tone = cue.spellFootprint;
  const projection = projectSpellFootprint(stageBattle.value.fighters, aspect.value, cue.actor, spellFootprintStyle[tone].shape, 1.15, illustratedRoom);
  if (projection) return { tone, projection, duration: (cue.timing?.contactMs ?? 450) + 145 };
});
const impactFootprints = computed(() => {
  const feedback = live.impactFeedback.value;
  if (!feedback || live.talentStageCues?.value?.some(effect => effect.kind === 'the-world')) return [];
  const cue = livePose.value;
  return feedback.targets.flatMap(impact => {
    if (painted.replaces('impact', impact.targetId) || painted.replaces('release', impact.targetId)) return [];
    if (live.talentStageCues?.value?.some(effect => effect.kind === 'reflection-signature' && effect.anchorId === impact.targetId
      && (effect.phase === 'return' || effect.variant === 'gold'))) return [];
    const local = live.talentStageCues?.value?.find(effect => effect.anchorId === impact.targetId
      && ['skill-art', 'bomb', 'restoration', 'glyph', 'heroic-accent', 'mane-signature', 'mina-signature', 'hall-signature', 'watcher-signature', 'support-signature'].includes(effect.kind));
    let base: SpellFootprintTone | undefined = !feedback.periodic && cue?.actor === feedback.actorId ? cue?.spellFootprint : undefined;
    if (local?.kind === 'skill-art') base = spellArtFootprint[local.variant];
    else if (local?.kind === 'support-signature') base = supportSignatureFootprint[local.variant];
    else if (local?.kind === 'watcher-signature') base = watcherSignatureFootprint[local.variant];
    else if (local?.kind === 'hall-signature') base = hallSignatureFootprint[local.variant];
    else if (local?.kind === 'bomb') base = 'ember';
    else if (local?.kind === 'restoration') base = 'binding';
    else if (local?.kind === 'mane-signature') base = local.variant === 'brotherly-love' ? 'mend'
      : local.variant === 'vengeance-armed' ? 'ward' : 'ember';
    else if (local?.kind === 'mina-signature') base = local.variant === 'echo-armed' ? 'binding' : 'bloom';
    else if (local?.kind === 'heroic-accent') base = 'ward';
    else if (local?.kind === 'glyph') base = /heal|love/.test(local.variant) ? 'mend' : 'ember';
    if (!base) return [];
    const tone = spellContactFootprint(impact.labels, base);
    if (!tone) return [];
    const rapid = cue?.flurryChain || cue?.riposteChain || ['spin-hit', 'spin-last'].some(motion => motion === cue?.motion);
    const strength = impact.quality?.critical ? 1.23 : impact.quality?.affinity === 'Resistant' ? .85 : 1;
    const projection = projectSpellFootprint(stageBattle.value.fighters, aspect.value, impact.targetId,
      spellFootprintStyle[tone].shape, (rapid ? .92 : 1.52) * strength, illustratedRoom);
    return projection ? [{ key: `${feedback.id}:${impact.targetId}`, projection, tone, duration: rapid ? 360 : 825 }] : [];
  });
});
const quakeTiming = computed(() => {
  const cue = livePose.value;
  if (cue?.motion !== 'quake') return undefined;
  const duration = motionCueDuration(cue);
  return {
    '--quake-duration': `${duration}ms`,
    '--quake-shiver': `${Math.round(duration * .413)}ms`,
    '--quake-contact': `${cue.timing?.contactMs ?? motionContactMs(cue.motion)}ms`,
  };
});
const interposeTrace = computed(() => {
  const cue = livePose.value;
  if (!cue?.interpose || cue.motion === 'riposte') return;
  const point = points.value[cue.interpose.protectorId];
  if (!point) return;
  const position = { x: point.x - 1.65, y: (point.y + point.feet) / 2 - 1 };
  return { motion: 'guard' as const, source: position, target: position, side: 'ally' as const };
});
function spriteMotion(fighter: Fighter) {
  const cue = livePose.value, pose = svgPose.value?.pose;
  if (!cue || cue.standProud || !pose || fighter.id !== cue.actor || !fighter.hp) return {};
  const direction = fighter.side === 'ally' ? 1 : -1;
  return {
    '--pose-spin': `${pose.rotation}rad`,
    '--pose-tilt': `${-direction * pose.lean}rad`, '--pose-gesture': `${direction * pose.swing * .65}rad`,
    '--pose-hand': `${direction * pose.hand}px`, '--pose-front': `${direction * pose.front}rad`,
    '--pose-rear': `${direction * pose.rear}rad`, '--pose-cloth': `${-direction * pose.swing * .12}rad`,
  };
}
function figureSize(fighter: Fighter) {
  const point = points.value[fighter.id];
  if (!point) return { width: '8%' };
  const card = illustratedCard(fighter);
  const artAspect = card?.aspect ?? (palierTome(fighter) ? 1000 / 1280 : undefined);
  if (artAspect) {
    // The rank and floor contact never move for a pose change. Only the
    // illustration uses the variant's authored height and aspect.
    const variantHeight = card ? card.height / (fighterIllustration(fighter)?.height ?? card.height) : 1;
    return { width: `${Math.max(0, point.feet - point.y) * variantHeight * artAspect / aspect.value}%` };
  }
  if (!spriteKey(fighter)) return { width: `${point.width ?? 8}%` };
  // Match WebGL's projected distance from head to ground, avoiding widths
  // inherited from the procedural shapes (some have very wide accessories).
  const artHeight = Math.max(0, point.feet - point.y);
  return { width: `${artHeight * spriteCell / spriteBody / aspect.value}%` };
}
function svgSpriteView(fighter: Fighter) {
  const spin = livePose.value?.actor === fighter.id ? svgPose.value?.pose?.rotation ?? 0 : 0;
  return combatSpriteView(fighter.side, Math.cos(spin) < 0);
}
const inspectionPosition = computed(() => {
  const point = inspectionId.value && points.value[inspectionId.value];
  if (!point) return undefined;
  const halfWidth = Math.max(3, (point.width ?? 8) / 2);
  return {
    '--inspect-x': `${point.x}%`,
    '--inspect-size': `${halfWidth}%`,
    side: point.x + halfWidth > 65 ? 'left' : 'right',
  };
});
const layerMotion = Object.fromEntries(Object.entries(reliefRig).flatMap(([figure, rig]) => {
  const [left, top, width, height] = profileDesigns[figure]!.viewBox;
  return Object.entries(rig).flatMap(([joint, {parts, pivot}]) => parts.map(name => [name, {
    className: 'joint-' + joint,
    style: { transformBox: 'view-box' as const,
      transformOrigin: `${100 * (pivot[0] - left) / width}% ${100 * (-pivot[1] - top) / height}%` },
  }]));
}));
let observer: ResizeObserver | undefined;
const actor = computed(() => currentActor(battle.value));
const allyOrder = computed(() => battle.value.fighters.filter(f => f.side === 'ally')
  .sort((a,b) => (a.slot ?? 0) - (b.slot ?? 0) || a.id.localeCompare(b.id)));
const inspectedAlly = computed(() => allyOrder.value.find(f => f.id === allyInspection.value));
const moveOpen = computed(() => selectedLive.value?.key === 'move' && !selectedLive.value.disabled);
const legalMoves = computed(() => moveOpen.value && !moveSubmitting.value && !live.busy.value && actor.value?.side === 'ally'
  ? selectedLive.value?.moveRanks ?? [] : []);
const canChooseRank = computed(() => !entering.value && !turnCard.value && !verdict.value && !duelEnded.value
  && !visibleBattleDialogue.value && !resolvingAction.value);
async function moveTo(rank: CombatRank) {
  const command = selectedLive.value;
  if (!command || !legalMoves.value.includes(rank) || !canChooseRank.value) return;
  moveSubmitting.value = true;
  try { await liveAct(command, rank); } finally { moveSubmitting.value = false; }
}
const actionBanner = computed(() => {
  if (!resolvingAction.value || entering.value || turnCard.value || verdict.value || duelEnded.value
    || visibleBattleDialogue.value || live.summonCue?.value) return null;
  const cue = announcement.value;
  if (cue && ['locked','cast','impact'].includes(cue.phase)) return {
    actor: journalFighterName(battle.value.fighters, cue.actorId), title: cue.label,
  };
  if (resolvingAction.value && livePose.value) {
    const pose = livePose.value;
    // The first result of a room-wide cast is not an aim reticle.
    if (live.paintedBeat?.value?.event.skillKey === 'skill.mane.judgement') return {
      actor: journalFighterName(battle.value.fighters, pose.actor), title: 'Jugement · Toute l’arène',
    };
    // The replay carries the authored technique label; remove only the actor prefix.
    const separator = pose.message.indexOf(' · ');
    const title = separator >= 0 ? pose.message.slice(separator + 3).split(' · ')[0] : pose.message;
    return { actor: journalFighterName(battle.value.fighters, pose.actor), title };
  }
  return null;
});
watch(() => actor.value?.id, () => {
  actionPage.value = 'general';
  liveKey.value = hovered.value = null;
  allyInspection.value = null;
});
const frameNodes = new Map<string, HTMLElement>();
const frameSizes = shallowRef<Record<string, { width: number; height: number }>>({});
const arenaSize = shallowRef({ width: 0, height: 0 });
let frameResize: ResizeObserver | undefined;
function measureFrameSizes() {
  const previous = frameSizes.value;
  const next = Object.fromEntries([...frameNodes].map(([id, el]) => [id, {
    width: el.offsetWidth || 120, height: el.offsetHeight || 76,
  }]));
  if (Object.keys(next).length !== Object.keys(previous).length ||
      Object.entries(next).some(([id, size]) => size.width !== previous[id]?.width || size.height !== previous[id]?.height)) {
    frameSizes.value = next;
  }
}
function registerFrame(id: string, element: unknown) {
  const previous = frameNodes.get(id);
  const el = element instanceof HTMLElement ? element : undefined;
  if (previous === el) return;
  if (previous) frameResize?.unobserve(previous);
  if (el) {
    frameNodes.set(id, el);
    frameResize?.observe(el);
  } else frameNodes.delete(id);
  void nextTick(measureFrameSizes);
}
const framePositions = computed(() => {
  const { width, height } = arenaSize.value;
  const root = dialog.value;
  if (!width || !height || !root) return {};
  const rootBox = (sharedPalier.value ? stage.value ?? root : root).getBoundingClientRect();
  const header = root.querySelector('.top')?.getBoundingClientRect();
  const rail = root.querySelector('.initiative-rail')?.getBoundingClientRect();
  const hud = root.querySelector('.hud')?.getBoundingClientRect();
  const toRect = (rect: DOMRect) => ({
    left: rect.left - rootBox.left, right: rect.right - rootBox.left,
    top: rect.top - rootBox.top, bottom: rect.bottom - rootBox.top,
  });
  const primary = actor.value?.id;
  const units = sceneFighters.value.filter(f => f.side === 'enemy').sort((a, b) =>
    Number(b.id === primary) - Number(a.id === primary) || Number(b.hp > 0) - Number(a.hp > 0));
  const obstacles = units.flatMap(unit => {
    const point = fallback.value[unit.id];
    if (!point || !unit.hp) return [];
    const x = point.x * width / 100, half = (point.width ?? 6) * width / 320;
    return [{ left: x - half, right: x + half, top: point.y * height / 100 + 5, bottom: point.feet * height / 100 }];
  });
  if (hud?.width) obstacles.push(toRect(hud));
  return placeFighterFrames(units.flatMap(unit => {
    const point = fallback.value[unit.id];
    if (!point) return [];
    const size = frameSizes.value[unit.id] ?? { width: 120, height: 76 };
    return [{ id: unit.id, x: point.x * width / 100, y: point.y * height / 100 - 3,
      width: size.width + 10, height: size.height }];
  }), { left: 12, right: width - 12,
    top: Math.max(12, (header?.bottom ?? rootBox.top) - rootBox.top + 8, (rail?.bottom ?? rootBox.top) - rootBox.top + 8), bottom: height * .83 },
    obstacles);
});
function frameStyle(fighter: Fighter) {
  const anchor = framePositions.value[fighter.id];
  const point = points.value[fighter.id];
  if (fighter.side === 'ally') return { '--party-index': allyOrder.value.findIndex(f => f.id === fighter.id),
    '--party-count': allyOrder.value.length, '--fighter-register': frameRegister(fighter)?.color };
  return { left: anchor ? `${anchor.x}px` : `${point?.x}%`, top: anchor ? `${anchor.y}px` : `${point?.y}%`,
    '--fighter-register': frameRegister(fighter)?.color };
}
const frameLeaders = computed(() => {
  const { width, height } = arenaSize.value;
  return sceneFighters.value.flatMap(fighter => {
    const point = fallback.value[fighter.id], to = framePositions.value[fighter.id];
    if (!point || !to || !fighter.hp || fighter.side === 'ally') return [];
    const x = point.x * width / 100, y = point.y * height / 100;
    return Math.hypot(x - to.x, y - to.y) > 13 ? [{ id: fighter.id, x, y, to }] : [];
  });
});
const targeting = computed(() => Boolean(selectedLive.value?.needsTarget)
  && (!selectedLive.value?.registerChoices?.length || selectedLive.value.registerChoices.includes(registerChoice.value))
  && selectedLive.value?.action !== 'move'  && !live.busy.value && !verdict.value && !entering.value);
const availableTargets = computed(() => targeting.value
  ? battle.value.fighters.filter(f => (f.hp || f.side === 'ally') && selectedLive.value?.targetIds.includes(f.id))
  : []);
const inspectable = computed(() => new Set(live.enemyRoster?.value
  .filter(unit => unit.canInspect === true).map(unit => unit.combatant.id)));
const inspectedEnemy = computed(() =>
  live.enemyRoster?.value.find(unit => unit.combatant.id === inspectionId.value && unit.canInspect === true));
const canInspect = computed(() => !turnCard.value && !choiceOpen.value && !targeting.value && !live.busy.value && !verdict.value && !entering.value && !duelEnded.value);
const activeStageTarget = computed(() => targeting.value
  ? pointerTarget.value ?? keyboardTarget.value : null);
const bondRankTargets = computed(() => {
  if (selectedLive.value?.key !== 'skill:' + rankWideBondSkillKey && selectedLive.value?.key !== 'skill:skill.thomas.erudition') return new Set<string>();
  const subject = availableTargets.value.find(fighter => fighter.id === activeStageTarget.value);
  return subject ? new Set(availableTargets.value.filter(fighter => fighter.side === 'enemy'
    && fighter.rank === subject.rank && fighter.hp > 0).map(fighter => fighter.id)) : new Set<string>();
});
const stageHaloCandidates = computed(() => (resolvingAction.value || turnCard.value ? [] : availableTargets.value)
  .filter(unit => unit.hp > 0 && !selectedLive.value?.unavailableTargetIds.includes(unit.id))
  .map(({id, side}) => ({id, side})));
const haloCandidateIds = computed(() => new Set(stageHaloCandidates.value.map(({id}) => id)));
const stageHighlight = computed(() => {
  const subject = availableTargets.value.find(fighter => fighter.id === (activeStageTarget.value ?? pickedEnemy.value));
  if (subject?.hp && haloCandidateIds.value.has(subject.id)) return { id: subject.id, side: subject.side };
  if (targeting.value) return null;
  if (resolvingAction.value || livePose.value || entering.value || verdict.value) return null;
  const id = pickedEnemy.value ?? (canInspect.value ? inspectionId.value ?? inspectedHover.value : null);
  const enemy = id && sceneFighters.value.find(fighter => fighter.id === id && isIllustratedEnemy(fighter));
  return enemy ? { id: enemy.id, side: enemy.side } : null;
});
const illustrationHighlighted = (fighter: Fighter) =>
  hasIllustratedTarget(fighter) && stageHighlight.value?.id === fighter.id;
const showTargetHalo = (fighter: Fighter) => fighter.hp > 0
  && (haloCandidateIds.value.has(fighter.id) || stageHighlight.value?.id === fighter.id);
function inspectPoint(id: string) { inspectedHover.value = id; }
function clearInspectPoint(id: string) { if (inspectedHover.value === id) inspectedHover.value = null; }
function sceneButton(attribute: 'data-stage-target' | 'data-inspect-enemy', id: string) {
  return Array.from(dialog.value?.querySelectorAll<HTMLButtonElement>(`button[${attribute}]`) ?? [])
    .find(button => button.getAttribute(attribute) === id);
}
function focusStageTarget(id = availableTargets.value[0]?.id) {
  void nextTick(() => {
    const button = id ? sceneButton('data-stage-target', id) : undefined;
    if (button) button.focus();
    else targetBar.value?.querySelector<HTMLButtonElement>('.cancel-target')?.focus();
  });
}
function pointAt(id: string) {
  keyboardTarget.value = null;
  pointerTarget.value = hovered.value = id;
}
function pointAway(id: string) {
  if (pointerTarget.value === id) pointerTarget.value = null;
  hovered.value = keyboardTarget.value;
}
function focusTarget(id: string, event: FocusEvent) {
  if (event.currentTarget instanceof HTMLElement && event.currentTarget.matches(':focus-visible'))
    keyboardTarget.value = hovered.value = id;
}
function blurTarget(id: string) {
  if (keyboardTarget.value === id) keyboardTarget.value = null;
  hovered.value = pointerTarget.value;
}
function closeInspection(restoreFocus = true) {
  const id = inspectionId.value;
  inspectionId.value = null;
  if (id && restoreFocus) void nextTick(() => sceneButton('data-inspect-enemy', id)?.focus());
}
function inspectEnemy(id: string) {
  if (!canInspect.value || !inspectable.value.has(id)) return;
  if (inspectionId.value === id) { closeInspection(); return; }
  allyInspection.value = null;
  inspectionId.value = id;
  void nextTick(() => inspection.value?.querySelector<HTMLButtonElement>('button')?.focus());
}
watch(targeting, enabled => {
  pointerTarget.value = keyboardTarget.value = hovered.value = null;
  if (enabled) { closeInspection(false); allyInspection.value = null; }
});
watch([() => props.runId, verdict], () => {
  pickedEnemy.value = inspectedHover.value = null;
  closeInspection(false);
});
const targetIds = computed(() => new Set(availableTargets.value.map(f => f.id)));
function canTargetPortrait(fighter: Fighter) {
  return !fighter.hp && targetIds.value.has(fighter.id);
}
function choosePortrait(fighter: Fighter) {
  if (canTargetPortrait(fighter)) { targetOnStage(fighter.id); return; }
  if (!canInspect.value) return;
  allyInspection.value = allyInspection.value === fighter.id ? null : fighter.id;
  closeInspection(false);
}
function targetNavigationPoint(fighter: Fighter) {
  return fighter.hp ? points.value[fighter.id] : { x: 100 * (allyOrder.value.indexOf(fighter) + .5) / allyOrder.value.length, y: 100 };
}
const targetPreviews = computed<Map<string, TacticalTargetPreviewDto & { label: string }>>(() => {
  if (live.busy.value || actor.value?.side !== 'ally') return new Map();
  return new Map((selectedLive.value?.targetPreviews ?? [])
    .filter(preview => targetIds.value.has(preview.targetId))
    .map(preview => [preview.targetId, { ...preview, label: targetPreviewLabel(preview) }] as const));
});
const unavailable = computed(() => targeting.value ? battle.value.fighters
  .filter(f => selectedLive.value?.unavailableTargetIds.includes(f.id)) : []);
const unavailableIds = computed(() => unavailable.value.map(f => f.id));
function targetOnStage(id: string) {
  if (!targeting.value || !targetIds.value.has(id) || !selectedLive.value) return;
  const subject = availableTargets.value.find(fighter => fighter.id === id);
  pickedEnemy.value = subject && isIllustratedEnemy(subject) ? id : null;
  void liveAct(selectedLive.value, id).finally(() => {
    if (pickedEnemy.value === id) pickedEnemy.value = null;
  });
}
function targetStyle(id: string) {
  const point = points.value[id];
  if (!point) return {};
  return { left: `${point.x}%`, top: `${point.y}%`,
    height: `${point.feet - point.y}%`, width: `${point.width ?? 8}%` };
}
function toggleMotion() {
  motionOverride.value = !motionEnabled.value;
  try { window.localStorage.setItem(motionKey, motionEnabled.value ? 'on' : 'off'); } catch { /* current encounter only */ }
}
// The aim guide belongs to the telegraph. During a painted throw it would
// advertise a different path to the moving projectile.
const showThreatGuide = computed(() => !paintedGate.value
  && (!motionEnabled.value || !paintedCast.value || announcement.value?.phase === 'locked'));
const threatPath = computed(() => {
  const threats = enemyThreats.value;
  if (threats?.targetIds.length !== 1) return null;
  const source = threats.actorId;
  const target = threats.targetIds[0];
  const from = source && points.value[source];
  const to = target && points.value[target];
  if (!from || !to) return null;
  const x = (from.x + to.x) / 2;
  const baseline = Math.min(from.y, to.y) - 13;
  return `M ${from.x-2} ${from.y+8} C ${x+4} ${baseline}, ${x-4} ${baseline}, ${to.x+2} ${to.y+5}`;
});
const order = computed(() => [
  ...battle.value.fighters.slice(battle.value.cursor), ...battle.value.fighters.slice(0, battle.value.cursor),
].filter(f => f.hp > 0 && f.inInitiative !== false));
let scene: ReturnType<typeof createSideBattleScene> | undefined;
let alive = true;

function focusAction(key?: string) {
  void nextTick(() => {
    const panel = actionPage.value === 'general' ? actionBar.value : submenuBar.value;
    const buttons = panel?.querySelectorAll<HTMLButtonElement>('button:not(:disabled)');
    const preferred = key && [...buttons ?? []].find(button =>
      button.dataset.actionKey === key || button.dataset.actionPage === key);
    (preferred || buttons?.[0])?.focus();
  });
}
function browseActions(page: ActionPage) {
  if (live.busy.value || choiceOpen.value || (page !== 'general' && actionPage.value !== 'general')) return;
  const from = actionPage.value;
  actionPage.value = page;
  liveKey.value = hovered.value = null;
  const firstCommand = submenuCommands.value.find(command => !command.disabled && !command.cooldown);
  focusAction(page === 'general' ? from : firstCommand?.key);
}
function chooseLive(command: LiveCommand) {
  if (command.disabled || live.busy.value || choiceOpen.value || commandPage(command) !== actionPage.value) return;
  if (command.key === 'move' || command.formationChoices?.length || command.needsTarget) {
    liveKey.value = command.key;
    hovered.value = null;
    if (command.action === 'move' || command.formationChoices?.length) void nextTick(() => targetBar.value?.querySelector<HTMLButtonElement>('[data-primary]')?.focus());
    else if (command.registerChoices?.length) void nextTick(() => targetBar.value?.querySelector('select')?.focus());
    else focusStageTarget();
  } else void liveAct(command);
}
async function liveAct(command: LiveCommand, target?: string) {
  if (command.disabled || live.busy.value) return;
  let confirmSacrifice = false;
  const sacrifice = commandVitalityCost(command, target);
  if (sacrifice > 0) {
    confirmSacrifice = window.confirm(`Mana insuffisante. Cette action coûte ${sacrifice} PV. Continuer ?`);
    if (!confirmSacrifice) return;
  }
  if (command.registerChoices?.length && !command.registerChoices.includes(registerChoice.value)) return;
  await live.apply(command.key, target, confirmSacrifice,
    ...(command.registerChoices?.length ? [registerChoice.value] as const : []));
  if (!live.error.value) {
    liveKey.value = hovered.value = null;
    actionPage.value = 'general';
    focusAction();
  }
}
function finish() {
  const terminal = live.terminal.value;
  if (!terminal || terminal === 'ScriptedDefeat') return;
  emit('finished', terminal);
}
function cancel() {
  if (turnCard.value) { live.skipTurnPresentation(); return; }
  if (entering.value) { skipEntrance(); return; }
  if (inspectionId.value) { closeInspection(); return; }
  if (allyInspection.value) { allyInspection.value = null; return; }
  if (live.busy.value) return;
  if (liveKey.value) {
    const previous = liveKey.value;
    liveKey.value = hovered.value = null;
    focusAction(previous);
  } else if (actionPage.value !== 'general') {
    browseActions('general');
  }
}
function keyboard(event: KeyboardEvent) {
  if (event.defaultPrevented || event.target instanceof HTMLSelectElement
    || (event.target instanceof Node && controlMenu.value?.contains(event.target))) return;
  if (event.key === 'Escape') {
    // Escape belongs to the battle UI, even when there is nothing to dismiss.
    // Repeated native close requests can be uncancelable and hide the entire battle.
    event.preventDefault();
    event.stopPropagation();
    if (!event.repeat) cancel();
    return;
  }
  if (turnCard.value || entering.value) return;
  const id = event.target instanceof HTMLButtonElement ? event.target.dataset.stageTarget : undefined;
  if (id && targeting.value && ['ArrowLeft', 'ArrowUp', 'ArrowRight', 'ArrowDown'].includes(event.key)) {
    const targets = [...availableTargets.value].sort((a, b) => (targetNavigationPoint(a)?.x ?? 0) - (targetNavigationPoint(b)?.x ?? 0)
      || (targetNavigationPoint(a)?.y ?? 0) - (targetNavigationPoint(b)?.y ?? 0));
    const i = targets.findIndex(fighter => fighter.id === id);
    if (i !== -1) {
      event.preventDefault();
      const direction = event.key === 'ArrowLeft' || event.key === 'ArrowUp' ? -1 : 1;
      focusStageTarget(targets[(i + direction + targets.length) % targets.length]?.id);
    }
    return;
  }
  if (event.repeat || event.ctrlKey || event.altKey || event.metaKey || actor.value?.side !== 'ally') return;
  if (!rootInactive.value && (event.key === '3' || event.key === '4')) {
    const command = live.commands.value.find(option => option.key === (event.key === '3' ? 'pass' : 'move'));
    if (command) {
      event.preventDefault();
      chooseLive(command);
    }
  }
}
function releaseScene() {
  scene?.dispose();
  scene = undefined;
  hasScene.value = false;
}

watch([stageBattle, motionEnabled, live.entranceStartedAt, livePose, entering], ([state, motion, startedAt, cue, opening]) => {
  try { scene?.update(state, motion, startedAt, cue, opening); } catch { releaseScene(); }
});
watch([visiblePendingRanks, entering], ([ranks, opening]) => {
  try { scene?.setPendingSeals(opening ? new Set() : ranks); } catch { releaseScene(); }
});
watch(unavailableIds, ids => {
  try { scene?.setUnavailable(ids); } catch { releaseScene(); }
});
watch([stageHighlight, stageHaloCandidates], ([highlighted, eligible]) => {
  try { scene?.setTargetHighlight(highlighted, eligible); } catch { releaseScene(); }
});
watch(illustrationPose, pose => {
  try { scene?.setIllustratedPose?.(pose); } catch { releaseScene(); }
});
onMounted(async () => {
  reduceMotion?.addEventListener?.('change', syncReducedMotion);
  dialog.value?.showModal();
  emit('sceneReady');
  const host = stage.value;
  const hud = dialog.value?.querySelector('.hud');
  if (host?.clientWidth && host.clientHeight) {
    arenaSize.value = { width: host.clientWidth, height: host.clientHeight };
    aspect.value = host.clientWidth / host.clientHeight;
  }
  if (typeof ResizeObserver !== 'undefined') {
    frameResize = new ResizeObserver(measureFrameSizes);
    for (const el of frameNodes.values()) frameResize.observe(el);
  }
  if (host && typeof ResizeObserver !== 'undefined') {
    observer = new ResizeObserver(() => {
      if (host.clientHeight && host.clientWidth) {
        aspect.value = host.clientWidth / host.clientHeight;
        arenaSize.value = { width: host.clientWidth, height: host.clientHeight };
      }
    });
    observer.observe(host);
    if (hud) observer.observe(hud);
  }
  try {
    const { createSideBattleScene: makeScene } = await import('./scene');
    if (!alive || !stage.value) return;
    scene = makeScene(stage.value, releaseScene, position => { anchors.value = position; },
      (sharedHall.value || sharedIsland.value || sharedPalier.value) ? { doors: stageDoors.value,
        sconcesExtinguished: sconcesExtinguished.value, island: sharedIsland.value,
        diorama: sharedDiorama.value, palier: sharedPalier.value } : undefined);
    scene.update(stageBattle.value, motionEnabled.value, live.entranceStartedAt.value, livePose.value, entering.value);
    scene.setPendingSeals(entering.value ? new Set() : visiblePendingRanks.value);
    scene.setUnavailable(unavailableIds.value);
    scene.setTargetHighlight(stageHighlight.value, stageHaloCandidates.value);
    scene.setIllustratedPose?.(illustrationPose.value);
    scene.setIllustratedHall?.(illustratedHall.value);
    hasScene.value = true;
  } catch { releaseScene(); }
});
watch(sconcesExtinguished, value => scene?.setSconcesExtinguished(value));
watch(illustratedHall, ready => scene?.setIllustratedHall?.(ready));
onBeforeUnmount(() => {
  alive = false;
  stopSvgFrames();
  observer?.disconnect();
  frameResize?.disconnect();
  reduceMotion?.removeEventListener?.('change', syncReducedMotion);
  releaseScene();
});
</script>

<template>
  <dialog ref="dialog" class="side-battle" :class="{ still: !motionEnabled }" :data-result="verdict" :data-entering="entering || undefined"
    :data-resolving-action="resolvingAction || undefined" :data-turn-presentation="!!turnCard || undefined" :style="{ '--combat-hud-fade': `${combatHudFadeMs}ms` }"
    aria-labelledby="side-battle-title" closedby="none" @cancel.prevent="cancel" @keydown="keyboard" @pointerdown="dismissOutsideControls">
    <div class="stage" :data-room-art="sharedDiorama && hasScene ? 'shared-hall-diorama' : sharedHall ? 'shared-hall' : sharedPalier ? 'palier-archives' : sharedIsland ? 'shared-island' : 'classic'"
      :data-sconces="sconcesExtinguished ? 'out' : 'lit'" :data-renderer="hasScene ? 'three' : 'flat'" :style="quakeTiming"
      :data-illustrated-hall="illustratedHall || undefined" :data-illustrated-room="illustratedRoom || undefined">
      <HallCombatBackdrop v-if="sharedHall" :dimmed="sconcesExtinguished" @ready="illustratedHall = $event" />
      <img v-if="sharedPalier" class="palier-battle-backdrop" :src="palierCombatBackdropUrl" alt=""
        data-palier-combat-backdrop width="1774" height="887" fetchpriority="high" decoding="async" />
      <PaintedFxLayer v-if="paintedOnFloor" :tracks="painted.below.value" :points="points"
        :width="arenaSize.width" :height="arenaSize.height" :motion="motionEnabled" />
      <div ref="stage" class="canvas" aria-hidden="true"></div>
      <span v-for="fighter in battle.fighters.filter(unit => unit.figure === 'grand-mannequin' && unit.hp && points[unit.id])"
        :key="`aura-${fighter.id}`" class="boss-aura" aria-hidden="true"
        :style="{ left: `${points[fighter.id]?.x}%`, top: `${points[fighter.id]?.y}%`,
          width: `${(points[fighter.id]?.width ?? 8) * 1.65}%`,
          height: `${(points[fighter.id]?.feet ?? 0) - (points[fighter.id]?.y ?? 0) + 6}%` }" />
      <span v-if="livePose?.motion === 'quake'" :key="`quake-${poseSerial}`" class="boss-quake"
        :style="{ left: `${points[livePose.actor]?.groundX ?? 50}%`, top: `${points[livePose.actor]?.feet ?? 65}%` }"
        aria-hidden="true" />
      <svg v-if="!hasScene && sharedHall && !illustratedHall" class="palace-fallback hall-side-fallback"
        viewBox="0 0 1200 650" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
        <path d="M0 0H1200V310H0Z" fill="#3e3644" />
        <path d="M0 308H1200V650H0Z" fill="#726562" />
        <path d="M0 330H1200M0 422H1200M0 525H1200M0 610H1200" fill="none" stroke="#94807b" />
        <path d="M0 372L1200 404V545L0 605Z" fill="#673344" stroke="#c09564" stroke-width="4" />
        <path v-for="panel in [145,415,685,955]" :key="panel"
          :d="`M${panel} 66h200v196h-200z M${panel+18} 83h164v162h-164z`"
          fill="none" stroke="#a78463" stroke-width="3" />
        <g v-for="post in [74,1060]" :key="post">
          <path :d="`M${post} 0v337`" stroke="#bcaf94" stroke-width="21" />
          <path :d="`M${post-20} 337h40v15h-40z`" fill="#947d58" />
        </g>
        <path d="M1000 272h200v31h-214v17h-16v20h230" fill="none" stroke="#b28b6a" stroke-width="8" />
        <g v-if="!sconcesExtinguished" fill="#ffc889">
          <circle v-for="x in [245,515,785,1055]" :key="x" :cx="x" cy="206" r="5" />
        </g>
      </svg>
      <IslandScenerySvg v-else-if="!hasScene && sharedIsland" class="palace-fallback" :doors="stageDoors" side />
      <svg v-else-if="!hasScene && !sharedHall && !sharedPalier" class="palace-fallback" viewBox="0 0 1200 650" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
        <path d="M0 252H1200V650H0Z" fill="#287d90" />
        <path d="M0 265H1200L1080 293H120ZM0 505H1200V517H0ZM0 567H1200V583H0Z" fill="#8bc2bc" opacity=".6" />
        <g v-for="column in 8" :key="column" :transform="`translate(${column*154-80} 0)`">
          <path d="M0 252V104a77 75 0 0 1 154 0" fill="none" stroke="#f9dda9" stroke-width="21" />
          <path d="M-19 252H19V229H-19Z" fill="#e6ab74" />
        </g>
        <circle cx="785" cy="144" r="106" fill="#ffe2a5" opacity=".8" />
        <path v-for="(colour,i) in ['#ffe296','#f29680','#d876a6','#a5dccc','#74cdd2','#ffbd97']" :key="colour"
          d="M785 144 L785 46 A98 98 0 0 1 870 95Z" :fill="colour" :transform="`rotate(${i*60} 785 144)`" />
      </svg>
      <BattleAtmosphere v-if="!entering && !verdict" :motion="motionEnabled" />
      <RoomClimateEffects :climate="room?.activeClimate ?? room?.climate" :motion="motionEnabled" surface="combat" />
      <svg class="rank-lanes" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
        <SentinelGroundEffect v-for="lane in hasScene ? [] : markedSealLanes.filter(lane => !paintedPendingRanks.has(lane.rank))" :key="`pending:${lane.rank}`"
          :lane="lane" :pending-path="lane.pendingPath" :data-seal-rank="lane.rank" phase="pending" :motion="motionEnabled" />
        <SentinelGroundEffect v-for="lane in fractureLanes.filter(lane => !paintedFractureRanks.has(lane.rank))" :key="`${sentinelFracture?.id}:${lane.rank}`"
          :lane="lane" :data-seal-rank="lane.rank" phase="fracture" :motion="motionEnabled" />
      </svg>
      <span class="visually-hidden" data-seal-status aria-live="polite">{{ sealAnnouncement }}</span>
      <PaintedFxLayer v-if="!paintedOnFloor" :tracks="painted.below.value" :points="points"
        :width="arenaSize.width" :height="arenaSize.height" :motion="motionEnabled" />
      <template v-if="!hasScene">
        <svg v-for="fighter in sceneFighters"
          :key="fighter.id" class="silhouette" :class="[fighter.id, fighter.side, { unreachable: unavailableIds.includes(fighter.id),
            'target-hover': activeStageTarget === fighter.id || illustrationHighlighted(fighter),
            'pose-foreground': svgForeground.includes(fighter.id),
            'pose-active': livePose?.actor === fighter.id && !livePose?.standProud && !!svgPose?.pose && fighter.hp,
            'pose-interposing': livePose?.interpose?.protectorId === fighter.id && livePose?.motion !== 'riposte',
            arriving: live.entranceStartedAt.value !== null && fighter.hp }]"
          :data-illustrated-silhouette="(palierTome(fighter) || !!illustratedCard(fighter)) || undefined"
          :data-illustrated-tome="palierTome(fighter) || undefined"
          :data-target-halo="showTargetHalo(fighter) ? fighter.side : undefined"
          :data-target-halo-pulse="motionEnabled && haloCandidateIds.has(fighter.id) || undefined"
          :data-butler="fighter.figure === 'majordome' || undefined"
          :data-boss="fighter.figure === 'grand-mannequin' && !!fighter.hp || undefined"
          :data-spinning="livePose?.actor === fighter.id && livePose.motion?.startsWith('spin') || undefined"
          :data-time-still="isTimeSuspended(fighter) || undefined"
          :data-rear-protected="hasRearProtectionAura(fighter) || undefined"
          :data-protection-aura="hasAllyProtectionAura(fighter) || undefined"
          :style="{ left: `${points[fighter.id]?.groundX}%`, top: `${points[fighter.id]?.feet}%`, ...figureSize(fighter),
            ...spriteMotion(fighter), '--target-halo-color': targetHaloColors[fighter.side], '--target-halo-period': `${targetHaloPeriodMs}ms`,
            opacity: fighter.defeatAt != null ? 0 : undefined,
            transition: fighter.defeatAt != null ? `opacity ${defeatDuration}ms ease` : undefined, '--entry-delay': `${entranceDelay(fighter.slot ?? 0)}ms`, '--entry-duration': `${entranceTravelDuration}ms` }"
          :viewBox="silhouetteViewBox(fighter)"
          aria-hidden="true">
          <template v-if="palierTome(fighter)">
            <PalierTomeFrame :key="`tome-${poseSerial}`" :motion="motionEnabled"
              :action="(livePose?.actor === fighter.id && livePose.tomeAction) || 'face'" />
          </template>
          <template v-else-if="illustratedCard(fighter)">
            <ellipse :cx="50 * (illustratedCard(fighter)?.aspect ?? 1)" cy="100"
              :rx="32 * (illustratedCard(fighter)?.aspect ?? 1)" ry="3" fill="#140b0b" opacity=".55" />
            <image class="combat-illustration" :href="illustratedCard(fighter)?.combatUrl"
              :width="100 * (illustratedCard(fighter)?.aspect ?? 1)" height="100"
              :data-palier-foe="palierCreature(fighter) ? fighter.figure : undefined"
              :data-combat-figure="palierCreature(fighter) ? undefined : fighter.figure"
              :data-illustration-idle="illustratedCard(fighter)?.idle"
              :data-illustrated-highlight="illustrationHighlighted(fighter) || undefined"
              @error="failIllustration" />
          </template>
          <CharacterSpriteFrame v-else-if="spriteKey(fighter)" :figure="fighter.figure" :direction="svgSpriteView(fighter)" :width="spriteCell" :height="spriteCell" />
          <template v-else-if="profileDesigns[fighter.figure]">
            <path v-for="layer in profileDesigns[fighter.figure]?.layers" :key="layer.name"
              :d="asSvgPath(layer)" :fill="layer.color" :class="layerMotion[layer.name]?.className" :style="layerMotion[layer.name]?.style" />
          </template>
          <template v-else>
            <ellipse cx="42" cy="107" rx="33" ry="5" fill="#123548" opacity=".66" />
            <path class="joint-rear" d="m27 78 12-4 3 28H24z" fill="#26223a"/>
            <path class="joint-front" d="m45 78 13-1 6 25H48z" fill="#26223a"/>
            <path d="m31 39 23 1 12 51-51-1zM31 39 3 70l12 15z" fill="currentColor" />
            <path d="M30 33Q26 10 46 12Q66 14 60 35L47 44Z" fill="currentColor" />
            <path d="M49 22 61 24 59 35 48 36Z" fill="#ffca99" />
            <path class="joint-gesture" d="m53 47 23-5 5 21-23 6z" fill="#41235e" stroke="#ffe0bd" stroke-width="2.5"/>
          </template>
        </svg>
      </template>
      <CombatMotionTrace v-if="interposeTrace" :key="`ward-${poseSerial}`" class="interposition-trace"
        v-bind="interposeTrace" :animated="motionEnabled" />
      <NativeStrikeVfx v-if="nativeWindup && !paintedCast" :key="`native-pose-${poseSerial}`"
        phase="pose" v-bind="nativeWindup" :animated="motionEnabled" />
      <NativeStrikeVfx v-for="impact in nativeContacts.filter(contact => !paintedOrdinaryContact(contact.key.slice(contact.key.indexOf(':') + 1)))" :key="`native-impact-${impact.key}`"
        phase="impact" v-bind="impact.props" :animated="motionEnabled" />
      <MannequinSpellVfx v-if="mannequinWindup && !paintedCast" :key="`mannequin-pose-${poseSerial}`"
        phase="pose" v-bind="mannequinWindup" :animated="motionEnabled" />
      <MannequinSpellVfx v-for="impact in mannequinContacts.filter(contact => !paintedOrdinaryContact(contact.key.slice(contact.key.indexOf(':') + 1)))" :key="`mannequin-impact-${impact.key}`"
        phase="impact" v-bind="impact.props" :animated="motionEnabled" />
      <PlateauSignatureVfx v-if="plateauFlight && !paintedCast" :key="`tray-flight-${poseSerial}`" phase="cast"
        v-bind="plateauFlight" :animated="motionEnabled" />
      <PlateauSignatureVfx v-if="plateauRebound" :key="`tray-rebound-${poseSerial}`" phase="cast"
        variant="grand" rebound v-bind="plateauRebound" :animated="motionEnabled" />
      <PlateauSignatureVfx v-for="impact in plateauContacts.filter(contact => !paintedOrdinaryContact(contact.key.slice(contact.key.indexOf(':') + 1)))" :key="`tray-impact-${impact.key}`" phase="impact"
        v-bind="impact.props" :animated="motionEnabled" />
      <WatcherLanternVfx v-if="watcherLantern && !paintedCast" :key="`lantern-${poseSerial}`" phase="flight"
        v-bind="watcherLantern" :animated="motionEnabled" />
      <WatcherLanternVfx v-for="burn in watcherBurns" :key="`lantern-burn-${burn.id}`" phase="burn"
        :data-watcher-burn="burn.id" :target="burn.target" :animated="motionEnabled" />
      <StandProudApparition v-if="standProud && !paintedApparition" :key="`stand-${poseSerial}`" v-bind="standProud" :animated="motionEnabled" />
      <PorteurSpellArtwork v-if="porteurArt && !paintedPorteur" :key="`porteur-art-${poseSerial}`" v-bind="porteurArt" :animated="motionEnabled" />
      <PorteurSpellArtwork v-for="impact in (paintedPorteur ? [] : porteurRankContacts).filter(contact => !paintedOrdinaryContact(contact.key.slice(contact.key.indexOf(':') + 1)))" :key="`porteur-impact-${impact.key}`"
        variant="rank-bond" :point="impact.point" :contacts="[impact.point]" :duration="620"
        impact-only :animated="motionEnabled" />
      <CombatMotionTrace v-if="trace" :key="poseSerial" v-bind="trace" :animated="motionEnabled && livePose?.standProud !== 'gold-guard'" />
      <BattleSpellFootprint v-if="castFootprint" :key="`cast-footprint-${poseSerial}`"
        v-bind="castFootprint" phase="cast" :animated="motionEnabled" />
      <BattleSpellFootprint v-for="mark in impactFootprints" :key="mark.key"
        :projection="mark.projection" :tone="mark.tone" :duration="mark.duration" phase="contact" :animated="motionEnabled" />
      <PaintedPorteurTrace v-if="paintedPorteur" :key="paintedPorteur.id" :flow="paintedPorteur" :stable="fallback" :live="points" />
      <PaintedFxLayer front :tracks="paintedPorteurTracks" :ink="ink" :points="points"
        :width="arenaSize.width" :height="arenaSize.height" :motion="motionEnabled" />
      <MinaSuspendedTargets v-if="!entering && !verdict" :fighters="battle.fighters" :points="points" :animated="motionEnabled" />
      <BattleTalentStageEffect v-for="item in talentStageEffects" :key="item.cue.id" v-bind="item" :animated="motionEnabled" />
      <span class="enemy-threat-announcer" aria-live="polite">{{ !announcement && enemyThreatLabels.length
        ? `Cible${enemyThreatLabels.length === 1 ? '' : 's'} : ${enemyThreatLabels.join(', ')}` : '' }}</span>
      <svg v-if="showThreatGuide && threatPath" class="trajectory" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
        <defs>
          <marker id="constellation-arrow" viewBox="0 0 8 8" refX="7" refY="4" markerWidth="6" markerHeight="6" orient="auto-start-reverse">
            <path d="M0 0 8 4 0 8Z" fill="#ff785f"/>
          </marker>
        </defs>
        <path class="trajectory-shadow" :d="threatPath" vector-effect="non-scaling-stroke" />
        <path class="trajectory-light" :d="threatPath" marker-end="url(#constellation-arrow)" vector-effect="non-scaling-stroke" />
      </svg>
      <svg v-if="!entering && frameLeaders.length" class="frame-leaders" :viewBox="`0 0 ${arenaSize.width} ${arenaSize.height}`" aria-hidden="true">
        <line v-for="lead in frameLeaders" :key="lead.id" :x1="lead.x" :y1="lead.y" :x2="lead.to.x" :y2="lead.to.y" />
      </svg>
      <div v-if="!entering && !verdict" class="party-band" aria-hidden="true" />
      <template v-for="fighter in visibleFrames" :key="fighter.id">
        <span v-if="fighter.hp > 0 && points[fighter.id] && tamedFrenzy(fighter)" class="tamed-frenzy-aura"
          :style="targetStyle(fighter.id)" aria-hidden="true" />
        <button v-if="fighter.hp && points[fighter.id] && targetIds.has(fighter.id)" type="button" class="stage-target"
          :aria-label="[`Viser ${journalFighterName(battle.fighters, fighter.id)}`, targetPreviews.get(fighter.id)?.label].filter(Boolean).join(' · ')"
          :data-stage-target="fighter.id" :data-side="fighter.side" :data-bond-rank="bondRankTargets.has(fighter.id) || undefined"
          :data-illustrated-target="hasIllustratedTarget(fighter) || undefined"
          :class="{ aiming: activeStageTarget === fighter.id }"
          :style="{ ...targetStyle(fighter.id), '--target-halo-color': targetHaloColors[fighter.side] }" @pointerenter="pointAt(fighter.id)" @pointerleave="pointAway(fighter.id)"
          @focus="focusTarget(fighter.id, $event)" @blur="blurTarget(fighter.id)" @click="targetOnStage(fighter.id)">
          <span class="target-marker" aria-hidden="true">{{ fighter.side === 'ally' ? '+' : '⌖' }}</span>
        </button>
        <button v-else-if="points[fighter.id] && canInspect && fighter.side === 'enemy' && inspectable.has(fighter.id)" type="button"
          class="stage-inspect" :data-inspect-enemy="fighter.id" :style="targetStyle(fighter.id)"
          :data-illustrated-target="isIllustratedEnemy(fighter) || undefined"
          :aria-label="`Inspecter ${journalFighterName(battle.fighters, fighter.id)}`" :aria-expanded="inspectionId === fighter.id"
          @click="inspectEnemy(fighter.id)"
          @pointerenter="inspectPoint(fighter.id)" @pointerleave="clearInspectPoint(fighter.id)"
          @focus="inspectPoint(fighter.id)" @blur="clearInspectPoint(fighter.id)">
          <span aria-hidden="true">Fiche</span>
        </button>
        <span v-if="fighter.hp && !entering && actor?.id === fighter.id && points[fighter.id]" class="turn-aura"
          :class="{ 'enemy-light': fighter.side === 'enemy' }" :style="targetStyle(fighter.id)" aria-hidden="true" />
        <span v-if="fighter.hp && !entering && actor?.id === fighter.id && points[fighter.id]" class="turn-light"
          :class="{ 'enemy-light': fighter.side === 'enemy' }"
          :style="{ ...targetStyle(fighter.id), width: `${Math.min(points[fighter.id]?.width ?? 8, 11)}%`, height: '22px', top: `${points[fighter.id]?.feet}%` }" aria-hidden="true" />
        <span v-if="fighter.hp && !entering && points[fighter.id] && showThreatGuide && enemyThreats?.targetIds.includes(fighter.id)"
          class="enemy-threat-marker" :data-enemy-threat="fighter.id" :style="targetStyle(fighter.id)" aria-hidden="true">
          <span>⌖</span>
        </span>
        <div v-if="!entering && points[fighter.id]" :data-fighter-id="fighter.id" :data-side="fighter.side" :inert="(resolvingAction || !!turnCard) || undefined" class="fighter" :ref="element => registerFrame(fighter.id, element)" :class="[fighter.id, { current: actor?.id === fighter.id,
          threatened: showThreatGuide && enemyThreats?.targetIds.includes(fighter.id), unreachable: unavailableIds.includes(fighter.id), gone: !fighter.hp }]"
          :style="frameStyle(fighter)">
          <span v-if="tamedFrenzy(fighter)" class="tamed-frenzy"
            title="Frénésie maîtrisée : +5 % de dégâts subis tant que la garde est préparée">Frénésie maîtrisée</span>
          <span v-if="(hovered === fighter.id || bondRankTargets.has(fighter.id)) && targetPreviews.has(fighter.id)" class="target-glance"
            :data-effectiveness="targetPreviews.get(fighter.id)?.effectiveness" aria-hidden="true">
            {{ targetPreviews.get(fighter.id)?.label }}
          </span>
          <button v-if="fighter.side === 'ally'" type="button" class="party-portrait"
            :disabled="!canInspect && !canTargetPortrait(fighter)"
            :data-stage-target="canTargetPortrait(fighter) ? fighter.id : undefined"
            :data-side="canTargetPortrait(fighter) ? fighter.side : undefined"
            :aria-label="canTargetPortrait(fighter) ? 'Viser ' + fighter.name + ' (K.O.)' : 'Fiche de ' + fighter.name"
            :aria-expanded="canInspect ? allyInspection === fighter.id : undefined"
            @pointerenter="canTargetPortrait(fighter) && pointAt(fighter.id)" @pointerleave="pointAway(fighter.id)"
            @focus="canTargetPortrait(fighter) && focusTarget(fighter.id, $event)" @blur="blurTarget(fighter.id)"
            @click="choosePortrait(fighter)">
            <img v-if="heroPortrait(fighter.figure)?.face" :src="heroPortrait(fighter.figure)?.face" alt="" />
            <span v-else>{{ fighter.name.slice(0, 1) }}</span>
          </button>
          <strong class="fighter-name" data-battle-rarity-name
            v-bind="fighter.side === 'enemy' ? enemyNameRarityAttrs(fighter.rarity) : undefined">
            {{ journalFighterName(battle.fighters, fighter.id) }}
          </strong>
          <span v-if="danger(fighter)" class="visually-hidden">{{ danger(fighter)?.label }}</span>
          <span class="fighter-meta">
            <span v-if="frameRegister(fighter)" class="fighter-register"
              :title="`Registre d’attaque : ${frameRegister(fighter)?.displayName}`">
              <span aria-hidden="true">{{ frameRegister(fighter)?.glyph }}</span>
              {{ frameRegister(fighter)?.displayName }}
            </span>
          </span>
          <BattleResourceBars :fighter="fighter" />
          <ProtectionBadge v-if="hasRearProtectionAura(fighter) && collectiveGuard[fighter.id]"
            class="rear-protection-label" label="Protection arrière" :edge="tooltipSide(fighter.id)"
            :detail="collectiveGuard[fighter.id]!.detail" :turns="collectiveGuard[fighter.id]!.turns" />
          <ProtectionBadge v-else-if="hasRearProtectionAura(fighter)"
            class="rear-protection-label" label="Protection arrière" :edge="tooltipSide(fighter.id)"
            detail="Dégâts subis : −10 % tant que l’allié est placé derrière le Porteur. Ne se cumule pas avec Garde collective." />
          <ProtectionBadge v-if="fighter.hp && fighter.counterGuardPrimed"
            class="counter-guard-ready-label" label="Contre-garde prête" :edge="tooltipSide(fighter.id)"
            :detail="[counterGuardDescription, fighter.counterGuardFirm && firmGuardDescription,
              fighter.otherEffects?.some(effect => effect.key === frenzyEffectKey) && frenzyCounterGuardDescription].filter(Boolean).join(' ')" />
          <ProtectionBadge v-if="fighter.hp && fighter.secondOpeningReady"
            class="second-opening-label" label="Seconde ouverture" :edge="tooltipSide(fighter.id)"
            :detail="secondOpeningDescription" />
          <BattleConditionStrip v-if="fighter.hp && frameConditions[fighter.id]?.length"
            :effects="frameConditions[fighter.id]!" :side="tooltipSide(fighter.id)" />
        </div>
      </template>
      <div v-if="rewrite?.phase === 'cast'" class="himlit-rewrite-title" role="status">Réécriture infinie</div>
      <HimlitRewriteEffect v-if="rewrite" :phase="rewrite.phase" :step="rewrite.step" :motion="motionEnabled"
        :painted="painted.replaces('cast',undefined,['sigil']) || painted.replaces('release',undefined,['vortex','doom'])"
        :source-x="points[rewrite.actorId]?.x"
        :source-y="rewrite.phase === 'cast' ? (points[rewrite.actorId]?.y ?? 39) + 5 : points[rewrite.actorId]?.feet" />
      <template v-if="live.impactFeedback.value">
        <BattleImpactReadout v-for="impact in live.impactFeedback.value.targets" :key="`${live.impactFeedback.value.id}-${impact.targetId}`"
          v-show="points[impact.targetId]" :impact="impact" :actor-id="live.impactFeedback.value.actorId"
          :periodic="live.impactFeedback.value.periodic" :source="live.impactFeedback.value.label" :motion="motionEnabled"
          :x="points[impact.targetId]?.x ?? 0"
          :y="Math.max(17, (points[impact.targetId]?.y ?? 0) - 6)" />
      </template>
    </div>

    <aside v-if="inspectedAlly && canInspect" class="ally-inspection" aria-label="Fiche du héros">
      <button type="button" aria-label="Fermer la fiche" @click="allyInspection = null">×</button>
      <small>Niveau {{ inspectedAlly.level ?? '?' }}</small>
      <h3>{{ inspectedAlly.name }}</h3>
      <p>{{ inspectedAlly.hp }} / {{ inspectedAlly.maxHp }} PV · {{ inspectedAlly.mana ?? 0 }} / {{ inspectedAlly.maxMana ?? 0 }} mana</p>
      <p>Garde : {{ inspectedAlly.guard ?? 0 }} · Charge : {{ inspectedAlly.charge ?? 0 }}</p>
      <BattleConditionStrip v-if="frameConditions[inspectedAlly.id]?.length" :effects="frameConditions[inspectedAlly.id]!" side="center" />
    </aside>
    <aside v-if="inspectedEnemy && canInspect && sceneFighters.some(unit => unit.id === inspectionId)" ref="inspection" class="battle-inspection"
      :data-side="inspectionPosition?.side" :style="inspectionPosition && {
        '--inspect-x': inspectionPosition['--inspect-x'], '--inspect-size': inspectionPosition['--inspect-size'],
      }">
      <EnemyBattleDossier :enemy="inspectedEnemy" :rarity="sceneFighters.find(unit => unit.id === inspectionId)?.rarity" :motion="motionEnabled" :skill-descriptions="live.spellDescriptions?.value" @close="closeInspection()" />
    </aside>

    <div v-if="live.summonCue?.value" class="summon-dialog" role="status">
      <span class="summon-kicker" aria-hidden="true">Renfort</span>
      <strong>{{ live.summonCue.value }}</strong>
    </div>

    <BattleOpeningCard v-if="entering" :phase="openingPhase" :fighters="battle.fighters"
      :featured="openingFeatured" :motion="motionEnabled"
      :room-name="roomName || (sharedHall ? 'Hall du Palais' : 'Le Palais')" @skip="skipEntrance" />

    <ImportantBattleDialogue v-if="visibleBattleDialogue" :line="visibleBattleDialogue.line"
      :previous="visibleBattleDialogue.previous" :motion="motionEnabled"
      @advance="live.continueDialogue(visibleBattleDialogue)" />

    <div v-if="duelEnded" class="himlit-duel-conclusion" role="status" data-himlit-duel-concluded>
      <strong>Fin du duel</strong>
    </div>

    <BattleInitiative v-if="!verdict && !entering && !duelEnded && !turnCard" :fighters="order" :roster="battle.fighters" :round="battle.round"
      :active-id="actor?.id" :can-inspect="canInspect" :inspectable="inspectable"
      @inspect="id => { const ally = allyOrder.find(f => f.id === id); if (ally) { closeInspection(false); allyInspection = allyInspection === id ? null : id; } else inspectEnemy(id); }" />

    <div v-if="actionBanner" class="action-banner" aria-hidden="true">
      <div class="banner-copy">
        <small>✦ &nbsp; {{ actionBanner.actor }} &nbsp; ✦</small><strong>{{ actionBanner.title }}</strong>
      </div>
    </div>

    <BattleTurnCard v-if="turnCard && !entering && !verdict" :key="turnCard.id" :fighter="turnCard"
      :name="journalFighterName(battle.fighters, turnCard.id) ?? turnCard.name" :duration="turnPresentationMs" @skip="live.skipTurnPresentation()" />

    <header class="top" :inert="(entering || !!turnCard) || undefined">
      <h2 id="side-battle-title" class="visually-hidden">{{ roomName || 'Les Gardiens du Hall' }}</h2>
      <div v-if="!verdict" ref="controlMenu" class="battle-menu" @keydown.esc.stop.prevent="closeControls(true)">
        <button ref="controlToggle" class="battle-menu-toggle" type="button" :autofocus="!entering" :aria-controls="controlsId"
          :aria-expanded="controlsOpen" @click="controlsOpen = !controlsOpen">
          Menu <span aria-hidden="true">{{ controlsOpen ? '▴' : '▾' }}</span>
        </button>
        <div :id="controlsId" :hidden="!controlsOpen" class="battle-menu-body">
          <div v-if="controlsOpen" class="top-controls">
            <slot name="session" />
            <slot name="developer-tools" />
            <button type="button" :aria-pressed="motionEnabled" @click="toggleMotion">Animations : {{ motionEnabled ? 'oui' : 'non' }}</button>
          </div>
        </div>
      </div>
      <div v-if="!verdict && $slots['room-modifiers']" class="modifier-controls">
        <slot name="room-modifiers" />
      </div>
    </header>

    <section v-if="actor && !verdict && !entering && !turnCard && !visibleBattleDialogue && !(canInspect && (inspectedAlly || inspectedEnemy))" :key="actor.id" class="turn-deck" :inert="resolvingAction || undefined" aria-label="Actions du combat">
      <div v-if="actor.side === 'enemy' || (actionPage === 'general' && !choiceOpen)" ref="actionBar"
        class="turn-menu actions" data-menu-level="general" :class="{ 'enemy-turn': actor.side === 'enemy' }">
        <div class="turn-heading">
          <b aria-hidden="true">{{ actor.side === 'ally' ? '✦' : '❖' }}</b>
          <div><small>{{ actor.side === 'enemy' ? 'Tour ennemi' : 'À toi de jouer' }}</small><strong>{{ actor.name }}</strong></div>
        </div>
        <div v-if="actor.side === 'ally'">
          <div class="turn-buttons live-options" role="group" aria-label="Actions disponibles">
            <BattleActionButton v-for="command in basicActions" :key="command.key" :command="command"
              :selected="liveKey === command.key" :busy="live.busy.value" @choose="chooseLive" />
            <button type="button" data-action-page="spells" :aria-expanded="actionPage === 'spells'"
              :disabled="live.busy.value" @click="browseActions('spells')">Techniques <span aria-hidden="true">›</span></button>
            <button type="button" data-action-page="items" :aria-expanded="actionPage === 'items'"
              :disabled="live.busy.value" @click="browseActions('items')">Objets <span aria-hidden="true">›</span></button>
            <BattleActionButton v-for="command in generalActions" :key="command.key" :command="command"
              :selected="liveKey === command.key" :busy="live.busy.value" @choose="chooseLive" />
          </div>
          <p v-for="restriction in generalRestrictions" :key="restriction" class="action-description skill-restriction">{{ restriction }}</p>
        </div>
        <div v-else-if="announcement && announcement.category !== 'Garde'" class="enemy-live-menu" :data-phase="announcement.phase">
          <p class="enemy-category" :class="{ 'category-active': announcement.phase === 'menu' }">
            <span aria-hidden="true">›</span> {{ announcement.category }}
          </p>
          <ul v-if="enemyMenuRows.length && announcement.phase !== 'menu'" class="enemy-options" :aria-label="`Options : ${actor.name}`">
            <li v-for="option in enemyMenuRows" :key="option.label"
              :class="{ scanning: announcement.phase === 'browse' && option.highlighted,
                locked: announcement.phase !== 'browse' && option.highlighted, 'enemy-option-unavailable': option.unavailable }"
              :aria-current="option.highlighted ? 'true' : undefined"
              :aria-disabled="option.unavailable ? 'true' : undefined"
              :data-spell-register="enemyOptionRegister(option.label)?.code" :style="{ '--spell-tint': enemyOptionRegister(option.label)?.color }"
              :title="enemyOptionRegister(option.label)?.displayName">
              <span class="enemy-option-text">
                <span v-if="enemyOptionRegister(option.label)" aria-hidden="true">{{ enemyOptionRegister(option.label)?.glyph }}</span>
                <span v-if="option.highlighted" aria-hidden="true">{{ announcement.phase === 'browse' ? '›' : '✓' }}</span>{{ option.label }}
                <small v-if="option.unavailable && !option.cooldown">Indisponible ce tour</small>
              </span>
              <BattleSkillCooldown v-if="option.cooldown" :cooldown="option.cooldown" />
            </li>
          </ul>
          <div class="enemy-choice" aria-live="polite">
            <template v-if="announcement.phase === 'menu'">{{ actor.name }} ouvre son menu…</template>
            <template v-else-if="announcement.phase === 'browse'">Choix du sort…</template>
            <template v-else>
              <template v-if="announcement.phase === 'cast'">{{ actor.name }} {{ announcement.options.length ? 'lance' : 'exécute' }} : {{ announcement.label }}</template>
              <template v-else-if="announcement.phase === 'impact'">Impact : {{ announcement.label }}</template>
              <template v-else>{{ announcement.options.length ? 'Sort choisi : ' : '' }}{{ announcement.label }}</template>
              <template v-if="enemyThreatLabels.length"> · {{ enemyThreatLabels.length === 1 ? 'Cible' : 'Cibles' }} : {{ enemyThreatLabels.join(', ') }}</template>
            </template>
          </div>
        </div>
      </div>
      <div v-else-if="actor.side === 'ally' && !choiceOpen" ref="submenuBar" class="turn-menu menu-branch" :data-menu-level="actionPage">
        <h3 class="branch-heading">{{ actionPageTitle }}</h3>
        <div>
          <div class="turn-buttons live-options" role="group"
            :aria-label="actionPageTitle">
            <button type="button" class="action-page-back" :disabled="live.busy.value"
              @click="browseActions('general')">‹ Actions</button>
            <BattleActionButton v-for="command in submenuCommands" :key="command.key" :command="command"
              :selected="liveKey === command.key" :busy="live.busy.value" @choose="chooseLive" />
            <p v-if="!submenuCommands.length" class="action-description">
              {{ actionPage === 'spells' ? 'Aucun sort équipé.' : 'Aucun consommable de combat dans la Besace.' }}
            </p>
          </div>
          <p v-for="restriction in submenuRestrictions" :key="restriction" class="action-description skill-restriction">{{ restriction }}</p>
        </div>
      </div>
      <div v-else-if="actor.side === 'ally' && selectedLive" ref="targetBar" class="turn-menu menu-branch" data-menu-level="choice">
        <h3 class="branch-heading" :data-spell-register="chosenRegister?.code" :style="{ '--spell-tint': chosenRegister?.color }">
          <span v-if="chosenRegister" aria-hidden="true">{{ chosenRegister.glyph }}</span>
          {{ selectedLive.label }}
        </h3>
        <div v-if="selectedLive.formationChoices?.length" class="targets rank-menu" aria-label="Rang de Contre-garde">
          <small>Garde mobile · une seule action</small>
          <button v-for="rank in selectedLive.formationChoices" :key="rank" type="button" :disabled="live.busy.value"
            :data-primary="actor.rank === rank ? '' : undefined" @click="liveAct(selectedLive, rank)">
            {{ actor.rank === rank ? 'Rester · ' + rankLabels[rank] : rankLabels[rank] }}
          </button>
          <button type="button" class="cancel-target" @click="cancel">Annuler <kbd aria-hidden="true">Échap</kbd></button>
        </div>
        <div v-else-if="liveKey === 'move'" class="targets rank-menu" aria-label="Choisir un rang">
          <small>Déplacement · utilise l’action du tour</small>
          <button v-for="(rank, index) in selectedLive.moveRanks" :key="rank" type="button" :disabled="!legalMoves.includes(rank)"
            :data-primary="index === 0 ? '' : undefined"
            :data-rank-command="rank"
            @click="moveTo(rank)">{{ rankLabels[rank] }}</button>
          <button type="button" class="cancel-target" @click="cancel">Annuler <kbd aria-hidden="true">Échap</kbd></button>
        </div>
        <div v-else class="targets live-targets" aria-label="Choisir une cible">
          <label v-if="selectedLive.registerChoices?.length" class="register-choice">
            Nouveau registre
            <select v-model="registerChoice" @change="registerChoice && focusStageTarget()">
              <option value="" disabled>Choisir un registre</option>
              <option v-for="code in selectedLive.registerChoices" :key="code" :value="code">{{ registerLabel(code) }}</option>
            </select>
          </label>
          <p v-else class="action-description">{{ availableTargets.length
            ? 'Sélectionne une cible sur la scène.' : selectedLive.registerChoices?.length && !registerChoice
              ? 'Choisis d’abord le nouveau registre.' : 'Aucune cible disponible.' }}</p>
          <button type="button" class="cancel-target" @click="cancel">Annuler <kbd aria-hidden="true">Échap</kbd></button>
        </div>
      </div>
    </section>
    <div class="hud" :inert="(entering || !!turnCard) || undefined">
      <section v-if="!actor && !verdict && !entering" ref="actionBar" class="actions" :inert="resolvingAction || undefined">
        <strong class="result" role="status">{{ live.koHandoff?.value
          ? `${live.koHandoff.value.displayName} est K.O.` : 'Combat en cours' }}</strong>
        <button v-if="live.koHandoff?.value" type="button" :disabled="live.busy.value"
          @click="live.skipKnockedOut()">Passer au combattant suivant</button>
      </section>
      <p v-if="live.error.value" class="log" role="alert">{{ live.error.value }}</p>
      <button v-if="damageMeter && !verdict" type="button" class="journal-meter"
        data-damage-meter-open="journal" aria-haspopup="dialog" :aria-expanded="damageMeterOpen"
        :disabled="live.busy.value" @click="openDamageMeter">
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M2 14h12M4 12V8m4 4V5m4 7V2" /></svg>
        Compteur de dégâts
      </button>
      <BattleJournal :entries="live.journal.value" compact />
    </div>
    <Transition name="verdict" :css="motionEnabled">
      <BattleVerdict v-if="verdict" :result="verdict" @continue="finish">
        <template #report>
          <button v-if="damageMeter" type="button" class="verdict-meter"
            data-damage-meter-open="verdict" aria-haspopup="dialog" :aria-expanded="damageMeterOpen"
            @click="openDamageMeter">Voir les dégâts</button>
        </template>
      </BattleVerdict>
    </Transition>
    <DamageMeterDialog v-if="damageMeterOpen && damageMeter" :report="damageMeter" :context="damageMeterContext"
      @close="damageMeterOpen = false" />
    <slot name="scene-handoff" />
  </dialog>
</template>

<style scoped>
.himlit-rewrite-title {
  position: absolute; z-index: 19; left: 50%; top: 16%; transform: translateX(-50%);
  padding: .35rem 1.05rem; white-space: nowrap; border-radius: 9px;
  color: #ffecd2; background: #291b35bd; font: 600 clamp(.9rem, 2vw, 1.45rem) Georgia, serif;
  box-shadow: 0 0 30px #1a0c2d45; pointer-events: none;
}
.himlit-duel-conclusion {
  position: absolute; z-index: 20; left: 50%; bottom: 1.4rem; transform: translateX(-50%);
  display: grid; gap: .3rem; padding: .8rem 1.25rem; max-width: 90%; text-align: center;
  color: #f2e7d4; background: #1d1724ed; border: 1px solid #9a7f6d; border-radius: 12px;
}
.himlit-duel-conclusion span { font-size: .88rem; }

.tamed-frenzy-aura { position:absolute; pointer-events:none; z-index:5; border-radius:46%;
  background:radial-gradient(ellipse at center, transparent 56%, #f163384d 68%, #ffc47480 73%, transparent 76%); }
.tamed-frenzy { display:block; font-size:.65rem; line-height:1.15; padding:.16rem .25rem;
  color:#ffe4a3; border:1px solid #e8ad66; border-radius:.3rem; background:#58292d; box-shadow:0 0 6px #f4a4566c; }
.register-choice { display:grid; gap:4px; padding:4px 6px; color:#d5eee9; font-size:12px; }
.register-choice select { max-width:100%; color:#f0fffa; background:#0a2335; padding:5px; border:1px solid #6faeaa; border-radius:4px; }
.side-battle:not([open]) { display:none }
.side-battle {
  --green-ward:drop-shadow(1px 0 0 #80f5ac) drop-shadow(-1px 0 0 #80f5ac) drop-shadow(0 0 5px #63e996a0);
  --ink:#061f30; --pale:#ffedd5; --cyan:#5de9dc; --coral:#ff806b; --gold:#ffe098;
  box-sizing:border-box; position:fixed; margin:0; inset:0; isolation:isolate;
  width:100vw; max-width:none; height:100dvh; max-height:none; border:0; padding:0;
  overflow:auto; color:var(--pale); color-scheme:dark; background:#07485b; font:14px/1.35 system-ui;
}
.stage { position:absolute; inset:0; overflow:hidden; background:radial-gradient(ellipse at 63% 31%,#99eed2 0,#32b8b2 32%,#0a6a83 70%,#1b4e74) }
.stage[data-room-art='shared-hall']{background:#24212f}
.stage[data-room-art='shared-hall-diorama']{background:#191126}
/* The 2:1 backdrop is centered. Keep outer controls above the party band,
   which sits inside that stage rather than at the viewport bottom. */
.side-battle:has(.stage[data-room-art='palier-archives']) {
  background:#080609;
  --arena-bottom-inset:max(0px, calc(50dvh - 25vw));
}
.stage[data-room-art='palier-archives'] {
  inset:50% auto auto 50%; width:min(100%, 200dvh); height:min(100dvh, 50vw); translate:-50% -50%;
  background:#080609;
}
.stage[data-room-art='palier-archives']::after { display:none }
.palier-battle-backdrop { position:absolute; inset:0; width:100%; height:100%; object-fit:contain; pointer-events:none; }
.side-battle:not(.still) .silhouette:not(.pose-active) [data-illustration-idle='flutter'] {
  animation:palier-flutter 2.8s ease-in-out infinite;
}
.side-battle:not(.still) .silhouette:not(.pose-active) [data-illustration-idle='drift'] {
  animation:palier-drift 4.1s ease-in-out infinite;
}
.side-battle:not(.still) .silhouette[data-time-still] :is([data-illustration-idle], .joint-cloth, .joint-gesture) {
  animation-play-state:paused;
}
@keyframes palier-flutter { 30% { translate:0 -4px; } 64% { translate:0 -1px; } 80% { translate:0 -3px; } }
@keyframes palier-drift { 50% { translate:2px -2px; } }

@media (prefers-reduced-motion: no-preference) {
  .side-battle:not(.still):has([data-combat-handoff="entry"][data-handoff-frame="reveal"]) > .stage {
    transform-origin: 50% 32%;
    animation: hall-spiral-settle var(--spiral-reveal, 450ms) cubic-bezier(.21,.64,.27,1) both;
  }
}
@keyframes hall-spiral-settle {
  from { transform: rotate(-8deg) scale(1.17); filter: blur(7px) saturate(.78); }
  55% { filter: blur(1.25px); }
  to { transform: none; filter: none; }
}
.stage[data-sconces='out'] .hall-side-fallback{filter:brightness(.7)}
.stage[data-illustrated-hall]::after{display:none}
.side-battle[data-result] .stage { filter:grayscale(1) brightness(.71); }
.side-battle[data-result] .title { filter:grayscale(1); opacity:.72; }
.side-battle:not(.still) :is(.stage,.title) { transition:filter 360ms ease, opacity 360ms ease; }
@media (prefers-reduced-motion: no-preference) {
  .side-battle { background-color:#101019; }
}
.verdict-enter-active { transition:opacity 360ms ease, transform 420ms ease-out; }
.verdict-enter-from { opacity:0; transform:scaleX(.94); }
@media(prefers-reduced-motion:reduce) {
  .side-battle:not(.still) :is(.stage,.title), .verdict-enter-active { transition:none; }
  .verdict-enter-from { opacity:1; transform:none; }
}
.summon-dialog {
  position:absolute; z-index:11; top:50%; left:50%; transform:translate(-50%,-50%); pointer-events:none;
  display:grid; gap:4px; justify-items:center; box-sizing:border-box; max-width:calc(100% - 36px);
  padding:12px 25px; border:1px solid #d5b674; border-radius:5px 12px 5px 12px;
  background:linear-gradient(145deg,#2c213c,#181b31); color:#ffedc9; box-shadow:0 6px 26px #0e1229b0;
  text-align:center; font:700 clamp(15px,1.8vw,22px)/1.2 Georgia,serif;
}
.summon-kicker { color:#e4bd8c; font:800 9px/1.2 system-ui; text-transform:uppercase; letter-spacing:.19em }
.stage::after { content:""; position:absolute; inset:0; pointer-events:none; z-index:0;
  background:linear-gradient(180deg,#071d30b0 0,transparent 23% 80%,#09243b60 93%,#071c2ab0 100%) }
.canvas,.palace-fallback,.trajectory { position:absolute; inset:0; width:100%; height:100% }
.canvas :deep(canvas) { width:100%; height:100%; display:block }
/* The rail is behind the fighter cards, targets, menus and journal. */
.top,.hud { position:absolute; z-index:3 }
.top {
  top:clamp(16px,4vh,46px); left:clamp(12px,2vw,32px); right:clamp(12px,2vw,32px);
  display:flex; align-items:flex-end; gap:clamp(8px,2vw,24px); pointer-events:none;
}
.top:has(.battle-menu-toggle[aria-expanded=true]) { z-index:10 }
.title p { margin:0 0 5px; font-size:11px; color:var(--gold); font-weight:800; letter-spacing:.19em }
.title h2 { margin:0; font:700 clamp(22px,2.7vw,37px)/1.04 system-ui; letter-spacing:-.05em; text-shadow:0 2px 6px var(--ink) }
button { border:1px solid #a8ded6a8; border-radius:7px; padding:7px 11px; background:#0b3145; color:#fff7e7;
  font:750 13px/1.2 system-ui; cursor:pointer }
button:hover,button[aria-pressed=true],button:focus-visible { background:#165369; border-color:#fff8df }
button:focus-visible { outline:2px solid #fff4bc; outline-offset:3px }
.battle-history { pointer-events:auto }
.battle-menu { position:relative; pointer-events:auto }
.battle-menu-toggle { white-space:nowrap; background:#0b3145ee }
.battle-menu-toggle span { margin-left:5px; color:var(--gold) }
.battle-menu-body { position:absolute; inset:calc(100% + 6px) auto auto 0 }
.top-controls {
  min-width:155px; display:grid; justify-items:stretch; gap:5px; padding:7px;
  background:#0b293df5; border:1px solid #6faeaa9c; border-radius:8px; box-shadow:0 6px 24px #051524b0;
}
.top-controls :deep(.session-menu--inline) { justify-items:start }
.top-controls :deep(.session-menu--inline .session-menu__panel) { inset-inline:calc(100% + 10px) auto; inset-block-start:0 }
.modifier-controls { margin-inline-start:auto; align-self:flex-start }
.rank-lanes { position:absolute; inset:0; width:100%; height:100%; pointer-events:none }
.trajectory { z-index:2; pointer-events:none; overflow:visible }
.trajectory-shadow,.trajectory-light { fill:none; stroke-linecap:round }
.trajectory-shadow { stroke:#3a2545; stroke-width:5.7 }
.trajectory-light { stroke:var(--coral); stroke-width:2.6; stroke-dasharray:6 6; animation:trace 1.6s linear infinite }
@keyframes trace { to { stroke-dashoffset:-24 } }
.fighter { pointer-events:none; position:absolute; z-index:2; transform:translate(-50%,-100%); text-align:center;
  display:grid; gap:3px; box-sizing:border-box; min-width:90px; max-width:clamp(124px,12vw,166px);
  border:1px solid color-mix(in srgb,var(--fighter-register,#acf3d0),#ba9b69 20%); box-shadow:0 3px 10px #071b2f80;
  background:linear-gradient(180deg,color-mix(in srgb,var(--fighter-register,#acf3d0) 17%,#0b2637),#09263be8 78%);
  border-radius:7px; padding:6px 10px; font-size:12px; line-height:1.2 }
.fighter:is(:hover,:focus-within) { z-index:4 }
/* Status popovers are readable above the action branches; only their contents receive pointer events. */
.fighter:has(.condition-tooltip, .protection-tooltip) { z-index:7 }
.fighter strong { overflow-wrap:anywhere; font-weight:750 }
.fighter-meta { display:flex; flex-wrap:wrap; justify-content:center; align-items:center; gap:2px 6px }
.fighter-register { color:#f6ead7; font-size:9px; font-weight:700; overflow-wrap:anywhere }
.fighter-register > span { color:color-mix(in srgb,var(--fighter-register,#acf3d0),#fff1cf 25%) }
.fighter-resources { font-size:10px; line-height:1.2; color:#b8dfdc }
.fighter.unreachable { border-color:#adb2b4; background:#262e36ed; color:#e3e7e8 }
.fighter.unreachable .fighter-resources { color:#c7ccd0 }
.silhouette.unreachable { filter:grayscale(1) }
.rank-menu button:disabled { opacity:.62; cursor:default }
.fighter.current:not(.unreachable) { box-shadow:0 0 0 1px #fff3bd,0 0 15px #f4e3a966 }
.fighter.threatened { outline:2px solid #ff9a84; outline-offset:2px }
.enemy-threat-marker {
  position:absolute; z-index:3; transform:translateX(-50%); pointer-events:none; display:grid;
  place-items:center; min-width:28px; min-height:28px;
}
.enemy-threat-marker > span {
  display:grid; place-items:center; width:clamp(23px,3vw,34px); aspect-ratio:1; border-radius:50%;
  border:2px solid #ff9a84; background:#421f2ad9; color:#ffe7d7; font:800 21px/1 system-ui,sans-serif;
  box-shadow:0 0 0 3px #241723c0,0 0 15px #ff876eaa;
}
.enemy-threat-announcer { position:absolute; width:1px; height:1px; clip-path:inset(50%); overflow:hidden; }
@media(prefers-reduced-motion:no-preference) {
  .side-battle:not(.still) .enemy-threat-marker > span { animation:enemy-threat-pulse 730ms ease-in-out infinite alternate }
}
@keyframes enemy-threat-pulse { to { scale:1.15; box-shadow:0 0 0 3px #241723c0,0 0 20px #ff876e } }
.fighter:is(.unreachable,.gone) .fighter-register > span { color:inherit }
.frame-leaders { position:absolute; inset:0; width:100%; height:100%; z-index:2; pointer-events:none }
.frame-leaders line { stroke:#cfe6dd; stroke-width:1; stroke-dasharray:3 3; opacity:.72 }
.fighter.gone { color:#ded9df; border-color:#85838a; opacity:.83 }
.silhouette { position:absolute; transform:translate(-50%,-100%); color:#eda137; z-index:1; pointer-events:none; overflow:visible; --direction:1 }
.silhouette.pose-foreground { z-index:2 }
.silhouette.enemy { --direction:-1 }
.side-battle:not(.still) .silhouette.arriving {
  animation: formation-arrival var(--entry-duration) cubic-bezier(.36,.03,.38,1) var(--entry-delay) both;
}
.side-battle:not(.still) .silhouette.arriving :is(.joint-front,.joint-rear) {
  animation: formation-steps var(--entry-duration) ease-in-out var(--entry-delay) both;
}
.side-battle:not(.still) .silhouette.arriving .joint-rear { animation-direction:reverse; }
.side-battle:not(.still) .silhouette.arriving[data-butler] { animation-name: butler-arrival; }
@keyframes butler-arrival {
  0% { translate:clamp(90px,10vw,180px) -10px; }
  32% { translate:35px -3px; rotate:-5deg; }
  55% { translate:13px 10px; rotate:14deg; }
  75% { translate:-8px 4px; rotate:7deg; }
  100% { translate:0 0; rotate:0deg; }
}
@keyframes formation-arrival {
  from { translate:calc(var(--direction) * clamp(-180px,-10vw,-90px)) 0; rotate:calc(var(--direction) * -4deg); }
  to { translate:0 0; rotate:0deg; }
}
@keyframes formation-steps {
  0%,100% { rotate:0deg; } 22% { rotate:-8deg; } 45% { rotate:11deg; } 68% { rotate:-9deg; } 84% { rotate:5deg; }
}
.side-battle {
  --chromatic-wheel:conic-gradient(from 25deg,#fba785,#fff098,#9ef6ab,#7fdffd,#ac9eff,#ff9dcc,#fba785);
}
/* Preserve measured frame and menu sizes while the replay owns the stage. */
.side-battle[data-resolving-action] :is(.fighter,.frame-leaders,.turn-deck,.hud > .actions) { visibility:hidden; opacity:0; }
@media (prefers-reduced-motion:no-preference) {
  .side-battle:not(.still) :is(.fighter,.frame-leaders,.turn-deck,.hud > .actions) {
    transition:opacity var(--combat-hud-fade) ease-out, visibility 0s;
  }
  .side-battle:not(.still)[data-resolving-action] :is(.fighter,.frame-leaders,.turn-deck,.hud > .actions) {
    transition:opacity var(--combat-hud-fade) ease-in, visibility 0s linear var(--combat-hud-fade);
    pointer-events:none;
  }
}
.side-battle[data-entering] :is(.top,.hud,.rank-lanes,.lane-label,.silhouette) { visibility:hidden; }
.silhouette :is(.joint-cloth,.joint-gesture,.joint-front,.joint-rear) { transform-box:fill-box; transform-origin:30% 14% }
.side-battle:not(.still) .silhouette .joint-cloth { animation: cloth-sway 3.2s ease-in-out infinite }
.side-battle:not(.still) .silhouette .joint-gesture { animation: joint-sway 2.75s ease-in-out infinite }
.side-battle:not(.still) .silhouette.pose-active { rotate: var(--pose-tilt); }
.side-battle:not(.still) .silhouette:is(.pose-active,.pose-interposing) :is(.joint-gesture,.joint-cloth) { animation: none; }
.side-battle:not(.still) .silhouette.pose-active .joint-gesture { rotate: var(--pose-gesture); translate: var(--pose-hand) 0; }
.side-battle:not(.still) .silhouette.pose-active .joint-front { rotate: var(--pose-front); }
.side-battle:not(.still) .silhouette.pose-active .joint-rear { rotate: var(--pose-rear); }
.side-battle:not(.still) .silhouette.pose-active .joint-cloth { rotate: var(--pose-cloth); }
.side-battle:not(.still) .silhouette.pose-interposing .joint-gesture { rotate: calc(var(--direction) * -19deg); }
@keyframes cloth-sway { 0%,100% { rotate:-2.7deg } 50% { rotate:2.7deg } }
@keyframes joint-sway { 0%,100% { rotate:-3.5deg } 50% { rotate:3.5deg } }
.stage-target,.stage-inspect { position:absolute; z-index:2; transform:translateX(-50%); min-width:38px; min-height:38px; padding:0 }
.stage-target {
  --zone:#ffd0d0; --wash:#ea5961; cursor:crosshair; border:1px dashed var(--zone); border-radius:44% 44% 34% 34%;
  background:radial-gradient(ellipse at 50% 70%,color-mix(in srgb,var(--wash) 14%,transparent),transparent 74%);
  box-shadow:0 0 0 1px #0e233cbb, 0 0 9px color-mix(in srgb,var(--wash) 55%,transparent);
}
.stage-target[data-side='ally'] { --zone:#c5ffd0; --wash:#39c979 }
.stage-target[data-bond-rank] { --zone:#ffe1a3; --wash:#dfa859; border-style:solid }
.stage-target:is(:hover,.aiming,:focus-visible) {
  border-style:solid; border-color:var(--zone); outline:1px solid var(--zone); outline-offset:3px;
  background:radial-gradient(ellipse at 50% 70%,color-mix(in srgb,var(--wash) 26%,transparent),transparent 77%);
}
.target-marker,.stage-inspect span {
  position:absolute; top:auto; bottom:-8px; left:50%; translate:-50% 0; border-radius:12px;
  padding:1px 5px; background:#0a243b; border:1px solid currentColor; color:var(--zone,#f8dfab);
  line-height:1.05; font-size:11px; pointer-events:none; white-space:nowrap;
}
.stage-inspect { cursor:help; border:1px solid transparent; border-radius:42%; background:transparent }
.stage-inspect span { opacity:0 }
.stage-inspect:is(:hover,:focus-visible,[aria-expanded=true]) { border-color:#f8dfab; background:#edd19718 }
.stage-inspect:is(:hover,:focus-visible,[aria-expanded=true]) span { opacity:1 }
.combat-illustration { filter:drop-shadow(0 2px 2px #100814ad); }
.silhouette[data-target-halo]:is(:not([data-illustrated-silhouette]),[data-illustrated-tome]),
.silhouette[data-target-halo] > .combat-illustration {
  filter:drop-shadow(0 0 5px var(--target-halo-color));
}
.silhouette[data-target-halo-pulse]:is(:not([data-illustrated-silhouette]),[data-illustrated-tome]),
.silhouette[data-target-halo-pulse] > .combat-illustration {
  animation:target-halo-pulse var(--target-halo-period,1400ms) ease-in-out infinite;
}
@keyframes target-halo-pulse {
  0%,100% { filter:drop-shadow(0 0 5px var(--target-halo-color)) }
  50% { filter:drop-shadow(0 0 5px color-mix(in srgb,var(--target-halo-color) 58%,transparent)) }
}
/* Selection still uses the real accessible action buttons. The illustration,
 * not a tinted body-sized hit zone, shows which legal opponent has focus. */
:is(.stage-target,.stage-inspect)[data-illustrated-target],
:is(.stage-target,.stage-inspect)[data-illustrated-target]:is(:hover,.aiming,:focus-visible,[aria-expanded=true]) {
  background:transparent; border:0; box-shadow:none; outline:none;
}
.stage-target[data-illustrated-target] .target-marker {
  width:7px; height:7px; box-sizing:border-box; padding:0; bottom:-3px;
  rotate:45deg; border:1px solid #d5aa63c2; border-radius:1px;
  color:transparent; font-size:0; background:#221720bb; box-shadow:0 1px 3px #100814;
}
.stage-target[data-illustrated-target]:is(.aiming,:focus-visible,[data-bond-rank]) .target-marker {
  border-color:var(--target-halo-color); background:var(--target-halo-color); box-shadow:0 0 5px var(--target-halo-color);
}
.boss-aura { position:absolute; z-index:1; pointer-events:none; transform:translate(-50%,-6%);
  border-radius:46%; background:radial-gradient(ellipse at 50% 54%, transparent 26%, #bf72ff30 47%, #af65ff27 56%, transparent 73%);
  box-shadow:inset 0 0 14px -9px #bd75fd; }
.silhouette[data-boss] { filter:drop-shadow(0 0 6px #b871edab) }
.silhouette[data-boss].unreachable { filter:grayscale(1) drop-shadow(0 0 3px #a987c98c) }
.silhouette[data-spinning] { rotate:y var(--pose-spin,0rad); }
.boss-quake { position:absolute; z-index:3; pointer-events:none; width:42%; height:24%; border-radius:50%;
  border:2px solid #d5a5f58a; box-shadow:0 0 22px #b474e492,inset 0 0 15px #e2b9f847;
  transform:translate(-50%,-50%); opacity:.42; }
.side-battle:not(.still) .boss-quake { animation:boss-quake var(--quake-duration) cubic-bezier(.15,.55,.3,1) both }
.side-battle:not(.still) .stage:has(.boss-quake) :is(.canvas,.palace-fallback,.silhouette) { animation:boss-shiver var(--quake-shiver) var(--quake-contact) both }
@keyframes boss-quake { from { transform:translate(-50%,-50%) scale(.12); opacity:.85 } to { transform:translate(-50%,-50%) scale(1.7); opacity:0 } }
@keyframes boss-shiver { 0%,100% { translate:0 0 } 18%,60% { translate:-3px 2px } 38%,78% { translate:3px -2px } }
.silhouette[data-protection-aura] { filter:var(--green-ward) }
.silhouette.unreachable[data-protection-aura] { filter:grayscale(1) var(--green-ward) }
.battle-inspection {
  position:absolute; z-index:6; right:clamp(16px,4vw,70px); top:clamp(110px,17vh,164px);
  --inspection-width:min(340px,calc(100vw - 32px));
  width:var(--inspection-width); max-height:calc(100dvh - clamp(110px,17vh,164px) - 46px);
  overflow:auto; border-radius:8px;
}
.battle-inspection[data-side='left'] {
  right:auto; left:clamp(16px,calc(var(--inspect-x) - var(--inspect-size) - var(--inspection-width) - 12px),
    calc(100% - var(--inspection-width) - 16px));
}
.battle-inspection[data-side='right'] {
  right:auto; left:clamp(16px,calc(var(--inspect-x) + var(--inspect-size) + 12px),calc(100% - var(--inspection-width) - 16px));
}
.hud { bottom:14px; right:clamp(10px,1.4vw,25px); width:min(360px,calc(100% - 32px),36vw) }
.hud:has(.journal-tooltip) { z-index:6 }
.side-battle[data-result] .hud { z-index:7 }
.hud .actions { margin-bottom:6px }
.journal-meter,.verdict-meter {
  background:#183347; color:#f6eee3; border:1px solid #78c9c798;
  border-radius:4px; padding:5px 9px; cursor:pointer; font:650 12px/1.35 system-ui,sans-serif;
}
.journal-meter { display:flex; align-items:center; gap:5px; margin:0 0 5px auto; }
.journal-meter svg { width:13px; height:13px; fill:none; stroke:#a0eae2; stroke-linecap:round; stroke-width:1.6; }
.verdict-meter { padding:9px 16px; }
.journal-meter:disabled { opacity:.58; cursor:default; }
:is(.journal-meter:not(:disabled),.verdict-meter):hover { background:#295164; }
:is(.journal-meter,.verdict-meter):focus-visible { outline:2px solid #a0eae2; outline-offset:2px; }

.actions>strong { display:block; margin-bottom:5px; color:var(--gold); font-weight:850 }
.log { margin:0 0 6px; padding:5px 8px; color:#ffded5; background:#36212d; border-radius:4px; font-size:12px }
.actions .result { font-size:20px; color:#ffeb99 }
.turn-menu {
  --frame:var(--gold); --surface:var(--combat-panel);
  position:absolute; z-index:4; box-sizing:border-box; left:50%; translate:-50% 0;
  bottom:calc(var(--party-height) + var(--arena-bottom-inset, 0px) + 10px); width:max-content; max-width:min(760px,54vw);
  max-height:40dvh; overflow:auto; padding:7px; color:var(--combat-ink);
  background:var(--surface); border:1px solid var(--combat-edge); border-radius:5px;
  box-shadow:0 10px 24px #0806118c;
}
.turn-menu.enemy-turn { --frame:var(--coral); width:min(440px,54vw); border-color:#c78d7d80; }
.branch-heading { margin:2px 6px 6px; font-size:14px; font-weight:850; line-height:1.2; overflow-wrap:anywhere; }
.turn-menu.menu-branch .targets { margin-top:0; }
.turn-heading { display:flex; gap:9px; align-items:center; padding:2px 5px 8px; line-height:1.13 }
.turn-heading>b { font-size:23px; color:var(--frame) }
.turn-heading small,.targets small {
  display:block; color:#add7d5; font:750 9px/1.3 system-ui; text-transform:uppercase; letter-spacing:.14em;
}
.enemy-turn .turn-heading small { color:#f8bcab }
.turn-heading strong { display:block; font-size:15px; color:#fff4db; margin-top:3px }
.turn-buttons,.targets,.enemy-options { display:grid; gap:4px }
.turn-buttons button,.targets button,.enemy-options li { min-height:28px; text-align:left; padding:4px 7px; border-radius:3px 7px 3px 3px }
.action-description { margin:6px 0 2px; color:#d5eeea; font-size:11px }
.skill-restriction { color:var(--gold); max-width:32ch; text-wrap:pretty }
.live-options { max-height:clamp(144px,36vh,255px); overflow:auto; padding:2px }
.live-targets { max-height:clamp(105px,25vh,220px); overflow:auto; padding-inline:2px }
.target-glance {
  position:absolute; left:50%; bottom:calc(100% + 4px); transform:translateX(-50%);
  color:#b5eee7; background:#102a3a; border:1px solid currentColor; border-radius:6px; padding:4px 8px;
  white-space:nowrap; font:750 11px/1.3 system-ui; box-shadow:0 4px 12px #091a29b3;
}
.target-glance[data-effectiveness="Weak"] { color:#ffe09a }
.target-glance[data-effectiveness="Resistant"] { color:#b9cbf4 }
.target-glance[data-effectiveness="Immune"] { color:#ecd3fb }
.turn-buttons button { position:relative; padding-right:19px; background:#103548; border-color:#7bbebb68 }
.turn-buttons button:hover:not(:disabled), .turn-buttons button[data-action-page][aria-expanded=true] { border-color:#ffe4a4; background:#22505c }
.turn-buttons button[data-action-page] span { position:absolute; right:6px; color:var(--gold) }
.turn-buttons .action-page-back { color:#bee7dc; background:#0b3145; }
.targets { margin-top:7px; border-top:1px solid #83c6bf75; padding-top:6px }
.targets [data-primary] { border-color:var(--gold) }
.targets .cancel-target { border-color:transparent; color:#bdd9dc; background:transparent }
.targets .cancel-target kbd { margin-left:3px }
kbd { font:700 10px/1 system-ui; display:inline-block; padding:2px 4px; border:1px solid #fae7c977; border-radius:3px; margin-right:4px }
.enemy-options { margin:0; padding:0; list-style:none }
.enemy-category { margin:0 0 5px; border-bottom:1px solid #d9906b8c; color:#ffe0b6; padding:4px 5px;
  font-size:11px; font-weight:800; letter-spacing:.06em; text-transform:uppercase }
.enemy-category.category-active { color:#ffd39e; background:#3a2433; border-radius:4px }
.enemy-live-menu .enemy-options { margin-left:6px }
.enemy-options li { border:1px solid #89778165; color:#ebd1c9; font-size:12px; box-sizing:border-box }
.enemy-options .enemy-option-unavailable { color:#b0a5ae; border-color:#89778145 }
.enemy-option-unavailable small { display:block; font-size:9px; color:#b0a5ae }
.enemy-options li { display:flex; align-items:center; justify-content:space-between; gap:4px }
.enemy-option-text { min-width:0; overflow-wrap:anywhere }
.enemy-option-text > span { margin-right:6px; opacity:.8 }
.enemy-options .scanning { border-color:#f7a495; background:#623747; color:#fff4dd }
.enemy-options .locked { border-color:#ffd785; background:#6d4348; color:#fff0c2; font-weight:800 }
.enemy-choice { margin:7px 2px 0; color:#ffe4b2; font-size:11px; min-height:2em }
.turn-aura { position:absolute; z-index:1; pointer-events:none; transform:translateX(-50%); opacity:.5;
  background:radial-gradient(ellipse,#adffef4d 0%,#8fead529 36%,transparent 73%); mix-blend-mode:screen }
.turn-aura.enemy-light { background:radial-gradient(ellipse,#ff956452 0%,#ffc58629 38%,transparent 73%) }
.turn-light {
  position:absolute; z-index:2; transform:translate(-50%,-50%); pointer-events:none;
  min-width:36px; border:2px solid #9bfff5; border-radius:50%;
  box-shadow:0 0 9px #80ffe9, inset 0 0 9px #80ffe9; opacity:.85;
}
.turn-light.enemy-light { border-color:#ffd299; box-shadow:0 0 12px #ff8e69,inset 0 0 9px #ff8e69 }
.side-battle:not(.still) :is(.turn-light,.turn-aura) { animation:turn-pulse 1.65s ease-in-out infinite }
.side-battle:not(.still) .turn-menu { animation:turn-reveal 180ms ease-out both }
.side-battle:not(.still) .targets { animation:turn-reveal 135ms ease-out both }
@keyframes turn-pulse { 50% { opacity:.36; scale:.9 } }
@keyframes turn-reveal { from { opacity:0; translate:-5px 4px } }
@media(prefers-reduced-motion:reduce) { .side-battle .turn-light,.side-battle .turn-aura,.side-battle .turn-menu,.side-battle .targets { animation:none } }
.still .trajectory-light { animation:none }
@media(prefers-reduced-motion:reduce) { .trajectory-light { animation:none } }
@media(max-width:1050px) { .commands { max-width:100% } }
@media(max-height:630px) { .top { top:10px } }
.rear-protection-label { color: #a7f6bd; }

/* The Palace combat chrome is shared by every stage. */
.side-battle {
  --gold:#ffe098; --combat-panel:#141122f3; --combat-ink:#fff1d7;
  --combat-edge:#d6ad7166; --party-height:clamp(78px,13.4dvh,125px);
  background:#0b0913;
}
.top { top:clamp(14px,3.8vh,37px); align-items:center; gap:12px; }
.top .title { margin-inline-end:auto; }
.top .title h2 { font:400 clamp(18px,2.1vw,34px)/1.05 Georgia,serif; letter-spacing:0; }
.top button,.battle-menu-toggle {
  border:1px solid var(--combat-edge); border-radius:3px; background:#141120ee; color:var(--combat-ink);
  box-shadow:inset 0 0 0 2px #141120, inset 0 0 0 3px #c79d502a; }
.top .top-controls { background:#151120f8; border-color:var(--combat-edge); }
.top .modifier-controls { margin-inline-start:0; }
.action-banner { position:absolute; z-index:2; top:clamp(78px,14.2dvh,144px); left:50%; translate:-50% 0;
  width:min(460px,64vw); padding:7px 10px 11px; text-align:center; pointer-events:none;
  background:linear-gradient(90deg,transparent,#110d1bea 20% 80%,transparent);
  color:var(--combat-ink); text-shadow:0 2px 6px #000; }
.action-banner::before,.action-banner::after { content:''; position:absolute; inset:0 0 auto; height:1px;
  background:linear-gradient(90deg,transparent,#dcb77c,transparent); }
.action-banner::after { inset:auto 0 0; }
.action-banner small { display:block; color:#edc382; font:750 clamp(9px,1vw,14px)/1.2 system-ui; letter-spacing:.22em; text-transform:uppercase; }
.action-banner strong { display:block; font:400 clamp(17px,2.25vw,36px)/1.1 Georgia,serif; margin-top:4px; }
.party-band { position:absolute; z-index:2; left:0; right:0; bottom:0; height:var(--party-height);
  background:linear-gradient(90deg,#0b0914,#171326 14% 86%,#0b0914); border-top:1px solid var(--combat-edge); pointer-events:none; }
.fighter[data-side='ally'] {
  pointer-events:none; z-index:3; transform:none; inset:auto auto 0 calc(var(--party-index) * (100% / var(--party-count)));
  box-sizing:border-box; width:calc(100% / var(--party-count)); min-width:0; max-width:none;
  height:var(--party-height); max-height:none; padding:7px 8%; padding-inline:clamp(4px,1.8vw,32px) clamp(4px,1.4vw,25px);
  border:0; border-right:1px solid #d6ad7133; border-top:2px solid transparent; border-radius:0; box-shadow:none;
  background:transparent; color:var(--combat-ink); display:grid; grid-template-columns:auto minmax(0,1fr);
  grid-auto-rows:min-content; align-content:center; text-align:left; column-gap:clamp(6px,1vw,17px); row-gap:2px; }
.fighter[data-side='ally'].current { border-top-color:#e9c182; background:linear-gradient(180deg,#b78c4337,transparent); }
.fighter[data-side='ally'] > :not(.party-portrait) { grid-column:2; min-width:0; }
.fighter[data-side='ally'] > strong { overflow:hidden; text-overflow:ellipsis; white-space:nowrap; font:400 clamp(12px,1.48vw,25px)/1.1 Georgia,serif; }
.fighter[data-side='ally'] .fighter-meta { order:3; display:flex; justify-content:flex-start; flex-wrap:wrap; gap:4px; }
.fighter[data-side='ally'] .target-glance { inset:auto auto calc(100% + 3px) 7px; transform:none; }
.party-portrait { grid-column:1; grid-row:1 / span 6; place-self:center; padding:0;
  display:grid; place-items:center; overflow:hidden; pointer-events:auto; width:clamp(28px,5vw,76px); aspect-ratio:1;
  border:1px solid #9ed0e6; border-radius:50%; background:#26283d; }
.party-portrait img { display:block; width:100%; height:100%; object-fit:cover; }
.current .party-portrait { border-color:#ffcf76; box-shadow:0 0 9px #f4a44482; }
.party-portrait:disabled { pointer-events:none; }
.gone .party-portrait:not([data-stage-target]) { filter:grayscale(.85); opacity:.72; }
.party-portrait[data-stage-target] { border-color:#8deac0; box-shadow:0 0 0 2px #8deac04d; }
.party-portrait[data-stage-target]:is(:hover,:focus-visible) { outline:2px solid #afffda; outline-offset:3px; }
.fighter[data-side='enemy'] { min-width:85px; border:0; padding:3px 9px; border-radius:0; box-shadow:none;
  background:linear-gradient(90deg,transparent,#151022e8 16% 84%,transparent); }
.fighter[data-side='enemy'].current { box-shadow:none; border-color:transparent; }
.fighter[data-side='enemy'] > strong { font:400 clamp(11px,1.13vw,18px)/1.1 Georgia,serif; }
.fighter[data-side='enemy'] .fighter-meta { font-size:9px; }
.ally-inspection { position:absolute; z-index:8; left:clamp(12px,3vw,54px); bottom:calc(var(--party-height) + var(--arena-bottom-inset, 0px) + 10px);
  width:min(330px,90vw); padding:18px; color:var(--combat-ink); background:var(--combat-panel); border:1px solid #cba161; border-radius:4px; }
.ally-inspection h3 { margin:.3em 0; font:400 27px Georgia,serif; }
.ally-inspection small { color:#f1ce96; }
.ally-inspection button { float:right; }
.hud { bottom:calc(var(--party-height) + var(--arena-bottom-inset, 0px) + 10px); right:clamp(8px,1.4vw,25px); width:min(320px,22vw); }
.side-battle[data-result] .hud { bottom:14px; }
.hud :deep(.battle-journal),.hud .journal-meter {
  background:var(--combat-panel); border:1px solid var(--combat-edge); border-radius:4px; color:var(--combat-ink); }
.hud :deep(.journal-toggle) { background:none; }
.turn-menu:not(.enemy-turn)[data-menu-level='general'] .turn-heading { display:none; }
.turn-menu:not(.enemy-turn) .turn-buttons { display:flex; flex-wrap:wrap; justify-content:center; gap:5px; }
.turn-menu:not(.enemy-turn) .turn-buttons :deep(button), .turn-menu .targets button {
  box-sizing:border-box; height:46px; padding:4px 12px; }
.turn-menu .register-choice select { color-scheme:dark; color:var(--combat-ink); background:#21192c; border:1px solid var(--combat-edge); }
.turn-menu .turn-buttons :deep(button[data-action-page]) { padding-right:19px; }
.turn-menu .enemy-options { max-height:15dvh; overflow:auto; }
.side-battle[data-turn-presentation] :is(.fighter,.party-band,.frame-leaders,.top,.hud,.summon-dialog) {
  visibility:hidden; opacity:0;
}
.side-battle[data-entering] .party-band,.side-battle[data-resolving-action] .party-band { opacity:0; }
.side-battle:not(.still) .party-band { transition:opacity var(--combat-hud-fade) ease; }
@media (max-width:950px) {
  .action-banner { top:clamp(98px,18dvh,133px); }
  .top { gap:5px; }
  .top .title p { font-size:9px; letter-spacing:.09em; }
  .top button { padding:5px 7px; font-size:10px; }
  .fighter[data-side='ally'] > :is(.fighter-meta,.fighter-resources) { font-size:8px; }
}

.turn-light, .turn-light.enemy-light {
  border-color:#ffcf76; box-shadow:0 0 11px #fbaa46a0,inset 0 0 9px #f8b6606a;
}
.turn-aura, .turn-aura.enemy-light { background:radial-gradient(ellipse,#fdbd6652 0%,#f2a94d29 38%,transparent 73%); }
.turn-menu:not(.enemy-turn)[data-menu-level='choice']:has([aria-label='Choisir un rang']) {
  width:max-content; max-width:76vw; padding:4px 8px; }
.turn-menu:has([aria-label='Choisir un rang']) .branch-heading { display:none; }
.turn-menu [aria-label='Choisir un rang'] { display:flex; flex-wrap:wrap; align-items:center; gap:5px;
  margin:0; padding:0; border:0; }
.turn-menu [aria-label='Choisir un rang'] small { display:none; }

/* Choosing a target must never put an opaque menu over the frontmost target.
   Keep the hint in the action dock; only its controls take pointer events. */
.turn-menu:not(.enemy-turn)[data-menu-level='choice']:has(.live-targets) {
  width:max-content; max-width:76vw; pointer-events:none; padding:4px 8px; overflow:visible; }
.turn-menu[data-menu-level='choice']:has(.live-targets) .branch-heading { display:none; }
.turn-menu[data-menu-level='choice'] .live-targets { display:flex; flex-wrap:wrap; gap:5px;
  align-items:center; padding:0; margin:0; border:0; }
.turn-menu[data-menu-level='choice'] .live-targets .action-description { margin:0 6px; padding:0; }
.turn-menu[data-menu-level='choice'] .live-targets :is(button,select) { pointer-events:auto; }


/* Leave the silhouettes and floor readable, but let the diorama edges fall into shadow. */
.stage::after {
  background:
    linear-gradient(90deg,#090711fa 0%,#090711b3 6%,#09071138 15%,transparent 24% 76%,#09071138 85%,#090711b3 94%,#090711fa 100%),
    linear-gradient(180deg,#0a0817ed 0%,transparent 24% 72%,#0a081779 87%,#0a0817f2 100%);
}
.top { justify-content:flex-end; }
.top > .visually-hidden { position:absolute; width:1px; height:1px; overflow:hidden; clip-path:inset(50%); }
.action-banner { top:clamp(102px,14.4dvh,146px); }
.banner-copy { min-width:0; }
.party-portrait { width:clamp(30px,5.4vw,82px); }
.fighter[data-side='ally'] .fighter-meta { order:3; }
.fighter[data-side='enemy'] .fighter-meta { gap:3px; }
.side-battle .top :deep(button), .side-battle .turn-menu :deep(button),
.side-battle .hud .journal-meter, .side-battle .hud :deep(.journal-toggle), .side-battle .ally-inspection button {
  --chrome-fill:#1c1628; --chrome-edge:#aa835c99;
  background:var(--chrome-fill); border-color:var(--chrome-edge); color:#fff1d7;
}
.side-battle .turn-menu :deep(button:is(:hover,[aria-expanded=true]):not(:disabled)),
.side-battle .top :deep(button:is(:hover,[aria-expanded=true]):not(:disabled)),
.side-battle .hud :deep(button:hover:not(:disabled)) { background:#3a2a3a; border-color:#efca89; color:#fff5e3; }
.side-battle .turn-menu :deep(button[data-action-key='action.basic.attack']:not(:disabled)) {
  background:#37261f; border-color:#d7ac66; color:#f6cb83;
}
.side-battle .turn-menu :deep(button[data-action-key='action.basic.attack']:is(:focus-visible,:hover):not(:disabled)) {
  background:#4b3324; color:#ffdd9e; border-color:#f1c778;
}
.side-battle .top :deep(.session-menu__panel) {
  color-scheme:dark; --panel:#21192c; --ink-3:#e6d5bd; --line-soft:#aa835c99;
  background:var(--panel); color:var(--ink-3);
}
.side-battle .top :deep(.devtools-panel.carnet-paper) {
  color-scheme:dark; --ink-2:#eee0cf; --ink-3:#dfcbba; --ink-4:#c9b4a1; --gold:#efc888;
}
.side-battle .top :deep(.devtools-panel :is(input:not([type=checkbox],[type=radio]),select,textarea)) {
  background:#20182c; color:#eee0cf; border-color:#aa835c99;
}
.side-battle .turn-menu :deep(button:disabled) { background:#211b2a; border-color:#a9895b55; color:#c6bbac; opacity:.73; }
.side-battle .turn-menu :is(.enemy-options li,.branch-heading)[data-spell-register],
.side-battle .turn-menu :deep(button[data-spell-register]) {
  color:color-mix(in srgb,var(--spell-tint) 78%,#f8efff);
}
.side-battle .turn-menu :is(.enemy-options li)[data-spell-register],
.side-battle .turn-menu :deep(button[data-spell-register]) {
  --register-wash:13%;
  background:color-mix(in srgb,var(--spell-tint) var(--register-wash),#21192c);
  border-color:color-mix(in srgb,var(--spell-tint) 55%,#33263a);
  border-inline-start:2px solid var(--spell-tint);
}
.side-battle .turn-menu .enemy-options li[data-spell-register].scanning,
.side-battle .turn-menu .enemy-options li[data-spell-register].locked,
.side-battle .turn-menu :deep(button[data-spell-register]:is(:hover,:focus-visible,[aria-expanded=true]):not(:disabled)) {
  --register-wash:26%;
  border-color:var(--spell-tint);
}
.side-battle .turn-menu :deep(button[data-spell-register]:disabled) { --register-wash:8%; }

@media (max-width:950px) { .action-banner { top:clamp(110px,21dvh,153px); } }
@media (max-width:760px) {
  .turn-menu { max-width:calc(100% - 24px); }
  .hud { bottom:calc(var(--party-height) + var(--arena-bottom-inset, 0px) + min(32dvh,148px)); width:min(235px,36vw); }
}
</style>
