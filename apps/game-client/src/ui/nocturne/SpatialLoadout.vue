<script setup lang="ts">
import { companionName } from '../../shared/config/palaceHeroNames';
import { computed, defineAsyncComponent, provide } from 'vue';
import { runInspectionHero } from '../../features/runs/runInspectionHero';
import { useRunStore } from '../../features/runs/stores/runStore';
import { allowsPalaceCinematic } from '../../features/infinite-way/motionPreference';

const Talents = defineAsyncComponent(() => import('../../features/runs/components/RunPartyTalents.vue'));
const Wardrobe = defineAsyncComponent(() => import('../../features/runs/components/team-management/RunEquipmentTab.vue'));
defineProps<{ page: string }>();
const selected = defineModel<string>('selected', { required: true });
const drafts = defineModel<Record<string,string[]>>('drafts', { required: true });
provide(runInspectionHero, computed({
  get: () => selected.value || null,
  set: value => { selected.value = value ?? ''; },
}));
const store = useRunStore();
const members = computed(() => store.currentRun?.party?.members ?? []);
const member = computed(() => members.value.find(m => m.id === selected.value) ?? members.value[0]);
</script>

<template>
  <div class="nv-loadout nocturne-ui">
    <Talents v-if="page === 'talents'" v-model:drafts="drafts" :motion="allowsPalaceCinematic()" />
    <template v-else-if="member && store.currentRun">
      <div role="group" aria-label="Vestiaire">
        <button v-for="m in members" :key="m.id" :aria-pressed="member.id === m.id"
          @click="selected = m.id">{{ companionName(m.definitionKey, m.displayName) }}</button>
      </div>
      <Wardrobe :key="member.id" :run-id="store.currentRun.id" :member="member"
        :items="store.currentRun.inventoryItems ?? []" />
    </template>
  </div>
</template>
