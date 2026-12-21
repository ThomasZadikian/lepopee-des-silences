import { palaceHeroName } from '../../shared/config/palaceHeroNames';
import { gridPath } from '../infinite-way/spatial/gridPath';

export type Point = { x: number; y: number };
export const width = 1672, height = 941;
export const entrance = { x: 352, y: 760 };

// Ground anchors are in painted-map coordinates, independent of the camera.
const crystal = { label: 'Cristal doré', art: 'eclats-palais' } as const;
export const closeViewObjects = [
  { ...crystal, id: 'cristal-tente', x: 548, y: 735 },
  { ...crystal, id: 'cristal-sentier', x: 1052, y: 548 },
] as const;
export const southLookout = { id: 'anselme', name: 'Anselme', job: 'Chef de fouille', x: 139, y: 851, approach: [160, 840] } as const;
export const basile = { id: 'basile', name: 'Maître d’œuvre Basile', job: 'Expédition', x: 1350, y: 589, approach: [1184, 524] } as const;
export const southExitNearby = ({x,y}:Point) => x <= 220 && y >= 820;
export const southExitBlocks = ({x,y}:Point) => x <= 205 && y >= 857;
export const people = [
  southLookout,
  { id: 'iria', name: 'Iria', job: 'Intendante', x: 719, y: 572, approach: [632, 576] },
  { id: 'silas', name: 'Silas', job: 'Manœuvre', x: 1130, y: 415, approach: [1056, 464] },
  { id: 'nora', name: 'Nora', job: 'Céramologue', x: 1106, y: 690, approach: [1016, 607] },
  basile,
] as const;
export const ruin = {id:'ruin', name:'Les ruines', job:'Entrée', x:1424, y:223, approach:[1400,240]} as const;

export const siblings = {id:'siblings',name:'Mina et Satyr',job:'Fratrie Rastre',x:804,y:709,approach:[704,704]} as const;
export const hizumi = {id:'hizumi',name:'Hizumi',job:'Compagnon',x:952,y:448,approach:[872,432]} as const;
export const companions = [
  {id:'mina', name:palaceHeroName('character.mina',''),site:siblings,x:764,y:704},
  {id:'thomas', name:palaceHeroName('character.thomas',''),site:siblings,x:859,y:696},
  {id:'mane', name:palaceHeroName('character.mane',''),site:hizumi,x:hizumi.x,y:hizumi.y},
] as const;
export type Companion = typeof companions[number];
export const sites = [siblings,hizumi,ruin,...people];
export type Site = typeof sites[number];
export const approach = (site: Site) => ({x:site.approach[0], y:site.approach[1]});
export const distance = (a:Point,b:Point) => Math.hypot(a.x-b.x,a.y-b.y);

// The coordinates are on the painted ground plane. Index the mask once,
// independently of camera zoom, browser size, and flame or sprite animation.
const ground = [
  // West loop: around the foot of the little tent, then behind it to the clearing.
  [88,581, 158,563, 192,536, 239,522, 302,524, 363,502, 450,482, 548,493,
    600,539, 638,590, 709,654, 695,707, 540,732, 390,737, 333,770, 199,799,
    112,750, 91,696, 90,647],
  [58,868, 265,740, 448,724, 556,705, 710,701, 779,759, 494,733, 305,815, 159,902],
  [390,500, 717,447, 832,392, 1000,413, 1128,381, 1244,414, 1207,565,
    1152,582, 1143,629, 969,646, 988,714, 1247,767, 1150,804, 868,815, 727,743,
    699,645, 601,636, 560,577, 463,558],
  [1074,421, 1245,338, 1328,275, 1361,220, 1473,215, 1392,303, 1343,347, 1235,411, 1189,473],
  [756,446, 838,367, 889,310, 943,274, 982,269, 939,342, 909,398, 938,442],
  [673,628, 810,652, 861,765, 658,737, 483,754, 542,709, 704,705],
];
function inside(p:number[], x:number, y:number) {
  let hit = false;
  for (let i=0, j=p.length-2; i<p.length; j=i, i+=2) {
    const a=p[i+1]!, b=p[j+1]!;
    if ((a>y)!==(b>y) && x < (p[j]!-p[i]!)*(y-a)/(b-a)+p[i]!) hit=!hit;
  }
  return hit;
}
// Ground footprints, not the projected height of the painted fabric and luggage.
const westFootprints = [
  [173,669, 214,629, 319,611, 435,597, 458,613, 477,648, 484,681, 438,698, 313,725, 243,714],
  [478,613, 539,605, 568,682, 543,710, 483,703, 469,675],
  [594,657, 674,647, 701,668, 684,714, 604,718, 583,690],
  [148,441, 300,420, 334,473, 295,516, 173,508, 146,486],
];
const obstacles = [[834,526,98,53],[720,555,47,45],[938,501,46,34],[668,454,34,26],[1110,665,49,42]] as const;
const unit=8, columns=width/unit;
const cell = ({x,y}:Point) => Math.round(y/unit)*columns+Math.round(x/unit);
const center = (i:number) => ({x:i%columns*unit,y:Math.floor(i/columns)*unit});
const mask = Uint8Array.from({length:columns*Math.ceil(height/unit)},(_,i)=>{
  const {x,y}=center(i);
  return Number(!southExitBlocks({x,y}) && ground.some(p=>inside(p,x,y)) &&
    !westFootprints.some(p=>inside(p,x,y)) &&
    !obstacles.some(([a,b,w,h])=>((x-a)/w)**2+((y-b)/h)**2<=1));
});
export function walkable(p:Point) {
  return p.x>=0 && p.x<width && p.y>=0 && p.y<height && mask[cell(p)]===1;
}
export function path(from: Point, to: Point) {
  if (!walkable(from) || !walkable(to)) return [];
  return gridPath(mask,columns,cell(from),cell(to))?.slice(1).map(center) ?? [];
}
