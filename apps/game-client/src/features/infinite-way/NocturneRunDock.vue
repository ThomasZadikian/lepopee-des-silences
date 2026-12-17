<script setup lang="ts">
type DockPage = 'hall' | 'party' | 'talents' | 'besace' | 'laws' | 'journal' | 'pause';
defineProps<{ active: DockPage; sheet?: boolean }>();
defineEmits<{ open: [page: DockPage, event: MouseEvent] }>();
const entries = [
  { key:'hall', label:'Traversée', icon:'⌂' },
  { key:'party', label:'Équipe', icon:'♙' },
  { key:'talents', label:'Talents', icon:'✧' },
  { key:'besace', label:'Besace', icon:'♧' },
  { key:'laws', label:'Lois', icon:'⚖' },
  { key:'journal', label:'Journal', icon:'▤' },
  { key:'pause', label:'Pause', icon:'Ⅱ' },
] as const;
</script>
<template>
  <nav class="carnet-dock nocturne-dock" :class="{ 'nocturne-dock--sheet': sheet }"
    :aria-label="sheet ? 'Chapitres du carnet' : 'Carnet de la traversée'">
    <template v-for="page in entries" :key="page.key">
      <button v-if="page.key !== 'pause' || sheet" type="button" :data-run-chapter="page.key"
        :aria-current="active === page.key ? 'page' : undefined"
        :aria-haspopup="!sheet && page.key !== 'hall' ? 'dialog' : undefined"
        @click="$emit('open', page.key, $event)">
        <span aria-hidden="true">{{ page.icon }}</span>{{ page.label }}
      </button>
    </template>
  </nav>
</template>
<style scoped>
.carnet-dock.nocturne-dock {
  position:absolute; z-index:12; left:50%; bottom:clamp(.55rem,2.4vh,1.35rem);
  transform:translateX(-50%); display:flex; flex-wrap:wrap; justify-content:center;
  gap:0; width:max-content; max-width:calc(100vw - 1rem); padding:.18rem clamp(.35rem,1.7vw,1.55rem);
  border:0; border-top:1px solid #d5b37559; border-radius:0; box-shadow:none;
  background:linear-gradient(90deg,transparent,#08090efa 12% 88%,transparent); pointer-events:auto;
}
.carnet-dock.nocturne-dock--sheet { position:static; transform:none; }
.nocturne-dock button { display:inline-flex; align-items:center; gap:clamp(4px,.6vw,9px); border:0; border-top:1px solid transparent;
  background:none; color:#c0b9b1; border-radius:0; min-height:36px; box-shadow:none;
  padding:.42rem clamp(.25rem,.9vw,.9rem); font:400 clamp(10px,1vw,15px)/1.1 Georgia,serif; cursor:pointer; }
.nocturne-dock button:is(:hover,[aria-current='page']) { color:#ffe1a8; background:none; border-top-color:#dbb977; }
.nocturne-dock button[aria-current='page'] { box-shadow:none; }
.nocturne-dock button:focus-visible { outline:1px solid #ffe1a8; outline-offset:2px; }
.nocturne-dock button span { color:inherit; font-size:1.04em; }
@media(max-width:600px) {
  .carnet-dock.nocturne-dock { width:calc(100vw - .5rem); bottom:.2rem; background:#08090ef5; }
  .carnet-dock.nocturne-dock--sheet { max-width:calc(100vw - .6rem); }
  .nocturne-dock button { font:500 .66rem/1.1 system-ui; min-height:30px; }
}
</style>
