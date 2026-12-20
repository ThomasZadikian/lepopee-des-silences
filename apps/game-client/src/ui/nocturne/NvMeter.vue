<script setup lang="ts">
defineProps<{value:number,max:number,kind:'hp'|'mp'}>()
</script>
<template><span class="nv-meter" :class="kind" role="meter" :aria-label="kind==='hp'?'Vie':'Mana'" aria-valuemin="0" :aria-valuemax="Math.max(1,max)" :aria-valuenow="Math.min(Math.max(1,max),Math.max(0,value))"><span :style="{width:Math.min(100,Math.max(0,100*value/Math.max(1,max)))+'%'}"></span></span></template>
