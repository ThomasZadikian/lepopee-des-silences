import {describe,expect,it} from 'vitest';
import {Plane,Raycaster,Vector2,Vector3} from 'three';
import {hallPaintedPartyMagnification,paintedLandmark,paintedCamera,paintedLayout,campZoom} from './paintedRoom';
import {HALL_DIORAMA,projectHallDioramaPoint} from '../hallDioramaLayout';
import {spatialGeometryFor} from './spatialRoomProfile';
import {HALL_ROOM_KEY} from '../hallDecor';
import {PALIER_ROOM_KEY} from '../palierRoomKey';

describe.each([HALL_ROOM_KEY,PALIER_ROOM_KEY])('painted map %s',key=>{
  const landing=key===PALIER_ROOM_KEY;
  const room=spatialGeometryFor(key)!;
  const {width,height}=paintedLayout(landing);
  it.each([[1440,810],[1280,960],[1920,810]])('round trips every anchor through the viewport at %i × %i',(w,h)=>{
    const {camera,place}=paintedCamera(landing);
    const ray=new Raycaster();
    for(const [x,z] of [room.entry,...Object.values(room.anchors)]){
      const point={x:room.origin[0]!+(x!+.5)*room.cellSize,z:room.origin[1]!+(z!+.5)*room.cellSize};
      for(const blend of [0,.5,1]){
        place(w,h,point,blend);
        const screen=projectHallDioramaPoint(camera,point)!;
        expect(screen.x).toBeGreaterThan(0);
        expect(screen.x).toBeLessThan(100);
        expect(screen.y).toBeGreaterThan(0);
        expect(screen.y).toBeLessThan(100);
        ray.setFromCamera(new Vector2(screen.x/50-1,1-screen.y/50),camera);
        const hit=ray.ray.intersectPlane(new Plane(new Vector3(0,1,0),-HALL_DIORAMA.floorY),new Vector3())!;
        expect(hit.x).toBeCloseTo(point.x,6);
        expect(hit.z).toBeCloseTo(point.z,6);
      }
    }
  });
  it('uses the camp zoom without revealing the edges during follow',()=>{
    const {camera,place}=paintedCamera(landing);
    place(1600,900,{x:999,z:999},1);
    expect(camera.right*2*campZoom*(landing?1:4/3)).toBeCloseTo(width);
    expect(camera.top*2*campZoom*(landing?1:4/3)).toBeCloseTo(height);
    expect(camera.position.x+camera.right).toBeCloseTo(width/2);
  });
});

it.each([
  [false,.24,.2,undefined],[false,.027,.51,'west-gallery'],[false,.5,.18,'threshold'],[false,.76,.2,undefined],[false,.973,.51,'east-gallery'],
  [true,.19,.2,'west-door'],[true,.5,.31,'tome'],[true,.81,.2,'east-door'],
  [true,.5,.6,undefined],[false,.5,.7,undefined],
] as const)('maps painted landmarks without moving ordinary floor targets (%s, %s, %s)',(landing,x,y,id)=>{
  const {width,depth,center}=paintedLayout(landing);
  expect(paintedLandmark(landing,{x:(x-.5)*width,z:center+(y-.5)*depth})).toBe(id);
});

it('enlarges the Hall party in the overview and tapers back in follow mode',()=>{
  expect(hallPaintedPartyMagnification(-1)).toBeCloseTo(1.50);
  expect(hallPaintedPartyMagnification(.5)).toBeCloseTo(1.27);
  expect(hallPaintedPartyMagnification(2)).toBeCloseTo(1.04);
});
