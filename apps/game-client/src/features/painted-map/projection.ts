import { foot, pieceOrder, type Piece } from './scenery';

type Size = {width:number;height:number};
const pct=(v:number,total:number)=>100*v/total+'%';

// The floor stays in the same coordinate system as picking and navigation.
// Project upright surfaces around their foot. Only floating planes translate as a whole.
export function viewVariables(x:number,y:number,size:Size,still:boolean) {
  const clamp=(v:number)=>Math.max(-1,Math.min(1,v));
  const strength=still?0:1.56;
  return {
    '--view-x':strength*clamp((x/size.width-.5)/.413),
    '--view-y':strength*clamp((y/size.height-.5)/.376),
    '--focus-x':100*x/size.width+'cqw',
    '--focus-y':100*y/size.width+'cqw',
    '--focus-depth':y,
  };
}

export function box(p:Piece, size:Size) {
  return {left:pct(p.x-p.w/2,size.width),top:pct(p.y-p.h,size.height),
    width:pct(p.w,size.width),height:pct(p.h,size.height)};
}

export function projected(p:Piece,size:Size) {
  const rise=p.relief??.91;
  const slope=rise ? (rise+.7)/3200 : 0;
  const unit=(n:number)=>100*n/size.width+'cqw';
  const transform=p.drift!==undefined
    ? 'translate(calc(var(--view-x) * '+(-9.75*size.width*p.drift/p.w)+'%),calc(var(--view-y) * '+(-9.46*size.height*p.drift/p.h)+'%))'
    : 'matrix(1,0,calc(var(--view-x) * '+(163*slope)+'),calc(1 + var(--view-y) * '+(89*slope)+'),0,0)';
  return {...box(p,size), zIndex:pieceOrder(p),
    transformOrigin:'50% '+pct(p.h+(p.pivot??0),p.h),
    transform:transform+(p.flip?' scaleX(-1)':''),
    '--local-x':unit(p.x-p.w/2),'--local-y':unit(p.y-p.h),
    '--line':foot(p)};
}
