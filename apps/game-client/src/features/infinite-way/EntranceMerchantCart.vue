<script setup lang="ts">
import { ref } from 'vue';
import CharacterSpriteFrame from '../side-battle/CharacterSpriteFrame.vue';
import { characterSpritesEnabled } from '../side-battle/characterSprites';
const showSprite = characterSpritesEnabled();

defineProps<{ busy: boolean }>();
const emit = defineEmits<{ open: [] }>();
const button = ref<HTMLButtonElement>();
defineExpose({ focus: () => button.value?.focus() });
</script>

<template>
  <button ref="button" class="caravan" type="button" :disabled="busy"
    aria-label="Ouvrir le Comptoir du marchand" @click="emit('open')">
    <svg viewBox="0 0 124 78" aria-hidden="true">
      <ellipse cx="62" cy="68" rx="55" ry="7" fill="#14111b" opacity=".62"/>
      <path d="M75 48 112 57 115 52 83 42Z" fill="#78503b" stroke="#ca9661" stroke-width="1.5"/>
      <path d="M23 27h60v27H23z" fill="#272131"/>
      <path d="M26 27h6v29h-6zM72 23h5v33h-5z" fill="#a37247"/>
      <path d="m18 44 12 3 52-5v12l-52 8-12-5Z" fill="#704834" stroke="#d3a36c" stroke-width="1.4"/>
      <path d="m29 54 52-8m-50 13 48-7" stroke="#d3a36c" opacity=".7"/>
      <path d="M17 29 28 12 73 9 87 24 83 30 31 36Z" fill="#2f8077" stroke="#e4bd7a" stroke-width="1.5"/>
      <path d="M28 12 33 11 43 34 31 36 17 29ZM47 11l10-1 10 21-12 2Zm24-2 2 0 14 15-4 6-7 1Z" fill="#ba9970" opacity=".9"/>
      <path d="m18 29 13 7 52-6" fill="none" stroke="#efd09b" stroke-width="2"/>
      <path d="m41 41 8-3 10 3v7l-18 2Zm18 0 8-5 7 4v6l-15 2Z" fill="#cb9e60" stroke="#5b3e31" stroke-width="1.3"/>
      <g fill="#2d2632" stroke="#c39563" stroke-width="2.4">
        <circle cx="34" cy="61" r="13"/><circle cx="74" cy="57" r="11"/>
        <path d="M34 50v22M23 61h22m-19-8 16 16m0-16L26 69M74 48v18m-9-9h18m-15-6 12 12m0-12L68 63" stroke-width="1.4"/>
      </g>
      <circle cx="34" cy="61" r="3" fill="#f3cb8b"/><circle cx="74" cy="57" r="2.5" fill="#f3cb8b"/>
      <circle cx="88" cy="39" r="12" fill="#fec86d" opacity=".17"/>
      <path d="M86 29v4m-3 1h8l2 3-2 9h-8l-1-9Z" fill="#f7be69" stroke="#81543c" stroke-width="1.4"/>
      <path d="M87 36v8" stroke="#fff1b1" stroke-width="1.6"/>
    </svg>
    <CharacterSpriteFrame v-if="showSprite" figure="marchand" direction="SW" class="merchant-figurine" />
    <span>Comptoir</span>
  </button>
</template>

<style scoped>
.caravan{position:relative;display:grid;justify-items:center;gap:0;min-width:76px;padding:0 3px 1px;border:0;border-radius:8px;
  color:#ffe4ad;background:transparent;cursor:pointer;text-shadow:0 2px 4px #0e1725}
.caravan svg{display:block;width:clamp(74px,8vw,112px);height:auto;filter:drop-shadow(0 3px 3px #140b115c)}
.caravan .merchant-figurine{position:absolute;width:60%;left:58%;bottom:21%;pointer-events:none}
.caravan span{font-size:clamp(10px,1vw,12px);font-weight:650;padding:1px 7px;border-radius:5px;
  background:#122431eb;border:1px solid #b78b54}
.caravan:hover:not(:disabled) svg,.caravan:focus-visible svg{filter:drop-shadow(0 0 6px #f4ba6eaa) brightness(1.13)}
.caravan:focus-visible{outline:2px solid #ffe4ad;outline-offset:3px}
.caravan:disabled{cursor:default}
</style>
