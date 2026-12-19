import { describe, expect, it } from 'vitest';
import { parseObservation } from '../v2/codec';
import { SeatCredential } from '../v2/types';
import { FixtureLayoutProvider } from './fixture-layout-provider';
import { projectLayout, ScenarioFields } from './layout-provider';

const credential: SeatCredential = {
  campaignId: 'campaign-wells-fixture',
  audience: 'commonwealth',
  epoch: 1,
  expiresUnixMs: 1,
  secret: 'mock',
};
const base = {
  contractVersion: 2,
  campaignId: credential.campaignId,
  audience: credential.audience,
  observationRevision: 'a'.repeat(64),
  worldAvailable: true,
  deadline: null,
  position: { gameTurn: 2, operationStage: 1, positionId: 'mock', activeSide: credential.audience },
  ownElements: [{ elementId: 'own', displayLabel: 'Own', currentLocationId: 'c02-r07' }],
  visibleLocations: ['c02-r07', 'c06-r07'].map((locationId) => ({ locationId, label: locationId })),
};
async function fixture() {
  const facts = (await new FixtureLayoutProvider().load(base))!;
  const inline = {
    ...facts,
    layoutHash: facts.layout.layoutHash,
    layoutVersion: 1,
    ownElements: [{ ...base.ownElements[0], strength: 0 }],
  } satisfies ScenarioFields;
  return { ...base, ...inline };
}

describe('inline #748 observation', () => {
  it('projects only visible holders, edges and own strength, preserving zero', async () => {
    const wire = await fixture();
    const observation = parseObservation(wire, credential);
    const { layout, tally, turnCard } = observation.scenario!;
    expect(tally?.wells).toEqual([
      { hexId: 'c02-r07', holder: 'axis' },
      { hexId: 'c06-r07', holder: 'unheld' },
    ]);
    expect(turnCard?.turn).toBe(2);
    expect(tally?.history).toHaveLength(1);
    const map = projectLayout(layout, observation, tally);
    expect(map.hexes).toHaveLength(2);
    expect(map.hexsides).toEqual([]);
    expect(map.units[0].strength).toBe(0);
    expect(map.units[0].side).toBe('commonwealth');
  });

  it('drops extra private fields from the optional envelopes and nested rows', async () => {
    const wire = await fixture();
    const extra = { privateData: 'withheld' };
    const observation = parseObservation(
      {
        ...wire,
        layout: { ...wire.layout, ...extra },
        turnCard: { ...wire.turnCard, ...extra },
        tally: {
          ...wire.tally,
          ...extra,
          current: { ...wire.tally!.current, axis: { ...wire.tally!.current.axis, ...extra } },
          history: wire.tally!.history.map((row) => ({ ...row, ...extra })),
          wells: wire.tally!.wells.map((well) => ({ ...well, ...extra })),
        },
      },
      credential,
    );
    expect(observation.scenario?.turnCard).toBeDefined();
    expect(observation.scenario?.tally).toBeDefined();
    expect(JSON.stringify(observation)).not.toContain('withheld');
  });

  it('rejects bad layout identity and drops mismatched cards independently', async () => {
    const wire = await fixture();
    for (const patch of [
      { layoutVersion: 2 },
      { layoutHash: 'other' },
      { layoutHash: undefined },
      { layout: { ...wire.layout, audience: 'axis' } },
      { layout: { ...wire.layout, observationRevision: 'stale' } },
      { layout: { ...wire.layout, campaignId: 'other' } },
    ]) {
      const observation = parseObservation({ ...wire, ...patch }, credential);
      expect(observation.scenario).toBeUndefined();
      expect(observation.ownElements[0].elementId).toBe('own');
    }
    const mismatch = parseObservation(
      {
        ...wire,
        tally: { ...wire.tally, observationRevision: 'stale' },
        turnCard: { ...wire.turnCard, audience: 'axis' },
      },
      credential,
    );
    expect(mismatch.scenario?.layout).toBeDefined();
    expect(mismatch.scenario?.tally).toBeUndefined();
    expect(mismatch.scenario?.turnCard).toBeUndefined();
  });

  it('keeps the old observation usable and never reads strength from a contact', () => {
    expect(parseObservation(base, credential).scenario).toBeUndefined();
    for (const strength of [null, undefined, -1, Infinity, 'secret']) {
      const observation = parseObservation(
        {
          ...base,
          ownElements: [{ ...base.ownElements[0], strength }],
          apparentContacts: [
            {
              handle: 'report',
              apparentLocationId: 'c06-r07',
              identification: 'presence',
              isCurrent: true,
              strength: 999,
            },
          ],
        },
        credential,
      );
      expect(observation.ownElements[0].strength).toBeUndefined();
      expect(observation.apparentContacts?.[0]).not.toHaveProperty('strength');
    }
  });
});
