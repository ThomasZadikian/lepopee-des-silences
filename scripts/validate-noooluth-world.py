#!/usr/bin/env python3
"""Check the authored forest manifest without overwriting paintings or geometry."""
import json
from pathlib import Path
from math import dist,isfinite

ROOT=Path(__file__).resolve().parents[1]
APP=ROOT/'apps/game-desktop'
D=json.loads((APP/'assets/noooluth/world.json').read_text())
sectors={s['id']:s for s in D['sectors']}
playable={k:s for k,s in sectors.items() if not s.get('decorative')}
assert len(sectors)==49 and len(playable)==31 and len(D['connections'])==34
assert len({s['regionId'] for s in playable.values()})==7
assert len(sectors)==len(D['sectors'])
def exists(path):
    assert path.startswith('res://') and (APP/path[6:]).is_file(),path
def polygon(p,points):
    x,y=p; inside=False
    for (a,b),(c,d) in zip(points,points[1:]+points[:1]):
        if (b>y)!=(d>y) and x<(c-a)*(y-b)/(d-b)+a: inside=not inside
    return inside
def ground(s,p):
    q=(p[0]-s['origin'][0],p[1]-s['origin'][1])
    return (any(polygon(q,poly) for poly in s['walkable']) and
            not any(polygon(q,poly) for poly in s.get('obstacles',[])) and
            not any(dist(q,prop['foot'])<prop.get('blockingRadius',0) for prop in s.get('props',[]) if prop.get('height','ground')=='ground'))
for s in sectors.values():
    exists(s['plate'])
    if s.get('panorama'): exists(s['panorama'])
    for p in s.get('props',[]):
        exists(p['texture']);assert 0<=p['layer']<=15 and all(v>0 for v in p['size'])
    for c in s.get('cuts',[]):assert 0<=c['layer']<=15
    for key in ('walkable','obstacles','upper','upperObstacles','ramps','water'):
        for poly in s.get(key,[]):
            assert len(poly)>=3
            assert all(len(p)==2 and all(isfinite(x) for x in p) for p in poly)
    if s.get('decorative'):assert not s['walkable']
exists(D['atlasTexture']);exists(D['connectorTexture'])
assert any(ground(s,D['arrival']) for s in playable.values())
graph={k:set() for k in playable}
for c in D['connections']:
    a,b=c['from'],c['to']; graph[a].add(b);graph[b].add(a)
    axis=0 if playable[a]['origin'][0]!=playable[b]['origin'][0] else 1
    assert (playable[b]['atlasUv'][axis]-playable[a]['atlasUv'][axis])*(playable[b]['origin'][axis]-playable[a]['origin'][axis])>0,('atlas inverse',a,b)
    assert ground(playable[a],c['start']),('start',a,b,c['start'])
    assert ground(playable[b],c['end']),('end',a,b,c['end'])
    # Real painted ground support in the joined sector masks: no gap hidden
    # by the decorative connection polygon. Sample the whole centre lane.
    n=int(dist(c['start'],c['end']))+1
    for i in range(n+1):
        p=[x+(y-x)*i/n for x,y in zip(c['start'],c['end'])]
        assert ground(playable[a],p) or ground(playable[b],p),('gap',a,b,p)
seen=set();todo=['canopy']
while todo:
    k=todo.pop()
    if k in seen:continue
    seen.add(k);todo.extend(graph[k]-seen)
assert seen==set(playable)
print('NOOOLUTH_MANIFEST_OK : 30 lieux, 31 plaques jouables, 18 reliefs décoratifs, 34 raccords au sol et ressources présentes.')
