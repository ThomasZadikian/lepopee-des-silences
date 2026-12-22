import { describe, expect, it } from 'vitest';
import { paintedHallLightOffset, paintedHallPillar } from './paintedHallDepth';
import { hallSpatialGeometry } from './spatialRoomProfile';

describe('Hall painting depth layers',()=>{
  it('uses the bounded camera offset, and stays still in wide and reduced-motion views',()=>{
    expect(paintedHallLightOffset({x:-10,z:8},1,true)).toEqual({x:-1.65,z:.75});
    expect(paintedHallLightOffset({x:4,z:2},.5,true)).toEqual({x:.38,z:.11});
    expect(paintedHallLightOffset({x:8,z:6},0,true)).toEqual({x:0,z:0});
    expect(paintedHallLightOffset({x:8,z:6},1,false)).toEqual({x:0,z:0});
  });

  it('puts the column pedestal entirely on existing blocked cells, with a way around',()=>{
    const {x,z,width,footprintDepth} = paintedHallPillar;
    const g=hallSpatialGeometry;
    const cell=(x:number,z:number)=>{
      const col=Math.floor((x-g.origin[0]!)/g.cellSize);
      const row=Math.floor((z-g.origin[1]!)/g.cellSize);
      return g.rows[row]?.[col];
    };
    for(const dx of [-width/2,width/2]) for(const dz of [-footprintDepth/2,footprintDepth/2]) {
      expect(cell(x+dx,z+dz)).toBe('#');
    }
    expect(cell(x,z-1)).toBe('.');
    expect(cell(x+1.4,z)).toBe('.');
    expect(cell(x+1.4,z+1)).toBe('.');
  });
});
