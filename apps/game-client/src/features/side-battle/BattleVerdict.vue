<script setup lang="ts">
import { onMounted, ref } from 'vue';

defineProps<{ result: 'victory' | 'defeat' | 'escape' }>();
const emit = defineEmits<{ continue: [] }>();
const continueButton = ref<HTMLButtonElement>();
onMounted(() => continueButton.value?.focus({ preventScroll: true }));
</script>

<template>
  <div class="battle-verdict" :data-verdict="result">
    <div class="verdict-stripe" aria-hidden="true" />
    <div class="verdict-content">
      <div class="verdict-signet" aria-hidden="true"><span>{{ result === 'escape' ? '↗' : '◇' }}</span></div>
      <p class="verdict-kicker">Fin du combat</p>
      <h3 class="verdict-title" role="status">{{ result === 'victory' ? 'Victoire' : result === 'escape' ? 'Fuite réussie' : 'Défaite' }}</h3>
      <div class="verdict-divider" aria-hidden="true" />
      <div class="verdict-actions">
        <slot name="report" />
        <button ref="continueButton" type="button" class="verdict-continue" @click="emit('continue')">
          Continuer <span aria-hidden="true">→</span>
        </button>
      </div>
      <slot />
    </div>
  </div>
</template>

<style scoped>
.battle-verdict {
  --verdict-light:#f1ddba;
  --verdict-muted:#c6a575;
  --verdict-glow:#b8905548;
  --verdict-core:#30281ff0;
  position:absolute; inset:0; z-index:6; isolation:isolate;
  display:grid; align-items:center; justify-items:center; text-align:center;
}
.battle-verdict[data-verdict="defeat"] {
  --verdict-light:#efcfcc;
  --verdict-muted:#c5928e;
  --verdict-glow:#b4788054;
  --verdict-core:#38292eee;
}
.battle-verdict[data-verdict="escape"] {
  --verdict-light:#dcefd9;
  --verdict-muted:#96bdab;
  --verdict-glow:#57967e52;
  --verdict-core:#192e2aef;
}
.verdict-stripe {
  position:absolute; inset-inline:0; top:50%; transform:translateY(-50%); z-index:-1;
  height:min(360px,100%); pointer-events:none;
  background:linear-gradient(180deg,transparent 0%,var(--verdict-glow) 20%,var(--verdict-core) 43% 57%,
    var(--verdict-glow) 80%,transparent 100%);
}
.verdict-stripe::before,.verdict-stripe::after {
  content:""; position:absolute; inset-inline:0; height:1px;
  background:linear-gradient(90deg,transparent 4%,var(--verdict-muted) 27% 73%,transparent 96%);
  opacity:.64;
}
.verdict-stripe::before { top:15%; }
.verdict-stripe::after { bottom:15%; }
.verdict-content {
  color:var(--verdict-light); width:min(100%,560px); padding:24px;
  box-sizing:border-box; text-shadow:0 2px 15px #161517;
}
.verdict-signet {
  position:relative; margin:0 auto 15px; width:35px; height:35px; display:grid; place-items:center;
  font:24px/1 Georgia,serif;
}
.verdict-signet::before {
  content:""; position:absolute; inset:4px; rotate:45deg; border:1px solid var(--verdict-muted);
  box-shadow:0 0 21px var(--verdict-glow);
}
.verdict-kicker {
  margin:0 0 7px; color:var(--verdict-light);
  font:650 10px/1.2 system-ui,sans-serif; text-transform:uppercase; letter-spacing:.34em;
}
.verdict-title {
  margin:0; padding-left:.095em;
  font:500 clamp(38px, 6.9vw, 90px)/1.07 Georgia,'Times New Roman',serif;
  letter-spacing:.095em; text-transform:uppercase;
}
.battle-verdict[data-verdict="escape"] .verdict-title { font-size:clamp(34px,5.2vw,72px); }
.verdict-divider {
  height:1px; width:min(220px,70%); margin:20px auto 25px;
  background:linear-gradient(90deg,transparent,var(--verdict-muted),transparent);
}
.verdict-actions { display:flex; flex-wrap:wrap; justify-content:center; gap:.5rem; }
.verdict-continue {
  background:#242329b8; color:var(--verdict-light); border:1px solid var(--verdict-muted);
  border-radius:3px; padding:9px 16px; cursor:pointer; font:650 13px/1.2 system-ui,sans-serif;
}
.verdict-continue span { margin-left:12px; }
.verdict-continue:hover { background:#40363be6; }
.verdict-continue:focus-visible { outline:2px solid var(--verdict-light); outline-offset:3px; }
</style>
