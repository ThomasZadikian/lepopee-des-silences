<script setup lang="ts">
import { computed, defineAsyncComponent, nextTick, ref, useId, watch } from 'vue';
import {
  createMapDraft, decodeMapDraft, MAP_DECORS, MAP_SURFACES, MAP_THEMES, mapCellKey,
  MAX_MAP_NAME, MAX_MAP_SIDE, MIN_MAP_SIDE, paintMapCell, previewMapRoom, resizeMapDraft,
  sameMapCell, validateMapDraft, type MapCoordinate, type MapDraft, type MapDraftCell, type MapTool,
} from './mapDraft';

const TacticalGridMap = defineAsyncComponent(() => import('../../palace-map/TacticalGridMap.vue'));
const MapDecorPreview = defineAsyncComponent(() => import('./MapDecorPreview.vue'));
const props = defineProps<{ characterId: string; isLoading?: boolean; launchError?: string | null }>();
const emit = defineEmits<{ playtest: [draft: MapDraft] }>();
const tools: { id: MapTool; label: string }[] = [
  { id: 'floor', label: 'Sol' }, { id: 'void', label: 'Vide' },
  { id: 'elevation', label: 'Relief' }, { id: 'obstacle', label: 'Obstacle' },
  { id: 'door', label: 'Porte' }, { id: 'start', label: 'Départ' },
  { id: 'exit', label: 'Sortie' }, { id: 'surface', label: 'Surface' },
  { id: 'decor', label: 'Décor' }, { id: 'encounter', label: 'Rencontre' },
];

const storageKey = computed(() => `leds:devtools:map-draft:v1:${props.characterId}`);
const draft = ref<MapDraft>(createMapDraft());
const tool = ref<MapTool>('floor');
const elevation = ref(0);
const surface = ref('');
const decor = ref('');
const selected = ref<MapCoordinate>({ ...draft.value.start });
const gridElement = ref<HTMLElement>();
const fileInput = ref<HTMLInputElement>();
const fileInputId = useId();
const showPreview = ref(false);
const saveMessage = ref('');
const actionMessage = ref('');
const errors = computed(() => validateMapDraft(draft.value));
const preview = computed(() => previewMapRoom(draft.value));
const byCell = computed(() => new Map(draft.value.cells.map((cell) => [mapCellKey(cell), cell])));
const mapRows = computed(() => Array.from({ length: draft.value.height }, (_, y) =>
  Array.from({ length: draft.value.width }, (_, x) => {
    const coordinate = { x, y };
    return { coordinate, key: mapCellKey(coordinate), cell: byCell.value.get(mapCellKey(coordinate)) };
  }),
));
const selectedCell = computed(() => byCell.value.get(mapCellKey(selected.value)));

watch(storageKey, (key) => {
  saveMessage.value = '';
  actionMessage.value = '';
  try {
    const previous = localStorage.getItem(key);
    draft.value = previous ? decodeMapDraft(previous) : createMapDraft();
    saveMessage.value = previous ? 'Brouillon local restauré.' : 'Enregistrement local par personnage.';
  } catch {
    draft.value = createMapDraft();
    saveMessage.value = 'Impossible de restaurer le brouillon local.';
  }
  selected.value = { ...draft.value.start };
}, { immediate: true });

watch(draft, (value) => {
  try {
    localStorage.setItem(storageKey.value, JSON.stringify(value));
    saveMessage.value = 'Brouillon enregistré sur cet appareil.';
  } catch {
    saveMessage.value = 'Impossible d’enregistrer le brouillon sur cet appareil.';
  }
}, { deep: true, flush: 'sync' });

function resize(side: 'width' | 'height', event: Event) {
  const size = Number((event.target as HTMLInputElement).value);
  const updated = resizeMapDraft(draft.value, side === 'width' ? size : draft.value.width,
    side === 'height' ? size : draft.value.height);
  if (updated === draft.value) {
    (event.target as HTMLInputElement).value = String(draft.value[side]);
    return;
  }
  draft.value = updated;
  selected.value = {
    x: Math.min(selected.value.x, updated.width - 1), y: Math.min(selected.value.y, updated.height - 1),
  };
}

function paint(point: MapCoordinate) {
  selected.value = point;
  const updated = paintMapCell(draft.value, point, tool.value, {
    elevation: elevation.value, surface: surface.value, decor: decor.value,
  });
  const label = tools.find(({ id }) => id === tool.value)?.label;
  actionMessage.value = updated === draft.value
    ? `Case ${point.x + 1}, ${point.y + 1} inchangée.`
    : `Case ${point.x + 1}, ${point.y + 1} : ${label}.`;
  draft.value = updated;
}

function focusCell(point: MapCoordinate, event: KeyboardEvent) {
  let { x, y } = point;
  switch (event.key) {
    case 'ArrowLeft': x--; break;
    case 'ArrowRight': x++; break;
    case 'ArrowUp': y--; break;
    case 'ArrowDown': y++; break;
    case 'Home': x = 0; break;
    case 'End': x = draft.value.width - 1; break;
    default: return;
  }
  event.preventDefault();
  selected.value = { x: Math.max(0, Math.min(draft.value.width - 1, x)), y: Math.max(0, Math.min(draft.value.height - 1, y)) };
  const key = mapCellKey(selected.value);
  void nextTick(() => gridElement.value?.querySelector<HTMLElement>(`[data-cell="${key}"]`)?.focus());
}

function labelFor(coordinate: MapCoordinate, cell: MapDraftCell | undefined) {
  if (!cell) return 'Vide';
  if (sameMapCell(coordinate, draft.value.start)) return 'Départ';
  if (sameMapCell(coordinate, draft.value.exit)) return 'Sortie';
  if (cell.blocked) return 'Obstacle';
  if (cell.door) return 'Porte';
  if (cell.encounter) return 'Rencontre';
  if (cell.decor) return MAP_DECORS[cell.decor as keyof typeof MAP_DECORS];
  return 'Sol';
}

function symbolFor(coordinate: MapCoordinate, cell: MapDraftCell | undefined) {
  if (!cell) return '·';
  if (sameMapCell(coordinate, draft.value.start)) return 'D';
  if (sameMapCell(coordinate, draft.value.exit)) return 'S';
  if (cell.blocked) return '×';
  if (cell.door) return 'P';
  if (cell.encounter) return 'R';
  if (cell.decor) return '◆';
  return cell.elevation || '·';
}

async function importFile(event: Event) {
  const input = event.target as HTMLInputElement;
  const file = input.files?.[0];
  if (!file) return;
  try {
    if (file.size > 200_000) throw new Error('Brouillon trop volumineux.');
    const imported = decodeMapDraft(await file.text());
    draft.value = imported;
    selected.value = { ...imported.start };
    actionMessage.value = 'Brouillon importé.';
  } catch (error) {
    actionMessage.value = error instanceof Error ? `Import refusé : ${error.message}` : 'Fichier de carte illisible.';
  } finally {
    input.value = '';
  }
}

function exportDraft() {
  const blob = new Blob([JSON.stringify(draft.value, null, 2)], { type: 'application/json' });
  const uri = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = uri;
  anchor.download = 'atelier-carte.json';
  anchor.click();
  setTimeout(() => URL.revokeObjectURL(uri), 0);
}

function launch() {
  if (errors.value.length || props.isLoading) return;
  const validDraft = decodeMapDraft(JSON.stringify(draft.value));
  emit('playtest', { ...validDraft, name: validDraft.name.trim() });
}
</script>

<template>
  <section class="atelier" aria-label="Atelier de cartes">
    <div class="atelier__header">
      <div>
        <h1>Atelier de cartes</h1>
        <p>Dessine une salle puis lance un essai avec ce personnage.</p>
      </div>
      <button type="button" class="atelier__primary" :disabled="errors.length > 0 || isLoading" @click="launch">
        {{ isLoading ? 'Lancement…' : 'Jouer la salle' }}
      </button>
    </div>

    <div class="atelier__workspace" :class="{ 'atelier__workspace--preview': showPreview }">
      <div class="atelier__controls">
        <fieldset class="atelier__settings">
          <legend>Carte</legend>
          <label>Nom <input v-model="draft.name" type="text" :maxlength="MAX_MAP_NAME" /></label>
          <label>Thème
            <select v-model="draft.theme" aria-label="Thème">
              <option v-for="(label, value) in MAP_THEMES" :key="value" :value="value">{{ label }}</option>
            </select>
          </label>
          <label>Largeur
            <input type="number" :value="draft.width" :min="MIN_MAP_SIDE" :max="MAX_MAP_SIDE"
              @change="resize('width', $event)" />
          </label>
          <label>Hauteur
            <input type="number" :value="draft.height" :min="MIN_MAP_SIDE" :max="MAX_MAP_SIDE"
              @change="resize('height', $event)" />
          </label>
        </fieldset>

        <fieldset>
          <legend>Outil</legend>
          <div class="atelier__toolbar">
            <button v-for="entry in tools" :key="entry.id" type="button"
              :aria-pressed="tool === entry.id" @click="tool = entry.id">{{ entry.label }}</button>
          </div>
          <div class="atelier__tool-option">
            <label v-if="tool === 'elevation'">Niveau
              <select v-model.number="elevation" aria-label="Niveau"><option v-for="level in [0, 1, 2, 3]" :key="level" :value="level">{{ level }}</option></select>
            </label>
            <label v-else-if="tool === 'surface'">Matière
              <select v-model="surface" aria-label="Matière">
                <option value="">Matière du thème</option>
                <option v-for="(label, value) in MAP_SURFACES" :key="value" :value="value">{{ label }}</option>
              </select>
            </label>
            <div v-else-if="tool === 'decor'" class="atelier__decor-picker">
              <label>Objet
                <select v-model="decor" aria-label="Objet">
                  <option value="">Aucun décor</option>
                  <option v-for="(label, value) in MAP_DECORS" :key="value" :value="value">{{ label }}</option>
                </select>
              </label>
              <MapDecorPreview v-if="decor" :theme="draft.theme" :prop="decor" />
            </div>
          </div>
        </fieldset>

        <p class="atelier__hint">Clique pour peindre. Au clavier : flèches pour naviguer, Entrée ou Espace pour appliquer l’outil.</p>
        <fieldset ref="gridElement" class="atelier__grid-scroll">
          <legend class="atelier__sr-only">Grille de la carte</legend>
          <div class="atelier__grid"
            :style="{ gridTemplateColumns: `repeat(${draft.width}, 2.15rem)` }">
            <template v-for="(row, y) in mapRows" :key="y">
              <button v-for="item in row" :key="item.key" type="button"
                class="atelier__cell" :class="{
                  'atelier__cell--void': !item.cell, 'atelier__cell--wall': item.cell?.blocked,
                  'atelier__cell--door': item.cell?.door, 'atelier__cell--encounter': item.cell?.encounter,
                  'atelier__cell--start': sameMapCell(item.coordinate, draft.start),
                  'atelier__cell--exit': sameMapCell(item.coordinate, draft.exit),
                  'atelier__cell--current': sameMapCell(item.coordinate, selected),
                }"
                :tabindex="sameMapCell(item.coordinate, selected) ? 0 : -1"
                :data-cell="item.key"
                :aria-label="`Case ${item.coordinate.x + 1}, ${item.coordinate.y + 1} : ${labelFor(item.coordinate, item.cell)}${item.cell ? `, niveau ${item.cell.elevation}` : ''}`"
                @focus="selected = item.coordinate"
                @click="paint(item.coordinate)" @keydown="focusCell(item.coordinate, $event)">
                {{ symbolFor(item.coordinate, item.cell) }}
              </button>
            </template>
          </div>
        </fieldset>
        <p class="atelier__hint">
          Case {{ selected.x + 1 }}, {{ selected.y + 1 }} : {{ labelFor(selected, selectedCell) }}
          <template v-if="selectedCell"> · Niveau {{ selectedCell.elevation }}</template>
          <template v-if="selectedCell?.surface"> · {{ MAP_SURFACES[selectedCell.surface as keyof typeof MAP_SURFACES] }}</template>
        </p>

        <p v-if="launchError" class="atelier__error" role="alert">{{ launchError }}</p>
        <output v-if="errors.length" class="atelier__error">
          <strong>À corriger avant le playtest</strong>
          <span v-for="error in errors" :key="error" class="atelier__error-line">{{ error }}</span>
        </output>
        <p v-else class="atelier__ready">Départ et sortie reliés.</p>

        <div class="atelier__toolbar">
          <button type="button" :aria-expanded="showPreview" @click="showPreview = !showPreview">
            {{ showPreview ? 'Masquer l’aperçu' : 'Voir l’aperçu' }}
          </button>
          <button type="button" @click="fileInput?.click()">Importer un JSON</button>
          <button type="button" @click="exportDraft">Exporter le JSON</button>
          <label :for="fileInputId" hidden>Fichier JSON de la carte</label>
          <input :id="fileInputId" ref="fileInput" type="file" accept=".json,application/json" hidden @change="importFile" />
        </div>
        <p class="atelier__hint">{{ saveMessage }}</p>
        <output v-if="actionMessage" class="atelier__hint">{{ actionMessage }}</output>
      </div>
      <div v-if="showPreview" class="atelier__preview">
        <TacticalGridMap :room="preview" interaction-locked />
      </div>
    </div>
  </section>
</template>

<style scoped>
.atelier { display: grid; gap: .75rem; min-width: 0; padding: .3rem; }
.atelier__header { display: flex; justify-content: space-between; align-items: flex-start; gap: .75rem; flex-wrap: wrap; }
.atelier__header h1, .atelier p { margin: 0; }
.atelier__header h1 { font-size: 1.28rem; }
.atelier__workspace, .atelier__controls { display: grid; align-content: start; gap: .75rem; min-width: 0; }
.atelier__workspace--preview { grid-template-columns: minmax(0, .86fr) minmax(0, 1.14fr); }
.atelier__header p, .atelier__hint { color: #bdb1c4; font-size: .82rem; }
.atelier fieldset { border: 1px solid #554b60; border-radius: .35rem; padding: .45rem .6rem .65rem; min-width: 0; margin: 0; }
.atelier legend { color: #ddc69b; font-size: .8rem; padding: 0 .28rem; }
.atelier label { display: grid; color: #e4dbe6; font-size: .82rem; gap: .24rem; }
.atelier__settings { display: grid; grid-template-columns: minmax(8rem, 1.6fr) minmax(6rem, 1fr) repeat(2, 4.5rem); gap: .45rem; }
.atelier__settings input, .atelier select { width: 100%; }
.atelier input, .atelier select, .atelier button { color: #eee5ef; background: #282131; border: 1px solid #665871; border-radius: .3rem; padding: .3rem .5rem; font: inherit; }
.atelier button { cursor: pointer; font-size: .82rem; }
.atelier button:focus-visible, .atelier input:focus-visible, .atelier select:focus-visible { outline: 2px solid #f1cd83; outline-offset: 2px; }
.atelier button:disabled { cursor: not-allowed; opacity: .48; }
.atelier button[aria-pressed="true"], .atelier .atelier__primary { color: #211a1b; background: #d3b173; border-color: #efcf97; font-weight: 650; }
.atelier__toolbar { display: flex; flex-wrap: wrap; gap: .32rem; }
.atelier__tool-option:not(:empty) { margin-top: .5rem; }
.atelier__tool-option label { max-width: 14rem; }
.atelier__decor-picker { display: flex; align-items: flex-start; gap: .65rem; }
.atelier__sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
.atelier__grid-scroll { margin: 0; padding: 0; min-inline-size: 0; overflow: auto; max-height: 24rem; border: 1px solid #584b60; border-radius: .35rem; }
.atelier__grid { display: grid; gap: 2px; width: max-content; padding: .35rem; }
.atelier .atelier__cell { width: 2.15rem; height: 2.15rem; padding: 0; background: #342d3f; }
.atelier .atelier__cell--void { color: #8a8191; border-style: dotted; background: #19161e; }
.atelier .atelier__cell--wall { color: #f5b5ad; background: #4a2d36; }
.atelier .atelier__cell--door { color: #f7d8a0; background: #504033; }
.atelier .atelier__cell--start { color: #d3f3d9; background: #2b4635; }
.atelier .atelier__cell--exit { color: #e8dcff; background: #49365d; }
.atelier .atelier__cell--encounter { color: #ffd2e6; background: #622e49; }
.atelier .atelier__cell--current { border-color: #e8c585; }
.atelier__ready { color: #b4e2be; font-size: .85rem; }
.atelier__error { color: #ffc9c4; font-size: .85rem; }
.atelier__error { display: block; }
.atelier__error-line { display: block; margin-top: .25rem; }
.atelier__preview { min-width: 0; height: min(60vh, 38rem); min-height: 24rem; overflow: hidden; border: 1px solid #665871; }
@media (max-width: 990px) { .atelier__workspace--preview { grid-template-columns: minmax(0, 1fr); } }
@media (max-width: 490px) { .atelier__settings { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
</style>
