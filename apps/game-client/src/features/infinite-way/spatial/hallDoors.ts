import { CanvasTexture, LinearFilter, Mesh, MeshBasicMaterial, PlaneGeometry, SRGBColorSpace } from 'three';
import { HALL_SPATIAL_DESTINATIONS, type HallSpatialPoint } from './hallSpatialNavigation';

// Coordinates in hall-painted.webp. The side facades run along the walls.
const W = 1672, H = 941;
const angle = 80 * Math.PI / 180;
const c = Math.cos(angle), s = Math.sin(angle), pitch = .54;
const sideX = 14, sideY = 696, span = 338;
type Brush = CanvasRenderingContext2D;

export function galleryAt(x: number, y: number) {
  const local = Math.min(x, 1-x)*W - sideX;
  const height = sideY - y*H;
  const along = local/c;
  const above = height-along*s*pitch;
  const facade = along>=0 && along<=span && above>=-8 && above<=264;
  // Inverse projection of the staircase, including the three risers.
  const rise = pitch*c + 8/20;
  const run = (local*rise + height*s)/(c*rise + s*s*pitch);
  const step = (local-run*c)/s;
  const stairs = run>=-8 && run<=span+8 && step>=-4 && step<=64;
  if (!facade && !stairs) return;
  return x < .5 ? 'west-gallery' : 'east-gallery';
}

function arch(g: Brush) {
  g.beginPath();
  g.moveTo(756,259);
  g.lineTo(756,118);
  g.bezierCurveTo(756,81,774,52,836,37);
  g.bezierCurveTo(898,52,916,81,916,118);
  g.lineTo(916,259);
  g.closePath();
}

function leaves(g: Brush, art: HTMLImageElement, fraction: number) {
  if (!fraction) return;
  g.save();
  arch(g);
  g.clip();
  g.drawImage(art,363,112,81,170,756,37,160,222);
  const a = fraction * 1.49;
  for (const sign of [-1,1]) {
    g.save();
    g.translate(836+sign*80,259);
    g.transform(Math.cos(a),sign*Math.sin(a)*.5,0,1,0,0);
    const x = sign<0 ? 0 : -80;
    g.drawImage(art,sign<0?756:836,37,80,222,x,-222,80,222);
    g.fillStyle = 'rgba(9,5,12,'+fraction*.55+')';
    g.fillRect(x,-222,80,222);
    g.restore();
  }
  g.restore();
}

function gallery(g: Brush, art: HTMLImageElement, fraction: number) {
  g.translate(sideX,sideY);
  const edge = span*c, top = -264-span*s*pitch;
  g.save();
  g.beginPath();
  g.moveTo(-sideX,top-12);
  g.lineTo(edge,top);
  g.lineTo(0,-264);
  g.lineTo(0,0);
  g.lineTo(-sideX,0);
  g.closePath();
  g.clip();
  g.drawImage(art,222,446,140,445,-sideX,top-12,sideX+edge,456);
  g.fillStyle='#100a1ba6';
  g.fillRect(-sideX,top-12,sideX+edge,456);
  g.strokeStyle='#936840';
  g.lineWidth=3;
  g.stroke();
  g.restore();
  for (let i=3;i>=1;i--) {
    const d=i*20;
    g.save();
    g.translate(d*s,d*pitch*c+i*8);
    g.transform(c,-pitch*s,0,1,0,0);
    g.drawImage(art,704,261,40,16,0,0,span,9);
    g.fillStyle='#170f1c99';
    g.fillRect(0,0,span,8);
    g.restore();
    g.save();
    g.translate((d-20)*s,(d-20)*pitch*c+i*8);
    g.transform(c,-pitch*s,s,pitch*c,0,0);
    g.drawImage(art,313,470,337,40,0,0,span,21);
    g.fillStyle='#b68759';
    g.fillRect(0,19,span,1);
    g.restore();
  }
  g.transform(c,-pitch*s,0,1,0,0);
  g.translate(-667,-264);
  g.drawImage(art,667,0,span,264,667,0,span,264);
  leaves(g,art,fraction);
  g.fillStyle='#180f2129';
  g.fillRect(667,0,span,264);
  g.fillStyle='#886038';
  g.fillRect(667,0,span,3);
}

export function createHallDoors(width:number, depth:number, center:number) {
  let art: HTMLImageElement | undefined;
  let threshold = false;
  // Only upload a small patch while its leaves move. The floor stays immutable.
  function patch(id:string, x:number, y:number, w:number, h:number, mirrored=false) {
    const canvas=document.createElement('canvas');
    canvas.width=w; canvas.height=h;
    const g=canvas.getContext('2d')!;
    const texture=new CanvasTexture(canvas);
    texture.colorSpace=SRGBColorSpace;
    texture.generateMipmaps=false;
    texture.minFilter=LinearFilter;
    const mesh=new Mesh(new PlaneGeometry(w/W*width,h/H*depth),new MeshBasicMaterial({map:texture,toneMapped:false}));
    mesh.rotation.x=-Math.PI/2;
    mesh.position.set(((x+w/2)/W-.5)*width,.006,center+((y+h/2)/H-.5)*depth);
    mesh.visible=false;
    const target=HALL_SPATIAL_DESTINATIONS.find(spot=>spot.id===id)!.point;
    let progress=0, near=false;
    function paint() {
      if (!art) return;
      g.save();
      g.translate(-x,-y);
      g.drawImage(art,x,y,w,h,x,y,w,h);
      if (id==='threshold') leaves(g,art,progress);
      else {
        if (mirrored) { g.translate(W,0); g.scale(-1,1); }
        gallery(g,art,progress);
      }
      g.restore();
      mesh.visible=true;
      texture.needsUpdate=true;
    }
    function update(player:HallSpatialPoint, dt:number, motion:boolean) {
      const distance=Math.hypot(player.x-target.x,player.z-target.z);
      near=distance <= (near ? 2.4 : 1.25);
      const open=id==='threshold' ? threshold : near;
      const next=Math.max(0,Math.min(1,progress+(open?1:-1)*(motion?dt/.8:1)));
      if (progress!==next) { progress=next; paint(); }
    }
    return {mesh,paint,update};
  }
  const patches=[patch('west-gallery',0,240,146,505),patch('east-gallery',W-146,240,146,505,true),
    patch('threshold',750,30,172,236)];
  return {
    meshes:patches.map(p=>p.mesh),
    setThreshold(open:boolean){ threshold=open; },
    load(image:HTMLImageElement) {
      art=image;
      for(const p of patches) p.paint();
      // Replace the former rear passages with matching stained glass bays.
      const canvas=document.createElement('canvas');
      canvas.width=W; canvas.height=H;
      const g=canvas.getContext('2d')!;
      g.drawImage(image,0,0);
      for(const x of [340,W-467]) g.drawImage(image,558,0,128,288,x,0,127,288);
      return canvas;
    },
    update(player:HallSpatialPoint,dt:number,motion:boolean) {
      for (const p of patches) p.update(player,dt,motion);
    },
  };
}
