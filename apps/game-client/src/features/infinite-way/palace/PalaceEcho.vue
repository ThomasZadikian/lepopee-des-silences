<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { actorRow, cell, signFor, type PalaceView } from './palaceLife'

const props = defineProps<{
  view: PalaceView
  instance: string
  revision: number
  members: readonly {displayName: string; isDefeated: boolean}[]
  motion: boolean
  loading: boolean
  blocked: boolean
}>()
const emit = defineEmits<{decide: [offer: string, choice: string, request: string]}>()
const dialog = ref<HTMLDialogElement>()
const visible = ref(false)
const hidden = ref(document.hidden)
const notice = ref('')
const quiet = ref(false)
const tick = ref(0)
const heroes = computed(() => props.members.filter(m => !m.isDefeated)
  .map(m => actorRow(m.displayName)).filter(row => row >= 0))
const paused = computed(() => props.blocked || hidden.value || props.loading || visible.value)
const cache = new Map<string,string>()
function decide(offer: string, choice: string) {
  if (props.loading || props.blocked) return
  const key = [props.instance, props.revision, offer, choice].join('/')
  const request = cache.get(key) ?? crypto.randomUUID()
  cache.set(key, request)
  emit('decide', offer, choice, request)
}
function updateVisibility() { hidden.value = document.hidden }
function open() {
  if (props.blocked || props.loading) return
  dialog.value?.showModal()
  visible.value = true
}
function preference(value?: boolean) {
  try {
    if (value !== undefined) localStorage.setItem('iw.palace.quiet', String(value))
    quiet.value = localStorage.getItem('iw.palace.quiet') === 'true'
  } catch { quiet.value = value ?? false }
}
onMounted(() => {
  preference()
  document.addEventListener('visibilitychange', updateVisibility)
})
onBeforeUnmount(() => document.removeEventListener('visibilitychange', updateVisibility))
watch(() => props.blocked, b => { if (b && visible.value) dialog.value?.close() })
watch([visible, hidden, () => props.motion], (_, __, cleanup) => {
  tick.value = 0
  if (!visible.value || !props.motion || hidden.value || window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) return
  const id = window.setInterval(() => { tick.value = (tick.value + 1) % 80 }, 150)
  cleanup(() => clearInterval(id))
})
function pose(row: number) {
  const phase = (tick.value + row * 17) % 80
  if (!tick.value) return 0
  if (phase === 5 || phase === 44) return 1
  if (phase >= 24 && phase < 32) return 2
  return phase >= 59 && phase < 68 ? 3 : 0
}
watch([paused, quiet, () => props.view.history.length, () => props.view.offers.length], (_, __, cleanup) => {
  notice.value = ''
  if (paused.value || quiet.value) return
  const key = 'iw.echo.' + props.instance + '.' + props.view.history.length + '.' + props.view.offers.length
  try { if (sessionStorage.getItem(key)) return } catch { /* private browsing */ }
  const start = window.setTimeout(() => {
    notice.value = props.view.offers.find(o => o.id === 'end')?.title
      ?? props.view.history.at(-1) ?? props.view.notice
    try { sessionStorage.setItem(key, '1') } catch { /* optional */ }
  }, 400)
  const stop = window.setTimeout(() => { notice.value = '' }, 4400)
  cleanup(() => { clearTimeout(start); clearTimeout(stop) })
}, { immediate: true })
</script>

<template>
  <button type="button" class="echo-trigger" :disabled="blocked || loading" @click="open"
    :title="view.notice" aria-haspopup="dialog">
    ✧ {{ view.theme === 'ordinaire' ? 'L’Écho' : view.name }}<span v-if="view.offers.length"> · {{ view.offers.length }}</span>
  </button>
  <Teleport to="body">
    <p v-if="notice" role="status" class="echo-notice">{{ notice }}</p>
    <dialog ref="dialog" class="echo-panel" aria-label="L’Écho du Palais" @close="visible = false" @keydown.stop>
      <template v-if="visible">
        <header><span>L’ÉCHO DU PALAIS</span><button type="button" @click="dialog?.close()">Fermer</button></header>
        <div class="state">
          <i class="sprite object" :style="cell(signFor(view.theme))" aria-hidden="true"></i>
          <div><h2>{{ view.name }}<small v-if="view.nuance"> · {{ view.nuance }}</small></h2>
          <p>{{ view.activity }}.</p></div>
        </div>
        <div class="cast" aria-hidden="true">
          <i v-for="row in heroes" :key="row" class="sprite hero" :style="cell(row * 4 + pose(row))"></i>
          <i v-if="view.theme === 'deuil' || view.theme === 'fete'" class="sprite resident"
            :style="cell((view.theme === 'deuil' ? 0 : 2) * 4 + pose(0))"></i>
        </div>
        <h3 v-if="view.offers.length">À découvrir</h3>
        <section v-for="offer in view.offers" :key="offer.id">
          <p>{{ offer.title }}</p>
          <button v-for="choice in offer.choices" :key="choice.id" type="button"
            :disabled="loading || blocked" @click="decide(offer.id, choice.id)">{{ choice.label }}</button>
        </section>
        <h3 v-if="view.history.length">Souvenirs du trajet</h3>
        <ol aria-live="polite"><li v-for="(line, index) in [...view.history].reverse()" :key="index">{{ line }}</li></ol>
        <label><input type="checkbox" :checked="quiet" @change="preference(!quiet)"> Masquer les bandeaux</label>
      </template>
    </dialog>
  </Teleport>
</template>

<style scoped>
.echo-trigger { white-space:nowrap; color:#f2d69d }
.echo-notice,.echo-panel { color:#f4ead6; background:#141523f7; border:1px solid #8e7650; box-shadow:0 12px 40px #0007 }
.echo-notice { position:fixed; z-index:12; top:12%; left:50%; transform:translateX(-50%); pointer-events:none; padding:.65rem 1.4rem; border-radius:3px; max-width:32rem }
.echo-panel { margin:auto; width:min(32rem,90vw); max-height:80vh; overflow:auto; padding:1.4rem; border-radius:8px; line-height:1.5 }
.echo-panel::backdrop { background:#080912a8 }
header,.state,.cast { display:flex; align-items:center; gap:1rem }
header { justify-content:space-between; letter-spacing:.16em; font-size:.75rem; color:#ddc397 }
.state { margin:1rem 0 }
.cast { justify-content:center; gap:0; border-bottom:1px solid #826e5377; padding-bottom:.5rem }
.sprite { flex:none; width:4.7rem; aspect-ratio:1; background-size:400% 400%; background-repeat:no-repeat }
.object { background-image:url('./mobilier.webp') }
.hero { background-image:url('./attente.webp') }
.resident { margin-left:1rem; background-image:url('./habitants.webp') }
h2,h3 { font-family:Georgia,serif; color:#efd197; font-weight:400; margin:0 }
h3 { margin-top:1rem }
p,ol { margin:.4rem 0 }
ol { padding-left:1.3rem }
section { margin-bottom:.8rem }
.echo-panel button { background:#252535; color:inherit; border:1px solid #927952; border-radius:3px; margin:.2rem .4rem .2rem 0; padding:.4rem .7rem; cursor:pointer }
.echo-panel button:hover,.echo-panel button:focus-visible { background:#464153; outline:1px solid #f3d9a8 }
label { display:block; margin-top:1rem; font-size:.85rem; color:#d5c6ae }
</style>
