<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue';
import { createHallDioramaBoard } from '../features/infinite-way/hallDioramaBoard';
import { roomVisualProfile } from '../features/infinite-way/roomVisualProfile';
import { createHallSpatialParty } from '../features/infinite-way/spatial/hallSpatialParty';
import {
  findHallSpatialPath, HALL_SPATIAL_DESTINATIONS, HALL_SPATIAL_ENTRY, type HallSpatialPoint,
} from '../features/infinite-way/spatial/hallSpatialNavigation';
import type { RunPartyMemberDto } from '../features/runs/types/runTypes';

const surface = ref<HTMLElement>();
const host = ref<HTMLElement>();
const ready = ref(false);
const unavailable = ref(false);
const walking = ref(false);
const position = ref<HallSpatialPoint>(HALL_SPATIAL_ENTRY);
const message = ref('Le Hall se charge.');
const activeLabel = ref('');
const motionQuery = typeof matchMedia === 'function' ? matchMedia('(prefers-reduced-motion: reduce)') : undefined;
let destination: HallSpatialPoint | undefined;
let board: ReturnType<typeof createHallDioramaBoard> | undefined;
const previewParty = createHallSpatialParty(HALL_SPATIAL_ENTRY, () => {
  walking.value = false;
  position.value = previewParty.position();
  destination = undefined;
  message.value = activeLabel.value ? `Arrivée : ${activeLabel.value}.` : 'Arrivée au point choisi.';
});
const party: readonly RunPartyMemberDto[] = ([
  ['character.player.self', 'Le Porteur'], ['character.mina', 'Mina'],
  ['character.thomas', 'Thomas'], ['character.mane', 'Mané'],
] as const).map(([definitionKey, displayName]) => ({
  id: definitionKey, definitionKey, displayName,
  maxVitality: 1, currentVitality: 1, guard: 0, mana: 0, charge: 0,
  isActive: true, isDefeated: false, skills: [],
}));

function applyMotion() {
  board?.update({
    current: 'start', reachable: [], visited: [], preview: [], encounters: [], treasures: [], party,
    exitRest: false, merchant: true, motion: !motionQuery?.matches, lit: true,
  });
}
function go(point: HallSpatialPoint, label = '') {
  if (!ready.value || unavailable.value) return;
  const path = findHallSpatialPath(previewParty.position(), point);
  const target = path?.at(-1);
  if (!path || !target) {
    message.value = 'Ce point est hors du sol praticable. Essaie un endroit dégagé.';
    return;
  }
  activeLabel.value = label;
  walking.value = true;
  destination = target;
  previewParty.move(path);
  if (!motionQuery?.matches) board?.preset('follow');
  if (motionQuery?.matches || path.length === 1) previewParty.frame(0, false);
  if (path.length === 1) {
    walking.value = false;
    position.value = previewParty.position();
    destination = undefined;
  }
  if (walking.value) message.value = label ? `En route : ${label}…` : 'Le groupe avance…';
  else if (path.length === 1) message.value = 'Le groupe est déjà là.';
  board?.redraw();
}
function stop() {
  if (!walking.value) return;
  previewParty.stop();
  walking.value = false;
  position.value = previewParty.position();
  destination = undefined;
  message.value = 'Le groupe s’arrête.';
  board?.redraw();
}
function key(event: KeyboardEvent) {
  if (event.key === 'Escape') {
    if (walking.value) { stop(); event.preventDefault(); }
    return;
  }
  if (event.target !== surface.value) return;
  const shift = {
    ArrowLeft: [-.75, 0], ArrowRight: [.75, 0], ArrowUp: [0, -.75], ArrowDown: [0, .75],
  }[event.key];
  if (!shift) return;
  event.preventDefault();
  const from = previewParty.position();
  go({ x: from.x + shift[0]!, z: from.z + shift[1]! });
}

onMounted(() => {
  const profile = roomVisualProfile('room.halldentree').exploration;
  if (!host.value || !surface.value || profile.mode !== 'diorama') return;
  function showUnavailable() {
    unavailable.value = true;
    ready.value = false;
    walking.value = false;
    message.value = 'La scène 3D est indisponible sur cet appareil.';
  }
  try {
    board = createHallDioramaBoard(
      host.value, surface.value, 'architecture-c-preview', [],
      () => undefined, showUnavailable, true, undefined,
      () => { ready.value = true; message.value = 'Clique sur le sol ou choisis un repère.'; },
      [], profile, { frame: previewParty.frame, onGround: go, destination: () => destination },
    );
    applyMotion();
    motionQuery?.addEventListener('change', applyMotion);
  } catch {
    showUnavailable();
  }
});
onUnmounted(() => {
  motionQuery?.removeEventListener('change', applyMotion);
  board?.dispose();
});
</script>

<template>
  <main class="hall-preview">
    <header>
      <p>Infinite Way · Architecture C</p>
      <h1>Le Hall en marche libre</h1>
      <p>Prototype de déplacement. Pas de combat, de transaction ni de sauvegarde sur cet écran.</p>
    </header>
    <section ref="surface" class="spatial-surface" tabindex="0" aria-label="Diorama du Hall. Utiliser les flèches pour avancer."
      @keydown="key">
      <div ref="host" class="spatial-canvas" aria-hidden="true" />
      <p v-if="!ready" class="spatial-cover">{{ unavailable ? 'Rendu 3D indisponible' : 'Le Hall se dessine…' }}</p>
      <div class="spatial-orbit" data-orbit-controls aria-label="Caméra">
        <button type="button" aria-label="Tourner à gauche" :disabled="!ready" @click="board?.turn(-1)">↶</button>
        <button type="button" aria-label="Recentrer la caméra" :disabled="!ready" @click="board?.preset('follow')">◎</button>
        <button type="button" aria-label="Tourner à droite" :disabled="!ready" @click="board?.turn(1)">↷</button>
      </div>
    </section>
    <footer>
      <div class="spatial-actions" aria-label="Repères accessibles">
        <button type="button" :disabled="!ready" @click="go(HALL_SPATIAL_ENTRY, 'Entrée')">Revenir à l’entrée</button>
        <button v-for="spot in HALL_SPATIAL_DESTINATIONS" :key="spot.id" type="button" :disabled="!ready"
          :data-spatial-anchor="spot.id" @click="go(spot.point, spot.label)">{{ spot.label }}</button>
        <button type="button" :disabled="!walking" @click="stop">Arrêter</button>
      </div>
      <p class="spatial-status" aria-live="polite" :data-walking="walking" :data-x="position.x" :data-z="position.z">{{ message }}</p>
    </footer>
  </main>
</template>

<style scoped>
.hall-preview { min-height:100dvh; display:grid; grid-template-rows:auto minmax(350px,1fr) auto; gap:.65rem; padding:clamp(.65rem,2vw,1.5rem); background:#100b1b; color:#f8e9d8; }
header h1 { margin:.12em 0; font:500 clamp(1.7rem,4vw,2.7rem)/1.15 Georgia,serif; }
header p { margin:0; color:#d5c6e1; }
header p:first-child { color:#e4be8b; letter-spacing:.12em; font-size:.78rem; }
.spatial-surface { position:relative; isolation:isolate; display:grid; min-width:0; min-height:0; overflow:hidden; border:1px solid #695776; border-radius:.9rem; background:radial-gradient(ellipse at 50% 45%,#30223c,#0c0914 85%); touch-action:none; }
.spatial-surface:focus-visible { outline:2px solid #e4be8b; outline-offset:3px; }
.spatial-canvas { position:absolute; inset:0; }
.spatial-canvas :deep(canvas) { width:100%; height:100%; display:block; cursor:crosshair; }
.spatial-cover { place-self:center; color:#e4be8b; }
.spatial-orbit { position:absolute; right:.7rem; bottom:.7rem; display:flex; gap:.4rem; }
.spatial-actions { display:flex; flex-wrap:wrap; gap:.5rem; }
button { min-height:44px; min-width:44px; border:1px solid #705d83; border-radius:.6rem; padding:.45rem .65rem; background:#221831; color:#f8e9d8; font:inherit; }
button:hover:not(:disabled),button:focus-visible { border-color:#e4be8b; }
button:disabled { opacity:.58; }
.spatial-status { min-height:1.55em; margin:.4rem 0 0; color:#e4be8b; }
@media (max-width:560px) { .hall-preview { grid-template-rows:auto minmax(310px,1fr) auto; } }
</style>
