<script setup lang="ts">
import { onMounted, ref } from 'vue'
import HallCampfireScene from './HallCampfireScene.vue'
import type { EventOutcomeDto } from '../types/eventTypes'

defineProps<{ outcome: EventOutcomeDto; busy: boolean; motion: boolean; inHall: boolean }>()
defineEmits<{ continue: [] }>()

const resume = ref<HTMLButtonElement>()
onMounted(() => resume.value?.focus({ preventScroll: true }))
</script>

<template>
  <section class="rest-panel" role="dialog" aria-modal="true" aria-labelledby="rest-title"
    @keydown.tab.prevent="resume?.focus()">
    <HallCampfireScene v-if="inHall" :motion="motion" />
    <div class="rest-copy">
      <span class="rest-kicker">Repos</span>
      <h2 id="rest-title">{{ outcome.title }}</h2>
      <p>{{ outcome.description }}</p>
      <button ref="resume" class="es-btn" type="button" :disabled="busy" @click="$emit('continue')">
        {{ busy ? 'Reprise…' : 'Reprendre la traversée' }}
      </button>
    </div>
  </section>
</template>

<style scoped>
.rest-panel { padding: clamp(14px, 2vw, 23px); color: var(--carnet-ink, #282517); }
.rest-copy { display: grid; justify-items: center; gap: 8px; padding: 18px 12px 4px; text-align: center; }
.rest-kicker { color: #716044; font: 600 11px var(--font-mono, monospace); letter-spacing: .2em; text-transform: uppercase; }
.rest-copy h2 { font: italic 400 clamp(24px, 3.2vw, 36px) var(--font-display, Georgia); }
.rest-copy p { margin: 0 0 8px; max-width: 46ch; line-height: 1.5; }
</style>
