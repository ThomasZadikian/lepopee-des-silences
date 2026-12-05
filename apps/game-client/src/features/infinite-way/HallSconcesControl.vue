<script setup lang="ts">
import { computed, ref } from 'vue';
import { httpRequest } from '../../shared/api/httpClient';
import type { RoomDto } from '../runs/types/runTypes';

const props = defineProps<{ runId: string; room: RoomDto; busy?: boolean }>();
const emit = defineEmits<{ changed: [roomId: string, extinguished: boolean] }>();
const pending = ref(false);
const error = ref('');
const extinguished = computed(() => !!props.room.hallSconcesExtinguished);

async function changeLighting() {
  if (props.busy || pending.value) return;
  const { id } = props.room;
  pending.value = true;
  error.value = '';
  try {
    const change = await httpRequest<{ roomId: string; hallSconcesExtinguished: boolean }>(
      `/api/v2/runs/${props.runId}/rooms/${id}/hall-sconces`, {
        method: 'PUT',
        body: JSON.stringify({ extinguished: !extinguished.value }),
      });
    if (change.roomId === id)
      emit('changed', id, change.hallSconcesExtinguished);
  } catch (caught) {
    error.value = caught instanceof Error ? caught.message : 'Les bougies n’ont pas pu être changées.';
  } finally {
    pending.value = false;
  }
}
</script>

<template>
  <div class="hall-light-control">
    <button type="button" class="hall-light-button" :aria-pressed="!extinguished"
      :aria-busy="pending" :disabled="busy || pending" @click="changeLighting">
      {{ extinguished ? 'Rallumer les bougies' : 'Éteindre les bougies' }}
    </button>
    <p v-if="error" class="hall-light-error" role="alert">{{ error }}</p>
  </div>
</template>

<style scoped>
.hall-light-control { position: relative; }
.hall-light-button {
  background: #222b35f0; border: 1px solid #ad9474; border-radius: 6px;
  color: #ffe4b2; padding: 5px 9px; font: inherit; font-size: 12px; cursor: pointer;
}
.hall-light-button:disabled { opacity: .58; cursor: wait; }
.hall-light-button:focus-visible { outline: 2px solid #ffe8ac; outline-offset: 3px; }
.hall-light-error {
  position: absolute; z-index: 20; right: 0; width: min(230px, 52vw);
  background: #361c28; border-radius: 6px; padding: 6px 9px; color: #ffd5c1;
  font-size: 12px;
}
</style>
