import { describe, expect, it } from 'vitest';
import { BufferGeometry, ExtrudeGeometry, Mesh } from 'three';
import { battleFigureFor, battleFigureIsBoss, battleFigureMetrics, catalogEnemyFigures } from './battleArtRegistry';
import { asSvgPath, profileDesigns } from './figureProfiles';
import { makeConstellationArt } from './constellationArt';
import { reliefRig } from './poses';
import { enemyPortrait } from './enemyPortraits';

const party = [
  'character.player.self',
  'character.thomas',
  'character.mane',
  'character.mina',
  'character.elise',
  'character.john',
] as const;
// Grounded in CatalogSeedRunner's Hall bindings, unbound Memory candidates, and Memory boss.
const foes = [
  'canon.enemy.veilleur-tapis',
  'canon.enemy.majordome',
  'canon.enemy.porteur-plateau',
  'canon.enemy.sentinelle-seuil',
  'canon.enemy.oeil-du-visionnaire',
  'canon.enemy.homoncule',
  'canon.enemy.enfant-argile',
  'canon.enemy.echo-colere',
  'canon.enemy.imperatrice-vipere',
] as const;

describe('habillages procéduraux des combats du Hall', () => {
  it('resolves every authored roster identity to a distinct skin, separate from the display name', () => {
    expect(Object.keys(catalogEnemyFigures)).toEqual(expect.arrayContaining(foes));
    const ids = [...party.map(key => battleFigureFor(key, 'ally')), ...foes.map(key => battleFigureFor(key, 'enemy'))];
    expect(new Set(ids).size).toBe(ids.length);
    expect(battleFigureFor(' ARCHETYPE.PORTEUR ', 'ally')).toBe('porteur');
    expect(battleFigureFor('canon.enemy.porteur-plateau', 'enemy')).not.toBe('porteur');
    expect(battleFigureFor('outside.catalog', 'enemy')).toBe('unknown-enemy');
    expect(battleFigureFor(undefined, 'ally')).toBe('porteur');
    expect(battleFigureFor('__proto__', 'enemy')).toBe('unknown-enemy');
    expect(battleFigureMetrics('__proto__', 'enemy')).toEqual(battleFigureMetrics('unknown-enemy', 'enemy'));
  });

  it('renders the same procedural contour layers and bounded stage geometry in both renderers', () => {
    const art = makeConstellationArt();
    try {
      for (const [keys, side] of [[party, 'ally'], [[...foes, 'developer.enemy.rare-training-dummy', 'canon.enemy.echo-politesse', 'canon.enemy.himlit', 'unknown'], 'enemy']] as const) {
        for (const key of keys) {
          const id = battleFigureFor(key, side);
          const design = profileDesigns[id]!;
          const {head, width, scale} = battleFigureMetrics(id, side);
          const rig = art.figure(id);
          const layers = design.layers;
          expect(scale, key).toBeGreaterThan(0);
          expect(layers.length, key).toBeGreaterThanOrEqual(3);
          expect(new Set(layers.map(l => asSvgPath(l))).size, key).toBe(layers.length);
          for (const layer of layers) {
            const mesh = rig.getObjectByName(layer.name);
            expect(mesh, `${key} · ${layer.name}`).toBeInstanceOf(Mesh);
            expect((mesh as Mesh<BufferGeometry>).geometry).toBeInstanceOf(ExtrudeGeometry);
            expect(layer.outline.every(([x,y]) => Number.isFinite(x) && y >= 0 && y <= head), key).toBe(true);
          }
          if (id !== 'veilleur-tapis' && id !== 'porteur') {
            const [minX, minY, boxWidth, boxHeight] = design.viewBox;
            expect(boxWidth).toBeGreaterThanOrEqual(width * .86);
            for (const {outline} of layers) {
              expect(outline.every(([x,y]) => x >= minX && x <= minX + boxWidth && -y >= minY && -y <= minY + boxHeight), key).toBe(true);
            }
          }
          for (const [joint, data] of Object.entries(reliefRig[id] ?? {})) {
            const pivot = rig.getObjectByName('pose-' + joint);
            expect(pivot?.children.map(child => child.name).sort(), `${key} · ${joint}`).toEqual([...data.parts].sort());
          }
        }
      }
    } finally { art.dispose(); }
  });

  it('keeps the original Porteur profile and moves the new relief details with their parent pieces', () => {
    const id = battleFigureFor('archetype.porteur', 'ally');
    const { layers, viewBox } = profileDesigns[id]!;
    expect(viewBox).toEqual([-1.75, -2.25, 2.8, 2.3]);
    const points = layers.flatMap(layer => layer.outline);
    expect([Math.min(...points.map(([x]) => x)), Math.max(...points.map(([x]) => x)),
      Math.min(...points.map(([, y]) => y)), Math.max(...points.map(([, y]) => y))]).toEqual([-1.63, .96, .03, 2.14]);
    expect(layers.find(layer => layer.name === 'flamme de la lanterne')?.glow).toBe(true);
    expect(layers.map(layer => layer.name)).toEqual(expect.arrayContaining([
      'mèche sous la capuche', 'couture de la capuche', 'baudrier du Porteur', 'boucle de ceinture',
      'pli intérieur du manteau',
    ]));
    expect(reliefRig[id]?.cloth?.parts).toContain('pli intérieur du manteau');
    expect(reliefRig[id]?.gesture?.parts).toEqual(expect.arrayContaining([
      'manchette du Porteur', 'laiton de la lanterne', 'socle de la lanterne',
    ]));
    expect(reliefRig[id]?.front?.parts).toContain('chevron de la botte avant');
    expect(reliefRig[id]?.rear?.parts).toContain('chevron de la botte arrière');
  });

  it('keeps Architecte 01 recognisable without enlarging Thomas in battle', () => {
    const id = battleFigureFor('character.thomas', 'ally');
    const { layers } = profileDesigns[id]!;
    const names = layers.map(layer => layer.name);
    expect(names).toEqual(expect.arrayContaining([
      'mèche d’argent de l’Architecte', 'manteau bleu pétrole', 'col et diagonale ivoire',
      'pan pétrole fendu', 'folio carré de Thomas', 'coins laiton du folio',
    ]));
    expect(layers.find(layer => layer.name === 'marque d’architecte')?.glow).toBe(true);
    expect(reliefRig[id]?.gesture?.parts).toContain('folio carré de Thomas');
    expect(reliefRig[id]?.cloth?.parts).toContain('pan pétrole fendu');
    const { scale, head } = battleFigureMetrics(id, 'ally');
    expect(scale * head).toBeCloseTo(1.3, 1);
  });

  it('keeps the Mané 02 silhouette and articulated sceptre on the existing combat profile', () => {
    const id = battleFigureFor('character.mane', 'ally');
    expect(id).toBe('mane-canon');
    const { layers } = profileDesigns[id]!;
    expect(layers.map(layer => layer.name)).toEqual(expect.arrayContaining([
      'couronne de tresses de Mané', 'visage brun de Mané', 'créole de la Garde du lien', 'tunique baie de la Garde du lien',
      'écharpe ivoire de la Garde du lien', 'anneau ovale du sceptre de Mané', 'jade du sceptre de Mané',
    ]));
    expect(reliefRig[id]?.gesture?.parts).toEqual(expect.arrayContaining([
      'main sur le sceptre de Mané', 'anneau ovale du sceptre de Mané', 'jade du sceptre de Mané',
    ]));
    expect(reliefRig[id]?.cloth?.parts).toContain('pan ivoire de Mané');
    expect(battleFigureMetrics(id, 'ally')).toEqual({ scale: .52, head: 2.10, width: 2.02 });
  });

  it('gives Him’Lit his own articulated duelist and two distinct portraits', () => {
    const figure = battleFigureFor('npc.himlit', 'enemy', 'canon.enemy.himlit');
    expect(figure).toBe('himlit');
    expect(battleFigureFor('boss.final.himlit', 'enemy')).toBe(figure);
    expect(battleFigureFor('canon.enemy.himlit.weakened', 'enemy')).toBe(figure);
    expect(battleFigureIsBoss(figure, 'Duelist')).toBe(true);
    expect(enemyPortrait(figure)).toEqual({
      face: expect.stringContaining('himlit-face.webp'),
      figure: expect.stringContaining('himlit-figure.webp'),
    });
    expect(profileDesigns[figure]?.layers.map(layer => layer.name)).toEqual(expect.arrayContaining([
      'mèche rabattue de Him’Lit', 'veste noire cintrée de Him’Lit', 'ceinture rouge de Him’Lit',
      'pan libre de Him’Lit', 'gant ouvert de Him’Lit',
    ]));
    expect(reliefRig[figure]?.gesture?.parts).toContain('gant ouvert de Him’Lit');
    expect(reliefRig[figure]?.cloth?.parts).toContain('pan libre de Him’Lit');
  });

  it('builds the distinctive visual landmarks of the new Hall residents', () => {
    const hall = {
      majordome: ['haut-de-forme', 'monocle', 'veston de cérémonie', 'bâton de service'],
      'porteur-plateau': ['plateau d’argent', 'tasse 1', 'tasse 2', 'tasse retournée'],
      'sentinelle-seuil': ['chapiteau brisé', 'veine de flamme froide'],
      'veilleur-tapis': ['capeline tombante', 'bras avant articulé'],
    };
    for (const [figure, landmarks] of Object.entries(hall)) {
      expect(profileDesigns[figure]?.layers.map(layer => layer.name)).toEqual(expect.arrayContaining(landmarks));
    }
  });
});
