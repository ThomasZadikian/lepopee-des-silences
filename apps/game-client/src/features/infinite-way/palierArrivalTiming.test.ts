import { describe, expect, it } from 'vitest';
import { PALIER_ARRIVAL_TEXT, palierArrivalMarks, samplePalierArrival } from './palierArrivalTiming';

describe('arrivée au Palier', () => {
  it('conserve exactement la phrase fournie et la révèle sur les pages, puis la laisse lisible', () => {
    expect(PALIER_ARRIVAL_TEXT).toBe("Soudainement, la vie reprit toute sa force dans les veines de nos quatre protagonistes, tandis qu’ils faisaient leurs premiers pas sur le Palier.");
    const { ink, reading, arc } = palierArrivalMarks;
    expect(samplePalierArrival(ink).letters).toBe(0);
    expect(samplePalierArrival((ink + reading) / 2).letters).toBeGreaterThan(0);
    expect(samplePalierArrival((ink + reading) / 2).letters).toBeLessThan(PALIER_ARRIVAL_TEXT.length);
    expect(samplePalierArrival(reading + .5).letters).toBe(PALIER_ARRIVAL_TEXT.length);
    expect(arc - reading).toBeGreaterThan(2);
  });

  it('fait face aux héros avant qu’ils avancent, puis termine sur le noir', () => {
    const { steps, push, end } = palierArrivalMarks;
    const before = samplePalierArrival(steps);
    expect(before.position[2]).toBeLessThan(before.aim[2]);
    expect(before.walk).toBe(0);
    expect(samplePalierArrival((steps + push) / 2).walk).toBeGreaterThan(0);
    expect(samplePalierArrival(push).walk).toBe(1);
    expect(samplePalierArrival(push).aura).toBeGreaterThan(.8);
    expect(samplePalierArrival(end).black).toBe(1);
    expect(samplePalierArrival(end).complete).toBe(true);
  });
});
