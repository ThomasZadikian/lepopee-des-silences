import type { HallSpatialPose } from './hallSpatialParty';
import type { HallSpatialPoint } from './hallSpatialNavigation';

const axes: Record<string, [number, number]> = {
  arrowleft: [-1,0], q: [-1,0], a: [-1,0], arrowright: [1,0], d: [1,0],
  arrowup: [0,-1], z: [0,-1], w: [0,-1], arrowdown: [0,1], s: [0,1],
};

export function keyboardStep(key: string, yaw: number) {
  const axis = axes[key.toLowerCase()];
  if (!axis) return;
  const [x,z] = axis;
  return { x: x*Math.cos(yaw) + z*Math.sin(yaw), z: z*Math.cos(yaw) - x*Math.sin(yaw) };
}

// Spread out at rest. In a narrow passage retain the validated breadcrumb trail.
export function createFormation(spread = 1) {
  let previous: readonly HallSpatialPose[] = [];
  return (poses: readonly HallSpatialPose[], dt: number, clear: (point: HallSpatialPoint)=>boolean) => {
    const leader = poses[0]!;
    function accessible(a: HallSpatialPoint, b: HallSpatialPoint) {
      const n = Math.ceil(Math.hypot(a.x-b.x,a.z-b.z)/.1);
      for(let i=1;i<=n;i++) if (!clear({x:a.x+(b.x-a.x)*i/n,z:a.z+(b.z-a.z)*i/n})) return false;
      return true;
    }
    previous = poses.map((pose,i)=>{
      if (!i) return pose;
      const lateral = [0,-1.15,1.15,0][i]! * spread;
      const behind = (i===3 ? 1.65 : .77) * spread;
      const c = Math.cos(leader.heading), s = Math.sin(leader.heading);
      const slot = {x:leader.x+lateral*c-behind*s,z:leader.z-lateral*s-behind*c};
      const row = { x:leader.x + [0,-1.2,1.2,2.4][i]! * spread, z:leader.z };
      const target = leader.walking ? pose : accessible(leader,slot) ? slot :
        Math.abs(leader.z)>8 && accessible(leader,row) ? row : pose;
      const old = previous[i];
      if (!old || Math.hypot(old.x-target.x,old.z-target.z)>3 || !accessible(old,target)) return {...pose,...target};
      const t = 1-Math.exp(-11*dt);
      return {...pose,x:old.x+(target.x-old.x)*t,z:old.z+(target.z-old.z)*t};
    });
    return previous;
  };
}
