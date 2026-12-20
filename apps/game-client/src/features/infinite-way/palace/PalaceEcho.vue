<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import PalaceVision from './PalaceVision.vue'
import { palaceSound } from './palaceSound'
import { enqueue, signals, type Signal } from './notifications'
import { actorRow, cell, signFor, type PalaceView } from './palaceLife'

const props = defineProps<{
  view: PalaceView
  instance: string
  traversal?: string
  revision: number
  members: readonly {displayName: string; isDefeated: boolean}[]
  motion: boolean
  loading: boolean
  blocked: boolean
  spatial?: boolean
  errorMessage?: string
}>()
const emit = defineEmits<{decide: [offer: string, choice: string, request: string]; visibility: [open: boolean]}>()
const dialog = ref<HTMLDialogElement>()
const guidance = ref<HTMLDivElement>()
let chosenRevision: number | undefined
const visible = ref(false)
const hidden = ref(document.hidden)
const volume = ref(0)
const sound = palaceSound()
const queue = ref<Signal[]>([])
const notice = ref('')
const quiet = ref(false)
const tick = ref(0)
const interactionCount = computed(() => props.view.offers.length)
const mood = computed(() => props.view.nuance ? `${props.view.name} · ${props.view.nuance}` : props.view.name)
const triggerLabel = computed(() => `Humeur du Palais : ${mood.value}` + (interactionCount.value
  ? `, ${interactionCount.value} interaction${interactionCount.value > 1 ? 's disponibles' : ' disponible'}`
  : ''))
const heroes = computed(() => props.members.filter(m => !m.isDefeated)
  .map(m => actorRow(m.displayName)).filter(row => row >= 0))
const paused = computed(() => props.blocked || hidden.value || props.loading || visible.value)
const cache = new Map<string,string>()
function decide(offer: string, choice: string) {
  if (props.loading || props.blocked) return
  const key = [props.instance, props.revision, offer, choice].join('/')
  const request = cache.get(key) ?? crypto.randomUUID()
  cache.set(key, request)
  chosenRevision = props.revision
  emit('decide', offer, choice, request)
}
watch([() => props.loading, () => props.revision], ([loading, revision]) => {
  if (loading || chosenRevision === undefined) return
  const confirmed = revision > chosenRevision
  chosenRevision = undefined
  if (confirmed && visible.value && (props.view.nextStep || props.view.lastInteraction)) {
    guidance.value?.scrollIntoView?.({ block: 'nearest' })
  }
}, { flush: 'post' })
function updateVisibility() { hidden.value = document.hidden }
function open() {
  if (props.blocked || props.loading) return
  const view = dialog.value
  if (!view) return
  if (!view.open) {
    if (typeof view.showModal === 'function') view.showModal()
    else view.setAttribute('open', '')
  }
  visible.value = true
}
function close() {
  const view = dialog.value
  if (typeof view?.close === 'function') view.close()
  else view?.removeAttribute('open')
  visible.value = false
}
defineExpose({ open })
function preference(value?: boolean) {
  try {
    if (value !== undefined) localStorage.setItem('iw.palace.quiet', String(value))
    quiet.value = localStorage.getItem('iw.palace.quiet') === 'true'
  } catch { quiet.value = value ?? false }
}
onMounted(() => {
  preference()
  try { volume.value = Math.max(0, Math.min(1, Number(localStorage.getItem('iw.palace.volume')) || 0)) } catch { /* session */ }
  document.addEventListener('visibilitychange', updateVisibility)
})
onBeforeUnmount(() => {
  document.removeEventListener('visibilitychange', updateVisibility)
  sound.dispose()
})
watch([paused, volume, () => props.view.nuance], () => {
  if (paused.value) sound.stop()
  else sound.play(props.view.nuance ? 'deuil' : props.view.theme,volume.value)
  try { localStorage.setItem('iw.palace.volume',String(volume.value)) } catch { /* session */ }
})
watch(() => props.blocked, b => { if (b && visible.value) close() })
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
function seen(id:string) {
  try { return !!sessionStorage.getItem('iw.echo.'+id) } catch { return false }
}
function remember(id:string) {
  try { sessionStorage.setItem('iw.echo.'+id,'1') } catch { /* private browsing */ }
}
watch(()=>props.view,(view,prior)=>{
  const changes = signals(view,props.instance,prior).map(s =>
    s.id.endsWith('.arrival') && props.traversal ? {...s,id:props.traversal+'.arrival'} : s
  ).filter(s=>!seen(s.id))
  if (visible.value) changes.forEach(s=>remember(s.id))
  queue.value = enqueue(queue.value,visible.value ? [] : changes,view)
},{immediate:true})
watch(visible,open=>{
  emit('visibility', open)
  if (open) { queue.value.forEach(s=>remember(s.id)); queue.value=[] }
})
let lastShown = 0
watch([paused,quiet,()=>queue.value[0]],(_,__,cleanup)=>{
  notice.value=''
  const first = queue.value[0]
  if (paused.value || quiet.value || !first) return
  if (seen(first.id)) { queue.value.shift(); return }
  const delay = Math.max(400,lastShown + 8000 - Date.now())
  const start = window.setTimeout(()=>{
    notice.value=first.text
    lastShown=Date.now()
    remember(first.id)
  },delay)
  const stop = window.setTimeout(()=>{ queue.value.shift();notice.value='' },delay+4000)
  cleanup(()=>{clearTimeout(start);clearTimeout(stop)})
},{immediate:true})
</script>

<template>
  <button type="button" class="echo-trigger" :disabled="blocked || loading" @click="open"
    :data-spatial-echo-trigger="spatial || undefined" :title="view.notice" :aria-label="triggerLabel" aria-haspopup="dialog" :aria-expanded="visible">
    <i class="echo-symbol" aria-hidden="true">✧</i>
    <span class="echo-mood"><small>Humeur du Palais</small><strong>{{ mood }}</strong></span>
    <span v-if="interactionCount" class="echo-count" aria-hidden="true">{{ interactionCount }}</span>
  </button>
  <Teleport to="body">
    <p v-if="notice" role="status" class="echo-notice">{{ notice }}</p>
    <dialog ref="dialog" class="echo-panel" :data-spatial-echo-dialog="spatial || undefined" aria-label="L’Écho du Palais" @close="visible = false" @keydown.stop>
      <template v-if="visible">
        <header><span>L’ÉCHO DU PALAIS</span><button type="button" @click="close">Fermer</button></header>
        <p v-if="errorMessage" class="echo-error" role="alert">{{ errorMessage }}</p>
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
        <p v-if="view.traces?.includes('butler') && view.theme==='deuil'">Un domestique ramasse le tissu du Majordome.</p>
        <p v-if="view.traces?.includes('lily')">Un lys témoigne de votre passage.</p>
        <section v-if="view.offers.length || view.nextStep || view.lastInteraction"
          class="echo-interactions" aria-label="Interactions du Palais" :aria-busy="loading">
          <h3>Interactions du Palais</h3>
          <div ref="guidance" role="status">
            <p v-if="view.nextStep" class="echo-next-step">
              <strong>Prochaine étape</strong><span>{{ view.nextStep }}</span>
            </p>
            <p v-if="view.lastInteraction" class="echo-last-interaction">
              <strong>Dernier choix</strong><span>{{ view.lastInteraction }}</span>
            </p>
          </div>
          <div v-for="offer in view.offers" :key="offer.id" class="echo-offer">
            <p>{{ offer.title }}</p>
            <p v-if="offer.hint" class="echo-offer-hint">{{ offer.hint }}</p>
            <button v-for="choice in offer.choices" :key="choice.id" type="button"
              :data-echo-offer="offer.id" :data-echo-choice="choice.id"
              :disabled="loading || blocked" @click="decide(offer.id, choice.id)">{{ choice.label }}</button>
          </div>
        </section>
        <PalaceVision v-if="view.traces?.includes('anomaly')" :theme="view.theme" :motion="motion"/>
        <h3 v-if="view.history.length">Souvenirs du trajet</h3>
        <ol aria-live="polite"><li v-for="(line, index) in [...view.history].reverse()" :key="index"><span v-for="part in line.split('  /  ')" :key="part" style="display:block">{{ part }}</span></li></ol>
        <label>Ambiance sonore · {{ Math.round(volume*100) }} %
          <input v-model.number="volume" type="range" min="0" max="1" step=".05">
        </label>
        <label><input type="checkbox" :checked="quiet" @change="preference(!quiet)"> Masquer les bandeaux</label>
      </template>
    </dialog>
  </Teleport>
</template>

<style scoped>
.echo-trigger {
  display:inline-flex; align-items:center; gap:.46rem; max-width:100%; min-height:33px; margin-top:.4rem;
  padding:.22rem .5rem; border-radius:4px; border:1px solid #9c7d555e; color:#f4dfb8;
  text-align:left; background:linear-gradient(90deg,#100e17fa,#09090fd6); cursor:pointer;
}
.echo-trigger:hover:not(:disabled) { border-color:#cca66b; color:#ffe5b6 }
.echo-trigger:focus-visible { outline:1px solid #ffe1a8; outline-offset:2px }
.echo-trigger:disabled { cursor:default; opacity:.72 }
.echo-symbol { font:normal 1rem Georgia,serif; color:#dfba80 }
.echo-mood { display:grid; gap:1px }
.echo-mood small { font:650 .56rem/1.1 system-ui; letter-spacing:.11em; text-transform:uppercase; color:#ddc699 }
.echo-mood strong { font:400 .83rem/1.12 Georgia,serif }
.echo-count { align-self:center; font:650 .65rem/1.3 system-ui; padding:.1rem .25rem; color:#3e2818; background:#e7c68c; border-radius:3px }
.echo-notice,.echo-panel { color:#f4ead6; background:#141523f7; border:1px solid #8e7650; box-shadow:0 12px 40px #0007 }
.echo-notice { position:fixed; z-index:12; top:12%; left:50%; transform:translateX(-50%); pointer-events:none; padding:.65rem 1.4rem; border-radius:3px; max-width:32rem }
.echo-panel { margin:auto; width:min(32rem,90vw); max-height:80vh; overflow:auto; padding:1.4rem; border-radius:8px; line-height:1.5 }
.echo-panel::backdrop { background:#080912a8 }
header,.state,.cast { display:flex; align-items:center; gap:1rem }
header { justify-content:space-between; letter-spacing:.16em; font-size:.75rem; color:#ddc397 }
.state { margin:1rem 0 }
.echo-next-step,.echo-last-interaction { display:grid; gap:.18rem; padding:.45rem .7rem; border-inline-start:1px solid #a68b60;
  color:#f2e7d4; background:linear-gradient(90deg,#2c2633,#1b1a27); font-size:.86rem }
.echo-last-interaction { background:linear-gradient(90deg,#201d2b,#1a1924); border-inline-start-color:#77708b }
.echo-interactions { margin-top:.85rem; padding:.7rem .85rem; border:1px solid #826e5377;
  border-radius:4px; background:#181724 }
.echo-interactions h3 { margin:0 }
.echo-error { color:#f6cbaa; }
.echo-offer + .echo-offer { margin-top:.55rem; padding-top:.35rem; border-top:1px solid #826e5344 }
.echo-offer-hint { color:#d5c7b5; font-size:.8rem }
.echo-next-step strong,.echo-last-interaction strong { font:650 .61rem/1.2 system-ui; letter-spacing:.13em; text-transform:uppercase; color:#e4c695 }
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
