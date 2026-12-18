import { describe, expect, it } from 'vitest';
import { exitRouteSurvey } from './exitRouteSurvey';

const node = (id: string, parentNodeIds: string[] = [], state = 'Pending') => ({ id, parentNodeIds, state });
const fork = [node('first'), node('left', ['first']), node('right', ['first']), node('elsewhere', ['left']), node('exit', ['left', 'right'])];

describe('exitRouteSurvey', () => {
  it('lights the union of paths from the current actionable frontier, not unrelated branches', () => {
    const view = exitRouteSurvey(fork, new Set(['first']), 'start', 'exit');
    expect(view.reachable).toBe(true);
    expect(view.edges).toEqual(new Set(['start:first', 'first:left', 'first:right', 'left:exit', 'right:exit']));
  });
  it('does not light historical choices or paths that are no longer reachable', () => {
    expect(exitRouteSurvey(fork, new Set(['elsewhere']), 'left', 'exit').reachable).toBe(false);
    expect(exitRouteSurvey(fork, new Set(['first']), 'start', 'unbuilt-door').reachable).toBe(false);
    expect(exitRouteSurvey(fork, new Set(['left']), 'first', 'exit').edges).toEqual(new Set(['first:left', 'left:exit']));
  });
  it('supports a guard encounter at the exit and a subsequent departure from that same point', () => {
    expect(exitRouteSurvey(fork, new Set(['exit']), 'left', 'exit').edges).toEqual(new Set(['left:exit']));
    expect(exitRouteSurvey(fork, new Set(['exit']), 'exit', 'exit')).toEqual({ reachable: true, edges: new Set() });
  });
  it('does not use a resolved step as a bridge to another branch', () => {
    const nodes = [node('first'), node('closed', ['first'], 'Resolved'), node('exit', ['closed'])];
    expect(exitRouteSurvey(nodes, new Set(['first']), 'start', 'exit').reachable).toBe(false);
  });
});
