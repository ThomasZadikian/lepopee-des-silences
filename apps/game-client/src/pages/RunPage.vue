<script setup lang="ts">
import { computed, defineAsyncComponent, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import GameShellLayout from '../app/layouts/GameShellLayout.vue';
import SessionMenu from '../features/account/components/SessionMenu.vue';
import { getAccessToken } from '../features/account/authSession';
import { useTacticalCombatStore } from '../features/combat/stores/useTacticalCombatStore';
import DevToolsLauncher from '../features/devtools/components/DevToolsLauncher.vue';
import { isDevToolsEnabled } from '../features/devtools/utils/isDevToolsEnabled';
import { allowsPalaceCinematic } from '../features/infinite-way/motionPreference';
import { isSpatialRun, runLocation } from '../features/runs/runLocation';
import { useRunStore } from '../features/runs/stores/runStore';
import { isDeveloperRunMode } from '../features/runs/types/runTypes';
import { playerApi } from '../shared/api/playerApi';

const HallSideBattle = defineAsyncComponent(() => import('../features/side-battle/HallSideBattle.vue'));
const store = useRunStore();
const battle = useTacticalCombatStore();
const router = useRouter();
const route = useRoute();
const authorized = ref(false);
const run = computed(() => store.currentRun?.id === route.params.runId ? store.currentRun : null);
const training = computed(() => isDeveloperRunMode(run.value?.mode));

watch(() => route.params.runId, async (id, _, invalidate) => {
  let stale = false;
  invalidate(() => { stale = true; });
  authorized.value = false;
  if (typeof id !== 'string' || !id.trim()) return;
  if (!run.value) await store.loadRun(id);
  if (stale || !run.value) return;
  if (isSpatialRun(run.value)) {
    await router.replace(runLocation(run.value));
    return;
  }
  const token = training.value && isDevToolsEnabled() ? getAccessToken() : null;
  if (!token) return;
  try {
    const { role } = await playerApi.getAccount(token);
    if (!stale && token === getAccessToken()) authorized.value = role === 'Developer' || role === 'Administrator';
  } catch { /* Leave developer controls disabled. */ }
}, { immediate: true });

function leave() {
  const source = run.value?.developerSourceRunId;
  const destination = source ? { name: 'run', params: { runId: source } }
    : { name: training.value ? 'developer-island' : 'threshold' };
  store.clearCurrentRun();
  void router.replace(destination);
}
</script>

<template>
  <GameShellLayout :hide-session-menu="training && !!battle.combat">
    <HallSideBattle v-if="run && training && battle.combat" :key="battle.combat.id"
      :run-id="run.id" :room="run.currentRoom" :room-name="run.currentRoom?.catalogName ?? undefined"
      :palace-theme="run.ambience?.theme" :motion="allowsPalaceCinematic()" @finished="leave" @scripted-defeat="leave">
      <template #session><SessionMenu inline /></template>
      <template #developer-tools>
        <button class="es-btn" type="button" @click="leave">{{ run.developerSourceRunId ? 'Retour au Hall' : 'Retour à l’île' }}</button>
        <DevToolsLauncher v-if="authorized && run.status === 'Active'" :run-id="run.id" />
      </template>
    </HallSideBattle>
    <section v-else class="carnet-paper" aria-live="polite">
      <p v-if="store.error" role="alert">{{ store.error }}</p>
      <p v-else-if="training">L’entraînement est terminé.</p>
      <p v-else-if="run && !isSpatialRun(run)">Cette traversée utilise une ancienne carte. Sa sauvegarde est conservée.
        Vous pouvez l’abandonner depuis le Seuil pour commencer une exploration libre.</p>
      <p v-else>Ouverture du Palais…</p>
      <button class="es-btn" type="button" @click="leave">{{ training ? 'Quitter l’entraînement' : 'Retour à l’accueil' }}</button>
    </section>
  </GameShellLayout>
</template>
