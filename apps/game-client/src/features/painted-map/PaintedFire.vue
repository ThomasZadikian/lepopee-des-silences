<script setup lang="ts">
import {onMounted,onUnmounted,ref} from 'vue';

const canvas=ref<HTMLCanvasElement>();
let frame=0;
const motion=window.matchMedia('(prefers-reduced-motion: reduce)');

function paint(b:CanvasRenderingContext2D,t:number) {
  b.clearRect(0,0,360,430);
  b.save();
  b.translate(180,340);
  b.scale(1.7,1.7);
  const smoke=b.createRadialGradient(0,0,0,0,0,30);
  smoke.addColorStop(0,'#e5ded2');
  smoke.addColorStop(1,'#e5ded200');
  b.fillStyle=smoke;
  for(let i=0;i<13;i++){
    const p=(t*.36+i/13)%1;
    b.save();
    b.translate(24*p+10*Math.sin(i+p*5),-45-p*127);
    b.scale(.6+p,.75+p);
    b.globalAlpha=.13*Math.sin(p*Math.PI);
    b.fillRect(-30,-30,60,60);
    b.restore();
  }
  b.globalCompositeOperation='lighter';
  for(let i=0;i<12;i++){
    const p=(i/12+t*(.92+i*.023))%1,x=Math.sin(i*9.84)*16;
    const y=-7-p*(27+21*Math.cos(i*13.4))+4*Math.sin(i+t*7),f=1-p;
    const h=f*(37+34*Math.sin(i*3.1+t*4)**2),d=Math.sin(i+t*9)*7+5;
    b.globalAlpha=.69*f;
    b.beginPath();
    b.moveTo(x-10*f,y);
    b.bezierCurveTo(x-15*f,y-h*.45,x+d+3,y-h*.73,x+d,y-h);
    b.quadraticCurveTo(x+21*f,y-3,x+4*f,y+3);
    b.fillStyle=i%4?'#ef5311':'#ffd850';
    b.fill();
  }
  b.fillStyle='#ffae44';
  for(let i=0;i<18;i++){
    const p=(i/18+t*.55)%1;
    b.globalAlpha=.95*(1-p);
    b.fillRect(Math.sin(8*i+p*6)*22+p*19,-22-p*106,1.8,3);
  }
  b.restore();
}

function start(){
  cancelAnimationFrame(frame);
  const b=canvas.value?.getContext('2d');
  if(!b) return;
  if(motion.matches) return paint(b,1);
  let last=-Infinity;
  function tick(now:number){
    if(now-last>=1000/30){paint(b!,now/1000);last=now}
    frame=requestAnimationFrame(tick);
  }
  frame=requestAnimationFrame(tick);
}
onMounted(()=>{start();motion.addEventListener('change',start)});
onUnmounted(()=>{cancelAnimationFrame(frame);motion.removeEventListener('change',start)});
</script>
<template><canvas ref="canvas" width="360" height="430" aria-hidden="true"/></template>
<style scoped>
canvas{position:absolute;width:126%;height:299%;left:-13%;bottom:-24%}
</style>
