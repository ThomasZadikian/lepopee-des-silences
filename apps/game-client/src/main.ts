import { createPinia } from 'pinia';
import { createApp } from 'vue';

import App from './App.vue';
import { router } from './app/router';
import { useEmotionalRegisterCatalog } from './features/emotional-registers/store';
import { useItemVocabulary } from './features/item-vocabulary/store';

import './shared/styles/global.css';
import './shared/styles/tokens.css';
import './shared/styles/carnet.css';
import './shared/styles/nocturne.css';
import './shared/styles/nocturne-iv.css';
import './shared/styles/clair-obscur.css';

const previewPath = '/prototype/hall-libre';
const standalonePreview = import.meta.env.VITE_HALL_SPATIAL_PREVIEW === '1'
  && location.pathname.replace(/\/$/, '') === previewPath;

if (standalonePreview) {
  // A separate laboratory scene, detached from actual traversals and the game router.
  const { default: HallSpatialPreviewPage } = await import('./pages/HallSpatialPreviewPage.vue');
  createApp(HallSpatialPreviewPage).mount('#app');
} else {
  const app = createApp(App);
  const pinia = createPinia();
  app.use(pinia).use(router);

  // The actual game still requires the Catalog-owned vocabulary before mount.
  await Promise.all([
    useEmotionalRegisterCatalog().load(),
    useItemVocabulary().load(),
  ]);
  app.mount('#app');
}
