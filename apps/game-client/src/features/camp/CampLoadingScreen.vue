<template>
  <div class="camp-loading" role="status" aria-label="Préparation du Camp">
    <span aria-hidden="true">✦</span>
    <strong>Le Camp des fouilles</strong>
    <small>Préparation du décor…</small>
  </div>
</template>

<style scoped>
.camp-loading{position:fixed;inset:0;z-index:1100;display:grid;align-content:center;justify-items:center;gap:.55rem;
  color:#fff1d7;background:radial-gradient(ellipse at 50% 48%,#231a29f5,#0b0913fc 72%);
  font-family:var(--nv-serif,Georgia,serif);text-shadow:0 2px 6px #090711}
.camp-loading span{color:var(--nv-gold,#e6bf82);font-size:.92em}
.camp-loading strong{font:normal clamp(1.25rem,3.8vw,2.1rem) var(--nv-serif,Georgia,serif)}
.camp-loading small{color:#dac6a8;font:clamp(.78rem,1.3vw,.94rem) var(--nv-sans,system-ui)}
</style>
