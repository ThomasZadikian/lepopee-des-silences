<script setup lang="ts">
import { computed, nextTick, onMounted, ref } from 'vue';
import portrait from '@/assets/npc-portraits/marchande-du-hall.webp';
import ItemRarityLabel from '@/shared/components/ItemRarityLabel.vue';
import { nocturneRarityAttrs } from '@/shared/theme/nocturneRarity';
import SigilIcon from '@/shared/components/SigilIcon.vue';
import PalaceDialogue from '../../dialogue/PalaceDialogue.vue';
import { usePalaceDialogueHistory } from '../../dialogue/dialogueHistory';
import type { PalaceDialogueLine } from '../../dialogue/palaceDialogue';
import type { RewardOfferDto } from '../../rewards/types/rewardTypes';

const props = withDefaults(defineProps<{
  offer: RewardOfferDto;
  balance: number | null;
  busy: boolean;
  error?: string | null;
  roomName?: string;
  motion?: boolean;
  spatial?: boolean;
  readOnly?: boolean;
}>(), { motion: undefined });
const emit = defineEmits<{ select: [choiceId: string]; close: [] }>();

const panel = ref<HTMLElement | null>(null);
type View = 'Acheter' | 'Vendre' | 'Discuter';
const tabs: View[] = ['Acheter', 'Vendre', 'Discuter'];
const view = ref<View>('Discuter');
const selectedId = ref<string | null>(null);
const knowsHall = ref(false);
const hallQuestion = 'Qu’est-ce qu’on raconte dans le Hall ?';
const previousMerchantLine: PalaceDialogueLine = { speakerId: 'player', speakerName: 'Toi', text: hallQuestion };
const merchantLine = computed<PalaceDialogueLine>(() => ({
  speakerId: 'marchande-hall',
  speakerName: 'La marchande du Palais',
  text: knowsHall.value ? 'Le Hall a ses habitudes : certains soirs, même les portes semblent écouter.'
    : 'Avant de reprendre la route, dis-moi : tu cherches quelque chose ou tu veux te délester ?',
}));
const remember = usePalaceDialogueHistory()?.conversation(() => `Le Comptoir · ${props.roomName || 'Le Palais'}`);
function askAboutHall() {
  remember?.(previousMerchantLine);
  knowsHall.value = true;
  remember?.(merchantLine.value);
}
const exit = computed(() => props.offer.choices?.find(o => o.payloadKey === 'decline:merchant'));
const options = computed(() => (props.offer.choices ?? []).filter(o =>
  view.value === 'Vendre' ? o.rewardType === 'MerchantSale'
    : view.value === 'Acheter' && ['TemporaryItem', 'Heal'].includes(o.rewardType),
));
const selected = computed(() => options.value.find(o => o.id === selectedId.value) ?? options.value[0]);
const price = computed(() => (view.value === 'Vendre'
  ? selected.value?.palaceShardSalePrice : selected.value?.palaceShardCost) ?? 0);
const needsBalance = computed(() => view.value === 'Acheter' && price.value > 0);
const canAfford = computed(() => !needsBalance.value
  || (props.balance === null ? props.spatial : props.balance >= price.value));
async function show(tab: View) {
  view.value = tab;
  selectedId.value = null;
  await nextTick();
  panel.value?.querySelector<HTMLButtonElement>('.merchant__tabs button[aria-pressed=true]')?.focus();
}
function leave() {
  if (props.busy) return;
  if (props.spatial) emit('close');
  else if (exit.value) emit('select', exit.value.id);
}
function trade() {
  if (!props.busy && !props.readOnly && selected.value && canAfford.value) emit('select', selected.value.id);
}
function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') {
    event.preventDefault();
    event.stopPropagation();
    leave();
  } else if (event.key === 'Tab') {
    const buttons = panel.value?.querySelectorAll<HTMLButtonElement>('button:not(:disabled)');
    const first = buttons?.[0];
    const last = buttons?.[buttons.length - 1];
    if (first && last && (event.shiftKey ? document.activeElement === first : document.activeElement === last)) {
      event.preventDefault();
      (event.shiftKey ? last : first).focus();
    }
  }
}
onMounted(() => {
  remember?.(merchantLine.value);
  panel.value?.focus();
});
</script>

<template>
  <div ref="panel" class="merchant" tabindex="-1" role="dialog" aria-modal="true"
    aria-label="Le Comptoir" :data-spatial-merchant-dialog="spatial ? 'true' : undefined" @keydown="onKeydown">
    <i class="merchant__frame" aria-hidden="true" />
    <i class="merchant__axis" aria-hidden="true" />
    <aside class="merchant__portrait">
      <span class="merchant__room"><small>◇ &nbsp; Infinite Way</small>{{ roomName || 'Le Palais' }}</span>
      <img :src="portrait" alt="" />
      <span class="merchant__name"><small>Rencontre · Marchand</small>La marchande du Palais</span>
    </aside>
    <div class="merchant__right">
      <header class="merchant__heading">
        <small>◆ &nbsp; Commerce du Palais</small>
        <h2>Le Comptoir</h2>
        <div v-if="!spatial || balance !== null" class="merchant__balance" aria-label="Solde en Éclats du Palais">
          <b>◆ &nbsp;{{ balance ?? '…' }}</b><span>Éclats du Palais</span>
        </div>
      </header>
      <div class="merchant__body">
        <nav class="merchant__tabs" aria-label="Services du marchand">
          <button v-for="tab in tabs" :key="tab" type="button" :aria-pressed="view === tab"
            :disabled="busy" @click="show(tab)">{{ tab }}</button>
        </nav>

        <div v-if="view === 'Discuter'" class="merchant__talk">
          <PalaceDialogue class="merchant__echo" :line="merchantLine" :previous="knowsHall ? previousMerchantLine : null"
            compact portrait-presented :advanceable="false" :motion="motion" />
          <button type="button" :disabled="busy" @click="show('Acheter')">
            Montre-moi ce que tu as. <span>Acheter →</span>
          </button>
          <button type="button" :disabled="busy" @click="show('Vendre')">
            J’ai quelques objets à te proposer. <span>Vendre →</span>
          </button>
          <button v-if="!knowsHall" type="button" :disabled="busy" @click="askAboutHall">
            {{ hallQuestion }} <span>Discuter →</span>
          </button>
          <button v-else type="button" :disabled="busy" @click="knowsHall = false">Revenir à la conversation.</button>
        </div>

        <div v-else-if="selected" class="merchant__columns">
          <ul class="merchant__list" :aria-label="view === 'Acheter' ? 'Stock' : 'Objets de la besace'">
            <li v-for="option in options" :key="option.id">
              <button type="button" class="nocturne-rarity-surface" v-bind="nocturneRarityAttrs(option.rarity)" :disabled="busy" :aria-pressed="option.id === selected.id"
                @click="selectedId = option.id">
                <span class="merchant__icon" aria-hidden="true">
                  <SigilIcon kind="marchand" :size="21" :stroke-width="1.25" />
                </span>
                <span class="merchant__item-name">{{ option.label }}
                  <ItemRarityLabel v-if="option.rarity" :rarity="option.rarity" />
                </span>
                <b><span v-if="option.id === selected.id" class="nocturne-rarity-check" aria-hidden="true">✓ </span>{{ view === 'Vendre' ? '+' : '' }}{{ (view === 'Vendre' ? option.palaceShardSalePrice : option.palaceShardCost) ?? 0 }} ◆</b>
              </button>
            </li>
          </ul>
          <section class="merchant__detail nocturne-rarity-surface" v-bind="nocturneRarityAttrs(selected.rarity)" aria-label="Détail de l’article">
            <ItemRarityLabel v-if="selected.rarity" :rarity="selected.rarity" />
            <h3>{{ selected.label }}</h3>
            <p v-if="selected.description">{{ selected.description }}</p>
            <p v-if="!canAfford" class="merchant__note">{{ balance === null ? 'Solde en cours de chargement.' : 'Solde insuffisant.' }}</p>
            <button type="button" class="merchant__confirm" :data-spatial-merchant-confirm="spatial ? (view === 'Acheter' ? 'buy' : 'sell') : undefined" :disabled="busy || readOnly || !canAfford" @click="trade">
              {{ view }} {{ selected.rewardType === 'Heal' ? 'le soin' : '1' }} · {{ view === 'Vendre' ? '+' : '' }}{{ price }} ◆
            </button>
          </section>
        </div>
        <p v-else class="merchant__empty">{{ view === 'Acheter' ? 'Aucun article en stock.' : 'Aucun objet à revendre.' }}</p>
        <slot name="receipt" />
        <p v-if="error" role="alert" class="merchant__error">{{ error }}</p>
        <footer>
          <span>{{ spatial ? 'Un seul échange par salle.' : 'Un échange possible par visite.' }}</span>
          <button type="button" :disabled="busy || (!spatial && !exit)" :data-spatial-merchant-close="spatial ? 'true' : undefined" @click="leave"><kbd>Échap</kbd> {{ spatial ? 'Reprendre la traversée' : 'Reprendre la run' }}</button>
        </footer>
      </div>
    </div>
  </div>
</template>

<style scoped>
.merchant {
  --gold: #efc88d;
  --mist: #c0ced4;
  --edge: #e6b97569;
  --serif: var(--font-display, Georgia, serif);
  position: relative; isolation: isolate; display: grid; grid-template-columns: minmax(190px, 32%) minmax(0, 1fr);
  gap: clamp(18px, 4vw, 65px); width: min(94vw, 1460px); height: min(92dvh, 880px); max-height: 100%;
  padding: clamp(18px, 3vw, 42px); color: #f7eddb; outline: none;
  background: radial-gradient(ellipse 32% 67% at 17% 56%, #aa753924, transparent 96%);
  text-shadow: 0 2px 6px #0008;
}
.merchant__frame, .merchant__axis { pointer-events: none; position: absolute; z-index: -1; }
.merchant__frame { inset: 0; border: 1px solid #d5ab6745; }
.merchant__frame::before, .merchant__frame::after { content: ''; position: absolute; width: 52px; height: 34px; border: solid var(--edge); }
.merchant__frame::before { top:-1px;left:-1px;border-width:2px 0 0 2px }
.merchant__frame::after { bottom:-1px;right:-1px;border-width:0 2px 2px 0 }
.merchant__axis { left: 33%; top: 4%; height: 92%; width: 1px; rotate: 9deg;
  background: linear-gradient(transparent, var(--gold), transparent); box-shadow: 7px 0 #e7b77b35; }
.merchant__portrait { min-width: 0; min-height: 0; display: grid; grid-template-rows: auto minmax(0, 1fr) auto; gap: 12px; }
.merchant__room, .merchant__name { font: 1.3rem var(--serif); color: #fff0d2; }
.merchant__name { text-align: center; padding-top: 9px; font-size: clamp(18px, 2.2vw, 33px); font-style: italic;
  border-top: 1px solid transparent; border-image: linear-gradient(90deg, transparent, var(--edge), transparent) 1;
  background: linear-gradient(90deg,transparent,#0b141ce8,transparent); }
.merchant__portrait img { display: block; width: 100%; height: 100%; min-height: 0; object-fit: contain; object-position: center bottom;
  filter: drop-shadow(0 10px 12px #020508cc) drop-shadow(0 0 16px #f4c27835); }
.merchant small { display: block; color: var(--gold); font: 600 .68rem/1.35 system-ui,sans-serif;
  letter-spacing: .15em; text-transform: uppercase; }
.merchant__room small,.merchant__name small { margin-bottom: 4px; }
.merchant__right { display: flex; flex-direction: column; min-height: 0; min-width: 0; }
.merchant__heading { position: relative; flex: none; isolation: isolate; padding: 14px clamp(14px, 2vw, 28px); margin-bottom: 11px; }
.merchant__heading::before { content:''; position:absolute; z-index:-1; inset:0 8px; transform:skewX(-11deg);
  background:linear-gradient(90deg,#0b131fed,#101b26ec 65%,#121a249c); border-block:1px solid var(--edge) }
.merchant__heading h2 { font: italic clamp(30px, 4vw, 60px)/1.07 var(--serif); margin: 4px 140px 0 0; color:#fff0d2 }
.merchant__balance { position:absolute; top:50%; right:30px; translate: 0 -50%; text-align:right; }
.merchant__balance b { display:block; font: 24px var(--serif); color: var(--gold); }
.merchant__balance span { font-size: .73rem; color: var(--mist); }
.merchant__body { min-height: 0; overflow: auto; padding: clamp(13px, 2vw, 24px); border: 1px solid var(--edge);
  background: linear-gradient(122deg,#0c1721fa,#0a121df1);
  box-shadow: 0 20px 56px #0007; }
.merchant__tabs { display:flex; flex-wrap:wrap; gap:6px; border-bottom:1px solid #e8ba7540; padding-bottom:10px; margin-bottom:16px; }
.merchant button { font:inherit; font-size:.9rem; color:inherit; border:1px solid #8396a06b;
  background:#1b2b35df; cursor:pointer; padding:8px 12px; }
.merchant button:focus-visible { outline:2px solid #ffe6aa; outline-offset:2px; }
.merchant button:hover:not(:disabled), .merchant button[aria-pressed=true] {
  border-color:#e4b978; background:#74552e61; color:#ffe7b5; }
.merchant button:disabled { cursor:not-allowed; opacity:.65; }
.merchant__tabs button { background:none; border-color:transparent; }
.merchant__tabs button[aria-pressed=true]::before { content:'◆'; color:var(--gold); margin-right:6px; font-size:.67rem; }
.merchant__talk button { width:100%; min-height:44px; margin-bottom:7px; text-align:left; display:flex; justify-content:space-between; gap:8px; }
.merchant__talk button span { color:var(--gold); flex:none; }
.merchant__echo { margin-bottom:14px; }
.merchant__columns { display:grid; grid-template-columns: 1fr 1fr; gap:14px; }
.merchant__list { list-style:none; margin:0; padding:0 4px 0 2px; display:grid; align-content:start; gap:7px; max-height:37dvh; overflow:auto; }
.merchant__list button { display:grid; grid-template-columns:33px minmax(0,1fr) auto; align-items:center; gap:8px; width:100%; text-align:left; }
.merchant__list button b { white-space:nowrap; color:var(--gold); font-size:.8rem; }
.merchant__item-name { display:grid; overflow-wrap:anywhere; }
.merchant__list button:focus-visible { outline:2px dashed #fff0d6; }
.merchant__list button[data-item-rarity] .merchant__icon { color:var(--item-rarity-color); filter:drop-shadow(0 0 .25rem var(--nocturne-rarity-light)); }
.merchant__icon { display:grid; place-items:center; border:1px solid var(--edge); color:var(--gold); height:33px; background:#ac824c29; }
.merchant__detail { min-height:200px; padding:15px; border:1px solid var(--edge); display:flex; flex-direction:column; gap:8px;
  background:radial-gradient(ellipse at 82% 15%,#7bc6bd18, transparent 70%),#0d1620; }
.merchant__detail h3 { margin:0; font:clamp(20px,2vw,30px) var(--serif); color:#fff0d2; }
.merchant__detail p { flex:1; margin:0; font-size:.88rem; color:#dce7ea; }
.merchant__detail .merchant__note { flex:0; color:#ffd2af; }
.merchant__detail .merchant__confirm { margin-top:auto; color:#191b20; background:linear-gradient(100deg,#ffe4aa,#d8ab65);
  text-shadow:none; border-color:#ffe7b5; font-weight:700; }
.merchant__detail .merchant__confirm:hover:not(:disabled) { background:#ffdf9a; color:#191b20; }
.merchant__empty, .merchant__error { margin:18px 0; color:var(--mist); }
.merchant__error { color:#ffd1c1; }
.merchant footer { display:flex; justify-content:space-between; align-items:center; gap:7px; margin-top:14px; color:var(--mist); font-size:.75rem; }
.merchant footer button { font-size:.75rem; }
.merchant kbd { border:1px solid var(--edge); color:var(--gold); padding:1px 5px; margin-right:3px; }
@media (max-width: 900px) {
  .merchant { grid-template-columns:minmax(115px,25%) minmax(0,1fr); gap:16px; }
  .merchant__axis { left:26%; }
}
</style>
