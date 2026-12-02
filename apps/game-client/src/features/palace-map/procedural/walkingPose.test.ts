import { expect, it } from 'vitest';
import { walkingPose } from './walkingPose';
import { makeHospitalCharacters } from './hospitalCharacters';

it('alternates opposite strides without changing the idle pose or reduced-motion path', () => {
  expect(walkingPose(0, false, false)).toBe(0);
  expect(walkingPose(115, true, true)).toBe(0);
  const variants = [0, 115, 230].map(ms => walkingPose(ms, true, false));
  expect(variants).toEqual([1, 2, 1]);
  const kit = makeHospitalCharacters();
  const poses = [0, ...variants].map(variant =>
    kit.build('porteur', variant)!.children.filter(p => p.name === 'boot').map(p => p.position.z));
  expect(poses[0]).not.toEqual(poses[1]);
  expect(poses[1]).toEqual([...poses[2]!].reverse());
  expect(poses[1]).toEqual(poses[3]);
  kit.dispose();
});
