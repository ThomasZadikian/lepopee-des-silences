const maxPreparationMs=8_000;

/** Use the browser image cache, waiting for decoded pixels rather than just HTTP. */
export function prepareCampImages(images:Iterable<HTMLImageElement>, signal:AbortSignal):Promise<void> {
  if(signal.aborted) return Promise.resolve();
  const unique=new Map<string,HTMLImageElement>();
  for(const image of images){
    const src=image.currentSrc || image.src;
    if(src && !unique.has(src)) unique.set(src,image);
  }
  return new Promise(resolve=>{
    let finished=false;
    let frame=0;
    function finish(){
      if(finished) return;
      finished=true;
      clearTimeout(timeout);
      cancelAnimationFrame(frame);
      signal.removeEventListener('abort',finish);
      resolve();
    }
    const timeout=setTimeout(finish,maxPreparationMs);
    signal.addEventListener('abort',finish,{once:true});
    // One missing image must not trap the player. Keep the scene mounted so
    // decoded textures and the initial sprite frames can already be painted.
    void Promise.allSettled(Array.from(unique.values(),async image=>image.decode())).then(()=>{
      if(!finished) frame=requestAnimationFrame(()=>{frame=requestAnimationFrame(finish);});
    });
  });
}
