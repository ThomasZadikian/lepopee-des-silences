import { expect, it } from 'vitest';
import { paintedActorScale, paintedActorRanges } from './paintedActorPerspective';

it('scales far silhouettes down and near silhouettes up only in overview',()=>{
  for (const range of Object.values(paintedActorRanges)) {
    expect(paintedActorScale(range.far,range,0)).toBeCloseTo(.80);
    expect(paintedActorScale(range.near,range,0)).toBeCloseTo(1.10);
    expect(paintedActorScale(range.far-100,range,1)).toBe(1);
    expect(paintedActorScale(range.near+100,range,1)).toBe(1);
  }
});

it('bounds the change and blends it out with the zoom without shifting depth',()=>{
  const range={far:0,near:100};
  expect(paintedActorScale(-100,range,0)).toBeCloseTo(.8);
  expect(paintedActorScale(200,range,0)).toBeCloseTo(1.1);
  expect(paintedActorScale(60,range,0)).toBeGreaterThan(paintedActorScale(40,range,0));
  expect(paintedActorScale(0,range,.5)).toBeCloseTo(.90);
  expect(paintedActorScale(100,range,.5)).toBeCloseTo(1.05);
});
