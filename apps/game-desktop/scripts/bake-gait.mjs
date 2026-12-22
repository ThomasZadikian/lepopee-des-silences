import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
import {mkdtempSync,writeFileSync,readFileSync,rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {resolve,join} from 'node:path';
const [repo,project]=process.argv.slice(2);
const app=resolve(repo,'apps/game-client');
const req=createRequire(resolve(app,'package.json'));
const {rolldown}=await import(pathToFileURL(req.resolve('rolldown')).href);
const {chromium}=req('playwright');
const work=mkdtempSync(join(tmpdir(),'iw-walk-bake-'));
const entry=join(work,'draw.mjs');
writeFileSync(entry,`export {drawHero} from ${JSON.stringify(resolve(app,'src/features/locomotion/hero.ts'))};`);
const b=await rolldown({input:entry});
const js=(await b.generate({format:'iife',name:'referenceGait'})).output[0].code;
await b.close();
const browser=await chromium.launch({executablePath:process.env.CHROMIUM || undefined,args:['--no-sandbox','--disable-gpu']});
try {
 const page=await browser.newPage();
 await page.addScriptTag({content:js});
 for(const [n,id] of ['porteur','mina','thomas','mane'].entries()){
  const data='data:image/webp;base64,'+readFileSync(resolve(project,'assets',id+'.webp')).toString('base64');
  const png=await page.evaluate(async({data,n})=>{
   const image=new Image();image.src=data;await image.decode();
   const c=document.createElement('canvas');c.width=128*17;c.height=640;
   const g=c.getContext('2d');
   for(let row=0;row<5;row++)for(let frame=0;frame<17;frame++){
    const pace=(frame-1)/16, wave=frame===0?0:Math.sin(pace*2*Math.PI), weight=Number(frame!==0);
    g.save();g.translate(frame*128,row*128);
    referenceGait.drawHero(g,image,n,row,{weight,run:0,pace:frame===0?0:pace,breath:0,cloth:{x:.08*wave},hair:{x:.045*wave},arm:{x:.09*wave},item:{x:-.045*wave}});
    g.restore();
   }
   return c.toDataURL('image/png').split(',')[1];
  },{data,n});
  writeFileSync(resolve(project,'assets',id+'-walk.png'),Buffer.from(png,'base64'));
 }
} finally {await browser.close();rmSync(work,{force:true,recursive:true});}
