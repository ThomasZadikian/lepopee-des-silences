import { BoxGeometry, Color, InstancedMesh, MeshBasicMaterial, Object3D, type Group } from 'three';
import type { HallSpatialPoint } from './hallSpatialNavigation';

type Gate = { id:string; approach: HallSpatialPoint };
type Echo = { id:string; point: HallSpatialPoint };

// One shared draw call for the bookstand, brass posts and votive lights.
export function roomProps(parent:Group, floor:number) {
  const mesh = new InstancedMesh(new BoxGeometry(),new MeshBasicMaterial(),128);
  const piece = new Object3D();
  mesh.count = 0;
  parent.add(mesh);
  const gold = 0xc49956, light = 0xffe6a5, walnut = 0x452a36, ink = 0x23182b;
  function box(at:HallSpatialPoint,x:number,y:number,z:number,w:number,h:number,d:number,color:number,roll=0) {
    if (mesh.count >= mesh.instanceMatrix.count) return;
    piece.position.set(at.x+x,floor+y,at.z+z);
    piece.rotation.z=roll;
    piece.scale.set(w,h,d);
    piece.updateMatrix();
    mesh.setMatrixAt(mesh.count,piece.matrix);
    mesh.setColorAt(mesh.count++,new Color(color));
  }
  function post(p:HallSpatialPoint,x:number) {
    box(p,x,.08,0,.32,.16,.32,ink);
    box(p,x,.19,0,.21,.08,.21,gold);
    box(p,x,.52,0,.1,.66,.1,walnut);
    box(p,x,.8,0,.16,.12,.16,gold);
    box(p,x,.97,0,.16,.16,.16,light,Math.PI/4);
  }
  function update(gates:readonly Gate[]=[], echoes:readonly Echo[]=[]) {
    mesh.count=0;
    for(const {id,approach:p} of gates) {
      if(id==='register'){
        box(p,0,.12,0,.91,.2,.65,ink);
        box(p,0,.49,0,.54,.67,.39,walnut);
        box(p,0,.78,0,1.17,.09,.75,gold);
        box(p,0,.89,0,1.25,.14,.81,walnut);
        for(const side of [-1,1]){
          box(p,side*.22,1,0,.43,.09,.57,light,.12*side);
          for(let i=0;i<3;i++) box(p,side*.21,1.052,i*.09-.1,.28,.01,.025,walnut,.12*side);
        }
        box(p,.49,1.16,.19,.04,.48,.04,gold,-.43);
        box(p,.58,1.38,.19,.12,.29,.06,0xe6ccbc,-.43);
        box(p,-.16,.82,.44,.12,.44,.02,0xb84250);
      } else if(id==='post') {
        post(p,-.68);post(p,.68);
        for(let i=-5;i<=5;i++) box(p,i*.12,.59+.008*i*i,0,.14,.082,.08,0xab3646,i*.13);
      }
    }
    for (const {point:p} of echoes) {
      box(p,0,.08,0,.38,.16,.36,ink);
      box(p,0,.22,0,.27,.15,.25,gold);
      box(p,0,.46,0,.19,.36,.19,0xc0adfa);
      box(p,0,.7,0,.24,.14,.24,walnut);
      box(p,0,.82,0,.12,.12,.12,light,.785);
    }
    mesh.instanceMatrix.needsUpdate=true;
    if(mesh.instanceColor) mesh.instanceColor.needsUpdate=true;
    mesh.computeBoundingSphere();
  }
  return {update,dispose(){parent.remove(mesh);mesh.dispose();mesh.geometry.dispose();mesh.material.dispose();}};
}
