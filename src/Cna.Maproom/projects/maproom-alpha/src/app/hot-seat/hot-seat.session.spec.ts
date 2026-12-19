import { FixtureLayoutProvider } from './fixture-layout-provider';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { CampaignV2Client } from '../v2/campaign-v2.client';
import {
  ActionOutcome,
  CampaignV2Error,
  ObservationView,
  OpeningView,
  SeatCredential,
} from '../v2/types';
import { LAYOUT_PROVIDER, LayoutProvider } from './layout-provider';
import { postCombatPhases } from './forced-step';
import { HotSeatSession } from './hot-seat.session';

const cred = (audience: 'axis' | 'commonwealth'): SeatCredential => ({
  campaignId: 'c1',
  audience,
  epoch: 1,
  secret: `SECRET-${audience}`,
  expiresUnixMs: 1,
});
const opening = (audience: 'axis' | 'commonwealth', stage: string, label: string): OpeningView => ({
  campaignId: 'c1',
  audience,
  stage,
  actingElementId: stage,
  revision: 1,
  visibleCut: { choices: [label] },
  publicActionRefs: [`ref-${audience}-${stage}`],
});

class FakeClient {
  queries: { audience: string; stage: string }[] = [];
  positionId = 'mock-position';
  gate: Promise<void> | undefined;
  open: Record<string, OpeningView> = {};
  submitted: string[] = [];
  discoveries: string[] = [];
  observations: string[] = [];
  observationGate: Promise<void> | undefined;
  async queryObservation(c: SeatCredential): Promise<ObservationView> {
    this.observations.push(c.audience);
    await this.observationGate;
    return {
      campaignId: c.campaignId,
      audience: c.audience,
      observationRevision: 'a'.repeat(64),
      position: {
        gameTurn: 1,
        operationStage: 1,
        positionId: this.positionId,
        activeSide: c.audience,
      },
      worldAvailable: false,
      deadline: null,
      ownElements: [],
      visibleLocations: [],
    };
  }

  async discoverOpenings(c: SeatCredential) {
    this.discoveries.push(c.audience);
    await this.gate;
    return Object.values(this.open)
      .filter((o) => o.audience === c.audience)
      .map((o) => ({
        openingStage: o.stage,
        actionStage: o.stage,
        actingElementIds: [o.actingElementId],
        ruleNotImplemented: false,
      }));
  }
  async queryOpening(c: SeatCredential, stage: string): Promise<OpeningView> {
    this.queries.push({ audience: c.audience, stage });
    await this.gate;
    const hit = this.open[`${c.audience}:${stage}`];
    if (!hit) throw new CampaignV2Error('no', 409, 'unavailable');
    return hit;
  }
  async submitAction(c: SeatCredential, o: OpeningView, ref: string): Promise<ActionOutcome> {
    await this.gate;
    this.submitted.push(`${c.audience}:${ref}`);
    return { kind: 'accepted' as const, openingRevision: o.revision, publicActionRef: ref };
  }
}

describe('HotSeatSession', () => {
  let session: HotSeatSession;
  let client: FakeClient;
  let provider: LayoutProvider;
  beforeEach(() => {
    client = new FakeClient();
    provider = { load: async () => null };
    TestBed.configureTestingModule({
      providers: [
        HotSeatSession,
        { provide: CampaignV2Client, useValue: client },
        { provide: LAYOUT_PROVIDER, useValue: provider },
      ],
    });
    session = TestBed.inject(HotSeatSession);
  });

  afterEach(() => {
    session.reset();
    vi.useRealTimers();
  });

  function offer(stage: string, phase: string, choice: string | string[], revision = 1) {
    const positionId = 'land.position.operation-1.first-player.' + phase;
    const ownerOpening = {
      ...opening('axis', stage, 'unused'),
      visibleCut: {
        campaignId: 'c1',
        positionId,
        ...(typeof choice === 'string' ? { choice } : { choices: choice }),
      },
      revision,
      publicActionRefs: (Array.isArray(choice) ? choice : [choice]).map(
        (_, i) => 'offered-' + revision + '-' + i,
      ),
    };
    client.positionId = positionId;
    client.open = { ['axis:' + stage]: ownerOpening };
  }

  it('uses the sole second-player reserve completion and stops for the next choice', async () => {
    const positionId = 'land.position.operation-1.second-player.reserve-designation';
    client.positionId = positionId;
    client.open['axis:second-reserve'] = {
      ...opening('axis', 'second-reserve', 'unused'),
      actingElementId: 'land.second-reserve',
      visibleCut: {
        campaignId: 'c1',
        positionId,
        side: 'Axis',
        choices: [{ kind: 'complete', elementId: null }],
      },
    };
    const submit = vi.spyOn(client, 'submitAction').mockImplementation(async (_, current, ref) => {
      offer('combat-selection', 'attack', ['attack']);
      return { kind: 'accepted', openingRevision: current.revision, publicActionRef: ref };
    });
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(submit).toHaveBeenCalledTimes(1);
    expect(submit.mock.calls[0][2]).toBe('ref-axis-second-reserve');
    expect(session.advanceNotes()).toEqual(['Second reserve']);
    expect(session.openings()[0].opening.stage).toBe('combat-selection');
  });

  it('auto-submits only the advertised ref, then stops at Reaction', async () => {
    offer('cycle-control', 'movement-and-combat.reserve-release', ['Finish']);
    const submit = vi.spyOn(client, 'submitAction').mockImplementation(async (_, opening, ref) => {
      offer('reaction', 'movement-and-combat.reaction', ['decline']);
      return { kind: 'accepted', openingRevision: opening.revision, publicActionRef: ref };
    });
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(submit).toHaveBeenCalledTimes(1);
    expect(submit.mock.calls[0][2]).toBe('offered-1-0');
    expect(session.openings()[0].opening.stage).toBe('reaction');
    expect(session.advanceNotes()).toEqual(['Cycle control']);
    session.handoffTo('commonwealth');
    expect(session.advanceNotes()).toEqual([]);
  });

  it('keeps a singleton manual if another form is advertised but cannot be fetched', async () => {
    offer('truck-convoy-pass', 'truck-convoy-movement', 'pass');
    client.open['unavailable'] = opening('axis', 'combat-selection', 'attack');
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.openings()).toHaveLength(1);
    expect(client.submitted).toEqual([]);
  });

  it('requires review, then discovers each new pass and submits its own revision and reference', async () => {
    let index = 0;
    offer('post-combat-pass', postCombatPhases[index], 'finish-without-activity');
    const submit = vi.spyOn(client, 'submitAction').mockImplementation(async (_, opening, ref) => {
      expect(opening.revision).toBe(index + 1);
      expect(ref).toBe('offered-' + (index + 1) + '-0');
      index++;
      if (index < 4)
        offer('post-combat-pass', postCombatPhases[index], 'finish-without-activity', index + 1);
      else offer('combat-selection', 'attack', ['attack']);
      return { kind: 'accepted', openingRevision: opening.revision, publicActionRef: ref };
    });
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.canReviewPhase()).toBe(true);
    expect(submit).not.toHaveBeenCalled();
    await session.endPhase();
    expect(submit).toHaveBeenCalledTimes(4);
    expect(client.queries.map((q) => q.stage)).toEqual([
      ...Array(4).fill('post-combat-pass'),
      'combat-selection',
    ]);
  });

  it.each([
    'unexpected position',
    'multiple choices',
    'Reaction',
    'competing attack',
    'rejection',
    'new owner',
  ])('stops phase review on %s', async (interruption) => {
    offer('post-combat-pass', postCombatPhases[0], 'finish-without-activity');
    const submit = vi.spyOn(client, 'submitAction').mockImplementation(async (_, opening, ref) => {
      if (interruption === 'rejection')
        return { kind: 'rejected', code: 'unavailable', requestId: undefined };
      offer(
        'post-combat-pass',
        postCombatPhases[interruption === 'unexpected position' ? 2 : 1],
        interruption === 'multiple choices' ? ['pass', 'act'] : 'finish-without-activity',
        2,
      );
      if (interruption === 'Reaction') offer('reaction', 'reaction', ['decline']);
      if (interruption === 'competing attack')
        client.open['axis:combat-selection'] = { ...opening, stage: 'combat-selection' };
      if (interruption === 'new owner')
        client.open = { 'commonwealth:post-combat-pass': { ...opening, audience: 'commonwealth' } };
      return { kind: 'accepted', openingRevision: opening.revision, publicActionRef: ref };
    });
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    await session.endPhase();
    expect(submit).toHaveBeenCalledTimes(1);
    if (interruption === 'new owner') expect(session.phase()).toBe('handoff');
    if (interruption === 'rejection') {
      expect(session.receipt()?.kind).toBe('rejected');
      expect(session.openings()).toEqual([]);
    }
  });

  it('finds Commonwealth first without loading either private view before confirmation', async () => {
    client.open['commonwealth:reserve'] = opening('commonwealth', 'reserve', 'private');
    await session.configure(cred('axis'), cred('commonwealth'));
    expect(session.phase()).toBe('handoff');
    expect(session.seat()).toBe('commonwealth');
    expect(client.queries).toEqual([]);
    expect(client.observations).toEqual([]);
    expect(session.openings()).toEqual([]);
  });

  it('stops automatic play and polling when the observation ends the game', async () => {
    vi.useFakeTimers();
    offer('truck-convoy-pass', 'truck-convoy-movement', 'pass');
    const terminal = { result: 'Axis win', axisWells: 2, commonwealthWells: 1, turn: 3 } as const;
    const read = client.queryObservation.bind(client);
    client.queryObservation = async (credential) => ({ ...(await read(credential)), terminal });
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.phase()).toBe('result');
    expect(session.terminal()).toEqual(terminal);
    expect(session.observation()).toBeNull();
    expect(session.seat()).toBeNull();
    expect(session.campaignId()).toBeNull();
    expect(session.openings()).toEqual([]);
    const calls = client.discoveries.length;
    await vi.advanceTimersByTimeAsync(30000);
    expect(client.discoveries).toHaveLength(calls);
    expect(client.submitted).toEqual([]);
    session.reset();
    expect(session.terminal()).toBeUndefined();
  });

  it('polls only discovery while waiting, then loads a new own opening and stops', async () => {
    vi.useFakeTimers();
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.searched()).toBe(true);
    client.discoveries.length = 0;
    await vi.advanceTimersByTimeAsync(2999);
    expect(client.discoveries).toEqual([]);
    await vi.advanceTimersByTimeAsync(1);
    expect(client.discoveries).toEqual(['axis', 'commonwealth']);
    expect(client.observations).toEqual(['axis']);
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'pick');
    await vi.advanceTimersByTimeAsync(3000);
    expect(session.openings()).toHaveLength(1);
    expect(client.submitted).toEqual([]);
    await vi.advanceTimersByTimeAsync(30000);
    expect(client.discoveries).toEqual(['axis', 'commonwealth', 'axis']);
  });

  it('clears the waiting view for an opposing opening and stops polling at the hand-off', async () => {
    vi.useFakeTimers();
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    client.open['commonwealth:reserve'] = opening('commonwealth', 'reserve', 'private');
    await vi.advanceTimersByTimeAsync(3000);
    expect(session.phase()).toBe('handoff');
    expect(session.observation()).toBeNull();
    expect(session.seat()).toBe('commonwealth');
    expect(client.queries).toEqual([]);
    const calls = client.discoveries.length;
    await vi.advanceTimersByTimeAsync(30000);
    expect(client.discoveries).toHaveLength(calls);
    await session.reveal();
    expect(session.openings()[0].opening.audience).toBe('commonwealth');
  });

  it('starts at a neutral hand-off to Axis and reveals nothing until confirmed', async () => {
    await session.configure(cred('axis'), cred('commonwealth'));
    expect(session.phase()).toBe('handoff');
    expect(session.seat()).toBe('axis');
    await session.findDecisions();
    expect(client.queries).toEqual([]);
    await session.reveal();
    expect(session.phase()).toBe('seat');
  });

  it('reads current observation even for empty discovery, and wipes it on hand-off', async () => {
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.observation()?.audience).toBe('axis');
    expect(client.observations).toEqual(['axis']);
    session.handoffTo('commonwealth');
    expect(session.observation()).toBeNull();
  });

  it('discards a late observation arriving after a hand-off', async () => {
    let release!: () => void;
    client.observationGate = new Promise<void>((resolve) => (release = resolve));
    await session.configure(cred('axis'), cred('commonwealth'));
    const pending = session.reveal();
    await vi.waitFor(() => expect(client.observations).toEqual(['axis']));
    session.handoffTo('commonwealth');
    release();
    await pending;
    expect(session.observation()).toBeNull();
  });

  it('discards a late layout response after handoff', async () => {
    let release!: () => void;
    const gate = new Promise<void>((resolve) => (release = resolve));
    let started!: () => void;
    const loading = new Promise<void>((resolve) => (started = resolve));
    const original = client.queryObservation.bind(client);
    client.queryObservation = async (credential) => ({
      ...(await original(credential)),
      worldAvailable: true,
      visibleLocations: [{ locationId: 'c01-r01', label: 'Visible' }],
    });
    provider.load = async (observation) => {
      started();
      await gate;
      const response = await new FixtureLayoutProvider().load({
        ...observation,
        campaignId: 'campaign-wells-fixture',
      });
      return response
        ? { ...response, layout: { ...response.layout, campaignId: observation.campaignId } }
        : null;
    };
    await session.configure(cred('axis'), cred('commonwealth'));
    const pending = session.reveal();
    await loading;
    session.handoffTo('commonwealth');
    release();
    await pending;
    expect(session.map()).toBeNull();
    expect(session.scenario()).toBeNull();
    expect(session.observation()).toBeNull();
  });

  it('refreshes observation after an accepted owner receipt', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'choice');
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    await session.choose(session.openings()[0], 'ref-axis-initiative-order');
    expect(client.observations).toEqual(['axis', 'axis']);
    expect(session.observation()?.audience).toBe('axis');
  });

  it('preserves map acceptance across rediscovery, then clears it on handoff or manual lookup', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'choice');
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    await session.choose(session.openings()[0], 'ref-axis-initiative-order');
    expect(session.receipt()?.kind).toBe('accepted');
    expect(client.discoveries).toEqual(['axis', 'axis', 'axis']);
    await session.findDecisions();
    expect(session.receipt()).toBeNull();
    await session.choose(session.openings()[0], 'ref-axis-initiative-order');
    session.handoffTo('commonwealth');
    expect(session.receipt()).toBeNull();
  });

  it('keeps opening-specific facts when the observation contract is unavailable', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'choice');
    client.queryObservation = async () => {
      throw new CampaignV2Error('bad observation');
    };
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.observation()).toBeNull();
    expect(session.openings()).toHaveLength(1);
    expect(session.observationError()).toContain('Current observation unavailable');
  });

  it('rejects mismatched credentials', () => {
    expect(() => session.configure(cred('commonwealth'), cred('axis'))).toThrow(CampaignV2Error);
    expect(() =>
      session.configure(cred('axis'), { ...cred('commonwealth'), campaignId: 'c2' }),
    ).toThrow(CampaignV2Error);
    expect(session.phase()).toBe('setup');
  });

  it('uses only advertised elements of the active seat', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'act-first');
    client.open['commonwealth:movement'] = opening('commonwealth', 'movement', 'choice');
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.openings().map((f) => f.opening.stage)).toEqual(['initiative-order']);
    expect(client.discoveries).toEqual(['axis', 'axis']);
    expect(client.queries).toEqual([{ audience: 'axis', stage: 'initiative-order' }]);
  });

  it('does not probe unsupported entries and clears their notice on hand-off', async () => {
    client.discoverOpenings = async () => [
      {
        openingStage: 'future-opening',
        actionStage: 'future-action',
        actingElementIds: [],
        ruleNotImplemented: true,
      },
    ];
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.unsupported()).toEqual(['Future opening']);
    expect(client.queries).toEqual([]);
    session.handoffTo('commonwealth');
    expect(session.unsupported()).toEqual([]);
  });

  it('uses the host action-stage mapping for an advertised element', async () => {
    const seatOpening = opening('axis', 'example', 'choice');
    client.discoverOpenings = async () => [
      {
        openingStage: 'example',
        actionStage: 'example-submit',
        actingElementIds: ['example'],
        ruleNotImplemented: false,
      },
    ];
    client.open['axis:example'] = seatOpening;
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    expect(session.openings()[0].entry.actionStage).toBe('example-submit');
  });

  it('destroys the prior seat decisions, outcome and error on hand-off', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'act-first');
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    await session.choose(session.openings()[0], 'ref-axis-initiative-order');
    expect(session.receipt()).not.toBeNull();
    session.handoffTo('commonwealth');
    expect(session.phase()).toBe('handoff');
    expect(session.openings()).toEqual([]);
    expect(session.receipt()).toBeNull();
    expect(session.error()).toBe('');
    expect(session.searched()).toBe(false);
    await session.reveal();
    expect(session.openings()).toEqual([]);
    expect(client.discoveries).toContain('commonwealth');
  });

  it('discards a lookup reply that lands after the hand-off', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'act-first');
    let release!: () => void;
    await session.configure(cred('axis'), cred('commonwealth'));
    client.gate = new Promise<void>((r) => (release = r));
    const pending = session.reveal();
    session.handoffTo('commonwealth');
    release();
    await pending;
    expect(session.openings()).toEqual([]);
    expect(session.searched()).toBe(false);
    expect(session.busy()).toBe(false);
  });

  it('discards a submit reply that lands after the hand-off', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'act-first');
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    let release!: () => void;
    client.gate = new Promise<void>((r) => (release = r));
    const pending = session.choose(session.openings()[0], 'ref-axis-initiative-order');
    session.handoffTo('commonwealth');
    release();
    await pending;
    expect(session.receipt()).toBeNull();
  });

  it('cannot act while on the hand-off screen, and never as the other seat', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'act-first');
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    const found = session.openings()[0];
    session.handoffTo('commonwealth');
    await session.choose(found, 'ref-axis-initiative-order');
    expect(client.submitted).toEqual([]);
  });

  it('stops discovery after Host rejection until manual retry', async () => {
    vi.useFakeTimers();
    client.open['axis:movement'] = opening('axis', 'movement', 'move');
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    client.submitAction = async () => ({
      kind: 'rejected',
      code: 'unavailable',
      requestId: undefined,
    });
    const found = session.openings()[0];
    await session.choose(found, found.opening.publicActionRefs[0]);
    expect(session.receipt()).toMatchObject({ kind: 'rejected', code: 'unavailable' });
    expect(session.openings()).toEqual([]);
    await vi.advanceTimersByTimeAsync(30000);
    expect(client.discoveries).toEqual(['axis', 'axis']);
    await session.findDecisions();
    expect(session.openings()).toHaveLength(1);
    expect(session.receipt()).toBeNull();
  });

  it('keeps credentials out of every public property and forgets them on reset', async () => {
    await session.configure(cred('axis'), cred('commonwealth'));
    expect(JSON.stringify(session)).not.toContain('SECRET');
    expect(Object.keys(session).join()).not.toMatch(/credential|secret/i);
    session.reset();
    expect(session.phase()).toBe('setup');
    expect(session.campaignId()).toBeNull();
    expect(session.seat()).toBeNull();
  });

  it('shows expiry only for the confirmed seat and clears state on unauthorized submission', async () => {
    client.open['axis:initiative-order'] = opening('axis', 'initiative-order', 'choice');
    await session.configure(cred('axis'), cred('commonwealth'));
    expect(session.seatExpiresAt()).toBeNull();
    await session.reveal();
    expect(session.seatExpiresAt()).toBe(1);
    client.submitAction = async () => {
      throw new CampaignV2Error('unauthorized', 401);
    };
    await session.choose(session.openings()[0], 'ref-axis-initiative-order');
    expect(session.openings()).toEqual([]);
    expect(session.receipt()).toBeNull();
    expect(session.error()).toContain('re-issue credentials');
    expect(session.observation()).toBeNull();
    session.handoffTo('commonwealth');
    expect(session.seatExpiresAt()).toBeNull();
  });

  it('keeps the opposite discovery failure private and stops polling', async () => {
    vi.useFakeTimers();
    await session.configure(cred('axis'), cred('commonwealth'));
    await session.reveal();
    client.discoverOpenings = async (credential) => {
      client.discoveries.push(credential.audience);
      if (credential.audience === 'commonwealth') throw new CampaignV2Error('private detail');
      return [];
    };
    await vi.advanceTimersByTimeAsync(3000);
    expect(session.error()).toContain('Could not check the other seat');
    expect(session.error()).not.toContain('private detail');
    const calls = client.discoveries.length;
    await vi.advanceTimersByTimeAsync(30000);
    expect(client.discoveries).toHaveLength(calls);
  });

  it('turns a host failure into a short audience-safe error', async () => {
    await session.configure(cred('axis'), cred('commonwealth'));
    client.discoverOpenings = async () => {
      throw new CampaignV2Error(
        'Host rejected the request (401 unauthorized).',
        401,
        'unauthorized',
      );
    };
    await session.reveal();
    expect(session.error()).toContain('401');
    expect(session.error()).not.toContain('SECRET');
  });
});
