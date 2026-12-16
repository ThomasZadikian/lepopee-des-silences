<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue';
import type {
  CombatantSkillRuntimeDto,
  TacticalCombatantRuntimeDto,
} from '../combat/types/combatContracts';
import { rankAreaLabel } from '../combat/rankArea';
import { useEmotionalRegisterCatalog } from '../emotional-registers/store';
import { battleEnemyFigureFor } from './battleArtRegistry';
import { enemyPortrait } from './enemyPortraits';
import { rankLabels } from './ranks';
import { hallHimlitKey } from './himlitDuel';
import EnemyTalentRings from './EnemyTalentRings.vue';

const props = defineProps<{
  enemy: TacticalCombatantRuntimeDto;
  motion?: boolean;
  rarity?: string | null;
  skillDescriptions?: Record<string, string> | null;
}>();
const emit = defineEmits<{ close: [] }>();
const titleId = useId();
const registers = useEmotionalRegisterCatalog();
const integer = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 0 });
const decimal = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 2 });

const rarityLabels = new Map([
  ['common', 'Commun'],
  ['uncommon', 'Non commun'],
  ['rare', 'Rare'],
  ['epic', 'Épique'],
  ['legendary', 'Légendaire'],
  ['chromatic', 'Chromatique'],
]);

const combatant = computed(() => props.enemy.combatant);
const obscured = computed(() => combatant.value.sourceDefinitionKey === hallHimlitKey);
const failedFace = ref<string>();
const portraitFace = computed(() => {
  const { sourceKey, sourceDefinitionKey, skills } = combatant.value;
  const face = enemyPortrait(battleEnemyFigureFor(sourceKey, sourceDefinitionKey, skills))?.face;
  return face === failedFace.value ? undefined : face;
});
const talents = computed(() => combatant.value.enemyTalents);
const showTalents = ref(false);
const talentTrigger = ref<HTMLButtonElement>();
watch(() => combatant.value.id, () => { showTalents.value = false; });

function openTalents() {
  // Ensure the same trigger receives focus after mouse and keyboard entry.
  talentTrigger.value?.focus({ preventScroll: true });
  showTalents.value = true;
}
const level = computed(() => props.enemy.level ?? talents.value?.level);
const talentBonus = computed(() => props.enemy.talentStatBonusPercent ?? talents.value?.talentStatBonusPercent);
const rarityBonus = computed(() => combatant.value.rarityStatBonusPercent);
const rarityCode = computed(() => {
  // The Catalogue field is optional on historical combat snapshots. No default
  // is inferred from the name, tier, boss identity or the encounter's risk.
  const snapshot = combatant.value as typeof combatant.value & { rarity?: string | null };
  return (props.rarity ?? snapshot.rarity)?.trim().toLowerCase() || undefined;
});
const rarityLabel = computed(() => rarityCode.value && rarityLabels.get(rarityCode.value));
const naturalRegister = computed(() => registers.definitionOf(combatant.value.naturalEmotionalRegister));
const attackRegister = computed(() => registers.definitionOf(combatant.value.effectiveAttackRegister));
const hasDistinctAttackRegister = computed(() =>
  attackRegister.value && attackRegister.value.code !== naturalRegister.value?.code,
);
const shownSlot = computed(() =>
  Number.isInteger(props.enemy.slot) && props.enemy.slot >= 0 ? props.enemy.slot + 1 : undefined,
);

const resources = computed(() => {
  const { currentVitality, maxVitality, guard, mana, maxMana, charge } = combatant.value;
  return [
    { label: 'Vitalité', value: fraction(currentVitality, maxVitality) },
    { label: 'Garde', value: numberLabel(guard) },
    { label: 'Mana', value: fraction(mana, maxMana) },
    { label: 'Charge', value: numberLabel(charge) },
  ].filter((entry) => entry.value !== undefined);
});
const statistics = computed(() => {
  const { attackPower, defense, magicAttack, magicDefense, speed, focus } = combatant.value;
  return [
    { label: 'Attaque', value: numberLabel(attackPower) },
    { label: 'Défense', value: numberLabel(defense) },
    { label: 'Att. magique', value: numberLabel(magicAttack) },
    { label: 'Déf. magique', value: numberLabel(magicDefense) },
    { label: 'Vitesse', value: numberLabel(speed) },
    { label: 'Focus', value: numberLabel(focus) },
  ].filter((entry) => entry.value !== undefined);
});

const affinityOutcomes = {
  Weak: 'Faiblesse',
  Resistant: 'Résistance',
  Immune: 'Immunité',
} as const;
const affinities = computed(() => (combatant.value.incomingAffinities ?? []).flatMap((affinity) => {
  if (affinity.outcome === 'Neutral') return [];
  const register = registers.definitionOf(affinity.incomingRegister);
  const label = affinityOutcomes[affinity.outcome];
  if (!register || !label) return [];
  return [{
    code: register.code,
    name: register.displayName,
    glyph: register.glyph,
    outcome: affinity.outcome,
    label,
    multiplier: Number.isFinite(affinity.effectiveMultiplier) && affinity.outcome !== 'Immune'
      ? decimal.format(affinity.effectiveMultiplier) : undefined,
  }];
}));
const hasOnlyNeutralAffinities = computed(() => {
  const known = combatant.value.incomingAffinities ?? [];
  return known.length > 0 && known.every((affinity) => affinity.outcome === 'Neutral');
});

const targetingLabels: Record<string, string> = {
  Self: 'Sur lui-même',
  SingleEnemy: 'Un adversaire',
  SingleAlly: 'Un allié',
  AllEnemies: 'Tous ses adversaires',
  AllAllies: 'Tous ses alliés',
};
const categoryLabels: Record<string, string> = {
  Physical: 'Physique',
  Magic: 'Magie',
};
const abilities = computed(() =>
  (combatant.value.skills ?? []).flatMap((skill) => {
    const name = skill.displayName?.trim();
    if (!name) return [];
    return [{
      key: skill.key,
      name,
      details: skillDetails(skill),
      description: props.skillDescriptions?.[skill.key.toLowerCase()]?.trim(),
      ultimate: skill.isUltimate,
    }];
  }),
);

function numberLabel(value?: number) {
  return typeof value === 'number' && Number.isFinite(value) ? integer.format(value) : undefined;
}

function positiveNumberLabel(value: number) {
  return value > 0 ? numberLabel(value) : undefined;
}

function fraction(value?: number, max?: number) {
  const current = numberLabel(value);
  const maximum = numberLabel(max);
  if (current === undefined || maximum === undefined) return current ?? undefined;
  return `${current} / ${maximum}`;
}

function skillDetails(skill: CombatantSkillRuntimeDto) {
  const register = registers.definitionOf(skill.emotionalRegister);
  const mana = positiveNumberLabel(skill.effectiveManaCost ?? skill.manaCost);
  const charge = positiveNumberLabel(skill.chargeCost);
  const knownArea = ['Cross', 'Diamond', 'Map'].includes(skill.tacticalAreaShape)
    ? rankAreaLabel(skill.tacticalAreaShape) : targetingLabels[skill.targetingType];
  return [
    categoryLabels[skill.category], register?.displayName, knownArea,
    mana && `${mana} mana`,
    charge && `${charge} charge`,
  ].filter(Boolean).join(' · ');
}

function keepPanelKeysLocal(event: KeyboardEvent) {
  // Reading/scrolling this non-modal panel never triggers a combat shortcut.
  // Stop propagation, not default behavior: Tab, Enter and Space work normally.
  event.stopPropagation();
  if (event.key === 'Escape') {
    event.preventDefault();
    emit('close');
  }
}
</script>

<template>
  <aside class="enemy-dossier" :aria-labelledby="titleId" @pointerdown.stop @click.stop @keydown="keepPanelKeysLocal">
    <header class="dossier-header">
      <div class="dossier-identity">
        <img v-if="portraitFace" :key="portraitFace" :src="portraitFace" class="dossier-portrait" alt=""
          decoding="async" @error="failedFace = portraitFace" />
        <div>
          <p class="eyebrow">Dossier de combat</p>
          <h2 :id="titleId">{{ combatant.displayName }}</h2>
        </div>
      </div>
      <button type="button" class="dossier-close" aria-label="Fermer le dossier ennemi" @click="emit('close')">
        <span aria-hidden="true">×</span>
      </button>
      <div class="dossier-meta">
        <span v-if="level != null" class="dossier-tag">Niveau {{ level }}</span>
        <span v-if="rarityLabel" class="dossier-tag" :data-rarity="rarityCode">{{ rarityLabel }}</span>
        <span v-if="rankLabels[enemy.rank]" class="dossier-tag">Rang {{ rankLabels[enemy.rank] }}</span>
        <span v-if="shownSlot !== undefined" class="dossier-tag">Position {{ shownSlot }}</span>
        <span v-if="combatant.status === 'Defeated'" class="dossier-tag">K.O.</span>
      </div>
    </header>

    <div v-if="obscured" class="dossier-body" role="group" aria-label="Informations masquées" tabindex="0">
      <dl class="dossier-values dossier-stats" data-himlit-obscured>
        <div v-for="name in ['Vitalité', 'Garde', 'Mana', 'Charge', 'Attaque', 'Défense', 'Att. magique', 'Déf. magique', 'Vitesse', 'Focus', 'Esquive', 'Affinités', 'Techniques']" :key="name">
          <dt>{{ name }}</dt><dd>???</dd>
        </div>
      </dl>
    </div>
    <div v-else class="dossier-body" role="group" aria-label="Détails de l’ennemi" tabindex="0">
      <dl v-if="resources.length" class="dossier-values dossier-resources" aria-label="Ressources en combat">
        <div v-for="resource in resources" :key="resource.label">
          <dt>{{ resource.label }}</dt>
          <dd>{{ resource.value }}</dd>
        </div>
      </dl>

      <p v-if="rarityBonus" class="dossier-register">Rareté : <strong>+{{ rarityBonus }} % aux caractéristiques de base</strong></p>

      <section v-if="talents" class="dossier-section dossier-talents">
        <h3>Talents actifs</h3>
        <p v-if="talents.branchName">Branche : <strong>{{ talents.branchName }}</strong> · {{ talents.branchRank }}/{{ talents.branchSize }} talents</p>
        <p v-else>Aucune branche active</p>
        <p v-if="talentBonus !== undefined">Talents : <strong>+{{ talentBonus }} % aux caractéristiques de base</strong></p>
        <button v-if="talents.talents.length" ref="talentTrigger" type="button" class="dossier-talent-link"
          data-enemy-talent-open aria-haspopup="dialog" :aria-expanded="showTalents" @click="openTalents">
          <span aria-hidden="true">✦</span> Voir les talents
        </button>
      </section>

      <section v-if="naturalRegister || attackRegister || statistics.length" class="dossier-section">
        <h3>Profil</h3>
        <p v-if="naturalRegister" class="dossier-register">
          <span aria-hidden="true">{{ naturalRegister.glyph }}</span>
          Registre naturel : <strong>{{ naturalRegister.displayName }}</strong>
        </p>
        <p v-if="hasDistinctAttackRegister && attackRegister" class="dossier-register">
          <span aria-hidden="true">{{ attackRegister.glyph }}</span>
          Registre d’attaque : <strong>{{ attackRegister.displayName }}</strong>
        </p>
        <dl v-if="statistics.length" class="dossier-values dossier-stats">
          <div v-for="statistic in statistics" :key="statistic.label">
            <dt>{{ statistic.label }}</dt>
            <dd>{{ statistic.value }}</dd>
          </div>
        </dl>
      </section>

      <section v-if="affinities.length || hasOnlyNeutralAffinities" class="dossier-section">
        <h3>Affinités défensives</h3>
        <ul v-if="affinities.length" class="dossier-affinities">
          <li v-for="affinity in affinities" :key="affinity.code" :data-outcome="affinity.outcome">
            <b><span aria-hidden="true">{{ affinity.glyph }}</span> {{ affinity.name }}</b>
            <span>{{ affinity.label }}<template v-if="affinity.multiplier"> · ×{{ affinity.multiplier }}</template></span>
          </li>
        </ul>
        <p v-else>Aucune faiblesse ni résistance signalée.</p>
      </section>

      <section class="dossier-section">
        <h3>Techniques</h3>
        <ul v-if="abilities.length" class="dossier-abilities">
          <li v-for="ability in abilities" :key="ability.key">
            <b>{{ ability.name }}</b>
            <span v-if="ability.ultimate" class="dossier-ultimate">Ultime</span>
            <small v-if="ability.details">{{ ability.details }}</small>
            <p v-if="ability.description">{{ ability.description }}</p>
          </li>
        </ul>
        <p v-else>Aucune technique renseignée.</p>
      </section>
    </div>

    <EnemyTalentRings v-if="showTalents && talents?.talents.length" :name="combatant.displayName"
      :portrait="portraitFace" :level="level" :talents="talents" :bonus="talentBonus" :motion="motion" @close="showTalents = false" />
  </aside>
</template>

<style scoped>
.enemy-dossier {
  display:flex;
  flex-direction:column;
  min-height:0;
  max-height:inherit;
  min-width:0;
  color:#29271d;
  background:var(--carnet-parchment, #f3e4c2);
  border:1px solid #ae8852;
  border-radius:8px;
  overflow:hidden;
  box-shadow:0 12px 30px #051014ad;
  font:500 .79rem/1.35 system-ui, sans-serif;
  pointer-events:auto;
}
.dossier-header {
  display:grid;
  grid-template-columns:minmax(0,1fr) auto;
  gap:.35rem .65rem;
  padding:.75rem .85rem;
  background:var(--carnet-leather, #263d32);
  color:#fff1cd;
  border-bottom:2px solid #ae8852;
}
.dossier-identity { display:flex; align-items:center; gap:.6rem; min-width:0; }
.dossier-identity > div { min-width:0; }
.dossier-portrait {
  flex:none;
  width:2.55rem;
  height:2.55rem;
  object-fit:cover;
  border:1px solid #ae8852;
  border-radius:4px;
  background:#142a21;
}
.eyebrow {
  margin:0;
  color:#e4c185;
  text-transform:uppercase;
  font:700 .62rem/1.35 system-ui, sans-serif;
  letter-spacing:.11em;
}
.dossier-header h2 {
  margin:.16rem 0 0;
  font:600 1.18rem/1.14 var(--font-display, Georgia), serif;
  overflow-wrap:anywhere;
}
.dossier-close {
  align-self:start;
  display:grid;
  place-items:center;
  width:1.75rem;
  height:1.75rem;
  padding:0;
  background:#142a21;
  color:#fff1cd;
  border:1px solid #c5aa72;
  border-radius:5px;
  font:600 1.13rem/1 system-ui, sans-serif;
  cursor:pointer;
}
.dossier-close:is(:hover, :focus-visible) {
  background:#355446;
  outline:2px solid #fff1cd;
  outline-offset:2px;
}
.dossier-meta {
  display:flex;
  flex-wrap:wrap;
  grid-column:1 / -1;
  gap:.25rem;
}
.dossier-tag {
  padding:.09rem .35rem;
  border:1px solid #a68e62;
  border-radius:3px;
  color:#fff1cd;
  font-size:.65rem;
}
.dossier-tag[data-rarity='uncommon'] { border-color:#72d595; color:#d5ffe2; background:#1b3d2c }
.dossier-tag[data-rarity='rare'] { border-color:#81bae9; color:#d5ecff; background:#173951 }
.dossier-tag[data-rarity='epic'] { border-color:#c49ce9; color:#efd9ff; background:#473754 }
.dossier-tag[data-rarity='legendary'] { border-color:#ffcf80; color:#ffdfaa }
.dossier-tag[data-rarity='chromatic'] {
  border-color:transparent; color:#fff9ee;
  background:linear-gradient(#251935,#251935) padding-box,
    linear-gradient(115deg,#ffaa9d,#ffe396,#a9f6b7,#9feaff,#c7afff,#ffb4db) border-box;
}
.dossier-body {
  display:grid;
  gap:.6rem;
  padding:.64rem .8rem .75rem;
  min-height:0;
  max-height:clamp(7.5rem, 41vh, 25rem);
  overflow:auto;
  overscroll-behavior:contain;
  scrollbar-color:#866638 #ead6ac;
}
.dossier-body:focus-visible { outline:2px solid #795737; outline-offset:-3px; }
.dossier-section {
  display:grid;
  gap:.25rem;
  border-top:1px solid #93774e72;
  padding-top:.45rem;
}
.dossier-section h3 {
  margin:0;
  color:#4b3728;
  font:700 .67rem/1.3 system-ui, sans-serif;
  letter-spacing:.05em;
  text-transform:uppercase;
}
.dossier-section p { margin:0; }
.dossier-talent-link {
  justify-self:start;
  padding:.28rem .58rem;
  color:#283e31;
  background:#e9dfba;
  border:1px solid #887449;
  border-radius:.3rem;
  font:700 .77rem/1.4 system-ui,sans-serif;
  cursor:pointer;
}
.dossier-talent-link:hover { background:#fbefcf; }
.dossier-talent-link:focus-visible { outline:2px solid #66512a; outline-offset:2px; }
.dossier-values {
  display:grid;
  grid-template-columns:repeat(2,minmax(0,1fr));
  gap:.26rem .55rem;
  margin:0;
}
.dossier-values div {
  display:flex;
  flex-wrap:wrap;
  align-items:baseline;
  justify-content:space-between;
  column-gap:.27rem;
  border-bottom:1px solid #93774e42;
}
.dossier-values dt { color:#4b3728; }
.dossier-values dd {
  margin:0;
  font-weight:750;
  font-variant-numeric:tabular-nums;
}
.dossier-resources div:first-child {
  grid-column:1 / -1;
  color:#244638;
  padding:.23rem .38rem;
  background:#faf0cd;
  border:1px solid #a88a5f80;
  border-radius:4px;
}
.dossier-register span { color:#78572c; }
.dossier-affinities, .dossier-abilities {
  display:grid;
  gap:.2rem;
  list-style:none;
  padding:0;
  margin:0;
}
.dossier-affinities li {
  display:flex;
  flex-wrap:wrap;
  color:#413149;
  gap:.25rem .4rem;
  justify-content:space-between;
  border-left:2px solid #80678f;
  padding:.07rem .3rem;
}
.dossier-affinities li[data-outcome='Weak'] { color:#692d23; border-color:#a34b38; }
.dossier-affinities li[data-outcome='Resistant'] { color:#28464d; border-color:#527980; }
.dossier-abilities li {
  padding:.24rem .35rem;
  border-left:2px solid #977042;
  background:#fff1cd81;
  overflow-wrap:anywhere;
}
.dossier-abilities small, .dossier-abilities p {
  display:block;
  color:#4e3b2a;
}
.dossier-ultimate {
  display:inline-block;
  margin-inline-start:.35rem;
  color:#74372e;
  font-size:.68rem;
  font-weight:750;
}
</style>
