<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, shallowRef, useId, watch } from 'vue';
import { createHallBattle, currentActor, enemyAdvanceRank, intentFor, legalTargets, nextEnemy, playAction, previewThreat, type BattleAction } from './battle';
import { asSvgPath, profileDesigns } from './figureProfiles';
import { projectFormation, projectRankLanes, type BattleAnchors } from './formation';
import { actionDuration, reliefRig } from './poses';
import { combatRanks, rankLabels } from './ranks';
import { placeActionMenu, type Rect } from './menuPlacement';
import { useLiveSideBattle, type LiveCommand } from './liveBattle';
import { chooseEnemyMove } from './enemyTurn';
import { targetPreviewLabel } from './targetPreview';
import type { TacticalTargetPreviewDto } from '../combat/types/combatContracts';
import type { createSideBattleScene } from './scene';

const props = withDefaults(defineProps<{ motion: boolean; returnLabel?: string; runId?: string; roomName?: string }>(), { returnLabel: 'Retour au graphe' });
const emit = defineEmits<{ close: []; finished: [status: 'Completed' | 'Failed' | 'Escaped'] }>();
const dialog = ref<HTMLDialogElement>();
const stage = ref<HTMLDivElement>();
const actionBar = ref<HTMLElement>();
const targetBar = ref<HTMLElement>();
const hasScene = ref(false);
const prototypeBattle = shallowRef(createHallBattle());
const liveKey = ref<string | null>(null);
const showItems = ref(false);
const selected = ref<BattleAction | null>(null);
const hovered = ref<string | null>(null);
const anchors = shallowRef<BattleAnchors>({});
const aspect = ref(16 / 9);
const motionOverride = ref<boolean>();
const motionEnabled = computed(() => motionOverride.value ?? props.motion);
const motionKey = 'leds.infinite-way.hall.motion';
if (props.runId && typeof window !== 'undefined') {
  try {
    const saved = window.localStorage.getItem(motionKey);
    if (saved === 'on' || saved === 'off') motionOverride.value = saved === 'on';
    else if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) motionOverride.value = false;
  } catch { /* local storage can be disabled */ }
}
const live = props.runId ? useLiveSideBattle(() => props.runId, () => motionEnabled.value) : null;
const isLive = computed(() => !!props.runId);
const battle = computed(() => live?.battle.value ?? prototypeBattle.value);
const selectedLive = computed(() => live?.commands.value.find(command => command.key === liveKey.value));
const liveItems = computed(() => live?.commands.value.filter(command => command.key.startsWith('item:')) ?? []);
const visibleLiveCommands = computed(() => live?.commands.value.filter(command => showItems.value
  ? command.key.startsWith('item:') : !command.key.startsWith('item:')) ?? []);
const announcement = computed(() => live?.enemyPreview.value ?? null);
const livePose = computed(() => live?.poseCue.value ?? null);
const liveDamageTargets = computed(() => live?.impactFeedback.value?.targets
  .filter(target => target.labels.some(label => label.kind === 'damage')).map(target => target.targetId) ?? []);

const fallback = computed(() => projectFormation(battle.value.fighters, aspect.value));
const lanes = computed(() => projectRankLanes(aspect.value));
const points = computed(() => hasScene.value && Object.keys(anchors.value).length ? anchors.value : fallback.value);
const effect = shallowRef<{ id: number; actor: string; target: string; kind: BattleAction; damage: number }>();
const layerMotion = Object.fromEntries(Object.entries(reliefRig).flatMap(([figure, rig]) => {
  const [left, top, width, height] = profileDesigns[figure]!.viewBox;
  return Object.entries(rig).flatMap(([joint, {parts, pivot}]) => parts.map(name => [name, {
    className: 'joint-' + joint,
    style: { transformBox: 'view-box' as const,
      transformOrigin: `${100 * (pivot[0] - left) / width}% ${100 * (-pivot[1] - top) / height}%` },
  }]));
}));
let effectId = 0;
let observer: ResizeObserver | undefined;
const actor = computed(() => currentActor(battle.value));
type Command = Exclude<BattleAction, 'enemy'>;
const hintId = useId();
const pointerHint = ref<string | null>(null);
const keyboardHint = ref<string | null>(null);
const hintDismissed = ref(false);
const hint = computed(() => hintDismissed.value ? null : pointerHint.value ?? keyboardHint.value);
const commandLabels: Record<Command, [label: string, key: string]> = {
  strike: ['Attaquer', '1'], cover: ['Couvrir', '2'], interrupt: ['Briser l’élan', '2'], pass: ['Attendre', '3'], move: ['Se déplacer', '4'],
};
const commandDescriptions = computed<Record<Command, string>>(() => ({
  strike: `Inflige ${actor.value?.power ?? 0} dégâts physiques. Avant : tous les rangs. Milieu : Avant et Milieu. Arrière : Avant seulement.`,
  cover: 'Ramène à 30 % les dégâts du prochain coup reçu par l’allié choisi, jusqu’à la fin du round.',
  interrupt: 'Ramène à un tiers les dégâts de la prochaine attaque de l’ennemi ciblé, quel que soit son rang.',
  pass: 'Passe le tour de ce personnage sans effectuer d’action.',
  move: 'Choisis Avant, Milieu ou Arrière. Le déplacement utilise toute ton action du tour.',
}));
const commands = computed<Command[]>(() => actor.value?.talent
  ? ['strike', actor.value.talent, 'pass', 'move'] : ['strike', 'pass', 'move']);
function describeWithPointer(action: string | null) {
  pointerHint.value = action;
  if (action) hintDismissed.value = false;
}
function describeWithKeyboard(action: string, event: FocusEvent) {
  if (!(event.currentTarget as HTMLButtonElement).matches(':focus-visible')) return;
  keyboardHint.value = action;
  hintDismissed.value = false;
}
function resetHints() {
  pointerHint.value = keyboardHint.value = null;
  hintDismissed.value = false;
}
const actorPoint = computed(() => actor.value && points.value[actor.value.id]);
const menuPosition = shallowRef<ReturnType<typeof placeActionMenu>>();
let menuObserver: ResizeObserver | undefined;
function positionMenu() {
  const root = dialog.value;
  const panel = actionBar.value;
  const active = actor.value;
  const point = actorPoint.value;
  if (!root || !panel || !active || !point || !panel.offsetWidth) return;
  const viewport = root.getBoundingClientRect();
  const header = root.querySelector('.top')?.getBoundingClientRect();
  const footer = root.querySelector('footer')?.getBoundingClientRect();
  const bounds = {
    left: 12, right: viewport.width - 12,
    top: (header?.bottom ?? viewport.top + 96) - viewport.top + 10,
    bottom: (footer?.top ?? viewport.bottom - 20) - viewport.top - 7,
  };
  function sprite(anchor: NonNullable<typeof point>): Rect {
    const x = anchor.x * viewport.width / 100;
    const half = Math.max(20, (anchor.width ?? 6) * viewport.width / 200);
    return { left: x - half, right: x + half, top: anchor.y * viewport.height / 100, bottom: anchor.feet * viewport.height / 100 };
  }
  function labelFor(id: string) {
    return root?.querySelector(`.fighter[data-fighter-id="${id}"]`)?.getBoundingClientRect();
  }
  function includeLabel(box: Rect, id: string, vertical: boolean) {
    const label = labelFor(id);
    if (!label) return box;
    return {
      ...box,
      left: Math.min(box.left, label.left - viewport.left),
      right: Math.max(box.right, label.right - viewport.left),
      top: vertical ? Math.min(box.top, label.top - viewport.top) : box.top,
    };
  }
  const obstacles = battle.value.fighters.flatMap(f => {
    const anchor = points.value[f.id];
    if ((!f.hp && !targetIds.value.has(f.id)) || f.id === active.id || !anchor) return [];
    return [includeLabel(sprite(anchor), f.id, true)];
  });
  for (const hud of root.querySelectorAll('.hud .commands, .hud .intent')) {
    const rect = hud.getBoundingClientRect();
    obstacles.push({ left: rect.left - viewport.left, right: rect.right - viewport.left, top: rect.top - viewport.top, bottom: rect.bottom - viewport.top });
  }
  const result = placeActionMenu(includeLabel(sprite(point), active.id, false), bounds, { width: panel.offsetWidth, height: panel.offsetHeight }, obstacles, active.side === 'enemy');
  menuPosition.value = result;
}
const menuStyle = computed(() => {
  const pos = menuPosition.value;
  const point = actorPoint.value;
  return {
    '--actor-x': `${point?.x ?? 50}%`, '--actor-y': `${point?.y ?? 42}%`,
    ...(pos && { left: `${pos.left}px`, top: `${pos.top}px`, '--link-y': `${pos.linkY}px` }),
  };
});
watch([points, selected, liveKey, actor], positionMenu, { flush: 'post' });
watch(actionBar, panel => {
  menuObserver?.disconnect();
  if (!panel) return;
  positionMenu();
  if (typeof ResizeObserver !== 'undefined') {
    menuObserver = new ResizeObserver(positionMenu);
    menuObserver.observe(panel);
  }
}, { flush: 'post' });
const enemyMove = computed(() => isLive.value ? null : chooseEnemyMove(battle.value));
const enemyCursor = ref(0);
const enemyLocked = ref(false);
const primaryEnemy = computed(() => nextEnemy(battle.value));
const availableTargets = computed(() => isLive.value
  ? battle.value.fighters.filter(f => selectedLive.value?.targetIds.includes(f.id))
  : selected.value ? legalTargets(battle.value, selected.value) : []);
const targetIds = computed(() => new Set(availableTargets.value.map(f => f.id)));
const targetPreviews = computed<Map<string, TacticalTargetPreviewDto & { label: string }>>(() => {
  if (!live || live.busy.value || actor.value?.side !== 'ally') return new Map();
  return new Map((selectedLive.value?.targetPreviews ?? [])
    .filter(preview => targetIds.value.has(preview.targetId))
    .map(preview => [preview.targetId, { ...preview, label: targetPreviewLabel(preview) }] as const));
});
const unavailable = computed(() => isLive.value
  ? battle.value.fighters.filter(f => selectedLive.value?.unavailableTargetIds.includes(f.id))
  : selected.value === 'strike'
  ? battle.value.fighters.filter(f => f.side === 'enemy' && f.hp > 0 && !targetIds.value.has(f.id)) : []);
const unavailableIds = computed(() => unavailable.value.map(f => f.id));
const advances = computed(() => isLive.value ? undefined : enemyAdvanceRank(battle.value, enemy.value));
function targetOnStage(id: string) {
  if (!targetIds.value.has(id)) return;
  if (isLive.value && selectedLive.value) void liveAct(selectedLive.value, id);
  else if (selected.value) act(selected.value, id);
}
function targetStyle(id: string) {
  const point = points.value[id];
  if (!point) return {};
  return { left: `${point.x}%`, top: `${point.y}%`,
    height: `${point.feet - point.y}%`, width: `${point.width ?? 8}%` };
}
function toggleMotion() {
  motionOverride.value = !motionEnabled.value;
  if (!motionEnabled.value) effect.value = undefined;
  if (isLive.value) {
    try { window.localStorage.setItem(motionKey, motionEnabled.value ? 'on' : 'off'); } catch { /* current encounter only */ }
  }
}
const defaultTarget = computed(() => {
  if (isLive.value) return availableTargets.value[0]?.id ?? null;
  const id = selected.value === 'cover' ? intentFor(battle.value, primaryEnemy.value)?.target : primaryEnemy.value?.id;
  return availableTargets.value.find(f => f.id === id)?.id ?? availableTargets.value[0]?.id ?? null;
});
const enemy = computed(() => {
  const candidate = hovered.value ?? defaultTarget.value;
  if (selected.value === 'strike' || selected.value === 'interrupt') {
    return availableTargets.value.find(f => f.id === candidate) ?? primaryEnemy.value;
  }
  if (selected.value === 'cover' && candidate) {
    return battle.value.fighters.find(f => f.side === 'enemy' && intentFor(battle.value, f)?.target === candidate) ?? primaryEnemy.value;
  }
  return primaryEnemy.value;
});
const threat = computed(() => isLive.value ? null : intentFor(battle.value, enemy.value));
const preview = computed(() => isLive.value ? null : previewThreat(battle.value, selected.value, hovered.value ?? defaultTarget.value, enemy.value));
const threatName = computed(() => battle.value.fighters.find(f => f.id === threat.value?.target)?.name);
const threatPath = computed(() => {
  if (announcement.value?.phase === 'impact') return null;
  const source = announcement.value?.actorId ?? enemy.value?.id;
  const target = announcement.value?.targetId ?? threat.value?.target;
  const from = source && points.value[source];
  const to = target && points.value[target];
  if (!from || !to) return null;
  const x = (from.x + to.x) / 2;
  const baseline = Math.min(from.y, to.y) - 13;
  return `M ${from.x-2} ${from.y+8} C ${x+4} ${baseline}, ${x-4} ${baseline}, ${to.x+2} ${to.y+5}`;
});
const order = computed(() => [
  ...battle.value.fighters.slice(battle.value.cursor), ...battle.value.fighters.slice(0, battle.value.cursor),
].filter(f => f.hp > 0));
const icons: Record<string, string> = { pilgrim: '✦', guardian: '◈', scribe: '✧', wayfinder: '✥', watcher: '❖', clay: '⬡', mask: '◉' };
let scene: ReturnType<typeof createSideBattleScene> | undefined;
let alive = true;

function select(action: BattleAction, keyboard = false) {
  selected.value = action;
  hovered.value = null;
  if (keyboard) void nextTick(() => targetBar.value?.querySelector<HTMLButtonElement>('[data-primary]')?.focus());
}
function focusAction() {
  void nextTick(() => actionBar.value?.querySelector<HTMLButtonElement>('button:not(:disabled)')?.focus());
}
function act(action: BattleAction, target?: string) {
  const next = playAction(battle.value, action, target);
  if (next === battle.value) return;
  if (motionEnabled.value && next.last && next.last.action !== 'pass' && next.last.action !== 'move') {
    const targetId = next.last.target;
    const before = battle.value.fighters.find(f => f.id === targetId)?.hp ?? 0;
    const after = next.fighters.find(f => f.id === targetId)?.hp ?? 0;
    effect.value = { id: ++effectId, actor: next.last.actor, target: targetId, kind: action, damage: before - after };
  } else effect.value = undefined;
  resetHints();
  prototypeBattle.value = next;
  selected.value = hovered.value = null;
  focusAction();
}
function chooseLive(command: LiveCommand) {
  if (!live || command.disabled || live.busy.value) return;
  if (command.key === 'move' || command.needsTarget) {
    liveKey.value = command.key;
    hovered.value = null;
    void nextTick(() => targetBar.value?.querySelector<HTMLButtonElement>('[data-primary]')?.focus());
  } else void liveAct(command);
}
async function liveAct(command: LiveCommand, target?: string) {
  if (!live || command.disabled || live.busy.value) return;
  let confirmSacrifice = false;
  if (command.requiresVitalityConfirmation) {
    confirmSacrifice = window.confirm(`Mana insuffisante. Cette action coûte ${command.vitalitySacrifice ?? 'de la'} PV. Continuer ?`);
    if (!confirmSacrifice) return;
  }
  await live.apply(command.key, target, confirmSacrifice);
  if (!live.error.value) {
    liveKey.value = hovered.value = null;
    showItems.value = false;
    resetHints();
    focusAction();
  }
}
function finish() {
  const terminal = live?.terminal.value;
  if (!terminal) return;
  emit('finished', terminal);
}
function retry() {
  effect.value = undefined;
  prototypeBattle.value = createHallBattle();
  selected.value = hovered.value = null;
  focusAction();
}
function exit() {
  dialog.value?.close();
  emit('close');
}
function cancel() {
  if (isLive.value) {
    if (live?.busy.value || !liveKey.value) return;
    liveKey.value = hovered.value = null;
  } else {
    if (!selected.value) { exit(); return; }
    selected.value = hovered.value = null;
  }
  focusAction();
}
function cancelDialog() {
  if (hint.value) { hintDismissed.value = true; return; }
  cancel();
}
function keyboard(event: KeyboardEvent) {
  if (event.target instanceof HTMLSelectElement) return;
  if (event.repeat || event.ctrlKey || event.altKey || event.metaKey || actor.value?.side !== 'ally') return;
  if (isLive.value) {
    if (event.key === '3' || event.key === '4') {
      const command = live?.commands.value.find(option => option.key === (event.key === '3' ? 'pass' : 'move'));
      if (command) { event.preventDefault(); chooseLive(command); }
    }
    return;
  }
  if (event.key === '1') select('strike', true);
  else if (event.key === '2' && actor.value.talent) select(actor.value.talent, true);
  else if (event.key === '3') act('pass');
  else if (event.key === '4') select('move', true);
  else return;
  event.preventDefault();
}
function releaseScene() {
  scene?.dispose();
  scene = undefined;
  hasScene.value = false;
}

watch([battle, motionEnabled], ([state, motion], _previous, onCleanup) => {
  if (!isLive.value && currentActor(state)?.side === 'enemy') {
    const move = chooseEnemyMove(state);
    if (!move) return;
    const scans = motion && move.options.length > 1;
    enemyCursor.value = scans ? (move.index + 1) % move.options.length : move.index;
    enemyLocked.value = !scans;
    const scanIntervalMs = 500;
    const confirmedReadMs = 900;
    const timers = scans ? [
      window.setTimeout(() => { enemyCursor.value = (move.index + 2) % move.options.length; }, scanIntervalMs),
      window.setTimeout(() => { enemyCursor.value = move.index; enemyLocked.value = true; }, 2 * scanIntervalMs),
    ] : [];
    timers.push(window.setTimeout(() => act('enemy'), confirmedReadMs + (scans ? 2 * scanIntervalMs : 0)));
    onCleanup(() => timers.forEach(timer => window.clearTimeout(timer)));
  }
  try { scene?.update(state, motion); } catch { releaseScene(); }
});
watch(unavailableIds, ids => {
  try { scene?.setUnavailable(ids); } catch { releaseScene(); }
});
onMounted(async () => {
  dialog.value?.showModal();
  const host = stage.value;
  if (host && typeof ResizeObserver !== 'undefined') {
    observer = new ResizeObserver(() => {
      if (host.clientHeight) aspect.value = host.clientWidth / host.clientHeight;
    });
    observer.observe(host);
  }
  try {
    const { createSideBattleScene: makeScene } = await import('./scene');
    if (!alive || !stage.value) return;
    scene = makeScene(stage.value, releaseScene, position => { anchors.value = position; });
    scene.update(battle.value, motionEnabled.value);
    scene.setUnavailable(unavailableIds.value);
    hasScene.value = true;
  } catch { releaseScene(); }
});
onBeforeUnmount(() => {
  alive = false;
  observer?.disconnect();
  menuObserver?.disconnect();
  releaseScene();
});
</script>

<template>
  <dialog ref="dialog" class="side-battle" :class="{ still: !motionEnabled }"
    aria-labelledby="side-battle-title" @cancel.prevent="cancelDialog" @keydown="keyboard">
    <div class="stage" :data-renderer="hasScene ? 'three' : 'flat'">
      <div ref="stage" class="canvas" aria-hidden="true"></div>
      <svg v-if="!hasScene" class="palace-fallback" viewBox="0 0 1200 650" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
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
      <svg class="rank-lanes" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
        <line v-for="lane in lanes" :key="lane.side + lane.rank" :data-rank="lane.rank"
          :x1="lane.far.x" :y1="lane.far.y" :x2="lane.near.x" :y2="lane.near.y"
          vector-effect="non-scaling-stroke" />
      </svg>
      <span v-for="lane in lanes" :key="lane.side + lane.rank" class="lane-label" :data-rank="lane.rank"
        :style="{ left: `${lane.near.x}%`, top: `${lane.near.y}%` }" aria-hidden="true">{{ rankLabels[lane.rank] }}</span>
      <template v-if="!hasScene">
        <svg v-for="fighter in battle.fighters" :key="fighter.id" class="silhouette" :class="[fighter.id, fighter.side, { unreachable: unavailableIds.includes(fighter.id), fallen: !fighter.hp, lunging: (effect?.actor === fighter.id && ['strike', 'enemy'].includes(effect.kind))
            || (livePose?.actor === fighter.id && ['strike', 'enemy'].includes(livePose.action)),
            recoiling: effect?.target === fighter.id && effect.damage > 0,
            'live-recoiling': liveDamageTargets.includes(fighter.id),
            gesturing: (effect?.actor === fighter.id && ['cover', 'interrupt'].includes(effect.kind))
              || (livePose?.actor === fighter.id && ['cover', 'interrupt'].includes(livePose.action)) }]"
          :style="{ left: `${points[fighter.id]?.groundX}%`, top: `${points[fighter.id]?.feet}%`, width: `${points[fighter.id]?.width ?? 8}%` }"
          :viewBox="profileDesigns[fighter.figure]?.viewBox.join(' ') ?? '0 0 85 115'"
          aria-hidden="true">
          <template v-if="profileDesigns[fighter.figure]">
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
            <path v-if="fighter.id === 'guardian'" class="joint-gesture" d="m52 45 26 6-4 24-22 20-16-22-3-22Z" fill="#ad4831" stroke="#ffcd84" stroke-width="3"/>
            <path v-else class="joint-gesture" d="m53 47 23-5 5 21-23 6z" fill="#41235e" stroke="#ffe0bd" stroke-width="2.5"/>
          </template>
        </svg>
      </template>
      <svg v-if="threatPath" class="trajectory" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
        <defs>
          <marker id="constellation-arrow" viewBox="0 0 8 8" refX="7" refY="4" markerWidth="6" markerHeight="6" orient="auto-start-reverse">
            <path d="M0 0 8 4 0 8Z" fill="#ff785f"/>
          </marker>
        </defs>
        <path class="trajectory-shadow" :d="threatPath" vector-effect="non-scaling-stroke" />
        <path class="trajectory-light" :d="threatPath" marker-end="url(#constellation-arrow)" vector-effect="non-scaling-stroke" />
      </svg>
      <template v-for="fighter in battle.fighters" :key="fighter.id">
        <button v-if="points[fighter.id] && targetIds.has(fighter.id)" type="button" class="stage-target" :disabled="live?.busy.value"
          tabindex="-1" :aria-label="`Viser ${fighter.name}`" :data-stage-target="fighter.id"
          :class="{ aiming: hovered === fighter.id }" :style="targetStyle(fighter.id)"
          @pointerenter="hovered = fighter.id" @pointerleave="hovered = null"
          @click="targetOnStage(fighter.id)" />
        <span v-if="actor?.id === fighter.id && points[fighter.id]" class="turn-aura"
          :class="{ 'enemy-light': fighter.side === 'enemy' }" :style="targetStyle(fighter.id)" aria-hidden="true" />
        <span v-if="actor?.id === fighter.id && points[fighter.id]" class="turn-light"
          :class="{ 'enemy-light': fighter.side === 'enemy' }"
          :style="{ ...targetStyle(fighter.id), width: `${Math.min(points[fighter.id]?.width ?? 8, 11)}%`, height: '22px', top: `${points[fighter.id]?.feet}%` }" aria-hidden="true" />
        <div v-if="points[fighter.id]" :data-fighter-id="fighter.id" class="fighter" :class="[fighter.id, { current: actor?.id === fighter.id,
          threatened: (announcement?.targetId ?? threat?.target) === fighter.id, unreachable: unavailableIds.includes(fighter.id), gone: !fighter.hp }]"
          :style="{ left: `${points[fighter.id]?.x}%`, top: `${points[fighter.id]?.y}%` }">
          <span v-if="hovered === fighter.id && targetPreviews.has(fighter.id)" class="target-glance"
            :data-effectiveness="targetPreviews.get(fighter.id)?.effectiveness" aria-hidden="true">
            {{ targetPreviews.get(fighter.id)?.label }}
          </span>
          <strong>{{ fighter.name }}</strong>
          <span class="rank-tag" :data-rank="fighter.rank">{{ rankLabels[fighter.rank] }}</span>
          <span class="fighter-life"><meter :aria-label="`Vitalité : ${fighter.name}`" :value="fighter.hp" :max="fighter.maxHp" />
            {{ fighter.hp ? `${fighter.hp} PV` : 'K.O.' }}</span>
          <span v-if="isLive && fighter.hp && (fighter.guard || fighter.mana != null)" class="fighter-resources">
            <template v-if="fighter.guard">{{ fighter.guard }} garde · </template><template v-if="fighter.mana != null">{{ fighter.mana }}/{{ fighter.maxMana }} mana</template>
          </span>
        </div>
        <span v-if="fighter.hp && points[fighter.id] && (threat?.target === fighter.id || actor?.id === fighter.id)"
          class="ground-ring" :class="{ warning: threat?.target === fighter.id, protected: preview?.protected && threat?.target === fighter.id }"
          :style="{ left: `${points[fighter.id]?.groundX}%`, top: `${points[fighter.id]?.feet}%` }" aria-hidden="true">
          <span v-if="preview?.protected && threat?.target === fighter.id">⬡</span>
        </span>
      </template>
      <template v-if="live?.impactFeedback.value">
        <div v-for="impact in live.impactFeedback.value.targets" :key="`${live.impactFeedback.value.id}-${impact.targetId}`"
          v-show="points[impact.targetId]" class="live-impact" :data-impact-target="impact.targetId"
          :data-impact-actor="live.impactFeedback.value.actorId"
          :style="{ left: `${points[impact.targetId]?.x}%`, top: `${((points[impact.targetId]?.y ?? 0) + (points[impact.targetId]?.feet ?? 0)) / 2}%` }"
          aria-hidden="true">
          <span class="impact-source">{{ live.impactFeedback.value.label }}</span>
          <b v-for="label in impact.labels" :key="label.kind + label.text" :class="label.kind">{{ label.text }}</b>
        </div>
      </template>
      <div v-if="effect && points[effect.target]" :key="effect.id" class="impact" :class="effect.kind"
        :style="{ animationDuration: `${actionDuration}ms`, left: `${points[effect.target]?.x}%`, top: `${((points[effect.target]?.y ?? 0) + (points[effect.target]?.feet ?? 0)) / 2}%` }"
        aria-hidden="true" @animationend="effect = undefined">
        <b>{{ effect.damage ? `${effect.damage > 0 ? '−' : '+'}${Math.abs(effect.damage)}` : effect.kind === 'cover' ? '⬡' : '✦' }}</b>
      </div>
    </div>

    <header class="top">
      <div class="title"><p>INFINITE WAY · {{ isLive ? 'COMBAT' : 'PROTOTYPE' }}</p><h2 id="side-battle-title">{{ roomName || 'Les Gardiens du Hall' }}</h2></div>
      <div class="order" aria-label="Ordre des tours">
        <strong>Round {{ battle.round }}</strong>
        <span v-for="fighter in order" :key="fighter.id" :class="[fighter.id, { active: actor?.id === fighter.id }]"
          :aria-current="actor?.id === fighter.id ? 'step' : undefined"><b aria-hidden="true">{{ icons[fighter.id] ?? (fighter.side === 'ally' ? '✦' : '❖') }}</b>{{ fighter.name }}</span>
      </div>
      <div class="top-controls">
        <slot v-if="isLive" name="session" /><button v-else type="button" class="return" autofocus @click="exit"><span aria-hidden="true">‹</span> <span>{{ returnLabel }}</span></button>
        <button type="button" :aria-pressed="motionEnabled" @click="toggleMotion">Animations : {{ motionEnabled ? 'oui' : 'non' }}</button>
      </div>
    </header>

    <section v-if="actor" :key="actor.id" ref="actionBar" class="turn-menu actions"
      :class="{ 'enemy-turn': actor.side === 'enemy', 'menu-left': menuPosition?.align === 'left' }" :style="menuStyle" aria-label="Actions du combat">
      <div class="turn-heading">
        <b aria-hidden="true">{{ icons[actor.id] ?? (actor.side === 'ally' ? '✦' : '❖') }}</b>
        <div><small>{{ actor.side === 'enemy' ? 'Tour ennemi' : 'À toi de jouer' }}</small><strong>{{ actor.name }}</strong></div>
      </div>
      <template v-if="live && actor.side === 'ally'">
        <div class="turn-buttons live-options" aria-label="Actions disponibles">
          <div v-for="command in visibleLiveCommands" :key="command.key" class="command-row"
            @pointerenter="describeWithPointer(command.key)" @pointerleave="describeWithPointer(null)">
            <button type="button" :disabled="command.disabled || live.busy.value"
              :aria-expanded="command.needsTarget || command.key === 'move' ? liveKey === command.key : undefined"
              :title="command.description" @click="chooseLive(command)">
              {{ command.label }} <small v-if="command.quantity">×{{ command.quantity }}</small>
              <small v-if="command.manaCost">{{ command.manaCost }} M</small>
              <small v-if="command.chargeCost">{{ command.chargeCost }} C</small>
            </button>
          </div>
          <button v-if="liveItems.length" type="button" :aria-pressed="showItems" :disabled="live.busy.value"
            @click="showItems = !showItems; liveKey = null">{{ showItems ? '‹ Actions' : 'Objets ›' }}</button>
        </div>
        <p v-if="selectedLive" class="action-description">{{ selectedLive.description }}</p>
        <div v-if="liveKey === 'move'" ref="targetBar" class="targets rank-menu" aria-label="Choisir un rang">
          <small>Déplacement · utilise l’action du tour</small>
          <button v-for="rank in combatRanks" :key="rank" type="button" :disabled="actor.rank === rank || live.busy.value"
            :data-primary="rank === combatRanks.find(candidate => candidate !== actor?.rank) ? '' : undefined"
            @click="selectedLive && liveAct(selectedLive, rank)">{{ rankLabels[rank] }}<span v-if="actor.rank === rank"> · actuel</span></button>
          <button type="button" class="cancel-target" @click="cancel">Annuler <kbd aria-hidden="true">Échap</kbd></button>
        </div>
        <div v-else-if="selectedLive?.needsTarget" ref="targetBar" class="targets live-targets" aria-label="Choisir une cible">
          <small>Sur la scène ou ici</small>
          <button v-for="target in availableTargets" :key="target.id" type="button" :disabled="live.busy.value"
            :data-primary="target.id === defaultTarget ? '' : undefined"
            @pointerenter="hovered = target.id" @pointerleave="hovered = null"
            @focus="hovered = target.id" @blur="hovered = null" @click="targetOnStage(target.id)">
            Cibler : {{ target.name }}
            <small v-if="targetPreviews.has(target.id)" class="target-estimate" :data-effectiveness="targetPreviews.get(target.id)?.effectiveness">
              {{ targetPreviews.get(target.id)?.label }}
            </small>
          </button>
          <small v-if="!availableTargets.length" class="range-note">Aucune cible disponible.</small>
          <small v-for="target in unavailable" :key="target.id" class="range-note">{{ target.name }} · hors de portée</small>
          <button type="button" class="cancel-target" @click="cancel">Annuler <kbd aria-hidden="true">Échap</kbd></button>
        </div>
      </template>
      <div v-else-if="isLive && announcement" class="enemy-live-menu" :data-phase="announcement.phase">
        <p class="enemy-category" :class="{ 'category-active': announcement.phase === 'menu' }">
          <span aria-hidden="true">›</span> {{ announcement.category }}
        </p>
        <ul v-if="announcement.options.length && announcement.phase !== 'menu'" class="enemy-options" :aria-label="`Options : ${actor.name}`">
          <li v-for="(option, index) in announcement.options" :key="option"
            :class="{ scanning: announcement.phase === 'browse' && announcement.cursor === index,
              locked: announcement.phase !== 'browse' && announcement.cursor === index }"
            :aria-current="announcement.cursor === index ? 'true' : undefined">
            <span v-if="announcement.cursor === index" aria-hidden="true">{{ announcement.phase === 'browse' ? '›' : '✓' }}</span>{{ option }}
          </li>
        </ul>
        <div class="enemy-choice" aria-live="polite">
          <template v-if="announcement.phase === 'menu'">{{ actor.name }} ouvre son menu…</template>
          <template v-else-if="announcement.phase === 'browse'">Choix du sort…</template>
          <template v-else>
            <template v-if="announcement.phase === 'cast'">{{ actor.name }} {{ announcement.options.length ? 'lance' : 'exécute' }} : {{ announcement.label }}</template>
            <template v-else-if="announcement.phase === 'impact'">Impact : {{ announcement.label }}</template>
            <template v-else>{{ announcement.options.length ? 'Sort choisi : ' : '' }}{{ announcement.label }}</template>
            <template v-if="announcement.targetId && announcement.targetId !== actor.id"> · Cible : {{ battle.fighters.find(f => f.id === announcement?.targetId)?.name }}</template>
          </template>
        </div>
      </div>
      <template v-else-if="actor.side === 'ally'">
        <div class="turn-buttons">
          <div v-for="command in commands" :key="command" class="command-row"
            @pointerenter="describeWithPointer(command)" @pointerleave="describeWithPointer(null)">
            <button type="button" :class="command" :aria-keyshortcuts="commandLabels[command][1]"
              :aria-pressed="command !== 'pass' ? selected === command : undefined"
              :aria-expanded="command !== 'pass' ? selected === command : undefined"
              :aria-describedby="`${hintId}-${command}`"
              @focus="describeWithKeyboard(command, $event)" @blur="keyboardHint = null"
              @click="command === 'pass' ? act(command) : select(command)">
              <kbd aria-hidden="true">{{ commandLabels[command][1] }}</kbd> {{ commandLabels[command][0] }}
              <span v-if="command !== 'pass'" aria-hidden="true">›</span>
            </button>
            <div v-show="hint === command" :id="`${hintId}-${command}`" class="command-tip" role="tooltip">
              {{ commandDescriptions[command] }}
            </div>
          </div>
        </div>
        <div v-if="selected === 'move'" ref="targetBar" class="targets rank-menu" aria-label="Choisir un rang">
          <small>Déplacement · utilise l’action du tour</small>
          <button v-for="rank in combatRanks" :key="rank" type="button" :disabled="actor.rank === rank"
            :data-primary="rank === combatRanks.find(candidate => candidate !== actor?.rank) ? '' : undefined"
            @click="act('move', rank)">{{ rankLabels[rank] }}<span v-if="actor.rank === rank"> · actuel</span></button>
          <button type="button" class="cancel-target" @click="cancel">Annuler <kbd aria-hidden="true">Échap</kbd></button>
        </div>
        <div v-else-if="selected" ref="targetBar" class="targets" aria-label="Choisir une cible">
          <small>Sur la scène ou ici</small>
          <button v-for="target in availableTargets" :key="target.id" type="button"
            :data-primary="target.id === defaultTarget ? '' : undefined"
            @focus="hovered = target.id" @blur="hovered = null"
            @pointermove="hovered = target.id" @pointerleave="hovered = null" @click="act(selected!, target.id)">
            Cibler : {{ target.name }}
          </button>
          <small v-for="target in unavailable" :key="target.id" class="range-note">
            {{ target.name }} · hors de portée
          </small>
          <button type="button" class="cancel-target" @click="cancel">Annuler <kbd aria-hidden="true">Échap</kbd></button>
        </div>
      </template>
      <template v-else-if="enemyMove">
        <ul class="enemy-options" :aria-label="`Options : ${actor.name}`">
          <li v-for="(option, index) in enemyMove.options" :key="option.label"
            :class="{ scanning: enemyCursor === index, locked: enemyLocked && enemyMove.index === index }"
            :aria-current="enemyLocked && enemyMove.index === index ? 'true' : undefined">
            <span aria-hidden="true">{{ option.glyph }}</span>{{ option.label }}
          </li>
        </ul>
        <div class="enemy-choice" aria-live="polite">
          <template v-if="enemyLocked">◈ {{ enemyMove.label }}<template v-if="enemyMove.targetId"> · {{ threatName }}</template></template>
          <template v-else>{{ actor.name }} jauge le groupe…</template>
        </div>
      </template>
    </section>
    <section class="hud" aria-label="Journal et menace">
      <div class="commands">
        <section v-if="!actor" ref="actionBar" class="actions">
          <strong class="result" role="status">{{ live?.terminal.value === 'Escaped' ? 'Fuite réussie' : battle.outcome === 'victory' ? 'Victoire' : battle.outcome === 'defeat' ? 'Défaite' : 'Combat en cours' }}</strong>
          <button v-if="live?.terminal.value" type="button" @click="finish">Continuer</button>
          <button v-else-if="!isLive" type="button" @click="retry">Rejouer le test</button>
        </section>
        <p v-if="live?.error.value" class="log" role="alert">{{ live.error.value }}</p>
        <p class="log" aria-live="polite">{{ battle.last?.message ?? 'Choisis une action, puis clique sur un personnage ou sur son bouton.' }}</p>
      </div>
      <div v-if="preview" class="intent" :class="{ protected: preview.protected, weakened: preview.weakened }" aria-live="polite">
        <span>{{ preview.weakened ? 'ÉLAN BRISÉ' : 'ATTAQUE ANNONCÉE' }} · {{ enemy?.name }} → {{ threatName }}</span>
        <strong><template v-if="preview.raw !== preview.damage">{{ preview.raw }} → </template>{{ preview.damage }} <small>dégâts</small></strong>
      </div>
      <div v-else-if="advances" class="intent advance" aria-live="polite">
        <span>{{ enemy?.name }} · HORS DE PORTÉE</span>
        <strong>Avance <small>vers {{ rankLabels[advances] }}</small></strong>
      </div>
    </section>
    <footer>{{ isLive ? 'Combat de profil · Avant / Milieu / Arrière' : 'Combat de test · Sans progression ni récompense' }}</footer>
  </dialog>
</template>

<style scoped>
.side-battle:not([open]) { display:none }
.side-battle {
  --ink:#061f30; --pale:#ffedd5; --cyan:#5de9dc; --coral:#ff806b; --gold:#ffe098;
  box-sizing:border-box; position:fixed; margin:0; inset:0; isolation:isolate;
  width:100vw; max-width:none; height:100dvh; max-height:none; border:0; padding:0;
  overflow:auto; color:var(--pale); color-scheme:dark; background:#07485b; font:14px/1.35 system-ui;
}
.stage { position:absolute; inset:0; overflow:hidden; background:radial-gradient(ellipse at 63% 31%,#99eed2 0,#32b8b2 32%,#0a6a83 70%,#1b4e74) }
.stage::after { content:""; position:absolute; inset:0; pointer-events:none; z-index:1;
  background:linear-gradient(180deg,#071d30b0 0,transparent 23% 70%,#09243ba0 87%,#071c2a 100%) }
.canvas,.palace-fallback,.trajectory { position:absolute; inset:0; width:100%; height:100% }
.canvas :deep(canvas) { width:100%; height:100%; display:block }
.top,.hud,footer { position:absolute; z-index:3; left:clamp(16px,4vw,70px); right:clamp(16px,4vw,70px) }
.top { top:clamp(16px,4vh,46px); display:grid; grid-template-columns:minmax(210px,1fr) minmax(0,510px) minmax(115px,1fr); align-items:start; gap:16px }
.title p { margin:0 0 5px; font-size:11px; color:var(--gold); font-weight:800; letter-spacing:.19em }
.title h2 { margin:0; font:700 clamp(22px,2.7vw,37px)/1.04 system-ui; letter-spacing:-.05em; text-shadow:0 2px 6px var(--ink) }
.order { display:flex; flex-wrap:wrap; align-items:center; justify-content:center; gap:6px; max-width:100%; justify-self:center; color:#fff9e9;
  padding:6px 9px; border:1px solid #6bd8c979; border-radius:9px; background:#09293be8 }
.order strong { margin-right:4px; color:var(--gold) }
.order span { padding:3px 6px; white-space:nowrap; font-size:12px; border:1px solid #c1e6e34d; border-radius:6px }
.order span.active { background:var(--cyan); color:var(--ink); border-color:var(--cyan); font-weight:850 }
.order b { margin-right:4px; color:var(--gold) }
.order .active b { color:#16645f }
button { border:1px solid #a8ded6a8; border-radius:7px; padding:7px 11px; background:#0b3145; color:#fff7e7;
  font:750 13px/1.2 system-ui; cursor:pointer }
button:hover,button[aria-pressed=true],button:focus-visible { background:#165369; border-color:#fff8df }
button:focus-visible { outline:2px solid #fff4bc; outline-offset:3px }
.top-controls { justify-self:end; display:flex; flex-wrap:wrap; justify-content:end; gap:5px }
.return { white-space:nowrap }
.return span { margin-left:3px }
.rank-lanes { position:absolute; inset:0; width:100%; height:100%; pointer-events:none }
.rank-lanes line { stroke:var(--rank-tint); stroke-width:2; stroke-dasharray:3 5; opacity:.72 }
.rank-lanes,.lane-label { --rank-tint:#b5eee7 }
.rank-lanes [data-rank="front"],.lane-label[data-rank="front"] { --rank-tint:#ffe19b }
.rank-lanes [data-rank="back"],.lane-label[data-rank="back"] { --rank-tint:#e1c0ff }
.lane-label { position:absolute; transform:translateX(-50%); margin-top:5px; pointer-events:none;
  padding:2px 6px; border-radius:4px; background:#09293be8; color:var(--rank-tint);
  font-size:clamp(8px,1vw,11px); font-weight:800; letter-spacing:.06em; text-transform:uppercase }
.trajectory { z-index:2; pointer-events:none; overflow:visible }
.trajectory-shadow,.trajectory-light { fill:none; stroke-linecap:round }
.trajectory-shadow { stroke:#3a2545; stroke-width:5.7 }
.trajectory-light { stroke:var(--coral); stroke-width:2.6; stroke-dasharray:6 6; animation:trace 1.6s linear infinite }
@keyframes trace { to { stroke-dashoffset:-24 } }
.fighter { pointer-events:none; position:absolute; z-index:2; transform:translate(-50%,-100%); background:#09263be8; text-align:center;
  display:grid; gap:3px; box-sizing:border-box; min-width:90px; max-width:clamp(124px,12vw,166px);
  border:1px solid #acf3d0a6; box-shadow:0 3px 10px #071b2f80; border-radius:7px; padding:6px 10px;
  font-size:12px; line-height:1.2 }
.fighter strong { overflow-wrap:anywhere; font-weight:750 }
.rank-tag { display:block; font-size:9px; font-weight:800; letter-spacing:.08em;
  text-transform:uppercase; color:#b8dfdc; line-height:1.2 }
.fighter-resources { font-size:10px; line-height:1.2; color:#b8dfdc }
.rank-tag[data-rank="front"] { color:#ffe19b }
.rank-tag[data-rank="back"] { color:#e1c0ff }
.fighter.unreachable { border-color:#adb2b4; background:#262e36ed; color:#e3e7e8 }
.fighter.unreachable :is(.rank-tag,.fighter-resources) { color:#c7ccd0 }
.silhouette.unreachable { filter:grayscale(1) }
.targets .range-note { color:#d5c9c4; letter-spacing:0; text-transform:none; font-size:10px }
.rank-menu button:disabled { opacity:.62; cursor:default }
.intent.advance strong { font-size:clamp(17px,2.4vw,25px) }
.fighter.current { border-color:var(--cyan); box-shadow:0 0 16px #75ffde82 }
.fighter.threatened { border-color:var(--coral) }
.fighter.gone { color:#ded9df; border-color:#85838a; opacity:.83 }
.fighter-life { display:flex; align-items:center; gap:7px; font-variant-numeric:tabular-nums; white-space:nowrap }
.fighter meter { flex:1; min-width:32px; width:0; height:9px; accent-color:var(--cyan) }
.ground-ring { position:absolute; width:clamp(35px,8vw,95px); height:19px; transform:translate(-50%,-50%); z-index:2; pointer-events:none;
  border:2px solid var(--cyan); border-radius:50%; box-shadow:0 0 14px #76ffeea9 }
.ground-ring.warning { border-color:var(--coral); box-shadow:0 0 15px #fd6f6287 }
.ground-ring.protected { border-color:var(--gold); box-shadow:0 0 17px #ffe0a6 }
.ground-ring span { position:absolute; bottom:14px; right:-8px; padding:0 6px; background:#153f55; color:var(--gold);
  border:1px solid var(--gold); border-radius:7px; font-size:22px; line-height:1 }
.silhouette { position:absolute; transform:translate(-50%,-100%); color:#eda137; z-index:1; pointer-events:none; overflow:visible; --direction:1 }
.silhouette.guardian { color:#df7256 }.silhouette.scribe { color:#b275de }.silhouette.enemy { --direction:-1 }
.silhouette.fallen { rotate:-35deg; opacity:.38 }
.silhouette :is(.joint-cloth,.joint-gesture,.joint-front,.joint-rear) { transform-box:fill-box; transform-origin:30% 14% }
.silhouette.watcher .joint-gesture { transform-origin:90% 5% }
.side-battle:not(.still) .silhouette:not(.fallen) .joint-cloth { animation: cloth-sway 2.8s ease-in-out infinite }
.side-battle:not(.still) .silhouette:not(.fallen) .joint-gesture { animation: joint-sway 2.4s ease-in-out infinite }
.side-battle:not(.still) .silhouette.guardian:not(.fallen) .joint-gesture { animation-duration:3.15s }
.side-battle:not(.still) .silhouette.scribe:not(.fallen) .joint-gesture { animation-duration:2.85s }
.side-battle:not(.still) .silhouette.watcher:not(.fallen) .joint-gesture { animation-duration:3.7s }
.side-battle:not(.still) .silhouette:not(.fallen):is(.lunging,.gesturing) .joint-gesture { animation: swing 480ms ease-in-out both }
.side-battle:not(.still) .silhouette.lunging .joint-front { animation:step-leg 480ms ease-in-out both }
.side-battle:not(.still) .silhouette.lunging .joint-rear { animation:step-leg 480ms ease-in-out reverse both }
.side-battle:not(.still) .silhouette.lunging { animation:lunge 480ms ease-in-out both }
.side-battle:not(.still) .silhouette.recoiling { animation:recoil 480ms ease-out both }
@keyframes cloth-sway { 0%,100% { rotate:-2.7deg } 50% { rotate:2.7deg } }
.side-battle:not(.still) .silhouette.live-recoiling:not(.lunging) { animation:live-recoil 210ms ease-out both }
@keyframes live-recoil { 0% { translate:calc(var(--direction)*-11px) 0 } 100% { translate:0 0 } }
@keyframes joint-sway { 0%,100% { rotate:-3.5deg } 50% { rotate:3.5deg } }
@keyframes swing { 0%,100% { rotate:0deg } 20% { rotate:calc(var(--direction)*13deg) } 49%,59% { rotate:calc(var(--direction)*-26deg) } }
@keyframes step-leg { 0%,100% { rotate:0deg } 26% { rotate:-12deg } 71% { rotate:10deg } }
@keyframes lunge { 0%,100% { translate:0 0 } 18% { translate:calc(var(--direction)*-7px) 0 } 50%,62% { translate:calc(var(--direction)*43px) 0 } }
@keyframes recoil { 0%,46%,100% { translate:0 0 } 62% { translate:calc(var(--direction)*-11px) 0 } }
.stage-target { position:absolute; z-index:2; transform:translateX(-50%); background:transparent; border:1px solid transparent;
  cursor:crosshair; min-width:28px; min-height:32px; border-radius:22%; padding:0 }
.stage-target:hover,.stage-target.aiming,.stage-target:focus-visible { background:#7be4d72a; border-color:var(--cyan);
  box-shadow:0 0 16px #75ffde82 }
.impact { pointer-events:none; z-index:2; position:absolute; transform:translate(-50%,-50%); animation:impact-rise ease-out both;
  display:grid; place-items:center; width:60px; height:60px; border-radius:50%; color:#fff0cc;
  background:radial-gradient(circle,#fff6c442,transparent 71%); font-size:clamp(20px,3vw,34px); text-shadow:0 2px 6px #051423 }
.impact.cover { border:2px solid #6cffdf; box-shadow:0 0 18px #65ffde; color:#98ffea }
.impact.interrupt { color:#f6cbff; box-shadow:0 0 23px #d077ff; border:2px solid #d88df8 }
.live-impact { position:absolute; z-index:4; pointer-events:none; transform:translate(-50%,-50%);
  display:grid; gap:3px; justify-items:center; white-space:nowrap; font:850 clamp(13px,1.8vw,22px)/1.12 system-ui;
  font-variant-numeric:tabular-nums; color:#fff1b8; }
.live-impact b { border-radius:999px; background:#0a1a29ed; border:1px solid currentColor; padding:2px 6px; }
.impact-source { color:#e0fff8; background:#0a1a29ed; border-radius:4px; padding:2px 6px; font-size:10px }
.live-impact .status { color:#c6fff0 }
.live-impact .damage { color:#ffd0c8 }
.live-impact .heal { color:#9cf4c5 }
.live-impact :is(.miss,.immune) { color:#e4dcff }
.side-battle:not(.still) .live-impact { animation:live-impact-rise 620ms ease-out both }
@keyframes live-impact-rise { from { translate:0 6px; scale:.9 } to { translate:0 -7px; scale:1 } }
@keyframes impact-rise { 0%,46% { opacity:0; translate:0 8px; scale:.76 } 56% { opacity:1 } 100% { opacity:0; translate:0 -26px; scale:1.28 } }
.hud { bottom:clamp(28px,5.2vh,52px); display:flex; align-items:end; justify-content:space-between; gap:20px; flex-wrap:wrap }
.commands { min-width:min(100%,390px); max-width:76%; padding:10px 12px; color:#fff5e3; background:#0b2d42ed;
  border:1px solid #74d7ce80; border-left:3px solid var(--cyan); border-radius:8px }
.actions>strong { display:block; margin-bottom:5px; color:var(--gold); font-weight:850 }
.log { margin:0; color:#cdeddf; font-size:12px }.actions .result { font-size:20px; color:#ffeb99 }
.commands:has(.result) .log { margin-top:5px }
.turn-menu {
  --frame:#70d9cb; --surface:#071f32f5; --menu-width:clamp(154px,16vw,204px);
  position:absolute; z-index:4; box-sizing:border-box; width:var(--menu-width);
  left:clamp(12px,calc(var(--actor-x,50%) + 25px),calc(100% - var(--menu-width) - 12px));
  top:clamp(110px,var(--actor-y,42%),calc(100% - 190px));
  color:#fff6e3; background:var(--surface); padding:7px; border:1px solid #639fa3;
  border-top:2px solid var(--frame); border-radius:2px 10px 5px 5px; box-shadow:0 10px 28px #071522a6;
}
.turn-menu::before {
  content:""; position:absolute; height:1px; width:9px; left:-9px; top:var(--link-y,24px);
  background:var(--frame); box-shadow:0 0 7px var(--frame); opacity:.8; pointer-events:none;
}
.turn-menu.menu-left::before { left:auto; right:-9px }
.turn-menu.enemy-turn {
  --frame:var(--coral); --surface:#201a30f5; border-color:#af766f; border-top-color:var(--frame);
}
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
.live-options { max-height:clamp(110px,22vh,210px); overflow:auto; padding:2px }
.live-targets { max-height:clamp(105px,25vh,220px); overflow:auto; padding-inline:2px }
.targets .target-estimate {
  margin-top:3px; text-transform:none; letter-spacing:0; color:#b5eee7; font:650 11px/1.3 system-ui;
}
.target-glance {
  position:absolute; left:50%; bottom:calc(100% + 4px); transform:translateX(-50%);
  color:#b5eee7; background:#102a3a; border:1px solid currentColor; border-radius:6px; padding:4px 8px;
  white-space:nowrap; font:750 11px/1.3 system-ui; box-shadow:0 4px 12px #091a29b3;
}
:is(.target-glance,.targets .target-estimate)[data-effectiveness="Weak"] { color:#ffe09a }
:is(.target-glance,.targets .target-estimate)[data-effectiveness="Resistant"] { color:#b9cbf4 }
:is(.target-glance,.targets .target-estimate)[data-effectiveness="Immune"] { color:#ecd3fb }
.command-row { position:relative }
.command-row>button { width:100% }
.command-tip {
  box-sizing:border-box; position:absolute; z-index:5; left:calc(100% + 10px); top:50%;
  transform:translateY(-50%); width:clamp(148px,18vw,220px); padding:7px 9px;
  pointer-events:auto; background:#0a2335; color:#fff5df; border:1px solid #78c4ba;
  border-left:2px solid var(--cyan); border-radius:4px; box-shadow:0 6px 16px #071522a6; font:500 12px/1.35 system-ui;
}
.command-tip::before { content:""; position:absolute; top:0; bottom:0; width:12px; right:100% }
.turn-buttons button { position:relative; padding-right:19px; background:#103548; border-color:#7bbebb68 }
.turn-buttons button:hover,.turn-buttons button[aria-expanded=true] { border-color:#ffe4a4; background:#22505c }
.turn-buttons button span { position:absolute; right:6px; color:var(--gold) }
.turn-buttons .strike kbd { color:#ffae97 }.turn-buttons .cover kbd { color:#91ffe8 }.turn-buttons .interrupt kbd { color:#dfbaff }
.targets { margin-top:7px; border-top:1px solid #83c6bf75; padding-top:6px }
.targets [data-primary] { border-color:var(--gold) }
.targets .cancel-target { border-color:transparent; color:#bdd9dc; background:transparent }
.targets .cancel-target kbd { margin-left:3px }
kbd { font:700 10px/1 system-ui; display:inline-block; padding:2px 4px; border:1px solid #fae7c977; border-radius:3px; margin-right:4px }
.enemy-options { margin:0; padding:0; list-style:none }
.enemy-category { margin:0 0 5px; border-bottom:1px solid #d9906b8c; color:#ffe0b6; padding:4px 5px;
  font-size:11px; font-weight:800; letter-spacing:.06em; text-transform:uppercase }
.enemy-category.category-active { color:#291a21; background:#ffd39e; border-radius:4px }
.enemy-live-menu .enemy-options { margin-left:6px }
.enemy-options li { border:1px solid #89778165; color:#ebd1c9; font-size:12px; box-sizing:border-box }
.enemy-options li>span { margin-right:6px; opacity:.8 }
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
@media(prefers-reduced-motion:reduce) { .side-battle .turn-light,.side-battle .turn-aura,.side-battle .turn-menu,.side-battle .targets,.side-battle .live-impact { animation:none } }
.intent { background:#0b293dfa; border:1px solid var(--coral); border-right:4px solid var(--coral);
  border-radius:8px; padding:8px 13px; min-width:170px; color:#ffe7c0 }
.intent.protected,.intent.weakened { border-color:var(--gold) }
.intent span { display:block; font-size:11px; font-weight:800; letter-spacing:.06em }
.intent strong { font-size:clamp(24px,4vw,38px); line-height:1.04; color:#fff3dc; font-variant-numeric:tabular-nums }
.intent small { font-size:13px; color:var(--gold) }
footer { bottom:15px; color:#bedacf; font-size:11px }
.still .trajectory-light { animation:none }
@media(prefers-reduced-motion:reduce) { .trajectory-light { animation:none } }
@media(max-width:1050px) { .top { grid-template-columns:1fr auto; gap:8px }.order { grid-row:2; grid-column:1/-1; justify-self:start }.commands { max-width:100% } }
@media(max-height:630px) { .hud { bottom:28px }.top { top:10px }.commands { padding:6px 9px } }
</style>
