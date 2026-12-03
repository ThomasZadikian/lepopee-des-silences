<script setup lang="ts">
import { defineAsyncComponent, onMounted, ref } from 'vue';
import { RouterLink, useRouter } from 'vue-router';
import { getAccessToken } from '../features/account/authSession';
import { getSelectedCharacterId } from '../features/account/selectedCharacter';
import { mapPlaytestApi } from '../features/devtools/api/mapPlaytestApi';
import type { MapDraft } from '../features/devtools/map-editor/mapDraft';
import { isDevToolsEnabled } from '../features/devtools/utils/isDevToolsEnabled';

const MapEditor = defineAsyncComponent(() => import('../features/devtools/map-editor/MapEditor.vue'));
const router = useRouter();
const characterId = getSelectedCharacterId() ?? '';
const access = ref<'checking' | 'allowed' | 'unavailable'>('checking');
const isLoading = ref(false);
const launchError = ref<string | null>(null);

onMounted(async () => {
  const token = getAccessToken();
  if (!isDevToolsEnabled() || !characterId || !token) {
    access.value = 'unavailable';
    return;
  }
  try {
    await mapPlaytestApi.checkAccess(characterId, token);
    access.value = 'allowed';
  } catch {
    access.value = 'unavailable';
  }
});

async function playtest(draft: MapDraft) {
  if (access.value !== 'allowed' || isLoading.value) return;
  isLoading.value = true;
  launchError.value = null;
  try {
    const token = getAccessToken();
    if (!token || getSelectedCharacterId() !== characterId) {
      throw new Error('La session ou le personnage a changé. Rouvre l’atelier.');
    }
    const { run } = await mapPlaytestApi.start(characterId, token, draft);
    if (!run?.id || run.mode !== 'DeveloperMapPlaytest') throw new Error('Le moteur n’a pas retourné une partie de test.');
    await router.push({ name: 'run', params: { runId: run.id }, query: { atelier: '1' } });
  } catch (error) {
    launchError.value = error instanceof Error ? error.message : 'Impossible de jouer ce brouillon.';
  } finally {
    isLoading.value = false;
  }
}
</script>

<template>
  <main class="map-workshop">
    <nav class="map-workshop__nav" aria-label="Navigation de l’atelier">
      <RouterLink :to="{ name: 'developer-island' }">‹ Île des développeurs</RouterLink>
      <span>Atelier · Hors canon</span>
    </nav>
    <output v-if="access === 'checking'">Vérification de l’accès développeur…</output>
    <section v-else-if="access === 'unavailable'" role="alert">
      <h1>Atelier indisponible</h1>
      <p>L’atelier est réservé aux développeurs et administrateurs sur un environnement de développement.</p>
    </section>
    <MapEditor
      v-else
      :character-id="characterId"
      :is-loading="isLoading"
      :launch-error="launchError"
      @playtest="playtest"
    />
  </main>
</template>

<style scoped>
.map-workshop {
  height: 100dvh;
  overflow: auto;
  background: #10131d;
  color: #e7edf4;
}
.map-workshop__nav {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 14px max(20px, 3vw);
  border-bottom: 1px solid #354050;
  color: #a4b9ce;
  font-size: .86rem;
  letter-spacing: .035em;
}
.map-workshop__nav a { color: #d6e5f4; }
.map-workshop :deep(.atelier) { max-width: 1440px; margin: auto; padding: 1.3rem max(20px, 3vw) 2rem; }
.map-workshop > output,
.map-workshop > section[role='alert'] { display: block; padding: 2rem; }
</style>
