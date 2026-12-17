<script setup lang="ts">
import ItemRarityLabel from '@/shared/components/ItemRarityLabel.vue'
import { nocturneRarityAttrs } from '@/shared/theme/nocturneRarity'
import ChipBadge from '@/shared/components/ChipBadge.vue'
import { itemRarityMeta, type ItemRarityMeta } from '@/shared/theme/typeColors'
import { computed, ref, watch } from 'vue'
import DefeatedEnemyList from './DefeatedEnemyList.vue'
import type { RewardOfferDto } from '../types/rewardTypes'

const props = withDefaults(
  defineProps<{
    offer: RewardOfferDto
    isLoading?: boolean
    errorMessage?: string | null
    /** The player's current currency balance — shown only when at least one card has a cost (merchant offers). */
    palaceShardCount?: number
  }>(),
  { palaceShardCount: 0 },
)

const defeatedEnemies = computed(() => props.offer.defeatedEnemies ?? [])
const bonusLoot = computed(() => props.offer.bonusLoot ?? [])
const palaceShardsAwarded = computed(() => props.offer.palaceShardsAwarded ?? 0)

const emit = defineEmits<{
  selectReward: [choiceId: string]
}>()

// ── Source / state labels ─────────────────────────────────────────────────
const SOURCE_LABELS: Record<string, string> = {
  NodeEvent:  'Événement',
  Combat:     'Combat',
  Elite:      'Élite',
  RoomBoss:   'Boss de salle',
  Rare:       'Rencontre rare',
}

const REWARD_TYPE_LABELS: Record<string, string> = {
  Heal:             'Soin',
  TemporaryItem:    'Objet',
  StatBonus:        'Bonus de stat',
  MemoryFragment:   'Fragment mémoriel',
  Decline:          'Renoncer',
}

const sourceLabel = computed(() =>
  props.offer.source ? (SOURCE_LABELS[props.offer.source] ?? props.offer.source) : null,
)

const isExpiredOrSelected = computed(() =>
  props.offer.state === 'Selected' || props.offer.state === 'Expired',
)

// ── Normalized card type ──────────────────────────────────────────────────
type NormalizedCard = {
  id: string
  label: string
  description: string
  rarity: ItemRarityMeta | null
  rewardType: string | undefined
  sourceEnemyDisplayName: string | null | undefined
  palaceShardCost: number
}

const normalizedCards = computed<NormalizedCard[]>(() => {
  const cards: NormalizedCard[] = []

  for (const c of props.offer.choices ?? []) {
    cards.push({
      id: c.id,
      label: c.label,
      description: c.description,
      rarity: c.rarity ? itemRarityMeta(c.rarity) : null,
      rewardType: c.rewardType,
      sourceEnemyDisplayName: c.sourceEnemyDisplayName,
      palaceShardCost: c.palaceShardCost ?? 0,
    })
  }

  // defensive: handle legacy `options` field
  for (const o of props.offer.options ?? []) {
    const id = o.id ?? o.key ?? o.rewardId ?? ''
    if (!id) continue
    cards.push({
      id,
      label: o.displayName ?? o.name ?? o.label ?? id,
      description: o.description ?? '',
      rarity: o.rarity ? itemRarityMeta(o.rarity) : null,
      rewardType: o.rewardType ?? o.type,
      sourceEnemyDisplayName: null,
      palaceShardCost: 0,
    })
  }

  return cards
})

const hasAnyCost = computed(() =>
  normalizedCards.value.some(c => c.palaceShardCost > 0),
)

// ── UI state ──────────────────────────────────────────────────────────────
const selectedId = ref<string | null>(null)
const taken = ref(false)

// The engine sends a no-op acknowledgement so a victory with no selectable
// loot is still resumable without presenting "Continuer" as a reward card.
const continueChoice = computed(() => {
  const choices = props.offer.choices ?? []
  const choice = choices[0]
  return normalizedCards.value.length === 1 && choice?.rewardType === 'Decline'
    && choice.payloadKey === 'combat:continue' ? choice : null
})

function continueAfterVictory() {
  const choice = continueChoice.value
  if (!choice || isExpiredOrSelected.value || props.isLoading || taken.value) return
  taken.value = true
  emit('selectReward', choice.id)
}

const chosen = computed<NormalizedCard | null>(() =>
  selectedId.value != null
    ? normalizedCards.value.find(c => c.id === selectedId.value) ?? null
    : null
)

function selectCard(id: string) {
  if (isExpiredOrSelected.value) return
  selectedId.value = id
  taken.value = false
}

function confirmChoice() {
  if (chosen.value == null || isExpiredOrSelected.value) return
  taken.value = true
  emit('selectReward', chosen.value.id)
}

// A failed purchase (insufficient funds) never selects the offer server-side —
// re-enable the confirm button so the player can pick a cheaper item or "Renoncer".
watch(() => props.errorMessage, (message) => {
  if (message) taken.value = false
})

function costLabel(card: NormalizedCard): string | null {
  return card.palaceShardCost > 0 ? `${card.palaceShardCost} Éclats du Palais` : null
}

function rewardTypeLabel(rewardType?: string): string {
  return rewardType ? (REWARD_TYPE_LABELS[rewardType] ?? rewardType) : 'Faveur'
}

const confirmBtnClass = 'es-btn--mint'
</script>

<template>
  <div class="rop-screen">
    <div class="rop-content" :class="{ 'rop-content--with-sidebar': defeatedEnemies.length > 0 }">

      <DefeatedEnemyList
        v-if="defeatedEnemies.length > 0"
        :enemies="defeatedEnemies"
      />

      <div class="rop-main">

      <!-- Header -->
      <div class="rop-header">
        <div class="rop-meta">
          <span v-if="sourceLabel" class="rop-source-chip">{{ sourceLabel }}</span>
          <span v-if="isExpiredOrSelected" class="rop-state-chip">
            {{ offer.state === 'Selected' ? 'Sélectionné' : 'Expiré' }}
          </span>
          <span v-if="hasAnyCost" class="rop-currency">
            <span class="rop-currency__value">{{ palaceShardCount }}</span> Éclats du Palais
          </span>
        </div>
        <h2 class="rop-title">{{ offer.title ?? (continueChoice ? 'Victoire' : 'Le Palais reconnaît ta traversée') }}</h2>
      </div>

      <p v-if="palaceShardsAwarded > 0" class="rop-palace-shards">
        Éclats du Palais · +{{ palaceShardsAwarded }}
      </p>

      <section v-if="bonusLoot.length" class="rop-bonus" aria-label="Butin bonus">
        <h3 class="rop-bonus__title">Butin bonus</h3>
        <p>{{ continueChoice ? "Obtenu à la victoire." : "Obtenu à la victoire, indépendamment de la récompense choisie." }}</p>
        <ul class="rop-bonus__list">
          <li v-for="entry in bonusLoot" :key="entry.itemKey" class="nocturne-rarity-surface"
              v-bind="nocturneRarityAttrs(entry.rarity)">
            <span class="rop-bonus__name rarity-prism-label" :data-item-rarity="itemRarityMeta(entry.rarity).code">{{ entry.itemDisplayName }} <strong>×{{ entry.inBag + entry.onGround }}</strong></span>
            <ItemRarityLabel :rarity="entry.rarity" />
            <span class="rop-bonus__placement">
              {{ [entry.sourceEnemyDisplayName, entry.inBag ? `${entry.inBag} dans la besace` : '',
                entry.onGround ? `${entry.onGround} au sol à la victoire` : ''].filter(Boolean).join(' · ') }}
            </span>
          </li>
        </ul>
      </section>

      <!-- Cartes -->
      <template v-if="continueChoice">
        <p v-if="!bonusLoot.length" class="rop-empty">Aucun butin pour ce combat.</p>
      </template>
      <div v-else-if="normalizedCards.length === 0" class="rop-empty">
        Aucune récompense disponible.
      </div>

      <div v-else class="rop-cards__grid">
        <button
          v-for="card in normalizedCards"
          :key="card.id"
          type="button"
          :class="[
            'rop-card nocturne-rarity-surface',
            selectedId === card.id && 'rop-card--sel nocturne-rarity-picked',
            isExpiredOrSelected && 'rop-card--frozen',
          ]"
          v-bind="nocturneRarityAttrs(card.rarity)"
          :aria-pressed="selectedId === card.id"
          :disabled="isExpiredOrSelected"
          @click="selectCard(card.id)"
        >
          <div class="rop-card__top">
            <ItemRarityLabel v-if="card.rarity" class="rop-card__rarity" :rarity="card.rarity" />
            <ChipBadge v-else :tone="['MemoryFragment', 'StatBonus', 'TemporaryItem'].includes(card.rewardType ?? '') ? 'mint' : null">
              {{ rewardTypeLabel(card.rewardType) }}
            </ChipBadge>
            <span v-if="selectedId === card.id" class="rop-card__pick nocturne-rarity-check" aria-hidden="true">✓</span>
          </div>
          <span v-if="card.sourceEnemyDisplayName" class="rop-card__source">{{ card.sourceEnemyDisplayName }}</span>
          <h3 class="rop-card__name">{{ card.label }}</h3>
          <p v-if="card.description" class="rop-card__desc">{{ card.description }}</p>
          <p v-if="costLabel(card)" class="rop-card__cost">{{ costLabel(card) }}</p>
        </button>
      </div>

      <p v-if="errorMessage" class="rop-purchase-error">{{ errorMessage }}</p>

      <!-- Footer actions -->
      <div v-if="!isExpiredOrSelected" class="rop-footer">
        <button v-if="continueChoice" type="button" class="es-btn es-btn--lg es-btn--mint"
          :disabled="isLoading || taken" @click="continueAfterVictory">
          Continuer
        </button>
        <button v-else
          :class="['es-btn', 'es-btn--lg', confirmBtnClass]"
          :disabled="selectedId == null || isLoading"
          :style="{
            opacity: selectedId == null ? 0.4 : 1,
            pointerEvents: selectedId == null ? 'none' : 'auto',
            minWidth: '260px',
          }"
          @click="confirmChoice"
        >
          {{ taken ? '✓ ' : '' }}Emporter « {{ chosen?.label ?? '—' }} » {{ taken ? '' : '→' }}
        </button>
      </div>
      <div v-else class="rop-footer">
        <span class="rop-resolved-note">Cette récompense a déjà été résolue.</span>
      </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.rop-screen {
  position: relative;
  width: 100%;
  background: var(--panel);
  border: 1px solid var(--line);
  color: var(--ink);
  font-family: var(--font);
  -webkit-font-smoothing: antialiased;
}

.rop-content {
  position: relative;
  display: flex;
  flex-direction: column;
  padding: 28px 32px;
  gap: 18px;
}

/* When enemies were defeated (combat rewards), lay the sidebar and the
   existing centered content side by side instead of stacking everything
   in a single centered column. */
.rop-content--with-sidebar {
  flex-direction: row;
  align-items: stretch;
  gap: 32px;
}

.rop-main {
  flex: 1;
  min-width: 0;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 18px;
  overflow-y: auto;
}

.rop-header { text-align: center; }

/* ── Meta row (source + state) ── */
.rop-meta {
  display: flex;
  justify-content: center;
  gap: 8px;
  margin-bottom: 8px;
  min-height: 22px;
}

.rop-source-chip {
  font-family: var(--font-mono);
  font-size: 0.6rem;
  letter-spacing: 0.18em;
  text-transform: uppercase;
  color: var(--ink-4);
  border: 1px solid var(--line-soft);
  padding: 2px 8px;
}

.rop-state-chip {
  font-family: var(--font-mono);
  font-size: 0.6rem;
  letter-spacing: 0.18em;
  text-transform: uppercase;
  color: var(--mint-dim);
  border: 1px solid var(--mint-dim);
  padding: 2px 8px;
}

.rop-currency {
  font-family: var(--font-mono);
  font-size: 0.68rem;
  letter-spacing: 0.02em;
  color: var(--ink-4);
  border: 1px solid var(--line-soft);
  padding: 2px 9px;
}

.rop-currency__value { color: var(--ink-2); }

.rop-title {
  margin: 0;
  font-family: var(--font-display);
  font-style: italic;
  font-weight: 400;
  font-size: 26px;
  color: var(--ink);
}

.rop-empty {
  text-align: center;
  color: var(--ink-4);
  font-size: 13px;
  padding: 24px;
}

.rop-palace-shards {
  align-self: center;
  margin: 0;
  padding: 5px 10px;
  border: 1px solid var(--line);
  background: var(--panel-2);
  color: var(--ink);
  font-size: 13px;
}
.rop-bonus {
  border: 1px solid var(--line);
  background: var(--panel-2);
  padding: 11px 15px;
}
.rop-bonus__title { margin: 0; font-size: 15px; }
.rop-bonus p { margin: 3px 0 8px; color: var(--ink-3); font-size: 11.5px; }
.rop-bonus__list {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: 7px;
  list-style: none;
  padding: 0;
  margin: 0;
}
.rop-bonus__list li {
  border: 1px solid var(--line-soft);
  padding: 4px 8px;
  min-width: 0;
}
.rop-bonus__name, .rop-bonus__placement { display: block; overflow-wrap: anywhere; }
.rop-bonus__name { font-size: 13px; }
.rop-bonus__placement { font-size: 11.5px; color: var(--ink-3); }

/* ── Cartes compactes — un popup, pas un écran ── */
.rop-cards__grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(150px, 200px));
  gap: 12px;
  justify-content: center;
  align-items: stretch;
}

.rop-card {
  appearance: none;
  margin: 0;
  font: inherit;
  color: inherit;
  text-align: start;
  box-sizing: border-box;
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 14px 16px;
  cursor: pointer;
  border: 1px solid var(--line);
  background: var(--panel-2);
  transition: border-color 0.2s;
}

.rop-card:hover:not(.rop-card--frozen) { border-color: var(--mint-dim); }
.rop-card--sel { background: var(--panel); }
.rop-card--frozen { cursor: default; }
.rop-card--frozen:not(.rop-card--sel) { opacity: 0.75; }

.rop-card__top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.rop-card__rarity {
  border-radius: 3px;
  border: 1px solid color-mix(in srgb, var(--item-rarity-color) 45%, transparent);
  color: var(--item-rarity-color);
  padding: 2px 5px;
  font-family: var(--font-caps);
  font-size: 9.5px;
}

.rop-card__pick {
  font-size: 13px;
}

/* Source-enemy tag: which enemy this loot dropped from (absent = generic/fallback) */
.rop-card__source {
  font-family: var(--font-mono);
  font-size: 9px;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--ink-5);
}

.rop-card__name {
  margin: 0;
  font-family: var(--font-display);
  font-style: italic;
  font-size: 15px;
  color: var(--ink);
}

.rop-card__desc {
  margin: 0;
  font-size: 11.5px;
  line-height: 1.4;
  color: var(--ink-3);
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.rop-card__cost {
  margin: 2px 0 0;
  font-family: var(--font-mono);
  font-size: 10px;
  color: var(--mint-dim);
}

.rop-purchase-error {
  text-align: center;
  color: var(--danger-dim);
  font-size: 0.8rem;
  margin: 0;
}

.rop-footer {
  display: flex;
  justify-content: center;
}

.rop-resolved-note {
  font-family: var(--font-mono);
  font-size: 0.6rem;
  letter-spacing: 0.14em;
  text-transform: uppercase;
  color: var(--ink-5);
}
</style>
