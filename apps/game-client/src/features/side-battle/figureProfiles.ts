import { catalogProfiles } from './catalogProfiles';

export type ProfilePoint = readonly [number, number];
export type ReliefProfile = {
  name: string;
  outline: readonly ProfilePoint[];
  depth: number;
  z: number;
  color: string;
  glow?: boolean;
};

// Coordinates are authored in stage units, with the ground at y=0. The contours serve
// both the beveled Three.js meshes and the SVG fallback, not two different characters.
export const pilgrimProfile: readonly ReliefProfile[] = [
  { name:'manteau au vent', depth:.39, z:-.23, color:'#b36a2b', outline:[
    [-.14,1.63],[.27,1.47],[.23,1.02],[.10,.47],[-.25,.25],[-.59,.30],[-.53,.61],[-1.01,.50],
    [-.91,.73],[-1.43,.67],[-1.22,.95],[-1.63,1.02],[-1.46,1.09],[-.99,1.14],[-.61,1.41],
  ] },
  { name:'pli du manteau', depth:.08, z:.17, color:'#db9131', outline:[
    [-1.52,1.03],[-.88,1.12],[-.48,1.47],[-.12,1.45],[.08,1.13],[-.36,.74],[-.98,.59],[-.69,.87],
  ] },
  { name:'pli intérieur du manteau', depth:.028, z:.265, color:'#a6632c', outline:[
    [-1.25,1.028],[-.94,1.10],[-.49,1.36],[-.55,1.17],[-.81,.94],[-1.11,.87],[-1.02,1.01],
  ] },
  { name:'pied arrière', depth:.20, z:-.09, color:'#282538', outline:[
    [-.22,.76],[.01,.71],[-.17,.54],[-.41,.15],[-.47,.05],[-.78,.05],[-.77,.16],[-.58,.22],[-.43,.57],
  ] },
  { name:'chevron de la botte arrière', depth:.022, z:.125, color:'#61483d', outline:[
    [-.489,.392],[-.474,.431],[-.380,.380],[-.328,.411],[-.356,.355],[-.395,.337],
  ] },
  { name:'pied avant', depth:.23, z:.14, color:'#342639', outline:[
    [-.02,.68],[.24,.70],[.36,.52],[.24,.18],[.48,.10],[.51,.03],[.15,.03],[.09,.12],[.12,.52],
  ] },
  { name:'chevron de la botte avant', depth:.026, z:.385, color:'#78523b', outline:[
    [.112,.331],[.116,.389],[.179,.357],[.292,.406],[.281,.350],[.180,.306],
  ] },
  { name:'corps incliné', depth:.52, z:-.22, color:'#a65b26', outline:[
    [-.17,1.57],[.27,1.49],[.16,1.08],[.23,.74],[.08,.54],[-.25,.65],[-.16,.98],[-.29,1.25],
  ] },
  { name:'pan de toile du Porteur', depth:.047, z:.322, color:'#bd894c', outline:[
    [-.05,1.23],[.075,1.25],[.10,1.08],[.11,.85],[.16,.70],[.043,.602],[-.042,.637],[-.014,.837],[-.05,1.035],
  ] },
  { name:'ceinture du Porteur', depth:.029, z:.388, color:'#523329', outline:[
    [-.181,.937],[-.052,.913],[.172,.923],[.196,.849],[.003,.835],[-.197,.865],
  ] },
  { name:'boucle de ceinture', depth:.018, z:.423, color:'#d7a456', outline:[
    [.026,.915],[.100,.918],[.115,.901],[.104,.856],[.027,.852],[.014,.869],[.018,.906],
    [.034,.900],[.032,.872],[.087,.871],[.096,.900],
  ] },
  { name:'écharpe au vent', depth:.13, z:.33, color:'#ffd059', outline:[
    [-.08,1.62],[.28,1.51],[.23,1.40],[-.25,1.49],[-.81,1.36],[-1.30,1.49],[-.89,1.53],[-.48,1.68],
  ] },
  { name:'épaule du manteau', depth:.21, z:.24, color:'#f4aa33', outline:[
    [-.26,1.51],[.02,1.64],[.25,1.51],[.18,1.30],[-.18,1.19],[-.45,1.16],
  ] },
  { name:'couture de l’épaule', depth:.026, z:.462, color:'#b36a2b', outline:[
    [-.409,1.190],[-.242,1.239],[-.027,1.365],[.036,1.460],[.006,1.400],[-.209,1.246],[-.354,1.187],
  ] },
  { name:'baudrier du Porteur', depth:.024, z:.488, color:'#684029', outline:[
    [-.143,1.511],[-.079,1.540],[.047,1.337],[.103,1.147],[.108,.969],[.056,.939],[.043,1.126],[-.017,1.312],
  ] },
  { name:'capuche pointue', depth:.51, z:-.22, color:'#ecaa38', outline:[
    [-.37,1.92],[-.27,1.78],[-.22,1.54],[.10,1.48],[.35,1.62],[.38,1.78],[.31,1.97],
    [.15,2.14],[-.14,2.07],[-.47,1.99],
  ] },
  { name:'facette de capuche', depth:.055, z:.29, color:'#ffd16a', outline:[
    [-.44,1.99],[.15,2.13],[.28,1.99],[.12,1.83],[-.21,1.67],[-.26,1.87],
  ] },
  { name:'couture de la capuche', depth:.02, z:.36, color:'#bc7b32', outline:[
    [-.236,1.877],[-.152,1.930],[-.023,1.990],[.151,2.067],[.177,2.054],[.023,1.971],[-.118,1.916],[-.234,1.849],
  ] },
  { name:'ombre du visage', depth:.055, z:.33, color:'#2d2231', outline:[
    [.25,2.00],[.35,1.81],[.36,1.67],[.13,1.54],[.10,1.68],[.16,1.88],
  ] },
  { name:'visage de profil', depth:.076, z:.36, color:'#d79566', outline:[
    [.268,1.91],[.316,1.843],[.334,1.819],[.389,1.787],[.338,1.756],[.344,1.720],[.309,1.656],[.224,1.634],[.205,1.795],
  ] },
  { name:'mèche sous la capuche', depth:.023, z:.452, color:'#4e3129', outline:[
    [.231,1.913],[.267,1.942],[.308,1.884],[.321,1.853],[.279,1.860],[.249,1.823],[.222,1.745],[.208,1.815],
  ] },
  { name:'sourcil du Porteur', depth:.017, z:.483, color:'#654332', outline:[
    [.275,1.831],[.310,1.842],[.333,1.825],[.318,1.810],[.276,1.812],
  ] },
  { name:'bras vers la lanterne', depth:.24, z:.28, color:'#c67a30', outline:[
    [.10,1.46],[.28,1.40],[.42,1.15],[.66,1.20],[.69,1.07],[.42,.97],[.29,1.01],[.06,1.30],
  ] },
  { name:'manchette du Porteur', depth:.024, z:.536, color:'#78462a', outline:[
    [.545,1.177],[.600,1.191],[.641,1.119],[.598,1.065],[.551,1.033],[.565,1.085],
  ] },
  { name:'main sur la poignée', depth:.14, z:.32, color:'#d99968', outline:[
    [.61,1.17],[.72,1.22],[.83,1.17],[.82,1.05],[.71,1.04],[.64,1.08],
  ] },
  { name:'poignée de lanterne', depth:.12, z:.34, color:'#50352b', outline:[
    [.70,1.08],[.71,.89],[.82,.88],[.84,1.05],[.89,1.05],[.87,.82],[.66,.84],[.65,1.07],
  ] },
  { name:'montants de la lanterne', depth:.23, z:.32, color:'#52342c', outline:[
    [.64,.87],[.89,.87],[.96,.79],[.91,.40],[.60,.40],[.54,.79],
  ] },
  { name:'flamme de la lanterne', depth:.018, z:.606, color:'#ffe098', glow:true, outline:[
    [.641,.75],[.87,.75],[.85,.48],[.65,.48],
  ] },
  { name:'laiton de la lanterne', depth:.022, z:.647, color:'#cd924e', outline:[
    [.579,.778],[.635,.826],[.880,.829],[.932,.785],[.885,.767],[.636,.768],
  ] },
  { name:'socle de la lanterne', depth:.023, z:.628, color:'#a97442', outline:[
    [.609,.455],[.894,.455],[.899,.420],[.614,.417],
  ] },
  { name:'croisillons de la lanterne', depth:.018, z:.633, color:'#af662b', outline:[
    [.63,.71],[.68,.74],[.88,.53],[.86,.48],[.73,.60],[.65,.48],[.61,.51],[.70,.63],
  ] },
];

export const watcherProfile: readonly ReliefProfile[] = [
  { name:'capeline tombante', depth:.66, z:-.37, color:'#271634', outline:[
    [-.89,1.89],[-.96,2.30],[-.71,2.65],[-.41,2.89],[-.28,2.81],[.09,3.01],[.30,2.89],
    [.82,2.78],[1.12,2.48],[1.42,2.07],[1.49,1.67],[1.82,1.09],[1.65,.99],
    [1.92,.17],[2.12,.05],[1.49,.08],[1.01,.20],[.56,.12],[.11,.05],[-.32,.08],
    [-.11,.30],[.09,.84],[-.17,1.31],[-.43,1.30],[-.76,1.48],
  ] },
  { name:'ourlet de traîne', depth:.30, z:.27, color:'#422650', outline:[
    [.55,1.96],[.88,1.94],[1.33,1.61],[1.51,1.04],[1.44,.52],[2.15,.04],[1.46,.06],
    [1.12,.15],[.63,.19],[.94,.39],[.82,.83],[.37,1.26],
  ] },
  { name:'pli violet en diagonale', depth:.21, z:.32, color:'#744399', outline:[
    [.08,2.92],[.34,2.83],[.91,2.68],[1.13,2.38],[1.44,1.94],[1.28,2.03],[1.49,1.65],
    [.80,2.04],[.42,2.25],[.25,2.59],[-.14,2.65],
  ] },
  { name:'grande cassure du manteau', depth:.115, z:.53, color:'#553171', outline:[
    [.48,2.43],[.91,2.23],[1.10,1.89],[.99,1.55],[1.32,1.10],[1.38,.49],[1.59,.15],
    [1.10,.17],[1.08,.56],[.74,1.01],[.76,1.54],[.38,1.88],
  ] },
  { name:'pli de lumière du dos', depth:.06, z:.58, color:'#9353b6', outline:[
    [.11,2.87],[.70,2.72],[.98,2.47],[.53,2.56],[.68,2.23],[.30,2.48],
  ] },
  { name:'épaule brisée', depth:.27, z:.32, color:'#37213e', outline:[
    [-.29,2.82],[.05,2.97],[.11,2.68],[.43,2.52],[.14,2.30],[-.13,1.83],[-.38,1.32],
    [-.58,1.71],[-.36,2.27],[-.63,2.50],
  ] },
  { name:'parure cramoisie', depth:.085, z:.64, color:'#e04a65', outline:[
    [-.16,2.91],[.06,2.92],[.00,2.57],[.28,2.45],[.27,2.35],[-.10,2.41],[-.28,2.18],
    [-.27,1.72],[-.52,1.28],[-.43,1.73],[-.41,2.15],[-.22,2.50],
  ] },
  { name:'bras avant articulé', depth:.20, z:.33, color:'#291934', outline:[
    [-.51,1.64],[-.36,1.59],[-.55,.97],[-.84,.77],[-1.00,.31],[-1.11,.17],[-1.39,.09],[-1.53,.11],
    [-1.64,.04],[-1.76,.05],[-1.58,.20],[-1.40,.22],[-1.20,.36],[-1.07,.88],[-.80,1.12],
  ] },
  { name:'pli carmin de la traîne', depth:.044, z:.67, color:'#b9325a', outline:[
    [.41,1.67],[.61,1.36],[.57,1.00],[.72,.71],[.61,.24],[.24,.13],[-.02,.07],[.13,.24],
    [.39,.48],[.44,.75],[.33,1.04],
  ] },
  { name:'capuche projetée en avant', depth:.45, z:.16, color:'#3f2358', outline:[
    [-1.19,2.15],[-1.08,2.53],[-.88,2.72],[-.69,2.74],[-.45,2.61],[-.40,2.35],[-.60,2.08],
    [-.55,1.82],[-.67,1.55],[-.90,1.73],[-1.05,1.72],[-1.15,1.91],
  ] },
  { name:'vide du masque', depth:.083, z:.63, color:'#180f28', outline:[
    [-1.125,2.28],[-.93,2.41],[-.67,2.35],[-.58,2.16],[-.70,1.95],[-.92,1.88],[-1.09,2.02],
  ] },
  { name:'œil de la rosace', depth:.034, z:.74, color:'#ff6471', glow:true, outline:[
    [-1.09,2.14],[-.87,2.31],[-.65,2.15],[-.87,1.97],
  ] },
  { name:'centre obscur', depth:.023, z:.79, color:'#352137', outline:[
    [-.94,2.15],[-.87,2.22],[-.79,2.15],[-.87,2.06],
  ] },
];

export function asSvgPath(layer: ReliefProfile): string {
  return `M${layer.outline.map(([x, y]) => `${x} ${-y}`).join('L')}Z`;
}

const wayfinderProfile: readonly ReliefProfile[] = [
  {name:'pan vert de l’Arpenteuse', depth:.24, z:-.23, color:'#1d6b60', outline:[[-.13,1.93],[.27,1.82],[.14,1.05],[-.10,.35],[-.68,.37],[-.55,.71],[-.91,.73],[-.45,1.18]]},
  {name:'botte arrière de l’Arpenteuse', depth:.23, z:-.09, color:'#242649', outline:[[-.32,.88],[.02,.92],[-.14,.20],[-.40,.07],[-.73,.07],[-.69,.22],[-.44,.24]]},
  {name:'botte avant de l’Arpenteuse', depth:.25, z:.15, color:'#333154', outline:[[.02,.92],[.29,.89],[.24,.23],[.51,.13],[.52,.04],[.13,.04],[.04,.16]]},
  {name:'tunique de l’Arpenteuse', depth:.40, z:-.16, color:'#47a79a', outline:[[-.37,1.72],[-.13,2.00],[.30,1.88],[.39,1.57],[.20,1.13],[.35,.76],[-.28,.79],[-.40,1.17]]},
  {name:'plastron de l’Arpenteuse', depth:.065, z:.26, color:'#f2cf89', outline:[[-.25,1.84],[.16,1.86],[.27,1.68],[.11,1.50],[-.08,1.62],[-.32,1.66]]},
  {name:'joue de l’Arpenteuse', depth:.25, z:.05, color:'#d89f70', outline:[[-.19,2.33],[.21,2.34],[.32,2.12],[.19,1.95],[-.08,1.95],[-.19,2.07]]},
  {name:'coiffe de l’Arpenteuse', depth:.38, z:-.09, color:'#284d64', outline:[[-.30,2.21],[-.26,2.42],[.04,2.50],[.28,2.36],[.48,2.25],[.10,2.18],[-.41,2.14]]},
  {name:'tresse de l’Arpenteuse', depth:.115, z:.34, color:'#eeb176', outline:[[-.25,2.24],[-.02,2.23],[-.16,1.77],[-.49,1.56],[-.56,1.65],[-.35,1.83]]},
  {name:'main de l’Arpenteuse', depth:.18, z:.27, color:'#66d0ba', outline:[[.04,1.76],[.32,1.83],[.44,1.43],[.75,1.51],[.77,1.30],[.38,1.24],[.24,1.39]]},
  {name:'instrument de l’Arpenteuse', depth:.10, z:.38, color:'#7b5361', outline:[[.73,.34],[.82,.33],[.80,2.03],[.71,2.03]]},
  {name:'compas lumineux de l’Arpenteuse', depth:.085, z:.46, color:'#98fcdb', glow:true, outline:[[.76,1.88],[.49,2.16],[.73,2.45],[1.00,2.18],[.78,1.95],[.94,2.18],[.74,2.36],[.56,2.17]]},
];
const clayProfile: readonly ReliefProfile[] = [
  {name:'patte arrière d’argile', depth:.41, z:-.23, color:'#734452', outline:[[.32,.83],[.70,.82],[.62,.31],[.92,.17],[.91,.04],[.37,.04],[.26,.19]]},
  {name:'patte avant d’argile', depth:.44, z:.12, color:'#8a4c48', outline:[[-.68,.65],[-.35,.67],[-.47,.26],[-.35,.09],[-.42,.02],[-.98,.02],[-.88,.18]]},
  {name:'dos d’argile', depth:.58, z:-.31, color:'#aa4c44', outline:[[-1.07,.63],[-.70,1.05],[-.31,1.37],[.22,1.26],[.53,1.35],[.98,.99],[.92,.48],[.45,.29],[-.30,.30],[-.77,.38]]},
  {name:'crête d’argile', depth:.19, z:.32, color:'#e98056', outline:[[-.52,1.05],[-.27,1.38],[.13,1.29],[.43,1.36],[.80,1.13],[.30,.97],[-.11,1.1]]},
  {name:'mâchoire d’argile', depth:.38, z:.22, color:'#c66d52', outline:[[-.84,1.01],[-.48,.88],[-.31,.60],[-.71,.41],[-1.09,.49],[-1.20,.69]]},
  {name:'œil d’argile', depth:.045, z:.65, color:'#ffce81', glow:true, outline:[[-1.07,.75],[-.80,.82],[-.69,.74],[-.89,.65]]},
];
const maskProfile: readonly ReliefProfile[] = [
  {name:'ruban du Masque', depth:.17, z:-.12, color:'#454478', outline:[[.16,1.54],[.46,1.38],[.60,1.09],[.39,.68],[.70,.43],[.46,.21],[.10,.64],[.25,1.01],[.02,1.28]]},
  {name:'traînée du Masque', depth:.13, z:.20, color:'#8e70a5', outline:[[-.25,1.20],[-.01,1.28],[.08,.91],[-.18,.59],[.07,.23],[-.24,.35],[-.40,.59],[-.16,.93]]},
  {name:'coque du Masque', depth:.42, z:-.19, color:'#837bb7', outline:[[-.84,1.79],[-.37,2.12],[.32,2.08],[.65,1.81],[.51,1.45],[.21,1.14],[-.28,1.17],[-.64,1.48]]},
  {name:'visage du Masque', depth:.105, z:.24, color:'#d5b9dd', outline:[[-.78,1.79],[-.40,2.03],[.20,2.01],[.25,1.66],[.12,1.31],[-.24,1.27],[-.56,1.49]]},
  {name:'ouverture du Masque', depth:.055, z:.37, color:'#2b234f', outline:[[-.68,1.75],[-.54,1.88],[-.10,1.81],[.05,1.66],[-.13,1.53],[-.48,1.55]]},
  {name:'iris du Masque', depth:.042, z:.46, color:'#fbbbfd', glow:true, outline:[[-.49,1.72],[-.33,1.84],[-.15,1.71],[-.31,1.57]]},
];

export const profileDesigns: Record<string, { viewBox: readonly [number, number, number, number]; layers: readonly ReliefProfile[] }> = {
  ...catalogProfiles,
  porteur: {viewBox:[-1.75, -2.25, 2.8, 2.3], layers:pilgrimProfile},
  'veilleur-tapis': {viewBox:[-1.9, -3.2, 4.2, 3.25], layers:watcherProfile},
  'veilleur-lanterne': {viewBox:[-2.1, -3.2, 4.4, 3.25], layers:[
    ...watcherProfile.map(layer => ({ ...layer, color: layer.glow ? layer.color : ({
      '#271634':'#141321', '#744399':'#353049', '#9353b6':'#504661', '#3f2358':'#28243b',
    } as Record<string, string>)[layer.color] ?? layer.color })),
    { name:'anse du Veilleur', depth:.05, z:.68, color:'#415775',
      outline:[[-1.60,.27],[-1.53,.39],[-1.42,.39],[-1.34,.27],[-1.39,.24],[-1.45,.34],[-1.51,.34],[-1.56,.24]] },
    { name:'cage de lanterne bleue', depth:.16, z:.68, color:'#364e74',
      outline:[[-1.68,.29],[-1.31,.29],[-1.28,.08],[-1.37,.02],[-1.62,.02],[-1.72,.08]] },
    { name:'flamme bleue du Veilleur', depth:.015, z:.86, color:'#71d8ff', glow:true,
      outline:[[-1.63,.085],[-1.57,.14],[-1.55,.20],[-1.49,.17],[-1.44,.245],[-1.38,.13],[-1.42,.075]] },
  ]},
  wayfinder: {viewBox:[-1, -2.58, 2.08, 2.65], layers:wayfinderProfile},
  clay: {viewBox:[-1.24, -1.43, 2.28, 1.48], layers:clayProfile},
  mask: {viewBox:[-.94, -2.20, 1.75, 2.24], layers:maskProfile},
};
