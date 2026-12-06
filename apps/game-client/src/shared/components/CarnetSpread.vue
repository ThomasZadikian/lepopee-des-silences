<script setup lang="ts">
import { ref, watch } from 'vue';

const props = defineProps<{ kicker: string; title: string; description?: string; pageKey?: string }>();
const paper = ref<HTMLElement | null>(null);
watch(() => props.pageKey, () => {
  if (paper.value) paper.value.scrollTop = 0;
}, { flush: 'post' });
</script>

<template>
  <section class="carnet-spread">
    <aside class="carnet-index">
      <p class="carnet-folio">{{ kicker }}</p>
      <p class="carnet-index__title">{{ title }}</p>
      <p v-if="description" class="carnet-index__lead">{{ description }}</p>
      <slot name="index" />
      <p class="carnet-index__motto">Le Palais n’oublie rien.</p>
    </aside>
    <div ref="paper" class="carnet-paper carnet-spread__page">
      <slot />
    </div>
  </section>
</template>
