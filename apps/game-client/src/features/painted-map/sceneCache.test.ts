import {expect,it} from 'vitest';
import {piece} from './scenery';
import {groundShadows,insidePaintedView,paintedViewport} from './sceneCache';

const size={width:1600,height:900};
const prop=piece('box','box','luggage',1200,630,120,100,{shadow:1,pivot:-16});

it('caches the shadows as one painted layer and preserves the original footprints',()=>{
  const svg=decodeURIComponent(groundShadows([prop,{...prop,shadow:undefined}],size).split(',')[1]!);
  expect(svg).toContain('viewBox="0 0 1600 900"');
  expect(svg).toContain('<rect x="1113" y="587.96" width="174" height="38.4"');
  expect(svg.match(/<rect /g)).toHaveLength(1);
});

it('keeps the entire painting in wide view and only culls beyond the follow margin',()=>{
  const view=paintedViewport({s:1.6,x:-10,y:-20},size);
  expect(paintedViewport({s:1,x:0,y:0},size)).toBeUndefined();
  expect(insidePaintedView(prop,undefined)).toBe(true);
  expect(insidePaintedView(prop,view)).toBe(false);
  expect(insidePaintedView({...prop,x:1190},view)).toBe(true);
  expect(insidePaintedView({...prop,x:1500,drift:.5},view)).toBe(true);
  expect(insidePaintedView({...prop,x:1500,lamp:[.5,.5]},view)).toBe(true);
});
