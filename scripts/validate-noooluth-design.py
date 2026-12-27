#!/usr/bin/env python3
"""Validate the approved design graph (not Godot collisions or runtime availability)."""
from collections import Counter, deque
from pathlib import Path
import json

ROOT = Path(__file__).resolve().parents[1]
MODEL = json.loads((ROOT / 'docs/reference/noooluth-design/traversees.json').read_text())
world = json.loads((ROOT / 'apps/game-desktop/assets/noooluth/world.json').read_text())
assert MODEL['status'] == 'reference-design-not-runtime'
sectors = {s['code']: s for s in MODEL['sectors']}
assert len(sectors) == len(MODEL['sectors']) == MODEL['counts']['sectors'] == 34
assert len({s['runtimeId'] for s in sectors.values()}) == 34
assert all(s['design'] and s['coordinatesAreSchematic'] for s in sectors.values())

def pair(e):
    a,b = e['from'], e['to']
    assert a in sectors and b in sectors and a != b
    return tuple(sorted((a,b)))

permanent = MODEL['permanentConnections']
links = {pair(e) for e in permanent}
assert len(permanent) == len(links) == MODEL['counts']['permanentConnections'] == 38
assert all(e['bidirectional'] for e in permanent)

climates = MODEL['climates']
assert {s['climate'] for s in climates} == set(['calm','frost','dry','storm','dark','transition'])
assert all(len(s['exclusivePassages']) == 2 for s in climates)
exclusive = [p for s in climates for p in s['exclusivePassages']]
assert len({p['id'] for p in exclusive}) == len({pair(p) for p in exclusive}) == MODEL['counts']['exclusiveConnections'] == 12
assert all(pair(p) not in links and p['design'] for p in exclusive)

def paths(edges, start):
    adjacency = {x: set() for x in sectors}
    for a,b in edges:
        adjacency[a].add(b); adjacency[b].add(a)
    distance = {start: 0}; q = deque([start])
    while q:
        a = q.popleft()
        for b in adjacency[a]:
            if b not in distance:
                distance[b] = distance[a] + 1; q.append(b)
    return distance

# Safe network must stay connected without any exclusive traversal.
for a in sectors:
    assert len(paths(links,a)) == 34
for s in climates:
    active = links | {pair(p) for p in s['exclusivePassages']}
    assert len(paths(active,'G1')) == 34
    for p in s['exclusivePassages']:
        before = paths(links,p['from'])[p['to']]
        after = paths(active,p['from'])[p['to']]
        assert before > after == 1
    print(f"{s['climate']}: {len(active)} liaisons, 34 secteurs connectés, 2 exclusivités")

# Verify the existing base/local basin are consistent with the design at this
# checkpoint; later planned maps can be added without modifying this check.
actual_nodes = {s['id'] for s in world['sectors'] if not s.get('decorative')}
actual_links = {tuple(sorted((p['from'],p['to']))) for p in world['connections']}
for s in sectors.values():
    if s['status'] != 'planned': assert s['runtimeId'] in actual_nodes, s['code']
for e in permanent:
    if e['status'] != 'planned':
        expected = tuple(sorted((sectors[e['from']]['runtimeId'],sectors[e['to']]['runtimeId'])))
        assert expected in actual_links, expected
# Actual authored runtime catalog must contain exactly the approved climate
# pairs, not merely a line in the reference graph.
runtime=json.loads((ROOT/'apps/game-desktop/assets/noooluth-traversals/passages.json').read_text())
actual={p['id']:p for p in runtime['passages']}
assert len(actual)==12
for c in climates:
    for p in c['exclusivePassages']:
        r=actual[p['id']]
        assert r['climate']==c['climate']
        assert {r['from'],r['to']}=={sectors[p['from']]['runtimeId'],sectors[p['to']]['runtimeId']}
        assert len(r['points'])>=2
        for overlay in r.get('overlays',[]):
            assert overlay['plate'].startswith('res://')
            assert (ROOT/'apps/game-desktop'/overlay['plate'][6:]).is_file()
            assert overlay.get('walkable') or overlay.get('upper')
assert len(MODEL['regionalExpeditions']) == 3
assert len(MODEL['biomeClimateMatrix']) == 7
print('NOOOLUTH_DESIGN_OK : 34 secteurs cibles, 38 liaisons permanentes, 12 exclusives, 34 fiches, 3 expéditions ; géographie actuelle cohérente au jalon. Ce test n’est pas une preuve de collisions.')
