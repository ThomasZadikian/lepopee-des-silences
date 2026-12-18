<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import type { Fighter } from './battle';
import { openingPlan, type EntranceRarity, type OpeningPhase } from './battleEntrance';
import TurnActorPortrait from './TurnActorPortrait.vue';
import { palierTomeArt } from './palierCombatArt';
import fracture from '../../assets/transitions/silences.webp';

const props = defineProps<{
  actorId?: string;
  phase: OpeningPhase;
  roomName: string;
  fighters: readonly Fighter[];
  featured?: { fighter: Fighter; name: string; rarity: EntranceRarity; label: string };
  motion: boolean;
}>();
const emit = defineEmits<{ skip: [] }>();
const skip = ref<HTMLButtonElement>();
onMounted(() => skip.value?.focus({ preventScroll: true }));
const plan = computed(() => openingPlan(props.fighters, props.motion, props.actorId));
const name = computed(() => props.featured && props.featured.fighter.id === plan.value.enemy?.id
  ? props.featured.name : plan.value.enemy?.name);
</script>

<template>
  <div class="encounter-intro" :class="{ still: !motion }" :data-opening-phase="phase" :data-mode="plan.mode"
    :style="{ '--span': plan.duration + 'ms' }" :data-featured="plan.tier">
    <div class="scene">
      <template v-if="plan.mode === 'pages'">
        <div class="volume" aria-hidden="true">
          <img :src="palierTomeArt.face" alt="" />
          <img v-for="i in 3" :key="i" class="leaf" :style="{ animationDelay: i * 240 + 'ms' }" :src="palierTomeArt.feuillet" alt="" />
        </div>
      </template>
      <template v-else-if="plan.mode !== 'ink'">
        <div v-if="plan.hero && plan.mode !== 'portrait'" class="figure left" :data-opening-unit="plan.hero.id">
          <TurnActorPortrait :fighter="plan.hero" />
        </div>
        <div v-if="plan.enemy" class="figure right" :data-opening-unit="plan.enemy.id">
          <TurnActorPortrait :fighter="plan.enemy" />
        </div>
      </template>
      <div class="legend" role="status">
        <span>{{ roomName }}<template v-if="featured && featured.fighter.id === plan.enemy?.id"> · {{ featured.label }}</template></span>
        <strong>{{ plan.mode === 'ink' ? 'Début du combat' : name }}</strong>
        <img :src="fracture" alt="" />
      </div>
    </div>
    <button ref="skip" type="button" class="skip-entrance" data-skip-entrance @click="emit('skip')">
      Passer l’intro <kbd aria-hidden="true">Échap</kbd>
    </button>
  </div>
</template>

<style scoped>
.encounter-intro { --light:#ebc98e; position:absolute; inset:0; z-index:12; overflow:hidden; color:#fff1d6; }
[data-featured=uncommon] { --light:#78ecad; }
[data-featured=rare] { --light:#80beff; }
[data-featured=epic] { --light:#d0a1ff; }
[data-featured=legendary] { --light:#ffa95b; }
[data-featured=chromatic] .legend strong { color:transparent; background:linear-gradient(95deg,#9ffce2,#bdbaff,#ffc5cb,#ffe597); background-clip:text; }
.scene { position:absolute; inset:0; background:radial-gradient(ellipse,#191320ce,#06050af7);
  box-shadow:inset 0 0 10vh color-mix(in srgb,var(--light) 17%,transparent); }
[data-mode=ink] .scene { background:linear-gradient(transparent 48%,#080510aa); }
.figure { position:absolute; height:98%; width:43%; top:8%; mask-image:linear-gradient(#000 52%,transparent 90%); }
.figure > * { filter:drop-shadow(0 0 2.2vh color-mix(in srgb,var(--light) 24%,transparent)); }
.left { left:3%; --from:-9%; }
.right { right:3%; --from:9%; }
[data-mode=portrait] .right { right:28.5%; }
[data-mode=boss] .right { width:52%; height:110%; top:2%; right:0; }
[data-mode=boss] .left { height:73%; top:24%; }
.legend { position:absolute; top:68%; width:100%; text-align:center; text-shadow:0 2px 9px #000,0 0 18px #000; }
.legend span { font:600 clamp(11px,1.4vh,18px) system-ui; text-transform:uppercase; letter-spacing:.24em; color:var(--light); }
.legend strong { display:block; font:clamp(23px,5.6vh,72px) Georgia,serif; margin-top:.5vh; }
.legend img { width:min(48vw,66vh); height:11vh; margin-top:-1vh; }
[data-mode=ink] strong { font-size:clamp(21px,3.8vh,48px); }
.volume { position:absolute; inset:8% 12% 39%; perspective:950px; }
.volume img { position:absolute; width:100%; height:100%; object-fit:contain; }
.volume .leaf { width:50%; height:86%; top:5%; left:50%; object-position:left; transform-origin:left; opacity:0; }
.skip-entrance { position:absolute; right:3%; bottom:4%; background:#100e18df; color:#fae3b8; border:1px solid #d6ad6755; padding:.6em 1em; }
kbd { margin-left:.6em; color:#c6bda8; }
@media (prefers-reduced-motion:no-preference) {
  .encounter-intro:not(.still) .scene { animation:veil var(--span) both; }
  .encounter-intro:not(.still) .figure { animation:arrive var(--span) ease-out both; }
  .encounter-intro:not(.still) .leaf { animation:turn 1.2s ease-in-out; }
  .encounter-intro:not(.still) .legend img { animation:write var(--span) both; }
}
@keyframes veil { 0%,100% { opacity:0 } 24%,73% { opacity:1 } }
@keyframes arrive { from { transform:translateX(var(--from)); } 40% { transform:none; } to { transform:scale(1.045); } }
@keyframes write { from { clip-path:inset(0 100% 0 0) } 60%,100% { clip-path:inset(0) } }
@keyframes turn { from { opacity:0; transform:rotateY(0); } 25%,74% { opacity:1 } to { opacity:0; transform:rotateY(-173deg) } }
</style>
