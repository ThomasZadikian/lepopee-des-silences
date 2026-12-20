import { describe, expect, it } from 'vitest';
import { keyboardStep, createFormation } from './explorationControls';

describe('free exploration',()=>{
  it('uses the screen direction for both keyboard layouts',()=>{
    expect(keyboardStep('Z',Math.PI/2)?.x).toBeCloseTo(-1);
    expect(keyboardStep('w',.5)).toEqual(keyboardStep('ArrowUp',.5));
    expect(keyboardStep('a',.5)).toEqual(keyboardStep('q',.5));
    expect(keyboardStep('Tab',0)).toBeUndefined();
  });
  it('spreads at rest without crossing a narrow obstacle',()=>{
    const poses = [0,1,2,3].map(z=>({x:0,z,heading:Math.PI,walking:false}));
    const formation = createFormation()(poses,.1,p=>p.x<.4 || p.x>.8);
    expect(formation[1]).toEqual(poses[1]);
    expect(formation[2]!.x).toBeLessThan(-1);
    expect(formation[0]).toEqual(poses[0]);
  });
});
