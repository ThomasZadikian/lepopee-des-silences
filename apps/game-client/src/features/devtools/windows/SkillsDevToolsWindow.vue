<script setup lang="ts">
import { useId, computed, ref } from 'vue';
import type { DevToolsSkillTarget } from '../types/devToolsTypes';
import type { SkillDefinitionView } from '../../party/types/skillTypes';

const props = defineProps<{
  disabled: boolean;
  isLoading: boolean;
  characters: DevToolsSkillTarget[];
  allSkills: SkillDefinitionView[];
}>();

const emit = defineEmits<{
  unlockSkill: [characterId: string, skillKey: string];
}>();

const search = ref('');
const requestedCharacterId = ref(props.characters[0]?.id ?? '');
const selectedCharacterId = computed({
  get: () => props.characters.find(({ id }) => id === requestedCharacterId.value)?.id
    ?? props.characters[0]?.id ?? '',
  set: (id) => { requestedCharacterId.value = id; },
});
const selectedSkillKey = ref<string | null>(null);

const filteredSkills = computed(() => {
  const query = search.value.trim().toLowerCase();
  const playerSkills = props.allSkills.filter((skill) => skill.audience !== 'Enemy');
  if (!query) return playerSkills;
  return playerSkills.filter((skill) =>
    skill.displayName.toLowerCase().includes(query) ||
    skill.key.toLowerCase().includes(query) ||
    skill.category.toLowerCase().includes(query));
});

const selectedSkill = computed(() =>
  filteredSkills.value.find((skill) => skill.key === selectedSkillKey.value) ?? null);

const selectedCharacter = computed(() => props.characters.find((c) => c.id === selectedCharacterId.value));
const alreadyKnown = computed(() => selectedCharacter.value?.skills.some(
  (skill) => skill.key.toLowerCase() === selectedSkillKey.value?.toLowerCase(),
) ?? false);

function selectSkill(skill: SkillDefinitionView) {
  selectedSkillKey.value = selectedSkillKey.value === skill.key ? null : skill.key;
}

function unlock() {
  const characterId = selectedCharacterId.value;
  if (!characterId || !selectedSkill.value || alreadyKnown.value || props.disabled || props.isLoading) return;
  emit('unlockSkill', characterId, selectedSkill.value.key);
}

const searchInputId = useId();
</script>

<template>
  <div class="devtools-window">
    <header class="devtools-window__head">
      <h2>Sorts</h2>
      <p>Ajoute un sort à la réserve de test du personnage. Équipe-le ensuite dans Équipe → Grimoire, entre deux combats.</p>
    </header>

    <div class="devtools-window__body">
      <label v-if="characters.length" class="devtools-label">
        Personnage cible
        <select v-model="selectedCharacterId" class="devtools-input" :disabled="characters.length < 2 || isLoading">
          <option v-for="c in characters" :key="c.id" :value="c.id">{{ c.displayName }}</option>
        </select>
      </label>
      <p v-if="characters.length === 1" class="devtools-catalog-empty">
        Un seul membre dans cette traversée. Ajoute un allié via « Compagnons » pour le sélectionner ici.
      </p>
      <p v-else-if="characters.length === 0" class="devtools-catalog-empty">Aucun membre dans cette traversée.</p>

      <div class="devtools-catalog-layout">
        <div>
          <div class="devtools-catalog-toolbar">
            <label :for="searchInputId" class="visually-hidden">Rechercher un sort</label>
            <input :id="searchInputId" v-model="search" class="devtools-input" placeholder="Rechercher un sort…">
          </div>
          <p v-if="filteredSkills.length === 0" class="devtools-catalog-empty">Aucun sort trouvé.</p>
          <div v-else class="devtools-catalog-grid">
            <button
              v-for="skill in filteredSkills"
              :key="skill.key"
              type="button"
              class="devtools-catalog-cell"
              :class="{ 'devtools-catalog-cell--sel': selectedSkillKey === skill.key }"
              @click="selectSkill(skill)"
            >
              <span class="devtools-catalog-cell__name">{{ skill.displayName }}</span>
              <span class="devtools-catalog-cell__meta">{{ skill.category }} · {{ skill.skillType }}</span>
            </button>
          </div>
        </div>

        <div class="devtools-catalog-sheet" v-if="selectedSkill">
          <h3 class="devtools-catalog-sheet__name">{{ selectedSkill.displayName }}</h3>
          <p class="devtools-catalog-sheet__desc">{{ selectedSkill.description }}</p>
          <div class="devtools-catalog-sheet__facts">
            <span class="devtools-catalog-fact">{{ selectedSkill.category }}</span>
            <span class="devtools-catalog-fact">{{ selectedSkill.skillType }}</span>
            <span class="devtools-catalog-fact">{{ selectedSkill.targetingType }}</span>
            <span v-if="selectedSkill.manaCost > 0" class="devtools-catalog-fact">{{ selectedSkill.manaCost }} PP</span>
            <span v-if="selectedSkill.chargeCost > 0" class="devtools-catalog-fact">{{ selectedSkill.chargeCost }} charge</span>
            <span v-if="selectedSkill.basePower > 0" class="devtools-catalog-fact">Puissance {{ selectedSkill.basePower }}</span>
            <span v-if="selectedSkill.isUltimate" class="devtools-catalog-fact">Ultime</span>
          </div>
          <button
            class="devtools-btn"
            :disabled="props.disabled || props.isLoading || !selectedCharacter || alreadyKnown"
            @click="unlock"
          >
            {{ alreadyKnown ? 'Sort déjà connu' : `Ajouter pour ${selectedCharacter?.displayName ?? '…'}` }}
          </button>
        </div>
        <p v-else class="devtools-catalog-empty">Sélectionne un sort pour voir son descriptif.</p>
      </div>
    </div>
  </div>
</template>
