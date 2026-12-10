<script setup lang="ts">
import { computed } from 'vue';
import { useRunStore } from '../stores/runStore';
import type { RunItemDto, RunModifierDto, RunPartyMemberDto } from '../types/runTypes';
import { itemRarityMeta } from '../../../shared/theme/typeColors';
import PalaceWardrobePortrait from './team-management/PalaceWardrobePortrait.vue';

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
const activeModifiers = computed(() => (props.modifiers ?? []).filter(mod =>
  !['ModifyInitiative', 'InitiativeBonus'].includes(mod.type)));
const inventoryKinds = computed(() => new Set(props.items?.map((item) => item.definitionKey || item.displayName)).size);

function percent(current: number, maximum: number): number {
  return maximum > 0 ? Math.max(0, Math.min(100, 100 * current / maximum)) : 0;
}
function bounded(current: number, maximum: number): number {
  return Math.min(Math.max(current, 0), Math.max(maximum, 1));
}
function manaMaximum(member: RunPartyMemberDto): number | undefined {
  return member.maxMana && member.maxMana > 0 ? member.maxMana : undefined;
}
const roster = computed(() => (props.allies ?? []).map(member => ({ member, manaMax: manaMaximum(member) })));

const modifierTypeLabels: Record<string, string> = {
  AddStartingGuard: 'Garde initiale', StartingGuardBonus: 'Garde initiale',
  ModifyDifficultyMultiplier: 'Difficulté', NextCombatDifficultyMultiplier: 'Difficulté du prochain combat',
  PermanentCombatDifficultyBonus: 'Difficulté', CombatDifficultyMultiplier: 'Difficulté des combats',
  ModifyRewardPowerMultiplier: 'Puissance des récompenses', RewardPowerMultiplierBonus: 'Puissance des récompenses',
  RewardPowerMultiplier: 'Puissance des récompenses', ModifyAttackPower: 'Attaque', AttackPowerBonus: 'Attaque',
  ModifyDefense: 'Défense', DefenseBonus: 'Défense', ModifySpeed: 'Vitesse', SpeedBonus: 'Vitesse',
  FocusBonus: 'Focus',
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

        <div v-if="roster.length" class="party-drawer__roster">
          <article v-for="{ member, manaMax } in roster" :key="member.id" class="party-card"
            :class="{ 'party-card--defeated': member.isDefeated }">
            <div class="party-card__portrait">
              <PalaceWardrobePortrait :definition-key="member.definitionKey" bust />
              <span v-if="member.isDefeated" class="pd-chip pd-chip--danger" aria-label="K.-O.">KO</span>
            </div>
            <header class="party-card__identity">
              <h4 class="party-card__displayname">{{ member.displayName }}</h4>
              <span v-if="member.combatLevel" class="party-card__level">Niv. {{ member.combatLevel }}</span>
            </header>
            <div class="party-card__resources">
              <div>
                <span class="party-card__stat"><span>Vitalité</span><strong>{{ member.currentVitality }} / {{ member.maxVitality }}</strong></span>
                <div class="party-card__bar-track" role="meter" :aria-label="`Vitalité : ${member.displayName}`"
                  aria-valuemin="0" :aria-valuemax="Math.max(member.maxVitality, 1)"
                  :aria-valuenow="bounded(member.currentVitality, member.maxVitality)"
                  :aria-valuetext="`${member.currentVitality} sur ${member.maxVitality}`">
                  <div class="party-card__bar-fill" :class="{ 'party-card__bar-fill--critical': percent(member.currentVitality, member.maxVitality) <= 25 }"
                    :style="{ width: percent(member.currentVitality, member.maxVitality) + '%' }" />
                </div>
              </div>
              <div>
                <span class="party-card__stat"><span>Mana</span><strong>{{ member.mana }}<template v-if="manaMax"> / {{ manaMax }}</template></strong></span>
                <div v-if="manaMax" class="party-card__bar-track" role="meter" :aria-label="`Mana : ${member.displayName}`"
                  aria-valuemin="0" :aria-valuemax="manaMax" :aria-valuenow="bounded(member.mana, manaMax)"
                  :aria-valuetext="`${member.mana} sur ${manaMax}`">
                  <div class="party-card__bar-fill party-card__bar-fill--mana" :style="{ width: percent(member.mana, manaMax) + '%' }" />
                </div>
              </div>
              <div v-if="member.guard > 0 || member.charge > 0" class="party-card__chips">
                <span v-if="member.guard > 0">Garde <strong>{{ member.guard }}</strong></span>
                <span v-if="member.charge > 0">Charge <strong>{{ member.charge }}</strong></span>
              </div>
            </div>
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
      <section v-if="activeModifiers.length" class="party-drawer__section">
        <h3 class="party-drawer__section-title">Effets de la traversée <span class="sr-only">(modificateurs actifs)</span></h3>
        <ul class="party-drawer__list">
          <li v-for="mod in activeModifiers" :key="mod.id" class="party-drawer__mod">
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
              <span class="pd-chip pd-chip--rarity" :style="{ '--item-rarity-color': itemRarityMeta(item.rarity).color }">
                {{ itemRarityMeta(item.rarity).label }}
              </span>
              <span class="party-drawer__item-name">{{ item.displayName }}</span>
              <span v-if="item.quantity > 1" class="party-drawer__item-qty">×{{ item.quantity }}</span>
            </div>
            <p v-if="item.description" class="party-drawer__item-desc">{{ item.description }}</p>
          </li>
        </ul>
      </section>

      <p v-if="!allies?.length && !activeModifiers.length && !items?.length" class="party-drawer__empty">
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

.pd-chip--rarity {
  border-color: color-mix(in srgb, var(--item-rarity-color) 45%, transparent);
  color: var(--item-rarity-color);
}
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
/* Gallery: four cards on a normal desktop, wrapping in the small drawer without overflow. */
.party-drawer__roster { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,11rem),1fr));
  gap:.65rem; background:radial-gradient(ellipse at 50% 0,#48383d,#202231 65%);
  border:1px solid #8a6a47; border-radius:.6rem; padding:.75rem; }
.party-card { min-width:0; overflow:hidden; background:#ead5a9; border:1px solid #ae8755;
  border-radius:.45rem; color:#272623; display:grid; grid-template-rows:auto auto 1fr; }
.party-card--defeated { border-color:#9c4d48; }
.party-card--defeated .party-card__portrait > :first-child { filter:grayscale(1) brightness(.53); }
.party-card__portrait { display:grid; place-items:center; position:relative; overflow:hidden; height:clamp(7.5rem,15vw,12rem);
  background:radial-gradient(ellipse at 50% 64%,#6e554d 0,#343241 51%,#1c202e 85%); }
.party-card__portrait :deep(.wardrobe-portrait) { width:min(93%,10.5rem); height:95%; }
.party-card__portrait .pd-chip--danger { position:absolute; inset:auto .6rem .5rem auto;
  color:#fff1df; background:#792f38; border-color:#e4a393; }
.party-card__identity { background:#242637; color:#ffe7bd; text-align:center; padding:.47rem .25rem;
  border-block:1px solid #aa8555; }
.party-card__displayname { margin:0; font:400 clamp(1.05rem,1.9vw,1.5rem)/1.15 var(--font-display); overflow-wrap:anywhere; }
.party-card__level { font-size:.8rem; color:#e4c69f; }
.party-card__resources { display:grid; align-content:start; gap:.6rem; padding:.7rem; }
.party-card__stat { display:flex; flex-wrap:wrap; gap:.15rem .4rem; align-items:baseline; justify-content:space-between;
  font-size:.875rem; font-variant-numeric:tabular-nums; }
.party-card__stat strong { font-size:.95rem; }
.party-card__bar-track { height:.5rem; border-radius:.5rem; overflow:hidden; background:#4d4340; margin-top:.22rem; }
.party-card__bar-fill { height:100%; background:#4f9b68; border-radius:inherit; }
.party-card__bar-fill--critical { background:#e06d61; }
.party-card__bar-fill--mana { background:#55a0c8; }
.party-card__chips { display:flex; flex-wrap:wrap; gap:.35rem; }
.party-card__chips span { border:1px solid #9a7a4b; border-radius:.25rem; padding:.22rem .35rem; font-size:.76rem; }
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
