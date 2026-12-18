import { describe, expect, it } from 'vitest';
import { palierArrivalMarks, samplePalierArrival } from './palierArrivalTiming';

describe('arrivée au Palier', () => {
  it('laisse le Tome dans le cadre quelques secondes avant de revenir vers les héros', () => {
    const { tome, arc } = palierArrivalMarks;
    expect(arc - tome).toBeGreaterThan(2);
    expect(arc - tome).toBeLessThan(4);
    expect(samplePalierArrival(tome).phase).toBe('tome');
    expect(samplePalierArrival(arc - .01).position).toEqual(samplePalierArrival(tome).position);
    expect(samplePalierArrival(arc).phase).toBe('travelling');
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
