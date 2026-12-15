<script setup lang="ts">
defineProps<{ motion: boolean }>()

const travellers = [
  { key: 'porteur', label: 'Le Porteur', x: 176, y: 189, flip: 1, dark: '#293433', light: '#617371', hair: '#302723', delay: '0s' },
  { key: 'mina', label: 'Mina', x: 278, y: 165, flip: 1, dark: '#563448', light: '#9b5b79', hair: '#403041', delay: '-2s' },
  { key: 'thomas', label: 'Thomas', x: 483, y: 165, flip: -1, dark: '#34445c', light: '#607ba3', hair: '#40312e', delay: '-4s' },
  { key: 'mane', label: 'Mané', x: 591, y: 187, flip: -1, dark: '#30463f', light: '#789381', hair: '#302821', delay: '-6s' },
]
const embers = [17, 26, 31, 35, 40, 45, 50, 59, 62, 67, 73]
</script>

<template>
  <div class="campfire" :class="{ 'campfire--still': !motion }">
    <svg viewBox="0 0 760 310" role="img"
      aria-label="Le Porteur, Mina, Thomas et Mané sont assis près d’un petit feu et discutent dans une alcôve du Palais.">
      <defs>
        <linearGradient id="camp-stone" x2="0" y2="1">
          <stop stop-color="#131a22"/><stop offset="1" stop-color="#242b2a"/>
        </linearGradient>
        <radialGradient id="camp-light">
          <stop stop-color="#ffab61" stop-opacity=".46"/><stop offset="1" stop-color="#f19d59" stop-opacity="0"/>
        </radialGradient>
        <linearGradient id="camp-flame" x2="0" y2="1">
          <stop stop-color="#e88539"/><stop offset=".65" stop-color="#ffc16a"/><stop offset="1" stop-color="#fff3ba"/>
        </linearGradient>
        <linearGradient id="camp-veil" x2="0" y2="1">
          <stop stop-color="#080e17" stop-opacity="0"/><stop offset="1" stop-color="#080e17" stop-opacity=".85"/>
        </linearGradient>
      </defs>
      <rect width="760" height="310" fill="url(#camp-stone)"/>
      <path d="M253 198V104a127 117 0 0 1 254 0v94M266 198v-92a114 102 0 0 1 228 0v92
        M321 193v-81a59 57 0 0 1 118 0v81" fill="none" stroke="#80745e" stroke-opacity=".35" stroke-width="2"/>
      <path d="M337 193v-80a43 41 0 0 1 86 0v80Z" fill="#121d28"/>
      <path d="M380 74v119M338 124h84M348 93l64 50m0-50-64 50" fill="none" stroke="#546673" stroke-opacity=".55"/>
      <g fill="#4a4741">
        <path d="M37 0h44v183l15 11v17H19v-17l18-11Zm641 0h44v183l19 11v17h-80v-17l17-11Z"/>
        <path d="M49 0h4v177h-4Zm642 0h4v177h-4Z" fill="#766958" opacity=".8"/>
      </g>
      <path d="M0 192h760v118H0Z" fill="#292827"/>
      <path d="M0 204h760M0 225h760M0 255h760M0 291h760M362 192l-294 118m308-118-100 118m108-118 100 118m-88-118 295 118"
        stroke="#a78b6e" stroke-opacity=".17" fill="none"/>
      <ellipse class="warm-light" cx="380" cy="213" rx="295" ry="104" fill="url(#camp-light)"/>
      <ellipse cx="380" cy="246" rx="233" ry="38" fill="#771e28" opacity=".22"/>
      <g v-for="person in travellers" :key="person.key" :transform="`translate(${person.x} ${person.y}) scale(${person.flip} 1)`">
        <title>{{ person.label }}</title>
        <ellipse cx="11" cy="58" rx="57" ry="10" fill="#101315" opacity=".68"/>
        <path d="M-25 43h65l13 8-7 12h-65l-11-8Z" fill="#433732" stroke="#97745a" stroke-width="1.5"/>
        <path :fill="person.dark" :stroke="person.light" stroke-width="1.4"
          d="M-9 10c6 19 24 24 42 21l17-2 12 14-9 10-19-9L9 52-24 47Z"/>
        <path d="M45 47l16-7 11 11q5 7-3 9l-22-5Zm-24 0 17 2 4 9-27 4q-9-3-3-8Z" fill="#232227" stroke="#67564a"/>
        <g class="traveller" :style="{ animationDelay: person.delay }">
          <path :fill="person.dark" :stroke="person.light" stroke-width="1.6"
            d="M-26 35q4-30 12-44L0-17 18-11l14 17 8 15-12 8L12 10l-2 19 15 13-38 7-18-8Z"/>
          <path :fill="person.light" opacity=".72" d="M-14-9 0-17 17-11l-4 12L4 13-2 28l-3-22Z"/>
          <path fill="#d29970" stroke="#3b2b29" d="M7-23 4-11l10 4 4-14Zm1-29q15-1 18 12l-1 6 6 5-6 3-3 10-13 1L0-27l-5-13Z"/>
          <path d="M17-33l6 1m-6 9 4 1" stroke="#51352e" stroke-width="1.4" stroke-linecap="round"/>
          <path :fill="person.hair" stroke="#37282a" stroke-width="1.3"
            d="M-6-44q8-16 22-10l11 8-2 7-8-4-10 6-7 11-7-7Z"/>
          <path v-if="person.key === 'porteur'" d="M-11-41l5-12 15-8 12 5 7 11-15-2-9 10-10 8Z" fill="#52535b" stroke="#ba9869" stroke-width="1.6"/>
          <path v-if="person.key === 'mina'" d="M-6-45Q9-58 20-49L7-38-3-26-8-12l-7-7Z" fill="#7e4c63" stroke="#ab7187"/>
          <path v-if="person.key === 'thomas'" d="M6-39l3 9 15 1 2-6-8-4Zm-1 9-7-3" fill="none" stroke="#d7bb8b" stroke-width="1.5"/>
          <path v-if="person.key === 'mane'" d="M-5-42q9-22 26-9l-9 6q-8 14-8 24l-8 13-8-8Z" fill="#78624f" stroke="#c89d6f"/>
          <g class="gesture" :style="{ animationDelay: person.delay }">
            <path :fill="person.dark" :stroke="person.light" stroke-width="1.5" d="M22 0l11 15 18-7 4 9-24 12-16-16Z"/>
            <path fill="#d6a17b" stroke="#835947" d="M50 10l8-6 6 4-2 7-9 4Z"/>
            <path v-if="person.key !== 'porteur'" d="M56 2h13l-2 11h-9Zm12 2q8-1 6 4-1 4-6 3" fill="#ae8469" stroke="#ffcd92"/>
          </g>
          <path v-if="person.key === 'thomas'" d="m-4 35 14-1 11 10-16 3Z" fill="#604442" stroke="#d29c71"/>
        </g>
      </g>
      <g transform="translate(380 228)">
        <ellipse cy="10" rx="47" ry="13" fill="#191a1a" opacity=".7"/>
        <path d="M-38 10q5-17 23-19h32q20 2 22 17-26 17-77 2Z" fill="#51443c" stroke="#ba9675" stroke-width="1.7"/>
        <path d="M-22 3l39 10m8-13-40 12" stroke="#482923" stroke-width="7" stroke-linecap="round"/>
        <path d="M-22 2l38 8m5-9-31 10" stroke="#b75c3a" stroke-width="2" stroke-linecap="round"/>
        <g class="flame">
          <path d="M-21 2c-15-19 7-23 4-40 9 5 10 14 10 15C-10-47 8-42 2-60 24-37 23-17 18-11c6-1 9-8 10-13 13 22-2 33-24 32Z" fill="url(#camp-flame)"/>
          <path d="M-7 7q-17-12 3-31 0 8 3 10 1-13 7-21C8-17 22-3 10 6Z" fill="#fff1bc"/>
        </g>
        <g v-for="(ember, index) in embers" :key="ember" :transform="`translate(${ember - 45} ${-25 - index % 4 * 13})`">
          <circle class="ember" :style="{ animationDelay: `-${index * 0.41}s` }" :r="index % 2 ? 1.4 : 2" fill="#ffe2a6"/>
        </g>
      </g>
      <rect y="267" width="760" height="43" fill="url(#camp-veil)"/>
    </svg>
  </div>
</template>

<style scoped>
.campfire { background: #171d21; box-shadow: inset 0 0 0 1px #ccb28c4c; border-radius: 12px; overflow: hidden; }
.campfire svg { display: block; width: 100%; }
.traveller { transform-origin: 0 37px; animation: camp-listen 8s ease-in-out infinite; }
.gesture { transform-origin: 22px 4px; animation: camp-speak 8s ease-in-out infinite; }
.flame { transform-origin: 4px 8px; animation: camp-flicker 1.35s ease-in-out infinite alternate; }
.warm-light { animation: camp-glow 2.45s ease-in-out infinite alternate; }
.ember { animation: camp-rise 4s linear infinite; }
@keyframes camp-listen { 0%, 41%, 100% { transform: rotate(0); } 17%, 25% { transform: rotate(5deg); } 60%, 70% { transform: rotate(-2deg); } }
@keyframes camp-speak { 0%, 42%, 100% { transform: rotate(0); } 16%, 26% { transform: rotate(-13deg); } 20% { transform: rotate(-7deg); } }
@keyframes camp-flicker { 0%, 74% { transform: scale(.93, 1.04) rotate(-5deg); } 29%, 100% { transform: scale(1.09, .90) rotate(4deg); } 47% { transform: scale(.96, 1.1); } }
@keyframes camp-glow { 0%, 42% { opacity: .76; } 100% { opacity: 1; } }
@keyframes camp-rise { from { opacity: 0; transform: translate(0, 7px); } 25% { opacity: .85; } to { opacity: 0; transform: translate(15px, -48px); } }
.campfire--still * { animation: none; }
@media (prefers-reduced-motion: reduce) { .campfire * { animation: none; } }
</style>
