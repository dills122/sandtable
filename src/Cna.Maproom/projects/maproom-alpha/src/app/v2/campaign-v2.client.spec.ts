import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { CampaignV2Client } from './campaign-v2.client';
import { CampaignV2Error, OpeningView, SeatCredential } from './types';

const credential: SeatCredential = {
  campaignId: 'c1',
  audience: 'axis',
  epoch: 1,
  secret: 'TOP-SECRET-VALUE',
  expiresUnixMs: 10,
};
const openingBody = {
  contractVersion: 2,
  campaignId: 'c1',
  audience: 'axis',
  stage: 'initiative-order',
  actingElementId: 'initiative-order',
  revision: 4,
  visibleCutBase64: btoa(JSON.stringify({ choices: ['act-first', 'act-last'] })),
  publicActionRefs: ['r1', 'r2'],
};
const opening: OpeningView = {
  campaignId: 'c1',
  audience: 'axis',
  stage: 'initiative-order',
  actingElementId: 'initiative-order',
  revision: 4,
  visibleCut: { choices: ['act-first', 'act-last'] },
  publicActionRefs: ['r1', 'r2'],
};

describe('CampaignV2Client', () => {
  let client: CampaignV2Client;
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    client = TestBed.inject(CampaignV2Client);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('reads only the matching seat observation and retains explicit display facts', async () => {
    const pending = client.queryObservation(credential);
    const req = http.expectOne('/api/v2/campaigns/c1/observation');
    expect(req.request.body).toEqual({ contractVersion: 2, credential });
    req.flush({
      contractVersion: 2,
      campaignId: 'c1',
      audience: 'axis',
      observationRevision: 'a'.repeat(64),
      position: { gameTurn: 2, operationStage: 1, positionId: 'p', activeSide: 'commonwealth' },
      deadline: 12345,
      worldAvailable: true,
      ownElements: [
        { elementId: 'own', parentFormationId: 'f', currentLocationId: 'L', displayLabel: 'Own' },
      ],
      visibleLocations: [{ locationId: 'L', label: 'Location' }],
      visibleEdges: [],
      apparentContacts: [
        {
          handle: 'report',
          apparentLocationId: 'L',
          identification: 'presence',
          isCurrent: true,
          representationId: 'private',
          strength: 42,
        },
      ],
    });
    const observation = await pending;
    expect(observation.apparentContacts).toEqual([
      { handle: 'report', apparentLocationId: 'L', identification: 'presence', isCurrent: true },
    ]);
    expect(observation).toMatchObject({
      position: { gameTurn: 2 },
      deadline: 12345,
      worldAvailable: true,
      ownElements: [{ elementId: 'own', currentLocationId: 'L' }],
    });
  });

  it('rejects an observation for another seat', async () => {
    const pending = client.queryObservation(credential);
    http.expectOne('/api/v2/campaigns/c1/observation').flush({
      contractVersion: 2,
      campaignId: 'c1',
      audience: 'commonwealth',
      observationRevision: 'a'.repeat(64),
      position: null,
      deadline: null,
      worldAvailable: false,
      ownElements: [],
      visibleLocations: [],
    });
    await expect(pending).rejects.toBeInstanceOf(CampaignV2Error);
  });

  it('rejects an unavailable world populated with element data', async () => {
    const pending = client.queryObservation(credential);
    http.expectOne('/api/v2/campaigns/c1/observation').flush({
      contractVersion: 2,
      campaignId: 'c1',
      audience: 'axis',
      observationRevision: 'a'.repeat(64),
      position: null,
      deadline: null,
      worldAvailable: false,
      ownElements: [{ elementId: 'wrong', displayLabel: 'wrong', currentLocationId: 'x' }],
      visibleLocations: [],
    });
    await expect(pending).rejects.toBeInstanceOf(CampaignV2Error);
  });

  it('discovers only the credential owner’s advertised openings', async () => {
    const pending = client.discoverOpenings(credential);
    const req = http.expectOne('/api/v2/campaigns/c1/openings/open');
    expect(req.request.body).toEqual({ contractVersion: 2, credential });
    const entry = {
      openingStage: 'example',
      actionStage: 'example-submit',
      actingElementIds: ['element-1'],
      ruleNotImplemented: false,
    };
    req.flush({
      contractVersion: 2,
      campaignId: 'c1',
      audience: credential.audience,
      open: [entry],
    });
    expect(await pending).toEqual([entry]);
  });

  it('rejects discovery for another audience', async () => {
    const pending = client.discoverOpenings(credential);
    http.expectOne('/api/v2/campaigns/c1/openings/open').flush({
      contractVersion: 2,
      campaignId: 'c1',
      audience: 'commonwealth',
      open: [],
    });
    await expect(pending).rejects.toBeInstanceOf(CampaignV2Error);
  });

  it('queries an opening with the v2 envelope', async () => {
    const pending = client.queryOpening(credential, 'initiative-order', 'initiative-order');
    const req = http.expectOne('/api/v2/campaigns/c1/openings');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      contractVersion: 2,
      credential,
      stage: 'initiative-order',
      actingElementId: 'initiative-order',
    });
    req.flush(openingBody);
    const view = await pending;
    expect(view.visibleCut).toEqual({ choices: ['act-first', 'act-last'] });
  });

  it('refuses an opening served for the other side', async () => {
    const pending = client.queryOpening(credential, 'initiative-order', 'initiative-order');
    http
      .expectOne('/api/v2/campaigns/c1/openings')
      .flush({ ...openingBody, audience: 'commonwealth' });
    await expect(pending).rejects.toBeInstanceOf(CampaignV2Error);
  });

  it('submits a choice and verifies the receipt', async () => {
    const pending = client.submitAction(credential, opening, 'r2', 'initiative-order');
    const req = http.expectOne('/api/v2/campaigns/c1/actions');
    expect(req.request.body).toMatchObject({
      openingRevision: 4,
      publicActionRef: 'r2',
      stage: 'initiative-order',
    });
    req.flush({ contractVersion: 2, accepted: true, openingRevision: 4, publicActionRef: 'r2' });
    expect(await pending).toEqual({ kind: 'accepted', openingRevision: 4, publicActionRef: 'r2' });
  });

  it('turns a 409 into a rejected outcome, not an exception', async () => {
    const pending = client.submitAction(credential, opening, 'r1');
    http
      .expectOne('/api/v2/campaigns/c1/actions')
      .flush(
        { contractVersion: 2, code: 'rule-not-implemented', requestId: 'rq' },
        { status: 409, statusText: 'Conflict' },
      );
    expect(await pending).toEqual({
      kind: 'rejected',
      code: 'rule-not-implemented',
      requestId: 'rq',
    });
  });

  it('never sends a ref outside the opening or for another seat', async () => {
    await expect(client.submitAction(credential, opening, 'forged')).rejects.toBeInstanceOf(
      CampaignV2Error,
    );
    await expect(
      client.submitAction({ ...credential, audience: 'commonwealth' }, opening, 'r1'),
    ).rejects.toBeInstanceOf(CampaignV2Error);
  });

  it('keeps the credential out of error messages', async () => {
    const pending = client.queryOpening(credential, 'initiative-order', 'initiative-order');
    http
      .expectOne('/api/v2/campaigns/c1/openings')
      .flush(
        { contractVersion: 2, code: 'unauthorized' },
        { status: 401, statusText: 'Unauthorized' },
      );
    const error = (await pending.catch((e: unknown) => e)) as CampaignV2Error;
    expect(error).toBeInstanceOf(CampaignV2Error);
    expect(error.status).toBe(401);
    expect(JSON.stringify([error.message, error.code, error.requestId])).not.toContain(
      credential.secret,
    );
  });

  it('sends the operator secret only on the grant call', async () => {
    const pending = client.issueGrant('OP', 'c1', 'axis');
    const req = http.expectOne('/api/v2/campaigns/c1/grants/axis');
    expect(req.request.headers.get('X-Sandtable-Operator')).toBe('OP');
    req.flush({ contractVersion: 2, grant: credential });
    const grant = await pending;
    const redeem = client.redeemSeat(grant);
    const seat = http.expectOne('/api/v2/campaigns/c1/seats');
    expect(seat.request.headers.has('X-Sandtable-Operator')).toBe(false);
    seat.flush({ contractVersion: 2, credential });
    expect((await redeem).audience).toBe('axis');
  });

  it('rejects a seat redemption that changes identity', async () => {
    const redeem = client.redeemSeat(credential);
    http.expectOne('/api/v2/campaigns/c1/seats').flush({
      contractVersion: 2,
      credential: { ...credential, audience: 'commonwealth' },
    });
    await expect(redeem).rejects.toBeInstanceOf(CampaignV2Error);
  });

  it('lists opening kinds', async () => {
    const pending = client.openingKinds();
    http
      .expectOne('/api/v2/campaigns/opening-kinds')
      .flush({ contractVersion: 2, kinds: ['Movement'] });
    expect((await pending).kinds).toEqual(['Movement']);
  });
});
