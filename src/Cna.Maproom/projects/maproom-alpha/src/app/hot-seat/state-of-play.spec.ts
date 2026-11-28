import { describe, expect, it } from 'vitest';
import { stateOfPlay } from './state-of-play';
import { JsonValue, OpeningView } from '../v2/types';

const opening = (visibleCut: JsonValue): OpeningView => ({
  campaignId: 'synthetic',
  audience: 'axis',
  stage: 'example',
  actingElementId: 'example-element',
  revision: 1,
  visibleCut,
  publicActionRefs: ['ref'],
});

describe('stateOfPlay', () => {
  it('reports explicitly exposed observation fields', () => {
    expect(
      stateOfPlay(
        opening({
          position: {
            gameTurn: 2,
            operationStage: 1,
            actingSide: 'commonwealth',
            positionId: 'example',
          },
          currentLocationId: 'location-a',
          deadlineUnixMilliseconds: 1234,
        }),
      ),
    ).toEqual({
      turn: 2,
      operationStage: 1,
      actingSide: 'commonwealth',
      positionId: 'example',
      owner: 'axis',
      element: 'example-element',
      locations: [{ element: 'example-element', location: 'location-a' }],
      deadlineUnixMs: 1234,
    });
  });

  it('lists only authoritative current locations of own elements exposed by the cut', () => {
    const state = stateOfPlay(
      opening({
        position: { activeSide: 'axis', gameTurn: 1, operationStage: 2 },
        ownElements: [{ elementId: 'owner-element', currentLocationId: 'location-b' }],
        apparentOpposingPresences: [{ elementId: 'other', currentLocationId: 'unrelated' }],
      }),
    );
    expect(state.actingSide).toBe('axis');
    expect(state.locations).toEqual([{ element: 'owner-element', location: 'location-b' }]);
  });

  it('does not invent a turn, acting side, deadline or current location from choices', () => {
    expect(
      stateOfPlay(
        opening({
          positionId: 'land.position.operation-3.example',
          choices: [{ destinationLocationId: 'other' }],
        }),
      ),
    ).toMatchObject({
      turn: null,
      operationStage: 3,
      actingSide: null,
      locations: [],
      deadlineUnixMs: null,
    });
  });
});
