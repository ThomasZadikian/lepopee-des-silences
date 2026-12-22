import { piece, type Piece } from '../painted-map/scenery';

const id=(name:string)=>'camp-kit/'+name;
type Point={x:number;y:number};

function stake(name:string,x:number,y:number,h:number,corner=false) {
  const prop=piece(id(name),corner?'camp-poteau-angle':'camp-piquet-simple','posts',
    x,y,h*(corner?251/454:155/410),h,{shadow:.86});
  return {prop, eye:{x:x+(corner?-prop.w*.28:prop.w*.31),y:y-h*(corner ? .67 : .53)}};
}

// Tie each end to a post ring. These ratios are the knot positions in the
// transparent rope crop, not the sprite's outer edge.
function rope(name:string, high:Point, low:Point, depth:number) {
  const flip=high.x>low.x;
  const uTop=flip ? .90 : .10, uBottom=flip ? .09 : .91;
  const vTop=.10, vBottom=.82;
  const w=Math.abs(high.x-low.x)/(Math.abs(uBottom-uTop));
  const h=(low.y-high.y)/(vBottom-vTop);
  const x=high.x-uTop*w+w/2;
  const y=high.y-vTop*h+h;
  return piece(id(name),'camp-corde-chanvre','ropes',x,y,w,h,{depth:depth-y,flip});
}

const upperWest=stake('escalier-ouest-haut',1329,243,50);
const lowerWest=stake('escalier-ouest-bas',1262,337,60,true);
const upperEast=stake('escalier-est-haut',1464,231,51);
const lowerEast=stake('escalier-est-bas',1410,323,60,true);

// The ropes and stakes are map dressing, not locks or obstacles. All solid
// accessories have small foot-only masks where there is navigable ground.
export const campFieldKit:Piece[]=[
  upperWest.prop,upperEast.prop,
  rope('corde-ouest',upperWest.eye,lowerWest.eye,331),
  rope('corde-est',upperEast.eye,lowerEast.eye,317),
  lowerWest.prop,lowerEast.prop,
  piece(id('fleche-temple'),'camp-panneau-fleche','posts',1158,473,53,68,
    {shadow:.60,footprint:{ellipse:[0,-4,9,7]}}),
  piece(id('barriere-contrebas'),'camp-barriere-treteaux','posts',1506,345,82,61,
    {shadow:.8}),
  // The sieve stands on the bare ground beside the excavation mat, not in the main aisle.
  piece(id('tamis'),'camp-tamis-sur-pieds','excavation',1085,780,68,60,
    {shadow:1.04,pivot:-7,footprint:{ellipse:[0,-12,24,12]}}),
  piece(id('carre-fouille'),'camp-carre-fouille-ficelle','excavation',1235,762,123,98,
    {depth:-17}),
  piece(id('caisse-tessons'),'camp-caisse-tessons','excavation',1470,591,59,49,
    {depth:77}),
  piece(id('niveau'),'camp-niveau-sur-trepied','excavation',1293,404,48,80,
    {shadow:.83}),
  piece(id('sac-echantillons'),'camp-sac-echantillons','luggage',555,543,45,43,
    {shadow:.82,footprint:{ellipse:[0,-8,15,8]}}),
  piece(id('lit-pliant'),'camp-lit-pliant','interiors',551,625,104,82,
    {shadow:.91,footprint:{ellipse:[0,-14,34,14]}}),
  piece(id('cafetiere'),'camp-cafetiere-rechaud','hearth',877,590,25,42,
    {shadow:.74,footprint:{ellipse:[0,-5,9,6]}}),
  piece(id('portemanteau'),'camp-portemanteau','interiors',504,520,45,88,
    {shadow:.70,footprint:{ellipse:[0,-6,9,6]}}),
  piece(id('bassine'),'camp-bassine-lavage','luggage',1535,798,57,65,
    {shadow:.86}),
  piece(id('coffret-outils'),'camp-coffret-outils','excavation',1270,680,57,59,
    {shadow:.85,footprint:{ellipse:[0,-8,17,9]}}),
];
