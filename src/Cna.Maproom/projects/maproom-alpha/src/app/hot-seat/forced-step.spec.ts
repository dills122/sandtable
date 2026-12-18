import { describe, expect, it } from 'vitest';
import { JsonValue, ObservationView, OpeningView } from '../v2/types';
import { forcedStep } from './forced-step';

function candidate(
  stage: string,
  phase: string,
  cut: Record<string, JsonValue>,
  refs = ['one'],
  player = 'first-player',
  actingElementId = 'seat',
) {
  const positionId = 'land.position.operation-1.' + player + '.' + phase;
  const opening: OpeningView = {
    stage,
    audience: 'axis',
    campaignId: 'game',
    actingElementId,
    revision: 1,
    publicActionRefs: refs,
    visibleCut: { campaignId: 'game', positionId, ...cut },
  };
  const observation: ObservationView = {
    campaignId: 'game',
    audience: 'axis',
    observationRevision: 'a'.repeat(64),
    position: { positionId, gameTurn: 1, operationStage: 1, activeSide: 'axis' },
    worldAvailable: false,
    ownElements: [],
    visibleLocations: [],
    deadline: null,
  };
  return forcedStep(opening, observation);
}
describe('traced singleton eligibility', () => {
  it('only completes Second reserve for the matching second player and single completion', () => {
    const complete = { kind: 'complete', elementId: null };
    const designate = { kind: 'designate', elementId: 'other' };
    const single = { side: 'Axis', choices: [complete] };
    const trySecond = (cut: Record<string, JsonValue>, refs = ['one']) =>
      candidate(
        'second-reserve',
        'reserve-designation',
        cut,
        refs,
        'second-player',
        'land.second-reserve',
      );
    expect(trySecond(single)).toBeTruthy();
    expect(trySecond({ ...single, side: 'Commonwealth' })).toBeNull();
    expect(trySecond({ ...single, choices: [designate] })).toBeNull();
    expect(trySecond({ ...single, choices: [designate, complete] })).toBeNull();
    expect(trySecond(single, ['one', 'two'])).toBeNull();
    expect(
      candidate(
        'second-reserve',
        'reserve-designation',
        single,
        ['one'],
        'first-player',
        'land.second-reserve',
      ),
    ).toBeNull();
    expect(
      candidate('second-reserve', 'reserve-designation', single, ['one'], 'second-player'),
    ).toBeNull();
  });

  it.each(['stage-entry-reserve', 'reserve-designation'])(
    'accepts only an offered completion for %s',
    (stage) => {
      expect(
        candidate(stage, 'reserve-designation', {
          choices: [{ kind: 'complete', elementId: null }],
        }),
      ).toBeTruthy();
      expect(
        candidate(stage, 'reserve-designation', {
          choices: [{ kind: 'designate', elementId: 'piece' }],
        }),
      ).toBeNull();
    },
  );
  it.each(['stage-entry-movement-completion', 'second-movement-completion'])(
    'requires the exact completion at %s',
    (stage) => {
      expect(
        candidate(stage, 'movement-and-combat.movement', { choice: 'complete-movement' }),
      ).toBeTruthy();
      expect(candidate(stage, 'movement-and-combat.movement', { choice: 'stop' })).toBeNull();
    },
  );
  it.each([
    'initiative-order',
    'stage-entry-initiative-declaration',
    'combat-selection',
    'reaction',
    'reserve-release',
    'movement-segment-completion',
    'second-reserve',
    'weather',
    'breakdown',
    'unknown',
  ])('leaves %s manual even with one ref', (stage) => {
    expect(
      candidate(stage, 'reserve-designation', { choices: [{ kind: 'complete', elementId: null }] }),
    ).toBeNull();
  });
  it('stops on Repeat, competing choices, missing refs and inconsistent position', () => {
    const cycle = 'movement-and-combat.reserve-release';
    expect(candidate('cycle-control', cycle, { choices: ['Repeat'] })).toBeNull();
    expect(candidate('cycle-control', cycle, { choices: ['Finish', 'Repeat'] })).toBeNull();
    expect(candidate('cycle-control', cycle, { choices: ['Finish'] }, ['one', 'two'])).toBeNull();
    expect(candidate('cycle-control', cycle, { choices: ['Finish'] }, [])).toBeNull();
    expect(
      candidate('cycle-control', cycle, { choices: ['Finish'], positionId: 'other' }),
    ).toBeNull();
  });
});
