<script setup lang="ts">
import { computed } from 'vue';
import type { RunPartyMemberDto, RunPartyMemberSkillDto } from '../../types/runTypes';
import { useRunStore } from '../../stores/runStore';
import { devToolsApi } from '../../../devtools/api/devToolsApi';
import { useDevTools } from '../../../devtools/composables/useDevTools';

const props = defineProps<{ member: RunPartyMemberDto }>();
const runStore = useRunStore();
const { hasToken, isLoading, error, message, runAction } = useDevTools();
const testSkills = computed(() => props.member.skills.filter(
  (skill) => skill.temporarySlot === 'DevToolsReserve'
    || skill.temporarySlot === 'DevTools' || skill.temporarySlot === 'DeveloperSandbox',
));
const isInCombat = computed(() => Boolean(runStore.currentRun?.activeCombatId));

async function setEquipped(skill: RunPartyMemberSkillDto, equipped: boolean) {
  const run = runStore.currentRun;
  if (!run || isInCombat.value || isLoading.value || !hasToken.value) return;

  const memberId = props.member.id;
  await runAction(async (token) => {
    const { run: updatedRun } = await devToolsApi.setSkillEquipped(token, run.id, memberId, skill.key, equipped);
    runStore.applyTestSkillLoadout(updatedRun);
  }, equipped ? 'Sort de test équipé.' : 'Sort remis dans la réserve.');
}
</script>

<template>
  <section class="test-grimoire" aria-label="Sorts de test de la traversée">
    <h4>Sorts de test de la traversée</h4>
    <p>Pour {{ member.displayName }}. Ces sorts ne prennent pas de place dans le grimoire permanent et ne modifient pas le profil.</p>
    <p v-if="!testSkills.length">Aucun sort de test. Utilise DevTools → Sorts pour en ajouter.</p>
    <template v-else>
      <p v-if="isInCombat">Change les sorts de test entre deux combats.</p>
      <p v-else-if="!hasToken">Ouvre les DevTools et saisis ton jeton pour modifier les sorts de test.</p>
      <ul>
        <li v-for="skill in testSkills" :key="skill.key">
          <div>
            <strong>{{ skill.displayName }}</strong>
            <small>{{ skill.temporarySlot === 'DevToolsReserve' ? 'En réserve' : 'Équipé pour le prochain combat' }}</small>
          </div>
          <button type="button" class="es-btn es-btn--mint" :disabled="isLoading || isInCombat || !hasToken"
            :aria-label="`${skill.temporarySlot === 'DevToolsReserve' ? 'Équiper' : 'Déséquiper'} : ${skill.displayName}`"
            @click="setEquipped(skill, skill.temporarySlot === 'DevToolsReserve')">
            {{ skill.temporarySlot === 'DevToolsReserve' ? 'Équiper' : 'Déséquiper' }}
          </button>
        </li>
      </ul>
    </template>
    <p v-if="error" role="alert">{{ error }}</p>
    <p v-if="message" role="status">{{ message }}</p>
  </section>
</template>

<style scoped>
.test-grimoire {
  display: grid;
  gap: .55rem;
  padding: .8rem 1rem;
  border: 1px solid currentColor;
  border-radius: .4rem;
}
.test-grimoire h4, .test-grimoire p { margin: 0; }
.test-grimoire ul { display: grid; gap: .35rem; padding: 0; margin: 0; list-style: none; }
.test-grimoire li { display: flex; align-items: center; justify-content: space-between; gap: 1rem; }
.test-grimoire small { display: block; }
</style>
