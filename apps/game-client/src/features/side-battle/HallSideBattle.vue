<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue';
import { createHallBattle, currentActor, intentFor, legalTargets, playAction, type BattleAction } from './battle';
import type { createSideBattleScene } from './scene';

const props = defineProps<{ motion: boolean }>();
const emit = defineEmits<{ close: [] }>();
const dialog = ref<HTMLDialogElement>();
const stage = ref<HTMLDivElement>();
const hasScene = ref(false);
const battle = shallowRef(createHallBattle());
const selected = ref<BattleAction | null>(null);
const actor = computed(() => currentActor(battle.value));
const threat = computed(() => intentFor(battle.value));
const threatName = computed(() => battle.value.fighters.find(f => f.id === threat.value?.target)?.name);
const targets = computed(() => selected.value ? legalTargets(battle.value, selected.value) : []);
const order = computed(() => [
  ...battle.value.fighters.slice(battle.value.cursor), ...battle.value.fighters.slice(0, battle.value.cursor),
].filter(f => f.hp > 0));
let scene: ReturnType<typeof createSideBattleScene> | undefined;
let alive = true;

function act(action: BattleAction, target?: string) {
  battle.value = playAction(battle.value, action, target);
  selected.value = null;
}
function retry() {
  battle.value = createHallBattle();
  selected.value = null;
}
function exit() {
  dialog.value?.close();
  emit('close');
}
function releaseScene() {
  scene?.dispose();
  scene = undefined;
  hasScene.value = false;
}

watch([battle, () => props.motion], ([state, motion], _previous, onCleanup) => {
  if (currentActor(state)?.side === 'enemy') {
    // The delay is visual only: there is no real-time action or time limit.
    const timer = window.setTimeout(() => act('enemy'), motion ? 420 : 0);
    onCleanup(() => window.clearTimeout(timer));
  }
  try { scene?.update(state, motion); } catch { releaseScene(); }
});
onMounted(async () => {
  dialog.value?.showModal();
  try {
    const { createSideBattleScene: makeScene } = await import('./scene');
    if (!alive || !stage.value) return;
    scene = makeScene(stage.value, releaseScene);
    scene.update(battle.value, false);
    hasScene.value = true;
  } catch { releaseScene(); }
});
onBeforeUnmount(() => {
  alive = false;
  releaseScene();
});
</script>

<template>
  <dialog ref="dialog" class="side-battle" aria-labelledby="side-battle-title" @cancel.prevent="exit">
    <header>
      <div>
        <p>Infinite Way · Prototype</p>
        <h2 id="side-battle-title">Le Veilleur du Hall</h2>
      </div>
      <button type="button" class="return" autofocus @click="exit">Retour au graphe</button>
    </header>
    <div class="order" aria-label="Ordre des tours">
      <strong>Round {{ battle.round }}</strong>
      <span v-for="fighter in order" :key="fighter.id" :class="{ active: actor?.id === fighter.id }"
        :aria-current="actor?.id === fighter.id ? 'step' : undefined">{{ fighter.name }}</span>
    </div>
    <div class="stage" :data-renderer="hasScene ? 'three' : 'flat'">
      <div ref="stage" class="canvas" aria-hidden="true"></div>
      <div v-if="!hasScene" class="silhouettes" aria-hidden="true">
        <svg v-for="fighter in battle.fighters" :key="fighter.id" viewBox="0 0 64 96"
          :class="[fighter.side, fighter.id, { fallen: !fighter.hp }]">
          <ellipse cx="32" cy="90" rx="25" ry="5" fill="#12101a" opacity=".8" />
          <path d="M22 65h9v23H20zm12 0h9l5 23H36z" fill="#231e31" />
          <path d="M19 36 42 36 52 73 12 73Z" fill="currentColor" />
          <path d="m31 35 11 1 10 37H31z" fill="#161121" opacity=".4" />
          <path d="M18 30Q15 11 33 8Q50 12 46 32L35 40Z" fill="currentColor" />
          <path d="M33 16 45 21 43 33 34 36Z" fill="#e1af91" />
          <path d="M21 57 43 40" stroke="#fdcc81" stroke-width="2.5" />
        </svg>
      </div>
      <div v-if="threat" class="intent" aria-live="polite">
        {{ threat.weakened ? 'Élan brisé' : 'Attaque annoncée' }} : {{ threatName }} · {{ threat.damage }} dégâts avant protection
      </div>
    </div>
    <ul class="roster" aria-label="Vitalité des combattants">
      <li v-for="fighter in battle.fighters" :key="fighter.id">
        <strong>{{ fighter.name }}</strong>
        <meter :aria-label="`Vitalité : ${fighter.name}`" :value="fighter.hp" :max="fighter.maxHp" />
        <small>{{ fighter.hp ? `${fighter.hp} / ${fighter.maxHp} PV` : 'K.O.' }}{{ battle.covered === fighter.id ? ' · Protection' : '' }}</small>
      </li>
    </ul>
    <section class="actions" aria-label="Actions du combat">
      <template v-if="actor?.side === 'ally'">
        <strong>Au tour de {{ actor.name }}</strong>
        <div class="buttons">
          <button type="button" :aria-pressed="selected === 'strike'" @click="selected = 'strike'">Attaquer</button>
          <button v-if="actor.talent === 'cover'" type="button" :aria-pressed="selected === 'cover'" @click="selected = 'cover'">Couvrir</button>
          <button v-if="actor.talent === 'interrupt'" type="button" :aria-pressed="selected === 'interrupt'" @click="selected = 'interrupt'">Briser l’élan</button>
          <button type="button" @click="act('pass')">Attendre</button>
        </div>
        <div v-if="selected" class="buttons" aria-label="Choisir une cible">
          <button v-for="target in targets" :key="target.id" type="button" @click="act(selected!, target.id)">
            Cibler : {{ target.name }}
          </button>
          <button type="button" @click="selected = null">Annuler</button>
        </div>
      </template>
      <template v-else-if="actor">
        <strong>Au tour de {{ actor.name }}</strong>
        <span>Le Veilleur passe à l’action…</span>
      </template>
      <template v-else>
        <strong role="status">{{ battle.outcome === 'victory' ? 'Victoire' : 'Défaite' }}</strong>
        <button type="button" @click="retry">Rejouer le test</button>
      </template>
    </section>
    <p class="log" aria-live="polite">{{ battle.last?.message ?? 'Choisis une action, puis une cible.' }}</p>
    <footer>Combat de test. La traversée et les récompenses ne sont pas modifiées.</footer>
  </dialog>
</template>

<style scoped>
.side-battle{box-sizing:border-box;width:min(960px,94vw);max-height:92dvh;overflow:auto;background:#1e1729;border:1px solid #806688;border-radius:16px;color:#f6eeff;padding:clamp(10px,2vw,24px);font:14px/1.35 system-ui;color-scheme:dark;box-shadow:0 12px 80px #09060f}
.side-battle::backdrop{background:#100b18db}header{display:flex;justify-content:space-between;align-items:center;gap:12px}h2{font:clamp(24px,4vw,36px)/1.1 Georgia,serif;margin:3px 0 8px}header p{margin:0;color:#e3b978;text-transform:uppercase;letter-spacing:.14em;font-size:11px}
.order,.buttons{display:flex;gap:7px;align-items:center;flex-wrap:wrap}.order span{color:#d9cfe5;border:1px solid #66566d;border-radius:999px;padding:3px 9px}.order .active{color:#211625;background:#ffd298}
.stage{position:relative;overflow:hidden;height:clamp(146px,38vh,330px);margin:10px 0;background:radial-gradient(ellipse at 50% 70%,#755569,#2b203f 68%,#21172e);border-radius:8px}.canvas,.silhouettes{position:absolute;inset:0}.canvas :deep(canvas){width:100%;height:100%;display:block}.silhouettes{display:flex;gap:3%;align-items:end;justify-content:center;padding-bottom:7%}.silhouettes svg{width:12%;max-height:64%;color:#957453}.silhouettes .guardian{color:#559889}.silhouettes .scribe{color:#9e698e}.silhouettes .enemy{margin-left:18%;color:#7d77a9;transform:scaleX(-1)}.silhouettes .fallen{opacity:.34}
.intent{position:absolute;top:8px;left:8px;right:8px;margin:auto;width:fit-content;max-width:95%;box-sizing:border-box;background:#25182bec;color:#f9deb4;padding:4px 10px;border-radius:6px;text-align:center}
.roster{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:7px;list-style:none;padding:0;margin:0 0 9px}.roster li{display:grid;gap:2px;background:#30253c;border-radius:5px;padding:5px 8px}.roster meter{width:100%;height:10px}.actions{display:flex;align-items:center;gap:7px;flex-wrap:wrap;min-height:44px}.actions>strong{margin-right:5px}.actions button,.return{background:#463452;border:1px solid #806688;color:#fff4ff;font:inherit;border-radius:6px;padding:5px 8px;cursor:pointer}.actions button:hover,.return:hover,.actions button[aria-pressed=true]{background:#765686}.side-battle button:focus-visible{outline:2px solid #ffdf9f;outline-offset:2px}
.log{min-height:1.35em;margin:4px 0;color:#f5ce9c}footer{color:#c6b7cd;font-size:12px}
</style>
