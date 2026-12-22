import { foot, pieceOrder, type Piece } from './scenery';

type Size = {width:number;height:number};
const pct=(v:number,total:number)=>100*v/total+'%';

// The floor stays in the same coordinate system as picking and navigation.
// Parallax is confined to the floating planes, not the collision plane.
export function viewVariables(x:number,y:number,size:Size,still:boolean) {
  const clamp=(v:number)=>Math.max(-1,Math.min(1,v));
  const strength=still?0:1.56;
  return {
    '--view-x':strength*clamp((x/size.width-.5)/.413),
    '--view-y':strength*clamp((y/size.height-.5)/.376),
  };
}

export function box(p:Piece, size:Size) {
  return {left:pct(p.x-p.w/2,size.width),top:pct(p.y-p.h,size.height),
    width:pct(p.w,size.width),height:pct(p.h,size.height)};
}

export function projected(p:Piece,size:Size) {
  const rise=p.fabric ? 0 : (p.relief??0);
  const slope=rise ? (rise+.7)/3200 : 0;
  const transform=p.drift!==undefined
    ? 'translate(calc(var(--view-x) * '+(-9.75*size.width*p.drift/p.w)+'%),calc(var(--view-y) * '+(-9.46*size.height*p.drift/p.h)+'%))'
    : slope ? 'matrix(1,0,calc(var(--view-x) * '+(163*slope)+'),calc(1 + var(--view-y) * '+(89*slope)+'),0,0)' : '';
  return {...box(p,size), zIndex:pieceOrder(p),
    transformOrigin:'50% '+pct(p.h+(p.pivot??0),p.h),
    transform:[transform,p.flip?'scaleX(-1)':''].filter(Boolean).join(' ') || 'none'};
}

type Focus = {x:number;y:number};

export function fabricReveal(p:Piece, focus:Focus, size:Size) {
  const behind=Math.min(1,(foot(p)-focus.y)/20);
  if (!p.fabric || behind<=0) return undefined;
  const radius=size.width*.056;
  const x=focus.x-(p.x-p.w/2), y=focus.y-size.width*.028-(p.y-p.h);
  if (x < -radius || x > p.w+radius || y < -radius || y > p.h+radius) return undefined;
  const unit=(n:number)=>100*n/size.width+'cqw';
  return {maskImage:`radial-gradient(circle at ${unit(p.flip?p.w-x:x)} ${unit(y)}, rgb(0 0 0 / ${1-.78*behind}) 1.8cqw, black 5.6cqw)`};
}
