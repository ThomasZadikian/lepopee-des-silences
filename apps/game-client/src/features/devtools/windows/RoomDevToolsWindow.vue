<script setup lang="ts">
import { computed, ref } from 'vue';
import LawArrivalCard from '../../palace-laws/LawArrivalCard.vue';
import { resolveRoomClimateDisplay, roomWeatherTypes } from '../../room-climate/roomClimateDisplay';
import type { PalaceRoomStateKey, RoomClimateKey } from '../types/devToolsTypes';

const props = defineProps<{
  disabled: boolean;
  isLoading: boolean;
}>();

const emit = defineEmits<{
  forcePalaceState: [state: PalaceRoomStateKey];
  forceClimate: [climate: RoomClimateKey];
}>();

const palaceState = ref<PalaceRoomStateKey>('Silent');
const climate = ref<RoomClimateKey>('Heatwave');

const palaceStates: PalaceRoomStateKey[] = ['Neutral', 'Silent', 'Painful', 'Enraged', 'Violent'];
const climates: RoomClimateKey[] = ['None', ...roomWeatherTypes];
const preview = ref(false);
const weather = computed(() => climate.value === 'None' ? null : resolveRoomClimateDisplay(climate.value));
const climateName = (type: RoomClimateKey) => type === 'None' ? 'Aucun' : resolveRoomClimateDisplay(type)?.displayName;
</script>

<template>
  <div class="devtools-window">
    <header class="devtools-window__head">
      <h2>Salle</h2>
      <p>Force l'état du Palais ou le climat de la salle courante.</p>
    </header>

    <div class="devtools-window__body">
      <label class="devtools-label">
        État du Palais
        <select v-model="palaceState" class="devtools-input">
          <option v-for="state in palaceStates" :key="state" :value="state">{{ state }}</option>
        </select>
      </label>
      <button class="devtools-btn" :disabled="props.disabled || props.isLoading" @click="emit('forcePalaceState', palaceState)">
        Forcer cet état
      </button>

      <label class="devtools-label">
        Climat
        <select v-model="climate" class="devtools-input">
          <option v-for="entry in climates" :key="entry" :value="entry">{{ climateName(entry) }}</option>
        </select>
      </label>
      <button class="devtools-btn" :disabled="props.disabled || props.isLoading" @click="emit('forceClimate', climate)">
        Forcer ce climat
      </button>
      <button class="devtools-btn" :disabled="!weather" @click="preview = true">
        Aperçu de l’annonce
      </button>
      <Teleport to="body">
        <LawArrivalCard v-if="preview && weather" :laws="[]" :weather="weather"
          room-name="Aperçu de la météo" preview @dismiss="preview = false" />
      </Teleport>
    </div>
  </div>
</template>
