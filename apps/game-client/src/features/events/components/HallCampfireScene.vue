<script setup lang="ts">
import { heroPortrait } from '../../side-battle/heroPortraits'

defineProps<{ motion: boolean }>()

// Full-body portraits from the same registry as the turn cards, not new character art.
const travellers = [
  { key: 'porteur', label: 'Le Porteur', x: 161, y: 270, flip: 1, width: 106, height: 231, delay: '-6s' },
  { key: 'mina', label: 'Mina Rastre', x: 273, y: 239, flip: 1, width: 157, height: 190, delay: '-.8s' },
  { key: 'thomas', label: 'Satyr Rastre', x: 489, y: 240, flip: -1, width: 139, height: 206, delay: '-2.7s' },
  { key: 'mane-canon', label: 'Hizumi Mastore', x: 605, y: 269, flip: -1, width: 146, height: 217, delay: '-4.6s' },
].map(person => ({ ...person, portrait: heroPortrait(person.key)?.figure }))
const embers = [17, 26, 31, 35, 40, 45, 50, 59, 62, 67, 73]
</script>

<template>
  <div class="campfire" :class="{ 'campfire--still': !motion }">
    <svg viewBox="0 0 760 310" role="img"
      aria-label="Le Porteur, Mina, Thomas et Mané se retrouvent autour d’un petit feu dans une alcôve du Palais.">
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
      <ellipse cx="380" cy="257" rx="274" ry="43" fill="#771e28" opacity=".30"/>
      <ellipse class="warm-light" cx="380" cy="233" rx="305" ry="143" fill="url(#camp-light)"/>
      <path d="M75 277Q380 239 685 277 M132 289Q380 262 628 289"
        fill="none" stroke="#d1aa71" stroke-opacity=".16"/>
      <g v-for="person in travellers" :key="person.key"
        :transform="`translate(${person.x} ${person.y}) scale(${person.flip} 1)`">
        <title>{{ person.label }}</title>
        <ellipse cy="1" :rx="person.width * .32" :ry="person.height * .033" fill="#101315" opacity=".68"/>
        <g class="traveller" :style="{ animationDelay: person.delay }">
          <image v-if="person.portrait" class="traveller-portrait" :href="person.portrait"
            :x="-person.width / 2" :y="-person.height" :width="person.width" :height="person.height"
            preserveAspectRatio="xMidYMax meet" />
        </g>
      </g>
      <g transform="translate(380 253)">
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
.traveller { transform-origin: 0 0; animation: camp-listen 7.6s ease-in-out infinite; }
.traveller-portrait { filter: drop-shadow(0 5px 5px #140e0fbb) drop-shadow(0 0 5px #f3a76138); }
.flame { transform-origin: 4px 8px; animation: camp-flicker 1.35s ease-in-out infinite alternate; }
.warm-light { animation: camp-glow 2.45s ease-in-out infinite alternate; }
.ember { animation: camp-rise 4s linear infinite; }
@keyframes camp-listen {
  0%, 46%, 100% { transform: rotate(0) scaleY(1); }
  16%, 28% { transform: rotate(2deg) scaleY(1.015); }
  65%, 74% { transform: rotate(-.8deg) scaleY(.992); }
}
@keyframes camp-flicker { 0%, 74% { transform: scale(.93, 1.04) rotate(-5deg); } 29%, 100% { transform: scale(1.09, .90) rotate(4deg); } 47% { transform: scale(.96, 1.1); } }
@keyframes camp-glow { 0%, 42% { opacity: .76; } 100% { opacity: 1; } }
@keyframes camp-rise { from { opacity: 0; transform: translate(0, 7px); } 25% { opacity: .85; } to { opacity: 0; transform: translate(15px, -48px); } }
.campfire--still * { animation: none; }
@media (prefers-reduced-motion: reduce) { .campfire * { animation: none; } }
</style>
