<script setup lang="ts">
import {computed,ref} from 'vue';
import {actorOrder,foot,pieceOrder,type Piece} from './scenery';

const props=defineProps<{pieces:readonly Piece[];width:number;height:number;actor:{x:number;y:number}}>();
const emit=defineEmits<{preview:[id:string,offset:number|undefined]}>();
const selected=ref(props.pieces.find(p=>p.footprint)?.id);
const piece=computed(()=>props.pieces.find(p=>p.id===selected.value));
function preview(event:Event){
  const n=(event.target as HTMLInputElement).valueAsNumber;
  if(piece.value && Number.isFinite(n)) emit('preview',piece.value.id,n);
}
const line=computed(()=>piece.value && foot(piece.value));
</script>
<template>
  <div class="depth-inspector">
    <svg :viewBox="'0 0 '+width+' '+height" aria-hidden="true">
      <g v-for="p in pieces" :key="p.id" :transform="'translate('+p.x+' '+p.y+') scale('+(p.flip?-1:1)+' 1)'"
        :class="{selected:p.id===selected}">
        <ellipse v-if="p.footprint && 'ellipse' in p.footprint" :cx="p.footprint.ellipse[0]" :cy="p.footprint.ellipse[1]"
          :rx="p.footprint.ellipse[2]" :ry="p.footprint.ellipse[3]"/>
        <polygon v-else-if="p.footprint" :points="p.footprint.polygon.join(' ')"/>
      </g>
      <line v-if="piece && line!=null" :x1="piece.x-piece.w/2" :x2="piece.x+piece.w/2" :y1="line" :y2="line" stroke="#ffd358" stroke-width="3"/>
      <circle :cx="actor.x" :cy="actor.y" r="6" fill="cyan"/>
    </svg>
    <aside @click.stop @keydown="event=>{if(event.key!=='F8')event.stopPropagation()}">
      <select v-model="selected" aria-label="Décor à inspecter">
        <option v-for="p in pieces" :key="p.id" :value="p.id">{{p.id}} · {{p.art}}</option>
      </select>
      <div v-if="piece">Pieds {{actor.y.toFixed(1)}} · seuil {{typeof piece.depth==='string'?piece.depth:line?.toFixed(1)}} ·
        {{actorOrder(actor.y)>pieceOrder(piece)?'devant':'derrière'}}</div>
      <label v-if="piece && typeof piece.depth!=='string'">Décalage
        <input type="number" step="0.1" :value="piece.depth??0" @input="preview">
        <button type="button" @click="emit('preview',piece.id,undefined)">Rétablir</button>
      </label>
    </aside>
  </div>
</template>
<style scoped>
.depth-inspector,svg{position:absolute;inset:0;width:100%;height:100%;pointer-events:none;z-index:10000002}
g{stroke:#ff736a;fill:#d5302355}
.selected{stroke:#ffe287;fill:#ffdc6580}
aside{position:absolute;top:15%;left:2%;pointer-events:auto;background:#15182eeb;padding:10px;font:14px/1.6 monospace;color:#fff;z-index:10000003}
input{width:7em;margin:0 6px} select,input{font:inherit;color:#ffe8b7;background:#1a2038}
</style>
