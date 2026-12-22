import type {Piece} from './scenery';
import tones from './painted-tones.json';

export function toneFor(p:Pick<Piece,'layer'|'art'|'fabric'>) {
  switch(p.layer) {
    case 'luggage': case 'excavation': case 'rocks': return 'objects';
    case 'plants': return tones.foliage.textures.includes(p.art) ? 'foliage' : undefined;
    case 'interiors': return p.fabric ? undefined : 'interior';
    default: return undefined;
  }
}
