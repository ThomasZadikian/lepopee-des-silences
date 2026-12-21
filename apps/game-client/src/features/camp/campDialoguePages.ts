/** Split by what actually fits, preferring a nearby sentence break to a mid-sentence one. */
export function campDialoguePages(text: string, fits: (chunk: string) => boolean): string[] {
  let remaining=text.trim();
  const pages:string[]=[];
  while(remaining){
    if(fits(remaining)){pages.push(remaining);break;}
    const boundaries=Array.from(remaining.matchAll(/\s+/gu),m=>m.index);
    let cut=0, stop=0;
    for(const boundary of boundaries){
      const candidate=remaining.slice(0,boundary);
      if(!fits(candidate)) break;
      cut=boundary;
      if(/[.!?…][»”"]?$/u.test(candidate)) stop=cut;
    }
    if(stop >= cut*.48 && stop>0) cut=stop;
    if(!cut){
      const graphemes=typeof Intl.Segmenter==='function'
        ? Array.from(new Intl.Segmenter('fr',{granularity:'grapheme'}).segment(remaining),x=>x.segment)
        : Array.from(remaining);
      for(const value of graphemes){
        if(cut && !fits(remaining.slice(0,cut+value.length))) break;
        cut+=value.length;
      }
    }
    pages.push(remaining.slice(0,cut));
    remaining=remaining.slice(cut).trimStart();
  }
  return pages;
}
