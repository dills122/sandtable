import { describe, expect, it } from 'vitest';
import { observedStateOfPlay, stateOfPlay } from './state-of-play';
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

describe('observedStateOfPlay', () => {
  it('uses host current position, deadline and current owner location labels', () => {
    expect(
      observedStateOfPlay({
        campaignId: 'c1',
        audience: 'axis',
        observationRevision: 'a'.repeat(64),
        position: {
          gameTurn: 2,
          operationStage: 1,
          positionId: 'position',
          activeSide: 'commonwealth',
        },
        deadline: 12345,
        worldAvailable: true,
        ownElements: [{ elementId: 'e', displayLabel: 'Own element', currentLocationId: 'l' }],
        visibleLocations: [{ locationId: 'l', label: 'Location' }],
      }),
    ).toEqual({
      turn: 2,
      operationStage: 1,
      actingSide: 'commonwealth',
      positionId: 'position',
      owner: 'axis',
      element: null,
      locations: [{ element: 'Own element', location: 'Location' }],
      deadlineUnixMs: 12345,
    });
  });
});
