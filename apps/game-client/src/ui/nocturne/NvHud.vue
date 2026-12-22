<script setup lang="ts">
import {computed,ref} from 'vue'
import NvIcon from './NvIcon.vue'
import NvMeter from './NvMeter.vue'
import './nocturne.css'
const props=defineProps<{heroes:{level?:number,id:string,name:string,face:string,hp:number,maxHp:number,mp:number,maxMp:number}[],room:string,mood:string,shards?:number,quest?:string,goal?:string,action?:{id:string,label:string,disabled?:boolean},quiet?:boolean,places:{id:string,label:string,group?:string}[],echoDisabled?:boolean,busy?:boolean}>()
const emit=defineEmits<{open:[key:string],hero:[id:string],inspect:[id:string],act:[id:string]}>()
const groups = computed(()=>{
  const names = ['À proximité','Passage','Rencontres','Services','Dangers','Échos','Découvertes','Trajets'];
  return names.map(name=>({name,items:props.places.filter(p=>(p.group ?? 'Trajets')===name)})).filter(g=>g.items.length);
})
const sheet=ref<HTMLDialogElement>()
function inspect(id:string){sheet.value?.close();emit('inspect',id)}
function act(){if(props.action&&!props.action.disabled&&!props.busy)emit('act',props.action.id)}
</script>
<template>
<section data-orbit-controls class="nv nv-hud" aria-label="Exploration">
<div class="nv-team" data-spatial-party="live">
<button :data-spatial-party-member="h.id" v-for="h in heroes" :key="h.id" class="nv-hero" :aria-label="h.name+' · '+h.hp+'/'+h.maxHp+' PV · '+h.mp+'/'+h.maxMp+' mana'" @click="emit('hero',h.id)">
<img v-if="h.face" :src="h.face" alt=""><span v-else>{{h.name.slice(0,1)}}</span><NvMeter kind="hp" :value="h.hp" :max="h.maxHp"/><NvMeter v-if="h.maxMp" kind="mp" :value="h.mp" :max="h.maxMp"/><em>{{h.name}}</em><span class="nv-sr"><template v-if="h.level">Niv. {{h.level}} · </template>{{h.hp}} / {{h.maxHp}} PV · {{h.mp}} / {{h.maxMp}} Mana</span>
</button></div>
<button class="nv-room" :disabled="echoDisabled" :aria-label="'Humeur du Palais : ' + mood + ' · ' + room + ' · Écho du Palais'" @click="emit('open','echo')"><NvIcon name="eclipse"/><span>{{room}}</span><em>{{mood}}</em></button>
<div class="nv-wallet"><template v-if="shards != null"><NvIcon name="shard"/><span>{{shards}}</span></template><button aria-label="Journal" @click="emit('open','journal')"><NvIcon name="feather"/></button><button aria-label="Pause" @click="emit('open','pause')"><NvIcon name="gear"/></button></div>
<button v-if="quest" class="nv-goal nv-stroke" @click="emit('open','locate')"><NvIcon name="objective"/><span>{{quest}}<em>{{goal}}</em></span></button>
<button v-if="action" class="nv-action nv-stroke" :disabled="busy||action.disabled" @click="act">{{action.label}}</button>
<nav class="nv-tools nv-stroke" aria-label="Outils">
<button aria-label="Observer" @click="sheet?.showModal()"><NvIcon name="observe"/></button>
<button aria-label="Besace" @click="emit('open','besace')"><NvIcon name="satchel"/></button>
<button aria-label="Carnet" @click="emit('open','carnet')"><NvIcon name="book"/></button>
</nav>
<dialog ref="sheet" class="nv-sheet" aria-label="Observer les environs"><button aria-label="Fermer" style="float:right" @click="sheet?.close()"><NvIcon name="close"/></button><h2>Observer</h2>
<p v-if="!places.length">Aucun lieu visible à proximité.</p>
<p v-if="quiet" role="status">Toutes les patrouilles de cette salle ont été dispersées.</p>
<small>Flèches ou ZQSD / WASD · Maj pour courir · E pour interagir · Espace pour s’arrêter</small>
<template v-for="group in groups" :key="group.name">
<h3>{{group.name}}</h3>
<button v-for="p in group.items"  :key="p.id" class="nv-line" @click="inspect(p.id)">{{p.label}} <NvIcon name="focus"/></button>
</template></dialog></section>
</template>
