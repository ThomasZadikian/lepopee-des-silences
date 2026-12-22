import type { Texture } from './textures';

export const layers = [
  'forest','ground','ruins','rocks','plants','interiors','posts','canvas','ropes',
  'luggage','excavation','hearth','lamps','shadows','lights','foreground',
] as const;
export type Layer = typeof layers[number];
type Point = { x:number; y:number };
type Footprint = { ellipse: readonly [number,number,number,number] } | { polygon: readonly number[] };
type Options = {
  // All offsets and footprint vertices are relative to the bottom centre, in map units.
  depth?: number | 'front' | 'back';
  pivot?: number;
  footprint?: Footprint;
  shadow?: number;
  flip?: boolean;
  relief?: number;
  drift?: number;
  fabric?: boolean;
  lamp?: readonly [number,number];
  fire?: boolean;
};
export type Piece = Point & Options & {
  id:string; art:Texture; layer:Layer; w:number; h:number;
};
export function piece<const Id extends string>(id:Id, art:Texture, layer:Layer,
  x:number,y:number,w:number,h:number, options:Options = {}) {
  return {id,art,layer,x,y,w,h,...options};
}

function resizeFootprint(shape:Footprint, scale:number):Footprint {
  if ('polygon' in shape) return {polygon:shape.polygon.map(v=>v*scale)};
  const [x,y,a,b]=shape.ellipse;
  return {ellipse:[x*scale,y*scale,a*scale,b*scale]};
}

// Overrides apply to just this instance, in the unscaled coordinates of its assembly.
export function assemble<const T extends readonly Piece[]>(id:string, x:number, y:number, parts:T,
  options:{scale?:number; depthShift?:number; edits?:Partial<Record<NoInfer<T[number]['id']>, Partial<Omit<Piece,'id'>>>>} = {}):Piece[] {
  const scale=options.scale ?? 1;
  if (!(scale>0)) throw new Error('Échelle invalide pour '+id);
  return parts.map(part=>{
    const v:Piece={...part,...options.edits?.[part.id as T[number]['id']]};
    return {...v,id:id+'/'+v.id,x:x+scale*v.x,y:y+scale*v.y,w:scale*v.w,h:scale*v.h,
      depth:typeof v.depth==='string'?v.depth:(v.depth??0)*scale+(options.depthShift??0), pivot:(v.pivot??0)*scale,
      footprint:v.footprint && resizeFootprint(v.footprint,scale)};
  });
}

export function foot(p:Piece) {
  if (p.depth==='back') return -1;
  if (p.depth==='front') return 1_000_000;
  return p.y+(p.depth??0);
}
// Place an actor on the near side at equality. Keep subpixel order for overlapping canvas seams.
export const actorOrder=(y:number)=>Math.round(y*10)+1;
export const pieceOrder=(p:Piece)=>Math.round(foot(p)*10);

export function blocks(p:Piece, point:Point) {
  const s=p.footprint;
  if (!s) return false;
  const x=(point.x-p.x)*(p.flip?-1:1), y=point.y-p.y;
  if ('ellipse' in s) {
    const [cx,cy,a,b]=s.ellipse;
    return ((x-cx)/a)**2+((y-cy)/b)**2<=1;
  }
  return inside(s.polygon,x,y);
}

export function inside(p:readonly number[], x:number, y:number) {
  let hit=false;
  for(let i=0,j=p.length-2;i<p.length;j=i,i+=2){
    const a=p[i+1]!,b=p[j+1]!;
    if(((a>y)!==(b>y)) && x<(p[j]!-p[i]!)*(y-a)/(b-a)+p[i]!) hit=!hit;
  }
  return hit;
}
