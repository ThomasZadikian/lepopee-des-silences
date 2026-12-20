<script setup lang="ts">
import {paths} from './paths'
defineProps<{name:keyof typeof paths}>()
</script>
<template><svg width="26" height="26" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.45" stroke-linecap="round" stroke-linejoin="round"><path :d="paths[name]"/></svg></template>
