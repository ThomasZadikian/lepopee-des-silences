<script setup lang="ts">
import { computed } from 'vue';
import type { RunPartyMemberDto, RunPartyMemberSkillDto } from '../../types/runTypes';
import EmotionalTypeBadge from '../../../combat/components/EmotionalTypeBadge.vue';
import { useEmotionalRegisterCatalog } from '../../../emotional-registers/store';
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
const equippedCount = computed(() => testSkills.value.filter(skill => skill.temporarySlot !== 'DevToolsReserve').length);
const registers = useEmotionalRegisterCatalog();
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
    <header class="test-grimoire__head">
      <div>
        <h4>Sorts de test de la traversée</h4>
        <p>{{ member.displayName }} · {{ equippedCount }} équipé{{ equippedCount === 1 ? '' : 's' }}</p>
      </div>
      <p>Sans effet sur le grimoire permanent.</p>
    </header>
    <p v-if="!testSkills.length">Aucun sort de test. Utilise DevTools → Sorts pour en ajouter.</p>
    <template v-else>
      <p v-if="isInCombat">Change les sorts de test entre deux combats.</p>
      <p v-else-if="!hasToken">Ouvre les DevTools et saisis ton jeton pour modifier les sorts de test.</p>
      <ul>
        <li v-for="skill in testSkills" :key="skill.key"
          :style="{ '--test-spell-tint': registers.definitionOf(skill.emotionalRegister)?.color }">
          <div>
            <strong>{{ skill.displayName }}</strong>
            <EmotionalTypeBadge v-if="skill.emotionalRegister" :type="skill.emotionalRegister" />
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
.test-grimoire { display:grid; gap:.9rem; }
.test-grimoire h4 { margin:0; font:600 1.3rem/1.2 Georgia,serif; }
.test-grimoire p { margin:0; color:var(--ink-3); font-size:.875rem; line-height:1.45; }
.test-grimoire__head {
  display:flex; flex-wrap:wrap; align-items:end; justify-content:space-between; gap:.55rem 1rem;
  padding-block-end:.65rem; border-bottom:1px solid var(--line-soft);
}
.test-grimoire ul { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,285px),1fr));
  gap:.65rem; padding:0; margin:0; list-style:none; }
.test-grimoire li {
  display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between; gap:.55rem 1rem;
  padding:.65rem .75rem; border:1px solid var(--line-soft);
  border-inline-start:4px solid color-mix(in srgb,var(--test-spell-tint,var(--line)) 78%,#493722); border-radius:.4rem;
  background:color-mix(in srgb,var(--test-spell-tint,var(--panel)) 15%,var(--panel));
}
.test-grimoire strong { display:block; line-height:1.3; }
.test-grimoire small { display:block; font-size:.8125rem; color:var(--ink-3); margin-top:.3rem; }
.test-grimoire [role='alert'] { color:var(--danger); }
</style>
