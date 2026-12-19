<script setup lang="ts">
import { computed } from 'vue';
import { useRoute } from 'vue-router';
import HallSpatialPreviewPage from './HallSpatialPreviewPage.vue';

const route = useRoute();
const runId = computed(() => typeof route.params.runId === 'string' ? route.params.runId : '');
</script>

<template>
  <HallSpatialPreviewPage :key="runId" :run-instance-id="runId" />
</template>
