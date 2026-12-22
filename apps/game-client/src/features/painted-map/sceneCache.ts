import type {Piece} from './scenery';

type Size = {width:number;height:number};
type Framing = {s:number;x:number;y:number};
type Viewport = {left:number;right:number;top:number;bottom:number};

export function groundShadows(pieces:readonly Piece[], {width,height}:Size) {
  const num=(n:number)=>Math.round(n*1e3)/1e3;
  const shapes=pieces.flatMap(p=>{
    if (!p.shadow) return [];
    const size=p.w*p.shadow, w=size*1.45, h=size*.32;
    const x=p.x-w/2, y=p.y+(p.pivot??0)+size*.103-h;
    return [`<rect x="${num(x)}" y="${num(y)}" width="${num(w)}" height="${num(h)}" fill="url(#shadow)"/>`];
  });
  // Same stops and farthest-corner ellipse as the individual CSS shadows.
  const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}"><defs><radialGradient id="shadow" r="70.710678%"><stop offset=".06" stop-color="#100a21" stop-opacity=".902"/><stop offset=".45" stop-color="#1b1031" stop-opacity=".478"/><stop offset=".71" stop-color="#1b1031" stop-opacity="0"/></radialGradient></defs>${shapes.join('')}</svg>`;
  return 'data:image/svg+xml,'+encodeURIComponent(svg);
}

export function paintedViewport({s,x,y}:Framing,{width,height}:Size):Viewport|undefined {
  if(s<=1) return undefined;
  const left=-x*width/(100*s), top=-y*height/(100*s);
  return {left,right:left+width/s,top,bottom:top+height/s};
}

export function insidePaintedView(p:Piece, view:Viewport|undefined) {
  if (!view || p.drift!==undefined || p.relief || p.lamp || p.fire) return true;
  const margin=32; // World-space spill beyond each edge prevents visible pops.
  return p.x+p.w/2>=view.left-margin && p.x-p.w/2<=view.right+margin
    && p.y>=view.top-margin && p.y-p.h<=view.bottom+margin;
}
