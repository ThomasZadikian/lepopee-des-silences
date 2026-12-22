import { describe, expect, it } from 'vitest';
import { entrance, exit, inscription, templePath, templeWalkable, threshold, unlocks } from './temple';

describe('vestibule spatial provisoire',()=>{
  it('joins both painted landmarks and rejects the wall or the closed doorway',()=>{
    for(const target of [inscription,threshold]) {
      const route=templePath(entrance,target,false);
      expect(route.length).toBeGreaterThan(1);
      expect(route.every(p=>templeWalkable(p,false))).toBe(true);
    }
    expect(templePath(entrance,{x:200,y:280},false)).toEqual([]);
    expect(templePath(threshold,exit,false)).toEqual([]);
  });
  it('requires observation and a matching symbol, then allows crossing the threshold',()=>{
    expect(unlocks(false,'moon')).toBe(false);
    expect(unlocks(true,'sun')).toBe(false);
    expect(unlocks(true,'star')).toBe(false);
    expect(unlocks(true,'moon')).toBe(true);
    const route=templePath(threshold,exit,true);
    expect(route.length).toBeGreaterThan(1);
    expect(route.at(-1)).toEqual({ x:800,y:472 });
  });
});
