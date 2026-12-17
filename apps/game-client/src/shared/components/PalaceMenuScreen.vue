<script setup lang="ts">
import { onMounted, onBeforeUnmount, ref, useId, watch } from 'vue';

const props = withDefaults(defineProps<{
  mode: 'hero' | 'enemy' | 'menu';
  screenKey?: string;
  nocturne?: boolean;
  motion?: boolean;
  stackedDock?: boolean;
  title: string;
  subtitle: string;
  closeLabel?: string;
}>(), { closeLabel: 'Retour à la traversée' });
const emit = defineEmits<{ close: [] }>();
const id = useId();
const dialog = ref<HTMLDialogElement>();
const back = ref<HTMLButtonElement>();
const floatingDock = ref<HTMLElement>();
const dockPixels = ref<number>();
let dockObserver: ResizeObserver | undefined;
function measureDock() {
  const box = floatingDock.value;
  if (!props.nocturne || !box) return;
  const bottom = parseFloat(getComputedStyle(box).bottom) || 0;
  dockPixels.value = Math.ceil(box.getBoundingClientRect().height + bottom + 12);
}
watch(floatingDock, (box, oldBox) => {
  if (oldBox) dockObserver?.unobserve(oldBox);
  if (box) dockObserver?.observe(box);
  measureDock();
}, { flush:'post' });
let opener: HTMLElement | null = null;
watch(() => props.screenKey, () => {
  if (dialog.value) dialog.value.scrollTop = 0;
}, { flush: 'post' });

onMounted(() => {
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  if (typeof dialog.value?.showModal === 'function') dialog.value.showModal();
  else dialog.value?.setAttribute('open', '');
  back.value?.focus({ preventScroll: true });
  if (props.nocturne && typeof ResizeObserver !== 'undefined') {
    dockObserver = new ResizeObserver(measureDock);
    if (floatingDock.value) dockObserver.observe(floatingDock.value);
    measureDock();
  }

});

onBeforeUnmount(() => {
  dockObserver?.disconnect();
  dialog.value?.close?.();
  if (opener?.isConnected) opener.focus({ preventScroll: true });
});

function handleKey(event: KeyboardEvent) {
  if (event.key !== 'Escape') return;
  event.preventDefault();
  if (!event.repeat) emit('close');
}
</script>

<template>
  <dialog ref="dialog" class="palace-screen"
    :data-talent-atlas="mode === 'menu' ? undefined : mode" :data-run-menu="mode === 'menu' ? screenKey : undefined"
    :class="{ 'palace-screen--carnet': mode !== 'enemy', 'palace-screen--nocturne nocturne-ui': nocturne && mode !== 'enemy', 'palace-screen--docked': $slots.dock, 'palace-screen--stacked-dock': stackedDock }"
    :style="dockPixels !== undefined ? { '--dock-measured': dockPixels + 'px' } : undefined"
    :aria-labelledby="id" closedby="closerequest"
    @pointerdown.stop @click.stop @keydown.stop="handleKey" @cancel.prevent.stop="emit('close')">
    <div class="atlas-frame">
      <header class="atlas-masthead">
        <div>
          <p>{{ subtitle }}</p>
          <h2 :id="id">{{ title }}</h2>
        </div>
        <button ref="back" class="atlas-back" type="button" autofocus @click="emit('close')">
          <span aria-hidden="true">←</span> {{ closeLabel }}
        </button>
      </header>
      <div class="atlas-page"><slot /></div>
    </div>
    <div v-if="$slots.dock" ref="floatingDock" class="palace-screen__dock" data-floating-menu-dock>
      <div class="palace-screen__dock-items"><slot name="dock" /></div>
    </div>
    <div v-if="motion" :key="screenKey ?? mode" class="palace-screen__reveal"
      :data-menu-reveal="screenKey ?? mode" aria-hidden="true" />
  </dialog>
</template>

<style scoped>
.palace-screen {
  position: fixed; inset: 0; box-sizing: border-box;
  width: 100%; max-width: none; height: 100dvh; max-height: none;
  margin: 0; padding: 0; border: 0; overflow: auto; overscroll-behavior: contain;
  color: #f5ecd9; color-scheme: dark; background: #0c151c;
  background-image: linear-gradient(120deg, #253833, transparent 56%), radial-gradient(ellipse at 91% 110%, #2f2538, transparent 65%);
}
.palace-screen--carnet { background: var(--carnet-leather); }
.palace-screen::backdrop { background: #070d15; }
.atlas-frame { box-sizing: border-box; display: flex; flex-direction: column; min-height: 100%; gap: .55rem; padding: .75rem clamp(.75rem, 1.4vw, 1.5rem); margin: auto; }
.atlas-masthead { display: flex; justify-content: space-between; align-items: center; gap: .75rem; border-bottom: 1px solid #d5bd7f50; padding: 0 0 .55rem; }
.atlas-masthead p { margin: 0 0 .28rem; color: #e6c78c; font: 700 .68rem/1.3 system-ui; letter-spacing: .16em; text-transform: uppercase; }
.atlas-masthead h2 { margin: 0; color: #fff0cf; font: 500 clamp(1.65rem, 2.4vw, 2.35rem)/1.07 var(--font-display, Georgia), serif; }
.atlas-back { border: 1px solid #9c8456; background: #20302f; color: #fff1d2; border-radius: .4rem; padding: .55rem .85rem; cursor: pointer; font: 660 .84rem/1.3 system-ui; }
.atlas-back:hover { background: #324840; }
.atlas-back:focus-visible { outline: 2px solid #fff0ba; outline-offset: 3px; }
.atlas-page { min-width: 0; flex: 1; display: flex; flex-direction: column; }
.palace-screen--docked { --dock-clearance: 4.1rem; scroll-padding-block-end: var(--dock-clearance); }
.palace-screen--stacked-dock { --dock-clearance: 7.5rem; }
.palace-screen--docked .atlas-frame { padding-block-end: var(--dock-clearance); }
.palace-screen__dock {
  position: fixed; z-index: 15; inset-block-end: .75rem; inset-inline-start: 50%;
  transform: translateX(-50%); display: grid; justify-items: center; gap: .3rem;
  max-width: calc(100vw - 1.5rem); pointer-events: none;
}
.palace-screen__dock-items { display: contents; pointer-events: auto; }
.palace-screen__reveal {
  position: fixed; inset: 0; z-index: 20; pointer-events: none; visibility: hidden;
  background: linear-gradient(110deg, #0d1b20 12%, #21413c 82%, #a47846);
}
@media (prefers-reduced-motion: no-preference) {
  .palace-screen__reveal { animation: palace-menu-reveal 220ms cubic-bezier(.22,.7,.25,1) both; }
}
@keyframes palace-menu-reveal {
  from { opacity: .8; transform: translateX(-6%); visibility: visible; }
  to { opacity: 0; transform: translateX(8%); visibility: hidden; }
}
@media (max-height: 780px) {
  .atlas-frame { padding-block-start: .8rem; }
  .atlas-masthead { padding-bottom: .55rem; }
  .atlas-masthead h2 { font-size: 2rem; }
}

.palace-screen--nocturne {
  --carnet-leather:#0a0a10; --carnet-edge:#cbb1844f; --carnet-gold:#e0bb83;
  color:#e7dfd1; background:radial-gradient(ellipse at 29% 26%,#191a24,#0b0c13 53%,#050609); }
.palace-screen--nocturne.palace-screen--docked {
  scroll-padding-block-end:max(var(--dock-clearance),var(--dock-measured,0px));
}
.palace-screen--nocturne.palace-screen--docked .atlas-frame {
  padding-block-end:max(var(--dock-clearance),var(--dock-measured,0px));
}
.palace-screen--nocturne::backdrop { background:#050609; }
.palace-screen--nocturne .atlas-frame { width:min(100%,1520px); padding-inline:clamp(.75rem,4.2vw,4.1rem); }
.palace-screen--nocturne .atlas-masthead { border-color:#cdb28636; }
.palace-screen--nocturne .atlas-masthead h2 { color:#f1e8d8; font-weight:400; }
.palace-screen--nocturne .atlas-back { border:0; border-bottom:1px solid #cdb28660; border-radius:0; background:none; color:#e4c793; }
.palace-screen--nocturne .atlas-back:hover { background:#29202b; }
.palace-screen--nocturne .palace-screen__reveal { background:linear-gradient(110deg,#090a10,#1d1725,#9a754633); }
@media(max-height:560px) and (orientation:landscape) {
  .palace-screen--nocturne .atlas-frame { padding-top:.35rem; gap:.3rem; }
  .palace-screen--nocturne .atlas-masthead { padding-bottom:.25rem; }
  .palace-screen--nocturne .atlas-masthead h2 { font-size:1.25rem; }
  .palace-screen--nocturne .atlas-masthead p { margin:0; font-size:.61rem; }
  .palace-screen--nocturne .atlas-back { padding:.28rem .4rem; }
  .palace-screen--nocturne.palace-screen--stacked-dock { --dock-clearance:4.7rem; }
  .palace-screen--nocturne .palace-screen__dock { inset-block-end:.3rem; gap:.12rem; }
}
</style>
