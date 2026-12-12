import assert from 'node:assert/strict';
import test from 'node:test';
import { compareMeters } from '../compare-damage-meters.mjs';

const context = { mode: 'DeveloperCombatTraining', status: 'Completed', enemies: [
  { definitionKey: 'dummy', level: 7, rarity: 'Common', branch: 'Rupture' },
] };
const entry = { side: 'Player', sourceName: 'Mina', skillName: 'Stand Proud',
  normal: 20, critical: 30, periodic: 10, guard: 50, hits: 2, criticalHits: 1, periodicHits: 1,
  misses: 0, dodges: 0, immunities: 0 };
const fixture = { schemaVersion: 1, context, report: { rounds: 3, partial: false, entries: [entry] } };

test('compares PV per round without rolled damage, guard, wall time or opposing attacks', () => {
  const other = { ...fixture,
    report: { ...fixture.report, seconds: 75, rounds: 2, entries: [entry, { ...entry, side: 'Enemy' }] } };
  const compared = compareMeters(fixture, other);
  assert.deepEqual(compared.warnings, []);
  assert.equal(compared.competitors[0].baseline.vitality, 60);
  assert.equal(compared.competitors[0].deltaPerRound, 10);
  assert.equal(compared.competitors[1].variation.perRound, 30);
  assert.equal(Object.hasOwn(compared.competitors[1].variation, 'dps'), false);
});

test('flags partial, unfinished and different encounters, and rejects invalid data', () => {
  const other = { ...fixture, context: { ...context, status: 'Active', roomNumber: 2 },
    report: { ...fixture.report, seconds: 0, partial: true } };
  const compared = compareMeters(fixture, other);
  assert.equal(compared.warnings.length, 3);
  assert.equal(compared.competitors[0].variation.perRound, 20);
  assert.throws(() => compareMeters({ ...fixture, schemaVersion: 2 }, other), /Format non reconnu/);
});
