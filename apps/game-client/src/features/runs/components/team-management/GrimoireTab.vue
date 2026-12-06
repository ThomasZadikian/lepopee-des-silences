<script setup lang="ts">
import { useId, computed, onMounted, ref, watch, type ComputedRef } from 'vue';
import type { PlayerCharacterView } from '../../../party/types/playerTypes';
import type { SkillDefinitionView } from '../../../party/types/skillTypes';
import { usePlayerStore } from '../../../party/stores/playerStore';
import { useRunStore } from '../../stores/runStore';
import { skillsApi } from '../../../party/api/skillsApi';
import { categoryLabel } from './grimoireDisplay';
import GrimoireSkillCard from './GrimoireSkillCard.vue';
import GrimoirePaginationControls from './GrimoirePaginationControls.vue';

const props = defineProps<{ character: PlayerCharacterView }>();

const playerStore = usePlayerStore();
const runStore = useRunStore();

const allSkills = ref<SkillDefinitionView[]>([]);
const isLoadingSkills = ref(false);
const loadError = ref<string | null>(null);

onMounted(loadSkills);

async function loadSkills() {
  isLoadingSkills.value = true;
  loadError.value = null;
  try {
    const response = await skillsApi.listActive();
    // Défensif : le serveur exclut déjà les sorts Audience "Enemy" de cette réponse, mais le
    // Grimoire ne doit jamais dépendre uniquement de ce filtre pour rester correct côté joueur.
    allSkills.value = response.skills.filter((skill) => skill.audience !== 'Enemy');
  } catch (caught) {
    loadError.value = caught instanceof Error ? caught.message : 'Chargement du grimoire impossible.';
  } finally {
    isLoadingSkills.value = false;
  }
}

// ── Recherche + tri ──
const PAGE_SIZE = 6;
const searchQuery = ref('');
const sortMode = ref<'alphabetical' | 'category'>('alphabetical');

const sortedSkills = computed(() => {
  const list = [...allSkills.value];
  if (sortMode.value === 'category') {
    list.sort((a, b) => {
      const categoryCompare = categoryLabel(a.effectType).localeCompare(categoryLabel(b.effectType));
      return categoryCompare !== 0 ? categoryCompare : a.displayName.localeCompare(b.displayName);
    });
  } else {
    list.sort((a, b) => a.displayName.localeCompare(b.displayName));
  }
  return list;
});

const filteredSkills = computed(() => {
  const query = searchQuery.value.trim().toLowerCase();
  if (!query) return sortedSkills.value;
  return sortedSkills.value.filter((skill) => skill.displayName.toLowerCase().includes(query));
});

const knownKeys = computed(() => new Set(props.character.skills.map((s) => s.skillKey)));

function isIncompatible(skill: SkillDefinitionView): boolean {
  return !skill.compatibleCharacterDefinitionKeys.some(
    (key) => key.toLowerCase() === props.character.definitionKey.toLowerCase(),
  );
}

// ── Staged equip/unequip state ("Valider les choix") ──
const pendingEquippedKeys = ref<Set<string>>(new Set());

function resetPendingFromCharacter() {
  pendingEquippedKeys.value = new Set(
    props.character.skills.filter((s) => s.isEquipped).map((s) => s.skillKey),
  );
}

resetPendingFromCharacter();
watch(() => props.character.id, resetPendingFromCharacter);

const hasPendingChanges = computed(() => {
  const committed = new Set(props.character.skills.filter((s) => s.isEquipped).map((s) => s.skillKey));
  if (committed.size !== pendingEquippedKeys.value.size) return true;
  for (const key of committed) {
    if (!pendingEquippedKeys.value.has(key)) return true;
  }
  return false;
});

const isLoadoutFull = computed(
  () => pendingEquippedKeys.value.size >= props.character.maxEquippedSkills,
);

function togglePending(skillKey: string) {
  const next = new Set(pendingEquippedKeys.value);
  if (next.has(skillKey)) {
    next.delete(skillKey);
  } else {
    if (isLoadoutFull.value) return;
    const skill = allSkills.value.find((s) => s.key === skillKey);
    if (skill && isIncompatible(skill)) return;
    next.add(skillKey);
  }
  pendingEquippedKeys.value = next;
}

// ── Sections : Équipés / Disponibles / Verrouillés ──
const equippedSkills = computed(() =>
  filteredSkills.value.filter((skill) => pendingEquippedKeys.value.has(skill.key)),
);
const availableSkills = computed(() =>
  filteredSkills.value.filter((skill) => knownKeys.value.has(skill.key) && !pendingEquippedKeys.value.has(skill.key)),
);
const lockedSkills = computed(() =>
  filteredSkills.value.filter((skill) => !knownKeys.value.has(skill.key)),
);

function useSectionPagination(items: ComputedRef<SkillDefinitionView[]>) {
  const currentPage = ref(1);
  const totalPages = computed(() => Math.max(1, Math.ceil(items.value.length / PAGE_SIZE)));
  const pageItems = computed(() => {
    const start = (currentPage.value - 1) * PAGE_SIZE;
    return items.value.slice(start, start + PAGE_SIZE);
  });

  watch(totalPages, (newTotal) => {
    if (currentPage.value > newTotal) currentPage.value = newTotal;
  });

  function goToPreviousPage() {
    if (currentPage.value > 1) currentPage.value -= 1;
  }

  function goToNextPage() {
    if (currentPage.value < totalPages.value) currentPage.value += 1;
  }

  return { currentPage, totalPages, pageItems, goToPreviousPage, goToNextPage };
}

const equippedPage = useSectionPagination(equippedSkills);
const availablePage = useSectionPagination(availableSkills);
const lockedPage = useSectionPagination(lockedSkills);

watch([sortMode, searchQuery], () => {
  equippedPage.currentPage.value = 1;
  availablePage.currentPage.value = 1;
  lockedPage.currentPage.value = 1;
});

const isSaving = ref(false);
const saveError = ref<string | null>(null);

async function validateChoices() {
  const committed = new Set(props.character.skills.filter((s) => s.isEquipped).map((s) => s.skillKey));
  const toEquip = [...pendingEquippedKeys.value].filter((key) => !committed.has(key));
  const toUnequip = [...committed].filter((key) => !pendingEquippedKeys.value.has(key));

  if (toEquip.length === 0 && toUnequip.length === 0) return;

  isSaving.value = true;
  saveError.value = null;
  try {
    for (const key of toUnequip) {
      await playerStore.unequipSkill(props.character.id, key);
    }
    for (const key of toEquip) {
      await playerStore.equipSkill(props.character.id, key);
    }
    if (playerStore.error) {
      saveError.value = playerStore.error;
      return;
    }
    if (runStore.currentRun) {
      await runStore.syncPartySkills();
    }
    resetPendingFromCharacter();
  } finally {
    isSaving.value = false;
  }
}

function cancelChoices() {
  resetPendingFromCharacter();
}

const searchInputId = useId();
const lockedSection = ref<HTMLDetailsElement | null>(null);
watch(searchQuery, (query) => {
  if (query.trim() && lockedSection.value) lockedSection.value.open = true;
});
</script>

<template>
  <div class="grimoire-root">
    <p v-if="loadError" class="grimoire-error">{{ loadError }}</p>
    <p v-if="saveError" class="grimoire-error">{{ saveError }}</p>

    <header class="grimoire-header">
      <div class="grimoire-header__identity">
        <h3 class="grimoire-title">Livre de sorts</h3>
        <span class="grimoire-count" aria-live="polite">{{ pendingEquippedKeys.size }} / {{ character.maxEquippedSkills }} équipés</span>
      </div>
      <div class="grimoire-actions">
        <button
          type="button"
          class="grimoire-btn grimoire-btn--ghost"
          :disabled="!hasPendingChanges || isSaving"
          @click="cancelChoices"
        >
          Annuler
        </button>
        <button
          type="button"
          class="grimoire-btn grimoire-btn--primary"
          :disabled="!hasPendingChanges || isSaving"
          @click="validateChoices"
        >
          {{ isSaving ? 'Validation…' : 'Valider les choix' }}
        </button>
      </div>
    </header>

    <div v-if="!isLoadingSkills" class="grimoire-toolbar">
      <label :for="searchInputId" class="visually-hidden">Rechercher un sort</label>
      <input :id="searchInputId"
        v-model="searchQuery"
        type="search"
        class="grimoire-search"
        placeholder="Rechercher un sort…"
      />
      <label class="grimoire-sort">
        Trier par
        <select v-model="sortMode" class="grimoire-sort__select">
          <option value="alphabetical">Alphabétique</option>
          <option value="category">Catégorie d'effet</option>
        </select>
      </label>
    </div>

    <p v-if="isLoadingSkills" class="grimoire-empty">Chargement du grimoire…</p>

    <template v-else>
      <div class="grimoire-deck">
      <section class="grimoire-section grimoire-section--equipped">
        <header class="grimoire-section__head">
          <h4 class="grimoire-section__title">Sorts équipés</h4>
          <span class="grimoire-section__count">{{ pendingEquippedKeys.size }} / {{ character.maxEquippedSkills }}</span>
        </header>
        <p v-if="!equippedSkills.length" class="grimoire-empty">
          {{ searchQuery ? 'Aucun sort équipé ne correspond à la recherche.' : 'Aucun sort équipé pour le moment.' }}
        </p>
        <div v-else class="grimoire-grid">
          <GrimoireSkillCard
            v-for="skill in equippedPage.pageItems.value"
            :key="skill.key"
            :skill="skill"
            :is-known="true"
            :is-equipped="true"
            :disabled="false"
            @toggle-equip="togglePending"
          />
        </div>
        <GrimoirePaginationControls
          v-if="equippedPage.totalPages.value > 1"
          :current-page="equippedPage.currentPage.value"
          :total-pages="equippedPage.totalPages.value"
          @previous="equippedPage.goToPreviousPage"
          @next="equippedPage.goToNextPage"
        />
      </section>

      <section class="grimoire-section grimoire-section--available">
        <header class="grimoire-section__head">
          <h4 class="grimoire-section__title">Sorts disponibles</h4>
          <span class="grimoire-section__count">{{ availableSkills.length }}</span>
        </header>
        <p v-if="!availableSkills.length" class="grimoire-empty">
          {{ searchQuery ? 'Aucun sort disponible ne correspond à la recherche.' : 'Aucun sort disponible pour le moment.' }}
        </p>
        <div v-else class="grimoire-grid">
          <GrimoireSkillCard
            v-for="skill in availablePage.pageItems.value"
            :key="skill.key"
            :skill="skill"
            :is-known="true"
            :is-equipped="false"
            :disabled="isLoadoutFull || isIncompatible(skill)"
            :archetype-incompatible="isIncompatible(skill)"
            @toggle-equip="togglePending"
          />
        </div>
        <GrimoirePaginationControls
          v-if="availablePage.totalPages.value > 1"
          :current-page="availablePage.currentPage.value"
          :total-pages="availablePage.totalPages.value"
          @previous="availablePage.goToPreviousPage"
          @next="availablePage.goToNextPage"
        />
      </section>

      </div>

      <details ref="lockedSection" class="grimoire-section grimoire-section--locked">
        <summary class="grimoire-locked-summary">
          <span>Sorts verrouillés</span>
          <span class="grimoire-section__count">{{ lockedSkills.length }}</span>
        </summary>
        <p v-if="!lockedSkills.length" class="grimoire-empty">
          {{ searchQuery ? 'Aucun sort verrouillé ne correspond à la recherche.' : 'Tous les sorts sont débloqués !' }}
        </p>
        <div v-else class="grimoire-grid">
          <GrimoireSkillCard
            v-for="skill in lockedPage.pageItems.value"
            :key="skill.key"
            :skill="skill"
            :is-known="false"
            :is-equipped="false"
            :disabled="true"
            @toggle-equip="togglePending"
          />
        </div>
        <GrimoirePaginationControls
          v-if="lockedPage.totalPages.value > 1"
          :current-page="lockedPage.currentPage.value"
          :total-pages="lockedPage.totalPages.value"
          @previous="lockedPage.goToPreviousPage"
          @next="lockedPage.goToNextPage"
        />
      </details>
    </template>
  </div>
</template>

<style scoped>
.grimoire-root { display: grid; gap: 1.05rem; }
.grimoire-header, .grimoire-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: .75rem 1rem;
}
.grimoire-header__identity { display: flex; align-items: center; flex-wrap: wrap; gap: .55rem .85rem; }
.grimoire-title { font: 400 clamp(1.45rem, 3vw, 2rem)/1.12 var(--font-display); color: var(--ink); margin: 0; }
.grimoire-count, .grimoire-section__count {
  color: var(--mint-dim);
  font-size: .865rem;
  font-weight: 650;
  font-variant-numeric: tabular-nums;
}
.grimoire-actions { display: flex; flex-wrap: wrap; gap: .5rem; }
.grimoire-btn, .grimoire-search, .grimoire-sort__select {
  min-height: 2.45rem;
  border: 1px solid var(--line);
  border-radius: 5px;
  background: var(--panel);
  color: var(--ink);
  padding: .45rem .8rem;
  font: .9rem/1.3 var(--font);
}
.grimoire-btn { font-weight: 650; cursor: pointer; }
.grimoire-btn:disabled { opacity: .63; cursor: not-allowed; }
.grimoire-btn--primary { background: #254c3e; border-color: #254c3e; color: #fff1cd; }
.grimoire-btn--primary:not(:disabled):hover { background: #386555; }
.grimoire-btn--ghost:not(:disabled):hover { border-color: var(--mint-dim); }
.grimoire-search { flex: 1; min-width: min(100%, 12rem); }
.grimoire-search::placeholder { color: var(--ink-3); }
.grimoire-sort { display: flex; align-items: center; gap: .45rem; color: var(--ink-2); font-size: .875rem; }
.grimoire-deck {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 20rem), 1fr));
  align-items: start;
  gap: .85rem;
}
.grimoire-section {
  display: flex;
  flex-direction: column;
  gap: .7rem;
  min-width: 0;
  padding: clamp(.85rem, 1.4vw, 1.15rem);
  border: 1px solid var(--line);
  border-radius: 8px;
  background: var(--panel);
}
.grimoire-section--equipped { border-top: 3px solid var(--mint-dim); }
.grimoire-section--available { border-top: 3px solid var(--gold); }
.grimoire-section__head { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: .4rem; }
.grimoire-section__title, .grimoire-locked-summary { font: 700 1rem/1.35 var(--font); color: var(--ink); margin: 0; }
.grimoire-section--locked { display: block; }
.grimoire-locked-summary { cursor: pointer; }
.grimoire-locked-summary .grimoire-section__count { margin-inline-start: .45rem; }
.grimoire-section--locked[open] .grimoire-locked-summary { margin-bottom: .85rem; }
.grimoire-section--locked .grimoire-grid { grid-template-columns: repeat(auto-fit, minmax(min(100%, 17.5rem), 1fr)); }
.grimoire-grid { display: grid; gap: .65rem; }
.grimoire-empty, .grimoire-error { font-size: .925rem; margin: 0; }
.grimoire-empty { color: var(--ink-3); }
.grimoire-error { color: var(--danger-dim); }
</style>
