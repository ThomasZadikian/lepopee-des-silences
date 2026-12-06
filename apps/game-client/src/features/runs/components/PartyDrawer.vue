<script setup lang="ts">
import { computed } from 'vue';
import { useRunStore } from '../stores/runStore';
import { statDescriptions } from '../../party/constants/statDescriptions';
import type { RunItemDto, RunModifierDto, RunPartyMemberDto, RunPartyMemberSkillDto } from '../types/runTypes';
import StatTooltip from '../../../shared/components/StatTooltip.vue';

const props = defineProps<{
  embedded?: boolean;
  allies: RunPartyMemberDto[] | null;
  modifiers: RunModifierDto[] | null;
  items: RunItemDto[] | null;
  caliceInfiniEnabled?: boolean;
  canUseCaliceInfini?: boolean;
}>();

defineEmits<{ close: []; openBesace: [] }>();

const runStore = useRunStore();
const inventoryKinds = computed(() => new Set(props.items?.map((item) => item.definitionKey || item.displayName)).size);

function vitalityPct(m: RunPartyMemberDto): number {
  if (!m.maxVitality) return 0;
  return Math.max(0, Math.min(100, (m.currentVitality / m.maxVitality) * 100));
}

function vitalityColor(pct: number): string {
  if (pct <= 25) return 'var(--danger-dim)';
  if (pct <= 50) return 'var(--mauve-dim)';
  return 'var(--mint-dim)';
}

const modifierTypeLabels: Record<string, string> = {
  AddStartingGuard: 'Garde initiale', StartingGuardBonus: 'Garde initiale',
  ModifyDifficultyMultiplier: 'Difficulté', NextCombatDifficultyMultiplier: 'Difficulté du prochain combat',
  PermanentCombatDifficultyBonus: 'Difficulté', CombatDifficultyMultiplier: 'Difficulté des combats',
  ModifyRewardPowerMultiplier: 'Puissance des récompenses', RewardPowerMultiplierBonus: 'Puissance des récompenses',
  RewardPowerMultiplier: 'Puissance des récompenses', ModifyAttackPower: 'Attaque', AttackPowerBonus: 'Attaque',
  ModifyDefense: 'Défense', DefenseBonus: 'Défense', ModifySpeed: 'Vitesse', SpeedBonus: 'Vitesse',
  ModifyInitiative: 'Initiative', InitiativeBonus: 'Initiative', FocusBonus: 'Focus',
  ManaBonus: 'Mana', ChargeBonus: 'Charge', DamageAmplificationBelowHpThreshold: 'Dégâts reçus à faible vitalité',
  RoomTraversalHpDrain: 'Vitalité perdue en changeant de salle', DotDurationExtension: 'Tours de dégâts continus en plus',
  AllyHealingBonus: 'Soins reçus par les alliés', LootChanceBonusPercent: 'Chance de butin',
  RoomTollAmount: 'Éclats exigés à l’entrée', MaxHpReductionPercent: 'Réduction de la vitalité maximale',
  CurrencyGainBonusPercent: 'Éclats gagnés', ItemNodeRerollCharge: 'Relance de récompense',
};
const plainModifierLabels: Record<string, string> = {
  FirstHitCritical: 'Premier coup réussi garanti critique',
  DuelDamageAsymmetry: 'Les attaques à cible unique sont renforcées ; les attaques de zone sont affaiblies',
  TapisPropreEnabled: 'Pas d’attaque au premier tour de chaque combattant',
  ConsumablesRestrictedInCombat: 'Consommables interdits en combat',
  ThirdCupHealCorruptionEnabled: 'Un soin peut être altéré par la troisième tasse',
  TurnOrderLock: 'Ordre des tours verrouillé',
  TurnOrderReverse: 'Ordre des tours inversé',
  AttackTypeOverride: 'Registre d’attaque modifié',
  RoomClimate: 'Climat de la salle modifié',
  HitCounterDoubleDamage: 'Certains coups comptés infligent des dégâts doublés',
  MirrorCombatCopy: 'Un double de combat apparaît',
  SuspendSevereLaws: 'Lois sévères suspendues',
  CruelDestinyForEveryone: 'Une destinée cruelle touche les deux camps',
  ReputationChangeDoubled: 'Variations de réputation doublées',
  WoundHealingBlocked: 'Certains liens ne peuvent pas être réparés',
  SilenceDuActive: 'Silence dû : coups physiques renforcés et sorts plus coûteux',
  PostDeathBasicAttackOnly: 'Après un K.O., le prochain combattant ne peut que faire une attaque de base',
  AbondanceExtraChoiceEnabled: 'Un choix de récompense supplémentaire',
  PresentationsEnabled: 'Les ennemis annoncent leur première action',
  MiroirEnabled: 'Le premier sort allié est copié par un ennemi',
  SkillForgotten: 'Un sort reste oublié pour l’étage',
  ForcedWeatherPlan: 'Climat imposé dans les prochaines salles',
  UpcomingRoomNamesRevealEnabled: 'Les prochaines salles sont révélées',
};

function modifierLabel(mod: RunModifierDto): string {
  const plain = plainModifierLabels[mod.type];
  if (plain) return plain;
  const label = modifierTypeLabels[mod.type];
  if (!label) return 'Effet actif';
  const sign = mod.value >= 0 ? '+' : '';
  return `${label} ${sign}${new Intl.NumberFormat('fr-FR').format(mod.value)}`;
}

function durationLabel(d: string): string {
  const map: Record<string, string> = {
    UntilRunEnds: 'Traversée entière',
    UntilFloorEnds: 'Jusqu’à la fin de l’étage',
    Permanent: 'Permanent',
    PermanentCandidate: 'À confirmer en fin de traversée',
    UntilRoomEnd: 'Jusqu’à la fin de la salle',
    UntilRoomEnds: 'Jusqu’à la fin de la salle',
    UntilCombatEnd: 'Jusqu’à la fin du combat',
    NextCombatOnly: 'Prochain combat',
    NextRewardOnly: 'Prochaine récompense',
    Immediate: 'Immédiat',
  };
  return map[d] ?? 'Durée non précisée';
}

function sourceLabel(s: string): string {
  const map: Record<string, string> = {
    PalaceLaw: 'Loi du Palais',
    Curse:     'Malédiction',
    Item:      'Objet',
    Event:     'Événement',
  };
  return map[s] ?? s;
}

function rarityTone(rarity: string): string {
  const r = rarity.toLowerCase();
  if (r.includes('epic') || r.includes('épic') || r.includes('relique')) return 'pd-chip--mint';
  if (r.includes('rare')) return 'pd-chip--mauve';
  return '';
}

const temporarySlots = [
  { key: 'Temporary1', label: 'Temp. I' },
  { key: 'Temporary2', label: 'Temp. II' },
  { key: 'Grimoire', label: 'Temp. III' },
] as const;

function visibleSkills(member: RunPartyMemberDto) {
  return member.skills?.filter((skill) => skill.temporarySlot !== 'DevToolsReserve') ?? [];
}

function temporarySkill(
  member: RunPartyMemberDto,
  slot: typeof temporarySlots[number]['key'],
) {
  return member.skills?.find((skill) => skill.temporarySlot === slot);
}
function temporaryLabel(slot: RunPartyMemberSkillDto['temporarySlot']): string | undefined {
  switch (slot) {
    case 'Temporary1': return 'Temp. I';
    case 'Temporary2': return 'Temp. II';
    case 'Grimoire': return 'Temp. III';
    case 'DevTools':
    case 'DeveloperSandbox': return 'Test';
  }
}
</script>

<template>
  <aside class="party-drawer" :class="{ 'carnet-embedded': embedded }" aria-label="Équipe">
    <button v-if="!embedded" class="party-drawer__close" @click="$emit('close')" aria-label="Fermer">✕</button>

    <div class="party-drawer__head-row">
      <span class="party-drawer__kicker">Équipe</span>
    </div>

    <div class="party-drawer__body">

      <!-- ── Alliés ── -->
      <section class="party-drawer__section">
        <header class="party-drawer__section-head">
          <h3 class="party-drawer__section-title">Alliés</h3>
          <span v-if="allies?.length" class="party-drawer__count">{{ allies.length }}</span>
        </header>

        <div v-if="allies && allies.length" class="party-drawer__roster">
          <article
            v-for="member in allies"
            :key="member.id"
            class="party-card"
            :class="{ 'party-card--defeated': member.isDefeated }"
          >
            <div class="party-card__top">
              <div class="party-card__name">
                <h4 class="party-card__displayname">{{ member.displayName }}</h4>
                <span v-if="member.isDefeated" class="pd-chip pd-chip--danger">KO</span>
                <span v-else class="pd-chip">{{ member.isActive ? 'Principal' : 'Allié' }}</span>
              </div>

              <div class="party-card__stats">
                <span class="party-card__stat">
                  <span class="party-card__stat-k">Vitalité</span>
                  <span class="party-card__stat-v" :style="{ color: vitalityColor(vitalityPct(member)) }">
                    {{ member.currentVitality }} / {{ member.maxVitality }}
                  </span>
                </span>
                <span v-if="member.guard > 0" class="party-card__stat">
                  <span class="party-card__stat-k">Garde</span>
                  <span class="party-card__stat-v">{{ member.guard }}</span>
                </span>
                <span class="party-card__stat">
                  <StatTooltip :text="statDescriptions.Mana" placement="bottom">
                    <span class="party-card__stat-k">Mana</span>
                  </StatTooltip>
                  <span class="party-card__stat-v">{{ member.mana }}</span>
                </span>
                <span v-if="member.charge > 0" class="party-card__stat">
                  <StatTooltip text="Jauge de combat limitée à 5, générée par les actions utiles pendant le combat." placement="bottom">
                    <span class="party-card__stat-k">Charge</span>
                  </StatTooltip>
                  <span class="party-card__stat-v">{{ member.charge }}</span>
                </span>
              </div>
            </div>

            <!-- Vitality bar -->
            <div class="party-card__bar-track" role="meter" :aria-label="`Vitalité : ${member.displayName}`"
              :aria-valuemin="0" :aria-valuemax="Math.max(member.maxVitality, 1)"
              :aria-valuenow="Math.min(Math.max(member.currentVitality, 0), Math.max(member.maxVitality, 1))"
              :aria-valuetext="`${member.currentVitality} sur ${member.maxVitality}`">
              <div
                class="party-card__bar-fill"
                :style="{
                  width: vitalityPct(member) + '%',
                  background: vitalityColor(vitalityPct(member)),
                }"
              />
            </div>

            <details class="party-card__loadout">
              <summary>Sorts de combat <span>{{ visibleSkills(member).length }}</span></summary>
              <p v-if="!visibleSkills(member).length" class="party-card__spells-empty">Aucun sort équipé.</p>
              <div v-else class="party-card__skills">
                <span
                  v-for="skill in visibleSkills(member)"
                  :key="skill.key"
                  class="party-card__skill"
                  :class="{ 'party-card__skill--temporary': temporaryLabel(skill.temporarySlot) }"
                >
                  {{ skill.displayName }}
                  <small v-if="temporaryLabel(skill.temporarySlot)">{{ temporaryLabel(skill.temporarySlot) }}</small>
                </span>
              </div>
              <div class="party-card__temporary-slots" aria-label="Compétences temporaires">
                <span
                  v-for="slot in temporarySlots"
                  :key="slot.key"
                  class="party-card__temporary-slot"
                  :class="{ 'party-card__temporary-slot--filled': temporarySkill(member, slot.key) }"
                >
                  <small>{{ slot.label }}</small>
                  {{ temporarySkill(member, slot.key)?.displayName ?? 'Libre' }}
                </span>
              </div>
            </details>
          </article>
        </div>

        <p v-else class="party-drawer__empty">
          Aucun allié dans la traversée.
        </p>
      </section>

      <!-- ── Calice infini ── -->
      <section v-if="caliceInfiniEnabled" class="party-drawer__section">
        <button
          type="button"
          class="party-drawer__manage-btn"
          :disabled="!canUseCaliceInfini"
          :title="canUseCaliceInfini ? 'Calice infini' : 'Calice infini — en recharge'"
          @click="runStore.useCaliceInfini()"
        >
          Utiliser le Calice infini
        </button>
      </section>

      <!-- ── Modificateurs actifs ── -->
      <section v-if="modifiers && modifiers.length" class="party-drawer__section">
        <h3 class="party-drawer__section-title">Modificateurs actifs</h3>
        <ul class="party-drawer__list">
          <li v-for="mod in modifiers" :key="mod.id" class="party-drawer__mod">
            <span class="party-drawer__mod-label">{{ modifierLabel(mod) }}</span>
            <span class="party-drawer__mod-meta">
              {{ durationLabel(mod.duration) }} · {{ sourceLabel(mod.sourceType) }}
            </span>
          </li>
        </ul>
      </section>

      <section v-if="embedded" class="party-drawer__besace" aria-label="Besace de traversée">
        <div>
          <h3 class="party-drawer__section-title">Besace</h3>
          <p v-if="!inventoryKinds">Aucun objet collecté.</p>
          <p v-else>{{ inventoryKinds }} {{ inventoryKinds === 1 ? 'type d’objet collecté' : 'types d’objets collectés' }}</p>
        </div>
        <button type="button" class="party-drawer__manage-btn" @click="$emit('openBesace')">Ouvrir la Besace <span aria-hidden="true">→</span></button>
      </section>
      <section v-else-if="items && items.length" class="party-drawer__section">
        <h3 class="party-drawer__section-title">Objets de run</h3>
        <ul class="party-drawer__list">
          <li v-for="item in items" :key="item.id" class="party-drawer__item">
            <div class="party-drawer__item-top">
              <span :class="['pd-chip', rarityTone(item.rarity)]">{{ item.rarity }}</span>
              <span class="party-drawer__item-name">{{ item.displayName }}</span>
              <span v-if="item.quantity > 1" class="party-drawer__item-qty">×{{ item.quantity }}</span>
            </div>
            <p v-if="item.description" class="party-drawer__item-desc">{{ item.description }}</p>
          </li>
        </ul>
      </section>

      <p v-if="!allies?.length && !modifiers?.length && !items?.length" class="party-drawer__empty">
        Aucune donnée d'équipe disponible.
      </p>
    </div>
  </aside>
</template>

<style scoped>
.party-drawer {
  position: fixed;
  top: 0;
  left: 0;
  bottom: 0;
  /* Au-dessus du plateau et de ses commandes. */
  z-index: 300;
  width: 380px;
  display: flex;
  flex-direction: column;
  background: var(--panel);
  border-right: 1px solid var(--line);
  padding: 24px 22px;
  overflow-y: auto;
  animation: party-drawer-slide .35s cubic-bezier(0.5, 0, 0.5, 1);
}

@keyframes party-drawer-slide {
  from { transform: translateX(-100%); }
  to { transform: translateX(0); }
}

.party-drawer__close {
  all: unset;
  position: absolute;
  top: 16px;
  right: 16px;
  cursor: pointer;
  color: var(--ink-4);
  font-size: 12px;
  padding: 4px;
  transition: color .15s;
}

.party-drawer__close:hover { color: var(--mint-dim); }

.party-drawer__head-row { margin-bottom: 16px; }

.party-drawer__kicker {
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: .14em;
  text-transform: uppercase;
  color: var(--ink-4);
}

.party-drawer__body {
  flex: 1;
  display: flex;
  flex-direction: column;
  gap: 20px;
}

/* ── Sections ── */
.party-drawer__section {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.party-drawer__section-title {
  font-family: var(--font-mono);
  font-size: 9.5px;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--ink-4);
  padding-bottom: 6px;
  border-bottom: 1px solid var(--line-soft);
  margin: 0;
}

.party-drawer__empty {
  font-family: var(--font-mono);
  font-size: 11px;
  color: var(--ink-4);
  font-style: italic;
}

.party-drawer__manage-btn {
  width: 100%;
  padding: 9px 14px;
  border: 1px solid var(--mint-dim);
  background: transparent;
  color: var(--mint-dim);
  font-family: var(--font);
  font-size: 10.5px;
  letter-spacing: 0.1em;
  text-transform: uppercase;
  cursor: pointer;
  transition: opacity .15s;
}

.party-drawer__manage-btn:hover:not(:disabled) { opacity: .8; }

.party-drawer__manage-btn:disabled {
  color: var(--ink-5);
  border-color: var(--line);
  cursor: not-allowed;
}

.party-drawer__list {
  list-style: none;
  padding: 0;
  margin: 0;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

/* ── Party card (ally) ── */
.party-card {
  padding: 10px 12px;
  border: 1px solid var(--line-soft);
  background: var(--panel-2);
  display: flex;
  flex-direction: column;
  gap: 6px;
  transition: opacity .2s;
}

.party-card--defeated { opacity: 0.5; }

.party-card__top {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.party-card__name {
  display: flex;
  align-items: center;
  gap: 6px;
}

.party-card__displayname {
  font-family: var(--font-display);
  font-style: italic;
  font-size: 14px;
  color: var(--ink);
  flex: 1;
}

.party-card__stats {
  display: flex;
  gap: 12px;
  flex-wrap: wrap;
}

.party-card__stat {
  display: flex;
  gap: 4px;
  align-items: baseline;
}

.party-card__stat-k {
  font-family: var(--font-mono);
  font-size: 8.5px;
  letter-spacing: 0.1em;
  text-transform: uppercase;
  color: var(--ink-4);
}

.party-card__stat-v {
  font-family: var(--font-mono);
  font-size: 11px;
  color: var(--ink-3);
}

.party-card__bar-track {
  height: 2px;
  background: var(--line-soft);
  overflow: hidden;
}

.party-card__bar-fill {
  height: 100%;
  transition: width .3s ease, background .3s ease;
}

.party-card__skills {
  display: flex;
  gap: 4px;
  flex-wrap: wrap;
}

.party-card__skill {
  font-family: var(--font-mono);
  font-size: 9px;
  letter-spacing: 0.06em;
  text-transform: uppercase;
  color: var(--ink-4);
  border: 1px solid var(--line-soft);
  padding: 1px 5px;
}

.party-card__skill small {
  margin-left: 4px;
  color: var(--mint-dim);
  font-size: 8px;
}

.party-card__skill--temporary {
  border-color: var(--mint-dim);
  color: var(--ink-3);
}

.party-card__temporary-slots {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 4px;
}

.party-card__temporary-slot {
  display: flex;
  flex-direction: column;
  min-width: 0;
  padding: 4px 5px;
  border: 1px dashed var(--line-soft);
  color: var(--ink-4);
  font-size: 9px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.party-card__temporary-slot small {
  color: var(--mint-dim);
  font-family: var(--font-mono);
  letter-spacing: 0.08em;
  text-transform: uppercase;
}

.party-card__temporary-slot--filled {
  border-style: solid;
  border-color: var(--mint-dim);
  color: var(--ink-3);
}

/* ── Chips ── */
.pd-chip {
  font-size: 9px;
  letter-spacing: .06em;
  text-transform: uppercase;
  padding: 2px 6px;
  border: 1px solid var(--ink-5);
  color: var(--ink-4);
  flex-shrink: 0;
}

.pd-chip--mint { border-color: var(--mint-dim); color: var(--mint-dim); }
.pd-chip--mauve { border-color: var(--mauve-dim); color: var(--mauve-dim); }
.pd-chip--danger { border-color: var(--danger-dim); color: var(--danger-dim); }

/* ── Modifiers ── */
.party-drawer__mod {
  display: flex;
  justify-content: space-between;
  align-items: baseline;
  gap: 8px;
  padding: 4px 0;
  border-bottom: 1px solid var(--line-soft);
  font-size: 12px;
}

.party-drawer__mod-label { color: var(--ink-3); flex: 1; }

.party-drawer__mod-meta {
  font-family: var(--font-mono);
  font-size: 10px;
  color: var(--ink-4);
}

/* ── Items ── */
.party-drawer__item {
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.party-drawer__item-top {
  display: flex;
  align-items: center;
  gap: 6px;
}

.party-drawer__item-name {
  font-size: 12.5px;
  color: var(--ink-3);
  flex: 1;
}

.party-drawer__item-qty {
  font-family: var(--font-mono);
  font-size: 11px;
  color: var(--ink-4);
}

.party-drawer__item-desc {
  font-size: 11.5px;
  color: var(--ink-4);
  margin: 0;
  padding-left: 4px;
}


.party-drawer__section-head, .party-drawer__besace {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: .75rem;
  padding-bottom: .45rem;
  border-bottom: 1px solid var(--line-soft);
}
.party-drawer__section-title { font: 600 1.05rem/1.3 var(--font); text-transform: none; letter-spacing: 0; color: var(--ink); }
.party-drawer__section-head .party-drawer__section-title,
.party-drawer__besace .party-drawer__section-title { border: 0; padding: 0; }
.party-drawer__count { min-width: 1.75rem; padding: .18rem .4rem; border: 1px solid var(--line); border-radius: 2rem; text-align: center; }
.party-drawer__roster {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 17.5rem), 1fr));
  align-items: start;
  gap: .9rem;
}
.party-card {
  min-width: 0;
  padding: clamp(1rem, 1.8vw, 1.45rem);
  gap: .8rem;
  border-radius: 7px;
}
.party-card--defeated { opacity: 1; border-inline-start: 4px solid var(--danger-dim); }
.party-card__top { gap: .85rem; }
.party-card__name { flex-wrap: wrap; gap: .45rem .8rem; }
.party-card__displayname { margin: 0; font: 400 clamp(1.45rem, 2.45vw, 2rem)/1.1 var(--font-display); color: var(--ink); }
.party-card__stats { display: grid; grid-template-columns: repeat(auto-fit, minmax(3.5rem, 1fr)); gap: .45rem .65rem; }
.party-card__stat { flex-direction: column; align-items: start; gap: .1rem; }
.party-card__stat-k, .party-card__stat-v { font-family: var(--font); text-transform: none; letter-spacing: 0; }
.party-card__stat-k { font-size: .865rem; color: var(--ink-3); }
.party-card__stat-v { font-size: 1.125rem; font-weight: 700; font-variant-numeric: tabular-nums; color: var(--ink); }
.party-card__bar-track { height: 7px; border-radius: 1rem; background: var(--line-soft); }
.party-card__bar-fill { border-radius: inherit; }
.party-card__loadout { border-top: 1px solid var(--line-soft); padding-top: .6rem; }
.party-card__loadout summary { cursor: pointer; font-size: .875rem; font-weight: 650; color: var(--ink-2); padding-block: .2rem; }
.party-card__loadout summary span { margin-inline-start: .4rem; color: var(--mint-dim); font-variant-numeric: tabular-nums; }
.party-card__loadout[open] summary { margin-bottom: .7rem; }
.party-card__spells-empty { margin: .2rem 0 .6rem; font-size: .9rem; color: var(--ink-3); }
.party-card__skills { gap: .35rem; margin-bottom: .65rem; }
.party-card__skill { font: 500 .875rem/1.3 var(--font); text-transform: none; letter-spacing: 0; padding: .25rem .4rem; border-radius: 4px; color: var(--ink-2); }
.party-card__skill small, .party-card__temporary-slot small { font-size: .75rem; }
.party-card__temporary-slots { grid-template-columns: repeat(auto-fit, minmax(min(100%, 6rem), 1fr)); gap: .45rem; }
.party-card__temporary-slot { font-size: .865rem; padding: .35rem .5rem; white-space: normal; color: var(--ink-2); }
.pd-chip { font: 600 .78rem/1.25 var(--font); letter-spacing: 0; text-transform: none; padding: .22rem .5rem; border-radius: 1rem; }
.party-drawer__manage-btn {
  width: auto;
  min-height: 2.45rem;
  align-self: flex-start;
  font: 650 .9rem/1.2 var(--font);
  text-transform: none;
  letter-spacing: 0;
  border-radius: 5px;
}
.party-drawer__besace { border-bottom: 0; border-top: 1px solid var(--line-soft); padding-top: .85rem; }
.party-drawer__besace p { margin: .2rem 0 0; font-size: .9rem; color: var(--ink-3); }
.party-drawer__mod { flex-wrap: wrap; font-size: .95rem; }
.party-drawer__mod-meta, .party-drawer__empty { font: .865rem/1.4 var(--font); color: var(--ink-3); }

@media (prefers-reduced-motion: reduce) {
  .party-drawer { animation: none; }
}
</style>
