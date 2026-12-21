import { Mesh, MeshBasicMaterial, OrthographicCamera, PlaneGeometry, SRGBColorSpace, TextureLoader } from 'three';
import hall from '../../../assets/palace-maps/hall-painted.webp';
import palier from '../../../assets/palace-maps/palier-painted.webp';
import {palierTomeArt} from '../../side-battle/palierCombatArt';
import {explorationScale} from './spatialRoomProfile';

const aspect = 16/9;
export const campZoom = 1.48;

// Project the existing server floor onto the lower part of the painting.
// The same orthographic camera serves billboards, labels and ray picking.
export function paintedLayout(landing: boolean) {
  const scale = explorationScale(landing);
  const width = 24 * scale / .91;
  const height = width / aspect;
  const top = landing ? .31 : .285;
  const slope = height * (.925 - top) / (20 * scale);
  const depth = height / slope;
  return { width, height, slope, depth, center: depth * (.5 - (top + .925)/2) };
}

export function paintedCamera(landing:boolean) {
  const {width,height,slope,center} = paintedLayout(landing);
  const camera = new OrthographicCamera(-1,1,1,-1,.1,180);
  const pitch = Math.asin(slope);
  camera.rotation.x = -pitch;
  function place(w:number,h:number,focus:{x:number;z:number},blend:number) {
    const zoom = 1 + (campZoom-1)*blend;
    const px = Math.min(w/width, h/height)*zoom;
    const halfX = w/(2*px), halfY = h/(2*px);
    const bound = (v:number,limit:number) => Math.sign(v)*Math.min(Math.abs(v),Math.max(0,limit));
    const x = bound(focus.x,width/2-halfX);
    const z = center + bound((focus.z-center)*slope,height/2-halfY)/slope;
    Object.assign(camera,{left:-halfX,right:halfX,top:halfY,bottom:-halfY});
    camera.position.set(x,80*slope,z+80*Math.cos(pitch));
    camera.updateProjectionMatrix();
    camera.updateMatrixWorld();
  }
  return {camera,place,pitch};
}

export function paintedScene(landing:boolean, ready:()=>void, fail:()=>void) {
  const {width,depth,center} = paintedLayout(landing);
  const loader = new TextureLoader();
  let disposed = false;
  const meshes: Mesh<PlaneGeometry,MeshBasicMaterial>[] = [];
  let outstanding = landing ? 3 : 1;
  function panel(url:string,w:number,h:number,y:number,z:number,ground=false) {
    const map=loader.load(url,()=>{if(!disposed && !--outstanding) ready();},undefined,()=>{if(!disposed) fail();});
    map.colorSpace=SRGBColorSpace;
    const mesh=new Mesh(new PlaneGeometry(w,h),new MeshBasicMaterial({map,toneMapped:false,alphaTest:.1}));
    mesh.position.set(0,y,z);
    mesh.rotation.x=ground ? -Math.PI/2 : -Math.asin(paintedLayout(landing).slope);
    meshes.push(mesh);
    return mesh;
  }
  const floor=panel(landing?palier:hall,width,depth,0,center,true);
  if(landing){
    const z=-7.5*explorationScale(true);
    panel(palierTomeArt.pupitre,1.8,2.1,1,z);
    panel(palierTomeArt.face,2.9,1.9,2.25,z+.15);
  }
  return {floor,meshes,dispose(){
    disposed=true;
    for(const mesh of meshes){mesh.material.map?.dispose();mesh.material.dispose();mesh.geometry.dispose();}
  }};
}

// The painted panels extend above the server floor. Route to the existing
// approach cell without ever committing a transition or encounter.
export function paintedLandmark(landing:boolean,point:{x:number;z:number}) {
  const {width,depth,center}=paintedLayout(landing);
  const x=.5+point.x/width, y=.5+(point.z-center)/depth;
  if (landing && Math.abs(x-.5)<.042 && y>.225 && y<.39) return 'tome';
  if(y<.075 || y>.31) return;
  if(landing) {
    if(Math.abs(x-.19)<.053) return 'west-door';
    if(Math.abs(x-.81)<.053) return 'east-door';
  } else {
    if(Math.abs(x-.5)<.077) return 'threshold';
    if(Math.abs(x-.24)<.04) return 'west-gallery';
    if(Math.abs(x-.76)<.04) return 'east-gallery';
  }
}
