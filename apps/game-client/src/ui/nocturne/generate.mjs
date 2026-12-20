import fs from 'node:fs'
import {fileURLToPath} from 'node:url'
process.chdir(fileURLToPath(new URL('.',import.meta.url)))
const paths={
observe:'M2 12Q12 0 22 12Q12 24 2 12Z M16 12a4 4 0 1 1-8 0a4 4 0 1 1 8 0 M12 1v2 M4 4l2 2 M20 4l-2 2',
satchel:'M4 6h16l2 14H2L4 6ZM8 6V3h8v3 M4 7l1 6h5m4 0h5l1-6 M10 11h4v5h-4z',
book:'M12 6Q8 2 2 4v15q6-2 10 2q4-4 10-2V4q-6-2-10 2v15 M5 8l4 1m-4 3l4 1m6-4l4-1m-4 5l4-1',
shard:'M13 1L4 13l5 10 11-13Z M13 1L9 23M4 13l16-3',
feather:'M2 22L17 7M7 17Q6 3 22 2L19 10l-5 1 3 2Q11 18 7 17Z',
gear:'M10 2h4l1 3 3-1 3 3-1 3 2 1v3l-3 1 1 3-3 3-3-1-1 2h-3l-1-3-3 1-3-3 1-3-2-1v-3l3-1-1-3 3-3 3 2z M16 12a4 4 0 1 1-8 0a4 4 0 1 1 8 0',
eclipse:'M17 5a8 8 0 1 0 0 14A9 9 0 0 1 17 5ZM17 7v10M12 12h10M15 10l4 4m0-4-4 4',
objective:'M12 1L22 12 12 23 2 12Z M12 7l4 5-4 5-4-5Z',
hall:'M2 21h20M4 21V10Q4 4 12 2Q20 4 20 10v11M8 21V10q4-8 8 0v11M12 10v11',
team:'M15 8a3 3 0 1 1-6 0a3 3 0 1 1 6 0M6 21q0-8 6-8t6 8ZM6 7a3 3 0 1 0 0 6M2 19q0-5 4-5M18 7a3 3 0 1 1 0 6m4 6q0-5-4-5',
talents:'M12 1l2 9 9 2-9 2-2 9-2-9-9-2 9-2ZM5 5l3 3m8 8 3 3M5 19l3-3m8-8 3-3',
laws:'M12 2v19M6 21h12M3 6h18M5 6l-4 9q4 5 8 0L5 6m14 0-4 9q4 5 8 0l-4-9M1 15h8m6 0h8',
pause:'M7 4h3v16H7zM14 4h3v16h-3z',
dialogue:'M2 4h20v13H11l-6 5v-5H2ZM6 9h12M6 13h7',
combat:'M3 2l4 1 13 15-2 2L4 6ZM14 20l6-6M21 2l-4 1-4 5m-4 5-6 6 2 2 6-6M4 14l6 6',
guard:'M12 2l9 4q0 12-9 16Q3 18 3 6ZM12 6v11M7 10h10',
rest:'M11 21C0 19 5 11 8 9q-1 5 2 5Q15 9 12 2q15 13 1 19l1-6Z',
merchant:'M2 10l3-7h14l3 7q-2 5-5 0-2 5-5 0-3 5-5 0-3 5-5 0zM4 13v8h16v-8M9 21v-6h6v6',
atlas:'M2 5l7-3 6 3 7-3v17l-7 3-6-3-7 3ZM9 2v17M15 5v17',
back:'M21 12H3M11 4l-8 8 8 8',
close:'M5 5l14 14M5 19L19 5',
pin:'M12 22S4 14 4 9a8 8 0 1 1 16 0q0 5-8 13ZM15 9a3 3 0 1 1-6 0a3 3 0 1 1 6 0',
stop:'M5 5h14v14H5Z',
focus:'M12 2v5m0 10v5M2 12h5m10 0h5M19 12a7 7 0 1 1-14 0a7 7 0 1 1 14 0',
lock:'M5 10h14v11H5ZM8 10V7a4 4 0 1 1 8 0v3M12 14v3',
loot:'M3 20V9q0-5 5-5h8q5 0 5 5v11ZM3 10h18M10 10v4h4v-4M7 4v16M17 4v16',
heart:'M12 21C-8 8 7-2 12 7c5-9 20 1 0 14Z',
mana:'M12 2S5 10 5 15a7 7 0 1 0 14 0q0-5-7-13ZM8 14q0 4 4 4',
echo:'M3 9v6m4-10v14m5-17v20m5-16v12m4-9v6',
enter:'M3 21h15V3H3m10 5 4 4-4 4M2 12h15',
turn:'M20 14A8 8 0 1 1 14 4M20 3v7h-7',
history:'M4 8a9 9 0 1 1 0 8M4 3v5h5m3 0v5l4 2'
}
const tokens=JSON.parse(fs.readFileSync('tokens.json'))
const write=(k,s)=>fs.writeFileSync(k,s+'\n')
for(const [id,d] of Object.entries(paths))write('icons/'+id+'.svg','<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="'+tokens.gold+'" stroke-width="1.45" stroke-linecap="round" stroke-linejoin="round"><path d="'+d+'"/></svg>')
write('tokens.css','.nv{'+Object.entries(tokens).map(([k,v])=>'--nv-'+k+':'+v+';').join('')+'}')
write('paths.ts','export const paths = '+JSON.stringify(paths,null,2)+' as const')
const dest=(name,w,h,body)=>write('art/'+name+'.svg','<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 '+w+' '+h+'" preserveAspectRatio="none">'+body+'</svg>')
dest('separator',500,20,'<path stroke="'+tokens.gold+'" fill="none" d="M5 11L229 10M271 10L495 9M242 10l8-8 8 8-8 8ZM235 10h10m10 0h10"/>')
let seed=342
const rand=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
for(const [name,w,h] of [['portrait',200,190],['wash',800,164],['meter',600,22],['page',620,800],['selected',500,88],['corner',900,270]]){
let body=''
for(let y=0;y<h*1.1;y+=.8){
let t=y/h,q=Math.abs(t-.5)*2,edge=name==='portrait'?Math.pow(q,3)*.23:.06*q
let x= name==='corner'?-5:Math.floor(w*(edge+rand()*.04)),r=Math.floor(w*(1-edge-rand()*.08-(name==='corner'?t*.45:0)))
let sl=Math.round(h*.06*(rand()-.9))
body+='<path stroke="white" opacity="'+(q>.89?rand()*.55:.94).toFixed(2)+'" stroke-width="'+(2+rand()*3).toFixed(2)+'" d="M'+x+' '+Math.round(y)+'L'+r+' '+Math.round(y+sl)+'"/>'
}
dest(name,w,h,body)
}
