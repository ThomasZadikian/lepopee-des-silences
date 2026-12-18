import { describe, expect, it } from 'vitest';
import type { PaintedTrack } from './paintedFxTracks';
import { atlasClock, finishContacts, flight } from './paintedMotion';

describe('painted motion during replay', () => {
  it.each(['arrow','bolt','fire','paper','quill','prism'])('keeps %s on time in both directions', id => {
    for (const dx of [-500, 500, 0]) {
      const sample = (t: number) => flight(id, t, 120, dx, -35)!;
      expect(sample(0).p).toBe(0);
      expect(sample(1).p).toBeCloseTo(1);
      expect(sample(1).lift).toBeCloseTo(0);
      expect(sample(.5).p).toBeLessThan(.5);
      expect(Number.isFinite(sample(.5).angle)).toBe(true);
    }
  });
  it('keeps authored paths separate and limits lift on a short shot', () => {
    expect(flight('wave',.5,120,500,0)).toBeUndefined();
    expect(flight('paper',.5,120,10,0)!.lift).toBeLessThan(2);
  });
  it('retains the previous visible hit only until its end or the next beat', () => {
    const a: PaintedTrack = {id:'1:impact:a:hit::',phase:'impact',source:'hero',target:'a',
      module:'hit',start:100,duration:480};
    const b = {...a,id:'1:impact:b:hit::',target:'b',start:350};
    expect(finishContacts([b],[a],1,350)).toEqual([a,b]);
    expect(finishContacts([b],[a,b],1,580)).toEqual([b]);
    expect(finishContacts([],[a],10,350)).toEqual([]);
    expect(finishContacts([],[{...a,phase:'cast'}],1,350)).toEqual([]);
    expect(finishContacts([],[b],1,300)).toEqual([]);
  });
});

it('uses the entire atlas on short shots without anticipating or duplicating the strike', () => {
  const cast: PaintedTrack = {id:'1:cast',phase:'cast',source:'a',target:'b',module:'arrow',start:0,duration:120};
  expect(Math.floor(atlasClock(cast,119,8,30,null,true)*.03)).toBe(7);
  expect(atlasClock({...cast,contactAt:50},50,16,30,6,true)).toBe(200);
  expect(atlasClock({...cast,contact:true},0,16,30,6,true)).toBe(0);
  expect(atlasClock({...cast,loop:true},350,8,30,null,true)).toBe(350);
});
