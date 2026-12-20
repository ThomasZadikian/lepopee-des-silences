<script setup lang="ts">
import { usePlayerStore } from '../features/party/stores/playerStore';
import { computed, onMounted } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { HALL_ROOM_KEY } from '../features/infinite-way/hallDecor';
import { PALIER_ROOM_KEY } from '../features/infinite-way/palierRoomKey';
import { runLocation } from '../features/runs/runLocation';
import type { RunDto } from '../features/runs/types/runTypes';
import HallSpatialPreviewPage from './HallSpatialPreviewPage.vue';

const player = usePlayerStore();
function refreshProfile() { if (!player.isLoading) void player.loadProfile(); }
onMounted(refreshProfile);
const route = useRoute();
const router = useRouter();
const runId = computed(() => typeof route.params.runId === 'string' ? route.params.runId : '');
const room = computed(() => route.name === 'run-spatial-palier' ? PALIER_ROOM_KEY : HALL_ROOM_KEY);
function replaceRoom(run: RunDto) { void router.replace(runLocation(run)); }
</script>

<template>
  <HallSpatialPreviewPage :shards="player.profile?.progression?.palaceShardCount" :facts="player.profile?.progression?.palaceRelationshipHistory" :key="`${runId}:${room}`" :run-instance-id="runId" :room-catalog-key="room" @profile-changed="refreshProfile" @active-room="replaceRoom" />
</template>
