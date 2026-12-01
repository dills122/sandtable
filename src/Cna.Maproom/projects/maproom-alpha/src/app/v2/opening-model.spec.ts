import { describe, expect, it } from 'vitest';
import { describeOpening, humanize, mapDecisionLocations } from './opening-model';
import { JsonValue, OpeningView } from './types';

const view = (visibleCut: JsonValue, refs: string[]): OpeningView => ({
  campaignId: 'c1',
  audience: 'axis',
  stage: 'x',
  actingElementId: 'x',
  revision: 1,
  visibleCut,
  publicActionRefs: refs,
});

describe('describeOpening', () => {
  it('labels string choices from the cut and keeps refs positional', () => {
    const d = describeOpening(
      view(
        {
          contractVersion: 2,
          campaignId: 'c1',
          positionId: 'p1',
          choices: ['act-first', 'act-last'],
        },
        ['r1', 'r2'],
      ),
    );
    expect(d.choices.map((c) => [c.ref, c.label])).toEqual([
      ['r1', 'act-first'],
      ['r2', 'act-last'],
    ]);
    expect(d.aligned).toBe(true);
    expect(d.facts).toEqual([{ label: 'Position id', value: 'p1' }]);
  });

  it('summarises object offers and folds numerator/denominator', () => {
    const d = describeOpening(
      view(
        {
          turn: 1,
          movementOffers: [
            {
              elementId: 'u1',
              originLocationId: 'A',
              destinationLocationId: 'B',
              totalCostNumerator: 3,
              totalCostDenominator: 2,
            },
            {
              elementId: 'u1',
              originLocationId: 'A',
              destinationLocationId: 'C',
              totalCostNumerator: 1,
              totalCostDenominator: 1,
            },
          ],
        },
        ['r1', 'r2'],
      ),
    );
    expect(d.choices[0].label).toBe(
      'Element id u1 · Origin location id A · Destination location id B · Total cost 3/2',
    );
    expect(d.choices[0].details).toContainEqual({ label: 'Total cost', value: '3/2' });
    expect(d.facts).toEqual([{ label: 'Turn', value: '1' }]);
  });

  it('prefers a label field on object choices', () => {
    const d = describeOpening(
      view(
        {
          options: [
            { label: 'Hold', cost: 1 },
            { label: 'Advance', cost: 2 },
          ],
        },
        ['a', 'b'],
      ),
    );
    expect(d.choices.map((c) => c.label)).toEqual(['Hold · Cost 1', 'Advance · Cost 2']);
  });

  it('keeps the element on reserve-designation style choices (live simulator shape)', () => {
    const d = describeOpening(
      view(
        {
          choices: [
            { kind: 'complete', elementId: null },
            { kind: 'designate', elementId: 'axis-infantry' },
          ],
        },
        ['r1', 'r2'],
      ),
    );
    expect(d.choices.map((c) => c.label)).toEqual([
      'complete',
      'designate · Element id axis-infantry',
    ]);
  });

  it('labels an explicit singleton choice without inferring from unrelated arrays', () => {
    const d = describeOpening(view({ choice: 'finish', locationIds: ['location-a'] }, ['a']));
    expect(d.aligned).toBe(true);
    expect(d.choices).toEqual([{ ref: 'a', label: 'finish', details: [] }]);
  });

  it('binds mixed owner offers and their final offer to refs in contract order', () => {
    const d = describeOpening(
      view(
        {
          ownElements: [{ elementId: 'owner-element' }],
          assaultOffers: [{ kind: 'sample-choice', actingElementId: 'owner-element' }],
          finishOffer: { kind: 'finish', actingElementId: 'owner-element' },
        },
        ['a', 'b'],
      ),
    );
    expect(d.choices.map((c) => [c.ref, c.label])).toEqual([
      ['a', 'sample-choice · Acting element id owner-element'],
      ['b', 'finish · Acting element id owner-element'],
    ]);
    expect(d.facts.map((f) => f.label)).toEqual(['Own elements']);
  });

  it('binds a standalone explicit offer instead of unrelated owner element metadata', () => {
    const d = describeOpening(
      view({ ownElements: [{ elementId: 'owner' }], sealOffer: { kind: 'confirm' } }, ['a']),
    );
    expect(d.choices.map((c) => c.label)).toEqual(['confirm']);
  });

  it('does not guess on malformed mixed offer counts', () => {
    const d = describeOpening(
      view(
        {
          ownElements: [{ elementId: 'owner' }],
          moveOffers: [{ kind: 'sample' }],
          refuseOffer: { kind: 'finish' },
        },
        ['a'],
      ),
    );
    expect(d.aligned).toBe(false);
    expect(d.choices.map((c) => c.label)).toEqual(['Option 1']);
  });

  it('falls back to Option N without dropping any ref when nothing aligns', () => {
    const d = describeOpening(view({ note: 'x', other: [1, 2, 3] }, ['a', 'b']));
    expect(d.aligned).toBe(false);
    expect(d.choices.map((c) => [c.ref, c.label])).toEqual([
      ['a', 'Option 1'],
      ['b', 'Option 2'],
    ]);
    expect(d.facts.find((f) => f.label === 'Other')?.items).toEqual(['1', '2', '3']);
  });

  it('does not guess between two equally plausible arrays', () => {
    const d = describeOpening(view({ left: ['a', 'b'], right: ['c', 'd'] }, ['r1', 'r2']));
    expect(d.aligned).toBe(false);
  });

  it('handles a non-object cut and an opening with no legal choices', () => {
    expect(describeOpening(view('plain', ['r1'])).facts).toEqual([
      { label: 'Visible state', value: 'plain' },
    ]);
    const empty = describeOpening(view({ choices: [] }, []));
    expect(empty.choices).toEqual([]);
    expect(empty.aligned).toBe(true);
  });

  it('renders nested structures and bounds pathological depth', () => {
    const d = describeOpening(view({ a: { b: { c: true, d: null } } }, []));
    expect(d.facts[0].children?.[0].children).toEqual([
      { label: 'C', value: 'Yes' },
      { label: 'D', value: 'None' },
    ]);
    let deep: JsonValue = 'leaf';
    for (let i = 0; i < 20; i++) deep = { k: deep };
    expect(describeOpening(view(deep, [])).truncated).toBe(true);
  });

  it('humanizes keys', () => {
    expect(humanize('originLocationId')).toBe('Origin location id');
    expect(humanize('act_first-now')).toBe('Act first now');
  });
});

describe('mapDecisionLocations', () => {
  it('keeps retreat destinations aligned to their refs and leaves the final choice in the list', () => {
    const cut = {
      moveOffers: [
        {
          kind: 'retreat-after-assault-move',
          elementId: 'x',
          originLocationId: 'A',
          destinationLocationId: 'B',
        },
      ],
      refuseOffer: { kind: 'refuse' },
    };
    const opening = { ...view(cut, ['move', 'refuse']), stage: 'post-assault-retreat' };
    expect(mapDecisionLocations(opening)).toMatchObject([
      { hexId: 'B', originHexId: 'A', ref: 'move', target: false, cost: undefined },
    ]);
    expect(mapDecisionLocations({ ...opening, publicActionRefs: ['refuse'] })).toEqual([]);
    expect(mapDecisionLocations({ ...opening, stage: 'unknown' })).toEqual([]);
  });
});
