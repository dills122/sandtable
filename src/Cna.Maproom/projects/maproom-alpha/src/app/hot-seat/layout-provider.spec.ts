import { FixtureLayoutProvider } from './fixture-layout-provider';
import { describe, expect, it } from 'vitest';
import {
  projectLayout,
  validateLayout,
  validateScenario,
  NotAvailableLayoutProvider,
} from './layout-provider';
import { ObservationView } from '../v2/types';

const observation: ObservationView = {
  campaignId: 'campaign-wells-fixture',
  audience: 'axis',
  observationRevision: 'rev',
  worldAvailable: true,
  position: null,
  deadline: null,
  visibleLocations: [{ locationId: 'c01-r01', label: 'One' }],
  apparentContacts: [
    {
      handle: 'visible-report',
      identification: 'presence',
      apparentLocationId: 'c01-r01',
      isCurrent: false,
    },
    {
      handle: 'outside-cut',
      identification: 'presence',
      apparentLocationId: 'c02-r01',
      isCurrent: true,
    },
  ],
  ownElements: [
    { elementId: 'own', displayLabel: 'Own counter', currentLocationId: 'c01-r01' },
    { elementId: 'hidden', displayLabel: 'Hidden counter', currentLocationId: 'c02-r01' },
  ],
};

describe('seat layout', () => {
  it('uses coordinates from fixture only and only observed own counters', async () => {
    const fixture = await new FixtureLayoutProvider().load(observation);
    const layout = validateLayout(fixture?.layout, observation);
    expect(layout).not.toBeNull();
    expect(layout!.hexes).toHaveLength(156);
    expect(Math.max(...layout!.hexes.map((h) => h.col))).toBe(12);
    expect(Math.max(...layout!.hexes.map((h) => h.row))).toBe(13);
    expect(layout!.markers.map((m) => m.hexId)).toEqual(['c02-r07', 'c06-r07', 'c10-r07']);
    expect(layout!.hexsides.filter((e) => e.kind === 'ridge')).toHaveLength(40);
    const projected = projectLayout(layout!, observation);
    expect(projected.hexes.map((h) => h.id)).toEqual(['c01-r01']);
    expect(projected.units.map((u) => u.id)).toEqual(['own']);
    expect(projected.contacts).toEqual([
      { hexId: 'c01-r01', handle: 'visible-report', identification: 'presence', isCurrent: false },
    ]);
    expect(projected.hexsides).toEqual([]);
  });
  it('rejects wrong audience, revision, campaign, enum, version, duplicate and out-of-bounds cells', async () => {
    const fixture = (await new FixtureLayoutProvider().load(observation))!.layout;
    const invalid = [
      { ...fixture, audience: 'commonwealth' },
      { ...fixture, observationRevision: 'old' },
      { ...fixture, campaignId: 'other' },
      { ...fixture, version: 2 },
      { ...fixture, units: [] },
      { ...fixture, hexes: [{ ...fixture.hexes[0], terrain: ['clear'] }] },
      { ...fixture, gridOrientation: 'flat' },
      { ...fixture, hexes: [{ ...fixture.hexes[0], terrain: 'unknown' }] },
      { ...fixture, hexes: [fixture.hexes[0], fixture.hexes[0]] },
      { ...fixture, hexes: [{ ...fixture.hexes[0], col: 1001 }] },
    ];
    for (const item of invalid) expect(validateLayout(item, observation)).toBeNull();
    expect(await new NotAvailableLayoutProvider().load()).toBeNull();
  });
  it('binds scenario cards and tally to revision and does not infer completion from turn alone', async () => {
    const turnThree: ObservationView = {
      ...observation,
      position: { gameTurn: 3, operationStage: 1, activeSide: 'axis', positionId: 'not-complete' },
    };
    const provider = new FixtureLayoutProvider();
    const response = (await provider.load(turnThree))!;
    expect(validateScenario(response, turnThree).tally?.endSummary).toBeNull();
    expect(
      validateScenario(
        { ...response, turnCard: { ...response.turnCard!, observationRevision: 'stale' } },
        turnThree,
      ).turnCard,
    ).toBeUndefined();
    expect(
      validateScenario(
        { ...response, tally: { ...response.tally!, audience: 'commonwealth' } },
        turnThree,
      ).tally,
    ).toBeUndefined();
    const complete: ObservationView = {
      ...turnThree,
      position: { ...turnThree.position!, positionId: 'wells-fixture-complete' },
    };
    const result = validateScenario((await provider.load(complete))!, complete);
    expect(result.tally?.history).toHaveLength(3);
    expect(result.tally?.endSummary).toContain('Sample result');
    expect(result.tally?.wells).toEqual([]);
    expect(await provider.load({ ...observation, campaignId: 'unrelated' })).toBeNull();
  });
});
