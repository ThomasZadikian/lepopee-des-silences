<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, useId } from 'vue';

const props = defineProps<{
  laws: ReadonlyArray<{ key: string; displayName: string; description: string; duration?: string | null }>;
  roomName: string;
  weather?: { displayName: string; description: string | null } | null;
  motion?: boolean;
  preview?: boolean;
}>();
const heading = computed(() => {
  if (!props.laws.length) return 'Météo du Palais';
  if (props.weather) return props.laws.length === 1 ? 'Loi et météo du Palais' : 'Lois et météo du Palais';
  return props.laws.length === 1 ? 'Loi du Palais' : 'Lois du Palais';
});
const emit = defineEmits<{ dismiss: [] }>();
const titleId = useId();
const dialog = ref<HTMLDialogElement>();
let opener: HTMLElement | null = null;

onMounted(() => {
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
  else dialog.value?.setAttribute('open', '');
});
onBeforeUnmount(() => {
  dialog.value?.close?.();
  if (opener?.isConnected) opener.focus({ preventScroll: true });
});
</script>

<template>
  <dialog ref="dialog" class="law-arrival" :class="{ 'law-arrival--still': motion === false, 'law-arrival--weather': weather && !laws.length }"
    :aria-labelledby="titleId" @cancel.prevent="emit('dismiss')">
    <div class="law-arrival__panel">
      <svg class="law-arrival__seal" viewBox="0 0 160 160" fill="none" aria-hidden="true">
        <circle cx="80" cy="80" r="63" stroke="currentColor" opacity=".34" />
        <circle cx="80" cy="80" r="51" stroke="currentColor" stroke-dasharray="2 6" opacity=".6" />
        <path d="M80 9 151 80 80 151 9 80Z M80 34 126 80 80 126 34 80Z" stroke="currentColor" opacity=".55" />
        <path v-if="laws.length" d="M56 59h48v43H56z M65 72h30M65 82h30M65 92h21 M80 43v11m0 53v10" stroke="currentColor" stroke-width="1.5" />
        <path v-else d="M58 91h43a11 11 0 0 0 0-22h-3a18 18 0 0 0-34-4 13 13 0 0 0-6 26z m11 8-5 8 m17-8-5 8 m17-8-5 8"
          stroke="currentColor" stroke-width="1.5" stroke-linecap="round" />
        <path d="m80 12 3 6-3 6-3-6zm68 68-6 3-6-3 6-3zm-68 68-3-6 3-6 3 6zM12 80l6-3 6 3-6 3z" fill="currentColor" />
      </svg>
      <div class="law-arrival__copy">
        <p class="law-arrival__folio">{{ preview ? 'Aperçu DevTools · sans effet en jeu' : roomName }}</p>
        <h2 :id="titleId">{{ heading }}</h2>
        <section v-for="law in laws" :key="law.key" class="law-arrival__effect">
          <h3>{{ law.displayName || law.key }}</h3>
          <p v-if="law.description">{{ law.description }}</p>
          <p v-if="law.duration === 'UntilRoomEnds'" class="law-arrival__duration">Dure jusqu’à la sortie de cette salle.</p>
        </section>
        <section v-if="weather" class="law-arrival__effect law-arrival__effect--weather">
          <h3>{{ weather.displayName }}</h3>
          <p v-if="weather.description">{{ weather.description }}</p>
          <p class="law-arrival__duration">Climat de cette salle.</p>
        </section>
        <footer>
          <small v-if="!preview">À retrouver dans Carnet → Lois</small>
          <button type="button" autofocus @click="emit('dismiss')">{{ preview ? 'Fermer' : 'Entrer dans la salle' }} <kbd aria-hidden="true">Échap</kbd></button>
        </footer>
      </div>
    </div>
  </dialog>
</template>

<style scoped>
.law-arrival {
  --law-gold:#f4d097;
  position:fixed; inset:0; margin:auto; padding:0; border:0;
  width:min(92vw, 760px); max-width:none; max-height:84dvh; overflow:auto;
  color:#fff0d3; background:transparent;
}
.law-arrival--weather { --law-gold:#b4dcef; }
.law-arrival::backdrop {
  background:radial-gradient(ellipse at 38% 51%, #11162360, #060913e6 82%),
    linear-gradient(102deg,#09101cbc,#17152280 48%,#070915c9);
  animation:law-veil 260ms ease both;
}
.law-arrival__panel {
  position:relative; isolation:isolate; display:grid; align-items:center;
  grid-template-columns:minmax(65px, .34fr) minmax(0,1fr);
  gap:clamp(10px,4vw,36px); padding:clamp(18px,4vw,46px);
  animation:law-reveal 310ms ease-out both;
}
.law-arrival__panel::before {
  content:''; position:absolute; inset:0 6%; z-index:-1; transform:skewX(-7deg);
  background:linear-gradient(90deg,transparent,#08101cee 24%,#101521eb 84%,transparent);
  border-block:1px solid #f4d09742;
}
.law-arrival__seal { width:100%; color:var(--law-gold); filter:drop-shadow(0 6px 12px #08080bb5); }
.law-arrival__copy { display:grid; gap:.55rem; min-width:0; }
.law-arrival__copy :is(p,h2,h3) { margin:0; }
.law-arrival__folio { color:var(--law-gold); font:700 .69rem/1.3 system-ui; letter-spacing:.22em; text-transform:uppercase; }
.law-arrival h2 { font:500 clamp(1.45rem,3.8vw,3rem)/1.08 Georgia,serif; text-shadow:0 4px 12px #000b; }
.law-arrival__effect { padding:.65rem 0 0; border-top:1px solid #f4d09742; overflow-wrap:anywhere; }
.law-arrival__effect h3 { font:600 clamp(1.08rem,2vw,1.45rem)/1.2 Georgia,serif; color:var(--law-gold); }
.law-arrival__effect p { color:#f3e7d4; font:400 .94rem/1.5 system-ui; margin-top:.4rem; white-space:pre-line; }
.law-arrival__effect--weather { --law-gold:#b4dcef; }
.law-arrival__effect .law-arrival__duration { color:var(--law-gold); font-size:.78rem; }
.law-arrival footer { display:flex; flex-wrap:wrap; align-items:center; gap:8px 18px; margin-top:.4rem; }
.law-arrival small { color:#ddd1bc; font:400 .75rem system-ui; }
.law-arrival button {
  cursor:pointer; padding:8px 12px; color:#f8e9d2; background:#141927; border:1px solid #977b63;
  border-radius:5px; font:600 .8rem/1.3 system-ui;
}
.law-arrival kbd { color:#e4c294; padding-left:.35em; }
.law-arrival button:focus-visible { outline:2px solid #ffe6b9; outline-offset:3px; }
@keyframes law-veil { from { opacity:0 } to { opacity:1 } }
@keyframes law-reveal { from { opacity:0; transform:translateX(-20px) } to { opacity:1; transform:none } }
.law-arrival--still::backdrop, .law-arrival--still .law-arrival__panel { animation:none; }
@media (prefers-reduced-motion: reduce) {
  .law-arrival::backdrop, .law-arrival__panel { animation:none; }
}
</style>
