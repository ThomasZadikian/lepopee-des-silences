import type {Piece} from './scenery';
import tones from './painted-tones.json';

export function toneFor(p:Pick<Piece,'layer'|'art'|'fabric'>) {
  switch(p.layer) {
    case 'luggage': case 'excavation': case 'rocks': return tones.objects.textures.includes(p.art) ? 'objects' : undefined;
    case 'plants': return tones.foliage.textures.includes(p.art) ? 'foliage' : undefined;
    case 'interiors': return !p.fabric && tones.interior.textures.includes(p.art) ? 'interior' : undefined;
    default: return undefined;
  }
}
