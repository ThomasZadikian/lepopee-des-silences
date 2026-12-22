import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
import {cpSync,existsSync,mkdirSync,writeFileSync,mkdtempSync,rmSync} from 'node:fs';
import {resolve,dirname,join} from 'node:path';
import {tmpdir} from 'node:os';
const [repo,outArg]=process.argv.slice(2);
if(!repo||!outArg) throw Error('node extract.mjs <repo> <projet Godot>');
const app=resolve(repo,'apps/game-client');
const out=resolve(outArg,'assets');
const src=resolve(app,'src');
const require=createRequire(resolve(app,'package.json'));
const {rolldown}=await import(pathToFileURL(require.resolve('rolldown')).href);
const work=mkdtempSync(join(tmpdir(),'iw-extract-'));
const imp=(x)=>JSON.stringify(resolve(src,'features',x));
try {
  const entry=join(work,'entry.mjs');
  writeFileSync(entry,`
  import * as camp from ${imp('camp/camp.ts')};
  import * as q from ${imp('camp/campQuest.ts')};
  import * as r from ${imp('camp/campRecruitDialogue.ts')};
  import {campPieces} from ${imp('camp/campScenery.ts')};
  import {toneFor} from ${imp('painted-map/paintedTones.ts')};
  import {groundShadows} from ${imp('painted-map/sceneCache.ts')};
  import {pieceOrder,foot,layers} from ${imp('painted-map/scenery.ts')};
  export {camp,q,r,campPieces,toneFor,groundShadows,pieceOrder,foot,layers};`);
  const bundle=await rolldown({input:entry});
  const file=join(work,'bundle.mjs'); await bundle.write({file,format:'esm'}); await bundle.close();
  const {camp:c,q,r,campPieces,toneFor,groundShadows,pieceOrder,foot,layers}=await import(pathToFileURL(file));
  function put(source,destination){const dest=resolve(out,destination);mkdirSync(dirname(dest),{recursive:true});cpSync(resolve(src,source),dest);return 'res://assets/'+destination;}
  const pieces=campPieces.map(p=>{
    const f=`features/painted-map/tones/${toneFor(p)}/${p.art}.webp`;
    const base=existsSync(resolve(src,f))?f:`features/painted-map/art/${p.art}.webp`;
    return {...p,key:pieceOrder(p),foot:foot(p),texture:put(base,'scene/'+base.split('/').slice(2).join('/'))};
  });
  const col=c.width/8, row=Math.ceil(c.height/8), mask=Array.from({length:col*row},(_,i)=>+c.walkable({x:i%col*8,y:Math.floor(i/col)*8}));
  const mapArt=name=>put('features/camp/art/'+name+'.webp',name+'.webp');
  const residents=c.people.map(p=>({...p,texture:mapArt(p.id+'-map'),portrait:mapArt(p.id)}));
  const heroIds=['porteur','mina','thomas','mane'];
  const heroes=Object.fromEntries(heroIds.map(id=>[id,put('assets/exploration-walk/walk-'+(id==='mane'?'mane-canon':id)+'.webp',id+'.webp')]));
  const portraits=Object.fromEntries(heroIds.map(id=>[id,put('assets/dialogue-portraits/'+id+'-neutral.webp',id+'-neutral.webp')]));
  const d={pieces,layers,width:c.width,height:c.height,grid:{col,row,unit:8,mask},entrance:c.entrance,sites:c.sites,residents,companions:c.companions,crystals:c.closeViewObjects,heroes,portraits,
    floor:mapArt('terrain'),forest:put('features/camp/art/tones/foret.webp','foret.webp'),
    objectives:q.campObjective,briefing:q.basileBriefing('[[PLAYER]]'),southAdvice:q.southAdvice,cameraReminder:q.cameraReminder,
    speakers:r.campSpeakerNames,hizumi:r.hizumiRecruitDialogue('[[PLAYER]]'),early:r.earlyRastreDialogue};
  put('assets/hall-diorama/noeuds.png','noeuds.png');
  put('assets/hall-diorama/noeuds.json','noeuds.json');
  writeFileSync(join(out,'shadows.svg'),decodeURIComponent(groundShadows(campPieces,c).split(',')[1]));
  writeFileSync(join(out,'camp.json'),JSON.stringify(d));
  if(new Set(pieces.map(p=>p.id)).size!==pieces.length) throw Error('Identifiants dupliqués');
  console.log(`${pieces.length} placements; ${new Set(pieces.map(p=>p.texture)).size} textures de décor; ${layers.length} couches; ${mask.filter(Boolean).length} cellules praticables`);
} finally {rmSync(work,{recursive:true,force:true});}
