import { AdditiveBlending, Mesh, PlaneGeometry, ShaderMaterial } from 'three';
import { boundedPaintedParallax } from './paintedDepthMotion';

export function createPaintedPalierDepth({width,depth,center}: {width:number;depth:number;center:number}) {
  // Cool light starts at the open arcade, then dies out before the foreground.
  // The astronomical inlay, the Tome and the stone underneath are not moved.
  const wash = new Mesh(new PlaneGeometry(.43*width,.32*depth), new ShaderMaterial({
    transparent:true, depthWrite:false, blending:AdditiveBlending, toneMapped:false,
    vertexShader:`
      varying vec2 uvLight;
      void main(){ uvLight=uv; gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.); }
    `,
    fragmentShader:`
      varying vec2 uvLight;
      void main(){
        float t=1.-uvLight.y;
        float band=(uvLight.x-(.43+.13*t))/(.095+.34*t);
        float extent=smoothstep(.04,.31,t)*(1.-smoothstep(.54,.97,t));
        float texture=.90+.10*sin(151.*uvLight.x+207.*uvLight.y);
        gl_FragColor=vec4(.55,.53,1.,.26*exp(-band*band)*extent*texture);
      }
    `,
  }));
  wash.name = 'palier-painted-depth-arcade-wash';
  wash.rotation.x = -Math.PI / 2;
  const z = center - .152*depth;
  wash.position.set(0,.013,z);

  return {
    meshes:[wash],
    update(camera:{x:number;z:number},follow:number,motion:boolean) {
      const o=boundedPaintedParallax(camera,{x:.18,z:.12,maxX:1.1,maxZ:.55},follow,motion);
      wash.position.set(o.x,.013,z+o.z);
    },
    dispose() {
      wash.geometry.dispose();
      wash.material.dispose();
    },
  };
}
