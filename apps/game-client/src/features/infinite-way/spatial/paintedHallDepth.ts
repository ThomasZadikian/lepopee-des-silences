import {
  AdditiveBlending, Mesh, MeshBasicMaterial, PlaneGeometry, ShaderMaterial,
  SRGBColorSpace, TextureLoader,
} from 'three';
import { boundedPaintedParallax } from './paintedDepthMotion';
import pillarArt from '../../../assets/hall-diorama/painted/colonne.webp';

// The pedestal fits inside the blocked south-west strip of the existing Hall
// grid. The path just north and east is already playable; do not make a new wall.
export const paintedHallPillar = {
  x: -21.9, z: 17.3, height: 7.4, width: 7.4 * 86 / 436,
  footprintDepth: .35,
} as const;

export function paintedHallLightOffset(cameraTravel: {x:number;z:number}, follow: number, motion: boolean) {
  // The camera is already clamped to the limits of the painted board.
  return boundedPaintedParallax(cameraTravel, {x:.34,z:.18,maxX:2.7,maxZ:1.3}, follow, motion);
}

export function createPaintedHallDepth(layout: {width:number;depth:number;center:number;slope:number}, redraw:()=>void) {
  const source = new TextureLoader().load(pillarArt, redraw);
  source.colorSpace = SRGBColorSpace;
  const geometry = new PlaneGeometry(paintedHallPillar.width, paintedHallPillar.height);
  geometry.translate(0, paintedHallPillar.height / 2, 0);
  const pier = new Mesh(geometry, new MeshBasicMaterial({
    map: source, color: 0xb9a999, toneMapped: false, alphaTest: .40,
  }));
  pier.name = 'hall-painted-depth-west-pillar';
  pier.rotation.x = -Math.asin(layout.slope);
  pier.position.set(paintedHallPillar.x, .008, paintedHallPillar.z);

  const shadow = new Mesh(new PlaneGeometry(2.15, 1.85), new ShaderMaterial({
    transparent: true, depthWrite: false, toneMapped: false,
    vertexShader: `
      varying vec2 uvShadow;
      void main(){ uvShadow=uv; gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.); }
    `,
    fragmentShader: `
      varying vec2 uvShadow;
      void main(){
        float opacity=1.-smoothstep(.06,.50,length(uvShadow-.5));
        gl_FragColor=vec4(.04,.023,.052,.54*opacity);
      }
    `,
  }));
  shadow.name = 'hall-painted-depth-column-shadow';
  shadow.rotation.x = -Math.PI / 2;
  shadow.position.set(paintedHallPillar.x + .21, .009, paintedHallPillar.z + .16);


  // The painted vitrail stays on the base plate. Only the translucent light
  // is on a separate layer, so nothing is doubled at the edge of the view.
  const wash = new Mesh(new PlaneGeometry(.25 * layout.width, .38 * layout.depth),
    new ShaderMaterial({
      transparent: true, depthWrite: false, blending: AdditiveBlending, toneMapped: false,
      vertexShader: `
        varying vec2 uvLight;
        void main(){ uvLight=uv; gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.); }
      `,
      fragmentShader: `
        varying vec2 uvLight;
        void main(){
          float t=1.-uvLight.y;
          float d=uvLight.x-(.18+.59*t);
          float core=d/(.055+.17*t);
          float halo=(d+.115)/(.035+.08*t);
          float pencil=exp(-core*core);
          float fringe=exp(-halo*halo);
          float fade=smoothstep(.02,.19,t)*(1.-smoothstep(.59,.98,t));
          float paper=.88+.12*sin(uvLight.x*189.0+uvLight.y*203.0);
          gl_FragColor=vec4(.60,.71,1.,fade*paper*(.34*pencil+.115*fringe));
        }
      `,
    }));
  wash.name = 'hall-painted-depth-vitrail-wash';
  wash.rotation.x = -Math.PI / 2;
  const base = { x: -.167 * layout.width, z: layout.center - .124 * layout.depth };
  wash.position.set(base.x,.013,base.z);
  return {
    meshes: [pier,shadow,wash],
    update(camera: {x:number;z:number}, follow:number, motion:boolean) {
      const o=paintedHallLightOffset(camera,follow,motion);
      wash.position.set(base.x+o.x,.013,base.z+o.z);
    },
    dispose() {
      pier.geometry.dispose(); pier.material.dispose(); source.dispose();
      shadow.geometry.dispose(); shadow.material.dispose();
      wash.geometry.dispose(); wash.material.dispose();
    },
  };
}
