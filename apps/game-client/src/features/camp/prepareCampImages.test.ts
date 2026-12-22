import {afterEach,beforeEach,expect,it,vi} from 'vitest';
import {prepareCampImages} from './prepareCampImages';

function image(src:string,decode=vi.fn(async()=>{})) {
  return {src,currentSrc:'',decode} as unknown as HTMLImageElement;
}

beforeEach(()=>{
  vi.useFakeTimers();
  vi.stubGlobal('requestAnimationFrame',(fn:FrameRequestCallback)=>setTimeout(()=>fn(0),16));
  vi.stubGlobal('cancelAnimationFrame',clearTimeout);
});
afterEach(()=>{
  vi.unstubAllGlobals();
  vi.useRealTimers();
});

it('decodes shared images once and allows two frames for the mounted scene',async()=>{
  const a=image('data:first'), same=image('data:first');
  const b=image('data:broken',vi.fn(async()=>{throw new Error('resource unavailable');}));
  const completed=vi.fn();
  const promise=prepareCampImages([a,same,b],new AbortController().signal).then(completed);
  await vi.advanceTimersByTimeAsync(16);
  expect(a.decode).toHaveBeenCalledOnce();
  expect(same.decode).not.toHaveBeenCalled();
  expect(b.decode).toHaveBeenCalledOnce();
  expect(completed).not.toHaveBeenCalled();
  await vi.advanceTimersByTimeAsync(16);
  await promise;
});

it('clears the loading gate even when decoding hangs',async()=>{
  const stalled=image('data:slow',vi.fn(()=>new Promise<void>(()=>{})));
  const completed=vi.fn();
  const promise=prepareCampImages([stalled],new AbortController().signal).then(completed);
  await vi.advanceTimersByTimeAsync(7999);
  expect(completed).not.toHaveBeenCalled();
  await vi.advanceTimersByTimeAsync(1);
  await promise;
  expect(completed).toHaveBeenCalledOnce();
});

it('cancels the timer on departure',async()=>{
  const stalled=image('data:slow',vi.fn(()=>new Promise<void>(()=>{})));
  const scene=new AbortController();
  const ready=prepareCampImages([stalled],scene.signal);
  scene.abort();
  await ready;
  expect(vi.getTimerCount()).toBe(0);
});
