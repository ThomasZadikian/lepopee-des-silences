<script setup lang="ts">
defineProps<{ kicker: string; title: string; description?: string }>();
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
    <div class="carnet-paper carnet-spread__page">
      <slot />
    </div>
  </section>
</template>
