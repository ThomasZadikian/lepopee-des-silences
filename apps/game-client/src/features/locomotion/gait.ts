type Spring = {
  x: number;
  v: number;
};
const joint = (): Spring => ({ x: 0, v: 0 });
export const reachByActor = [11.7, 10.8, 11.9, 10.4, 11] as const;

function spring(b: Spring, target: number, w: number, z: number, dt: number) {
  b.v += ((target - b.x) * w * w - 2 * z * w * b.v) * dt;
  b.x += b.v * dt;
}

/** A private gait per actor. Distances are expressed in the 128 px rig space.
* Travel is authoritative, the springs only affect the visual pose. */

export function createGait(i: number) {
  const s = { arm: joint(), hair: joint(), item: joint(), cloth: joint(), pace: 0, weight: 0, run: 0, breath: 0 };
  let v = 0;
  function advance(dt: number, distance: number, motion: boolean) {
    if (!motion || dt > .4 || distance > 48) {
      for (const j of [s.arm, s.cloth, s.hair, s.item])
        Object.assign(j, joint());
      s.pace = s.weight = s.run = s.breath = v = 0;
      return s;
    }
    if (dt <= 0)
      return s;
    const rate = Math.min(6, distance / (50.5 * dt));
    const steps = Math.ceil(dt * 180);
    dt /= steps;
    for (let k = 0; k < steps; k++) {
      s.pace = (s.pace + distance / (steps * 4 * reachByActor[i]!)) % 1;
      s.breath += dt;
      const breath = s.breath;
      const old = v;
      v += Math.sign(rate - v) * Math.min(Math.abs(rate - v), dt * 16);
      const a = Math.min(1, v / (i === 4 ? .65 : 2.4)), acc = (v - old) / dt;
      const weight = s.weight = a * a * (3 - 2 * a);
      const run = s.run = Math.max(0, Math.min(1, (v - 3) / 1.95));
      const f = Math.PI * 2 * s.pace, wave = Math.sin(f), step = Math.sin(2 * f - .6);
      const stride = weight * (1 + .2 * run);
      spring(s.arm, stride * [.143, .062, .072, .088, .085][i]! * wave + .0024 * acc + .014 * (1 - weight) * Math.sin(breath * 2.35 + i - .4), 30, .82, dt);
      spring(s.cloth, (stride * (.067 + .056 * Math.sin(f - .62) + .034 * step) + acc * .006) * [1, .51, 1.1, .68, .77][i]!, 21, .58, dt);
      spring(s.hair, (stride * (.023 + .041 * step + .028 * wave) + acc * .0023) * [.6, 1, .94, .64, .65][i]!, 26, .68, dt);
      if (i === 0) {
        // Pendulum in the world frame. Project shoulder acceleration along the handle.
        const drive = .016 * acc + stride * (.16 * Math.sin(f + .55) + .046 * step) + .005 * s.arm.v;
        spring(s.item, drive, 10.6, .39, dt);
      }
      else
        spring(s.item, (-.036 * s.arm.v + .0022 * acc + .018 * step * weight) * [1, .63, .79, 1.34, .9][i]!, 22, .74, dt);
    }
    return s;
  }
  return { advance, state: s };
}
export type Gait = ReturnType<typeof createGait>['state'];
