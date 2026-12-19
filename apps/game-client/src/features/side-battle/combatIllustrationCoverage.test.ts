import { createHash } from 'node:crypto';
import { readFileSync, readdirSync } from 'node:fs';
import { basename } from 'node:path';
import { URL } from 'node:url';
import { describe, expect, it } from 'vitest';
import { battleEnemyFigureFor, battleFigureFor, catalogEnemyFigures } from './battleArtRegistry';
import { fighterIllustration } from './illustratedCombat';
import type { Fighter } from './battle';
import { fighterPosition, projectFormation } from './formation';
import { combatRanks } from './ranks';
import { palierTomeArt, TOME_FIGURE } from './palierCombatArt';

const repo = new URL('../../../../../', import.meta.url);
const catalog = new URL('services/catalog/src/Leds.Catalog.Infrastructure/Persistence/', repo);
const catalogDomain = new URL('services/catalog/src/Leds.Catalog.Domain/Gameplay/', repo);
const engine = new URL('services/game-engine/src/', repo);
const artDirectory = new URL('../../assets/combat-illustre/art/', import.meta.url);

const readSource = (directory: URL, filename: string) => readFileSync(new URL(filename, directory), 'utf8');
const distinct = <T>(values: Iterable<T>) => [...new Set(values)];

function publishedEnemyKeys() {
  // Read production bootstraps, not battle fixtures or the client registry alone.
  const publishingSources = readdirSync(catalog)
    .filter(filename => /^Catalog.*Bootstrap\.cs$/.test(filename))
    .map(filename => readSource(catalog, filename))
    .join('\n');
  return distinct([...publishingSources.matchAll(/"(canon\.enemy\.[\w.-]+)"/g)].map(([, key]) => key!));
}

function starterKeys() {
  const source = readSource(catalog, 'CatalogHallStartingPartyBootstrap.cs');
  // ApplyAsync declares the three starter tuples whose slugs become character.<slug>.
  return [...source.matchAll(/\("([\w-]+)",[^\n]+new CompanionKitSpec\(/g)]
    .map(([, slug]) => `character.${slug}`);
}

function canonicalCharacterKeys() {
  const source = readSource(catalogDomain, 'CharacterCombatDefinitionCatalog.cs');
  return distinct([...source.matchAll(/new CharacterCombatDefinition\("([\w.-]+)",/g)].map(([, key]) => key!));
}

function trainingScenarioKeys() {
  const source = readSource(engine, 'Leds.GameEngine.Application/DevTools/DeveloperCombatTraining.cs');
  // The endpoint also accepts these scenario names without the settings form; its
  // default melee scenario must not fall through to an anonymous figure.
  return distinct([...source.matchAll(/\bEnemy\("([\w-]+)",/g)]
    .map(([, slug]) => `developer.training.${slug}`));
}

function authoredIllustration(figure: string, side: 'ally' | 'enemy', sourceKey: string) {
  const art = fighterIllustration({ figure, side, sourceKey });
  expect(art, `Illustration manquante : ${sourceKey} (${figure})`).toBeDefined();
  const filename = basename(art!.combatUrl);
  expect(filename).toBe(`${figure}.webp`);
  const webp = readFileSync(new URL(filename, artDirectory));
  expect(webp.toString('ascii', 0, 4), filename).toBe('RIFF');
  expect(webp.toString('ascii', 8, 12), filename).toBe('WEBP');
  expect(webp.toString('ascii', 12, 16), filename).toBe('VP8X');
  expect(webp.readUInt8(20) & 0x10, `${filename} doit être transparent`).not.toBe(0);
  const width = webp.readUIntLE(24, 3) + 1;
  const height = webp.readUIntLE(27, 3) + 1;
  expect(art!.aspect).toBeCloseTo(width / height, 5);
  expect(art!.height).toBeGreaterThan(0);
  return createHash('sha256').update(webp).digest('hex');
}

describe('contrat graphique du catalogue de combat', () => {
  it('couvre les protagonistes et les ennemis des publications Hall et Palier, sans silhouette recyclée', () => {
    const starters = starterKeys();
    const published = publishedEnemyKeys();
    // Fail closed if a publishing source or pattern changes, instead of passing
    // with an accidentally empty roster.
    expect(starters).toEqual(expect.arrayContaining(['character.mina', 'character.mane', 'character.thomas']));
    expect(published).toEqual(expect.arrayContaining([
      'canon.enemy.veilleur-tapis', 'canon.enemy.majordome', 'canon.enemy.porteur-plateau', 'canon.enemy.sentinelle-seuil',
      'canon.enemy.copiste-aveugle', 'canon.enemy.page-inachevee', 'canon.enemy.echo-politesse',
    ]));

    const mainDuel = readSource(engine, 'Leds.GameEngine.Domain/Runs/Run.cs')
      .match(/HallExitGuardEnemyKey\s*=\s*"([^"]+)"/)?.[1];
    expect(mainDuel).toBeDefined();

    const canonical = canonicalCharacterKeys();
    expect(canonical).toEqual(expect.arrayContaining(['character.player.self', 'character.elise', 'character.john']));
    const allies = distinct([...canonical, ...starters]);
    const enemies = distinct([...published, ...Object.keys(catalogEnemyFigures), mainDuel!]);
    const art = [
      ...allies.map(key => authoredIllustration(battleFigureFor(key, 'ally'), 'ally', key)),
      ...enemies.map(key => authoredIllustration(battleFigureFor(key, 'enemy'), 'enemy', key)),
      authoredIllustration(battleEnemyFigureFor('canon.enemy.veilleur-tapis', null,
        [{ key: 'skill.hall.watcher.lantern' }]), 'enemy', 'canon.enemy.veilleur-tapis'),
    ];
    expect(new Set(art).size).toBe(art.length);
  });

  it('couvre aussi les scénarios d’entraînement réellement acceptés par le moteur', () => {
    const keys = trainingScenarioKeys();
    expect(keys).toEqual(expect.arrayContaining([
      'developer.training.sword', 'developer.training.claw', 'developer.training.fist',
    ]));
    const art = keys.map(key => authoredIllustration(battleFigureFor(key, 'enemy'), 'enemy', key));
    expect(new Set(art).size).toBe(art.length);
  });

  it('résout les alias de sauvegarde, de variantes et de renforts sans changer leur identité', () => {
    const aliases = [
      ['npc.himlit', 'canon.enemy.himlit', 'himlit'],
      ['boss.final.himlit', undefined, 'himlit'],
      ['developer.enemy.training-dummy.talents-v2.dummy-1', 'developer.enemy.training-dummy', 'training-dummy'],
      ['developer.enemy.rare-training-dummy', undefined, 'training-dummy'],
      ['developer.enemy.grand-mannequin.v1', 'developer.enemy.grand-mannequin', 'grand-mannequin'],
      ['developer.enemy.training-warden', undefined, 'training-warden'],
      ['canon.enemy.porteur-plateau', undefined, 'porteur-plateau'],
    ] as const;
    for (const [sourceKey, sourceDefinitionKey, expected] of aliases) {
      const figure = battleEnemyFigureFor(sourceKey, sourceDefinitionKey);
      expect(figure).toBe(expected);
      authoredIllustration(figure, 'enemy', sourceKey);
    }
    const figure = battleFigureFor('player.self', 'ally');
    expect(figure).toBe('porteur');
    authoredIllustration(figure, 'ally', 'player.self');
    expect(fighterIllustration({ figure, side: 'ally', sourceKey: 'character.inconnu' })).toBeUndefined();
  });

  it('préserve les pieds et garde les silhouettes dans le cadre sur les trois rangs', () => {
    const rosters: ReadonlyArray<readonly string[]> = [
      ['canon.enemy.veilleur-tapis', 'canon.enemy.porteur-plateau', 'canon.enemy.sentinelle-seuil'],
      ['canon.enemy.majordome', 'canon.enemy.porteur-plateau', 'canon.enemy.porteur-plateau'],
      ['canon.enemy.copiste-aveugle', 'canon.enemy.page-inachevee', 'canon.enemy.echo-politesse'],
      ['developer.training.sweep', 'developer.training.archer', 'developer.training.mage'],
    ];
    for (const [layout, enemies] of rosters.entries()) {
      const keys = ['character.player.self', 'character.mina', 'character.thomas', 'character.mane', ...enemies];
      for (let rotation = 0; rotation < combatRanks.length; rotation++) {
        const fighters = keys.map((sourceKey, index): Fighter => {
          const side = index < 4 ? 'ally' : 'enemy';
          return {
            id: String(index), side, sourceKey, name: sourceKey, slot: index % 4,
            figure: battleFigureFor(sourceKey, side),
            rank: combatRanks[(index + rotation) % combatRanks.length]!, hp: 100, maxHp: 100,
            isBoss: layout === 1 && index === 4,
          };
        });
        for (const fighter of fighters) {
          const before = fighterPosition(fighters, fighter);
          const after = fighterPosition(fighters, fighter, true);
          expect([after.x, after.z], fighter.sourceKey!).toEqual([before.x, before.z]);
        }
        for (const aspect of [16 / 9, 21 / 9]) {
          const anchors = projectFormation(fighters, aspect, undefined, undefined, true);
          for (const fighter of fighters) {
            const point = anchors[fighter.id]!;
            const description = `${fighter.sourceKey} · ${fighter.rank} · ${aspect}`;
            expect(point.y, description).toBeLessThan(point.feet);
            expect(point.x - point.width! / 2, description).toBeGreaterThan(0);
            expect(point.x + point.width! / 2, description).toBeLessThan(100);
          }
        }
      }
    }
  });

  it('refuse également de réutiliser les mêmes octets entre deux lots d’illustrations', () => {
    const files = readdirSync(artDirectory).filter(file => file.endsWith('.webp'));
    expect(files.length).toBeGreaterThan(20);
    const owner = new Map<string, string>();
    for (const file of files) {
      const digest = createHash('sha256').update(readFileSync(new URL(file, artDirectory))).digest('hex');
      expect(owner.get(digest), `${file} reprenant une illustration déjà utilisée`).toBeUndefined();
      owner.set(digest, file);
    }
  });

  it('garde le Tome Ouvert en pièces animées et hors des illustrations fixes', () => {
    expect(battleFigureFor('boss.tome-ouvert', 'enemy')).toBe(TOME_FIGURE);
    expect(fighterIllustration({ figure: TOME_FIGURE, side: 'enemy', sourceKey: 'boss.tome-ouvert' })).toBeUndefined();
    expect(Object.keys(palierTomeArt)).toEqual(expect.arrayContaining([
      'face', 'ferme', 'dos', 'feuillet', 'pupitre', 'tourne',
    ]));
    expect(new Set(Object.values(palierTomeArt)).size).toBe(6);
  });
});
