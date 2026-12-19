import { describe, expect, it } from 'vitest';
import { terminalResult } from './terminal-result';

describe('terminal observation', () => {
  const scores = { axisWells: 1, commonwealthWells: 1, turn: 3 };
  it.each([
    ['axis', 'Axis win'],
    ['CommonwealthWin', 'Commonwealth win'],
    ['draw', 'Draw'],
  ])('uses the Host result %s even with equal scores', (result, label) => {
    expect(terminalResult({ ...scores, result, privateNote: 'discard' })).toEqual({
      ...scores,
      result: label,
    });
  });

  it('distinguishes absent and malformed results', () => {
    expect(terminalResult(undefined)).toBeUndefined();
    expect(terminalResult(null)).toBeUndefined();
    for (const bad of [
      false,
      {},
      { result: 'secret' },
      { axisWells: -1 },
      { commonwealthWells: 3 },
      { turn: 0 },
      { turn: 1.5 },
    ]) {
      expect(
        terminalResult(
          typeof bad === 'object' && Object.keys(bad).length
            ? { ...scores, result: 'draw', ...bad }
            : bad,
        ),
      ).toBe('unavailable');
    }
  });
});
