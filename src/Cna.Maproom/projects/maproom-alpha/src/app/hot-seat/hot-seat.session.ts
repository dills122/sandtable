import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { CampaignV2Client } from '../v2/campaign-v2.client';
import { STAGE_CATALOG } from '../v2/stage-catalog';
import {
  LAYOUT_PROVIDER,
  LayoutResponse,
  projectLayout,
  validateLayout,
  validateScenario,
} from './layout-provider';
import { forcedStep, postCombatPhases } from './forced-step';
import { humanize } from '../v2/opening-model';
import {
  ActionOutcome,
  Audience,
  CampaignV2Error,
  DiscoveredOpening,
  ObservationView,
  OpeningView,
  SeatCredential,
} from '../v2/types';

export type HotSeatPhase = 'setup' | 'locating' | 'handoff' | 'seat' | 'result';

export interface FoundOpening {
  readonly entry: { title: string; actionStage: string };
  readonly opening: OpeningView;
}

const OTHER: Record<Audience, Audience> = { axis: 'commonwealth', commonwealth: 'axis' };
export const seatLabel = (seat: Audience): string => (seat === 'axis' ? 'Axis' : 'Commonwealth');

const advertised = (entries: readonly DiscoveredOpening[]): boolean =>
  entries.some((entry) => entry.ruleNotImplemented || entry.actingElementIds.length > 0);

/**
 * Hot-seat state for two players sharing one browser. The invariant: at most one seat's decision
 * data exists in memory or in the DOM at a time, and it is destroyed before the hand-off screen
 * renders. Nothing here is written to storage, cookies or the URL.
 *
 * - Both credentials live in a true private field (`#seats`), never exposed to templates.
 * - Every asynchronous result is tagged with a generation; a reply that lands after a hand-off
 *   (or reset) belongs to the previous seat and is discarded unseen.
 * - Poll only read-only discovery. Fetch advertised opening details for a confirmed seat only.
 */
@Injectable()
export class HotSeatSession {
  private readonly client = inject(CampaignV2Client);
  private readonly layoutProvider = inject(LAYOUT_PROVIDER);
  readonly scenario = signal<LayoutResponse | null>(null);
  readonly map = computed(() => {
    const scenario = this.scenario();
    const observation = this.observation();
    if (!scenario || !observation) return null;
    const layout = projectLayout(scenario.layout, observation, scenario.tally);
    return layout.hexes.length ? layout : null;
  });
  #seats: Partial<Record<Audience, SeatCredential>> = {};
  #generation = 0;
  #poll?: ReturnType<typeof setTimeout>;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.reset());
  }

  readonly phase = signal<HotSeatPhase>('setup');
  /** The seat the device is handed to (handoff phase) or the seat in front of the screen (seat phase). */
  readonly seat = signal<Audience | null>(null);
  readonly openings = signal<readonly FoundOpening[]>([]);
  readonly observation = signal<ObservationView | null>(null);
  readonly terminal = signal<ObservationView['terminal']>(undefined);
  readonly observationError = signal('');
  /** Action receipt survives automatic rediscovery, not handoff or a new manual lookup. */
  readonly receipt = signal<ActionOutcome | null>(null);
  readonly advanceNotes = signal<readonly string[]>([]);
  private readonly singleAdvertised = signal(false);
  private readonly forced = computed(() => {
    const [found] = this.openings();
    if (
      !this.singleAdvertised() ||
      this.openings().length !== 1 ||
      this.unsupported().length ||
      found.entry.actionStage !== found.opening.stage
    )
      return null;
    const step = forcedStep(found.opening, this.observation());
    return step ? { ...step, found } : null;
  });
  readonly canReviewPhase = computed(() => this.forced()?.passIndex === 0);
  readonly unsupported = signal<readonly string[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  /** True once the active seat has had its decisions looked up at least once. */
  readonly searched = signal(false);
  readonly otherSeat = computed(() => {
    const seat = this.seat();
    return seat ? OTHER[seat] : null;
  });
  readonly configured = computed(() => this.phase() !== 'setup');
  readonly seatExpiresAt = computed(() => this.credential()?.expiresUnixMs ?? null);

  /** Replaces any prior session. Both credentials must match one campaign and their seats. */
  configure(axis: SeatCredential, commonwealth: SeatCredential): Promise<void> {
    if (
      axis.audience !== 'axis' ||
      commonwealth.audience !== 'commonwealth' ||
      axis.campaignId !== commonwealth.campaignId
    )
      throw new CampaignV2Error(
        'Seat credentials must be one Axis and one Commonwealth seat for the same campaign.',
      );
    this.wipe();
    this.#seats = { axis, commonwealth };
    this.phase.set('locating');
    return this.findDecisions();
  }

  campaignId(): string | null {
    return this.#seats.axis?.campaignId ?? null;
  }

  /** Destroys everything the active seat could see, then shows the neutral hand-off screen. */
  handoffTo(seat: Audience): void {
    this.wipe();
    this.seat.set(seat);
    this.phase.set('handoff');
  }

  /** The player confirms possession before any of their private opening details are fetched. */
  async reveal(): Promise<void> {
    if (this.phase() !== 'handoff') return;
    this.phase.set('seat');
    await this.findDecisions();
  }

  /** Ends the session and forgets both credentials. */
  reset(): void {
    this.wipe();
    this.#seats = {};
    this.phase.set('setup');
  }

  private wipe(): void {
    clearTimeout(this.#poll);
    this.#generation++;
    this.terminal.set(undefined);
    this.singleAdvertised.set(false);
    this.advanceNotes.set([]);
    this.openings.set([]);
    this.observation.set(null);
    this.scenario.set(null);
    this.observationError.set('');
    this.receipt.set(null);
    this.error.set('');
    this.busy.set(false);
    this.searched.set(false);
    this.unsupported.set([]);
    this.seat.set(null);
  }

  private credential(): SeatCredential | null {
    const seat = this.seat();
    return this.phase() === 'seat' && seat ? (this.#seats[seat] ?? null) : null;
  }

  /** Read-only discovery identifies the active seat's candidates; only those openings are fetched. */
  findDecisions(): Promise<void> {
    return this.advance('refresh');
  }

  private async advance(reason: 'refresh' | 'poll' | 'accepted'): Promise<void> {
    if (this.busy()) return;
    const generation = this.#generation;
    await this.scan(reason);
    const visited = new Set<string>();
    const first = this.forced();
    while (generation === this.#generation && first) {
      const step = this.forced();
      if (
        !step ||
        step.passIndex >= 0 ||
        step.turn !== first.turn ||
        step.stage !== first.stage ||
        step.player !== first.player ||
        visited.has(step.phase)
      )
        return;
      visited.add(step.phase);
      if (
        !(await this.submit(step.found, step.found.opening.publicActionRefs[0])) ||
        generation !== this.#generation
      )
        return;
      this.advanceNotes.update((notes) => [...notes, step.found.entry.title]);
      await this.scan('accepted');
    }
  }

  async endPhase(): Promise<void> {
    const first = this.forced();
    if (this.busy() || !first || first.passIndex !== 0) return;
    const generation = this.#generation;
    for (let index = 0; index < postCombatPhases.length; index++) {
      const step = this.forced();
      if (
        !step ||
        step.passIndex !== index ||
        step.turn !== first.turn ||
        step.stage !== first.stage ||
        step.player !== first.player ||
        generation !== this.#generation
      )
        return;
      if (
        !(await this.submit(step.found, step.found.opening.publicActionRefs[0])) ||
        generation !== this.#generation
      )
        return;
      this.advanceNotes.update((notes) => [...notes, postCombatPhases[index]]);
      await this.scan('accepted');
    }
  }

  private async scan(reason: 'refresh' | 'poll' | 'accepted'): Promise<void> {
    const locating = this.phase() === 'locating';
    const credential = locating ? this.#seats.axis : this.credential();
    if (!credential || this.busy()) return;
    const generation = this.#generation;
    clearTimeout(this.#poll);
    this.busy.set(true);
    this.error.set('');
    if (reason === 'refresh') this.receipt.set(null);
    if (reason !== 'poll') {
      this.openings.set([]);
      this.searched.set(false);
      this.unsupported.set([]);
    }
    const found: FoundOpening[] = [];
    const unsupported: string[] = [];
    try {
      const discovered = await this.client.discoverOpenings(credential);
      if (generation !== this.#generation) return;
      if (!advertised(discovered)) {
        const other = OTHER[credential.audience];
        const otherCredential = this.#seats[other]!;
        // Only the availability bit crosses the seat boundary.
        let otherHasOpening: boolean;
        try {
          otherHasOpening = advertised(await this.client.discoverOpenings(otherCredential));
        } catch {
          // The other credential's error details are private to that player.
          throw new CampaignV2Error(
            'Could not check the other seat. Retry discovery or end the session to renew credentials.',
          );
        }
        if (generation !== this.#generation) return;
        if (otherHasOpening) {
          this.handoffTo(other);
          return;
        }
      }
      if (locating) {
        this.handoffTo(credential.audience);
        return;
      }
      for (const candidate of discovered) {
        const title =
          STAGE_CATALOG.find((e) => e.openingStage === candidate.openingStage)?.title ??
          humanize(candidate.openingStage);
        if (candidate.ruleNotImplemented) {
          unsupported.push(title);
          continue;
        }
        for (const element of candidate.actingElementIds) {
          try {
            const opening = await this.client.queryOpening(
              credential,
              candidate.openingStage,
              element,
            );
            if (generation !== this.#generation) return;
            if (
              opening.audience !== credential.audience ||
              opening.campaignId !== credential.campaignId ||
              opening.actingElementId !== element
            )
              continue;
            found.push({ entry: { title, actionStage: candidate.actionStage }, opening });
          } catch (cause) {
            if (generation !== this.#generation) return;
            if (
              cause instanceof CampaignV2Error &&
              cause.status === 409 &&
              cause.code === 'unavailable'
            )
              continue;
            if (cause instanceof CampaignV2Error && cause.code === 'rule-not-implemented') {
              unsupported.push(title);
              continue;
            }
            throw cause;
          }
        }
      }
      if (reason !== 'poll' || found.length || unsupported.length)
        await this.refreshObservation(credential, generation);
      if (generation !== this.#generation) return;
      this.singleAdvertised.set(
        discovered.length === 1 &&
          discovered[0].actingElementIds.length === 1 &&
          !discovered[0].ruleNotImplemented,
      );
      this.openings.set(found);
      this.unsupported.set([...new Set(unsupported)]);
      this.searched.set(true);
      if (!found.length && !unsupported.length) {
        this.#poll = setTimeout(() => void this.advance('poll'), 3000);
      }
    } catch (cause) {
      if (generation !== this.#generation) return;
      this.openings.set([]);
      this.searched.set(false);
      this.recordError(cause);
    } finally {
      if (generation === this.#generation) this.busy.set(false);
    }
  }

  /** Submits one choice for the active seat. Reply for a prior seat is discarded. */
  async choose(found: FoundOpening, publicActionRef: string): Promise<void> {
    const generation = this.#generation;
    if (this.busy()) return;
    this.advanceNotes.set([]);
    if ((await this.submit(found, publicActionRef)) && generation === this.#generation)
      await this.advance('accepted');
  }

  private async submit(found: FoundOpening, publicActionRef: string): Promise<boolean> {
    const credential = this.credential();
    if (
      !credential ||
      this.busy() ||
      found.opening.audience !== credential.audience ||
      found.opening.campaignId !== credential.campaignId ||
      !this.openings().includes(found) ||
      !found.opening.publicActionRefs.includes(publicActionRef)
    )
      return false;
    const generation = this.#generation;
    this.busy.set(true);
    this.error.set('');
    this.receipt.set(null);
    let accepted = false;
    try {
      const result = await this.client.submitAction(
        credential,
        found.opening,
        publicActionRef,
        found.entry.actionStage,
      );
      if (generation !== this.#generation) return false;
      this.receipt.set(result);
      accepted = result.kind === 'accepted';
      this.openings.set([]);
      this.searched.set(false);
    } catch (cause) {
      if (generation !== this.#generation) return false;
      this.openings.set([]);
      this.searched.set(false);
      this.recordError(cause);
    } finally {
      if (generation === this.#generation) this.busy.set(false);
    }
    return accepted;
  }

  private async refreshObservation(credential: SeatCredential, generation: number): Promise<void> {
    if (generation !== this.#generation) return;
    this.observation.set(null);
    this.scenario.set(null);
    this.observationError.set('');
    try {
      const observation = await this.client.queryObservation(credential);
      if (
        generation !== this.#generation ||
        observation.campaignId !== credential.campaignId ||
        observation.audience !== credential.audience
      )
        return;
      if (observation.terminal) {
        // Invalidate this scan and discard both credentials before showing the shared result.
        this.wipe();
        this.#seats = {};
        this.terminal.set(observation.terminal);
        this.phase.set('result');
        return;
      }
      this.observation.set(observation);
      if (observation.scenario) {
        this.scenario.set(observation.scenario);
        return;
      }
      try {
        const response = await this.layoutProvider.load(observation, credential);
        if (generation !== this.#generation || this.observation() !== observation) return;
        const layout = validateLayout(response?.layout, observation);
        if (layout && response)
          this.scenario.set({ layout, ...validateScenario(response, observation) });
      } catch {
        /* Optional provider failure must not hide current observation. */
      }
    } catch (cause) {
      if (generation !== this.#generation) return;
      if (cause instanceof CampaignV2Error && cause.status === 401) throw cause;
      this.observationError.set(
        'Current observation unavailable; showing opening-specific facts where available.',
      );
    }
  }
  private recordError(cause: unknown): void {
    if (cause instanceof CampaignV2Error && cause.status === 401) {
      this.advanceNotes.set([]);
      this.openings.set([]);
      this.observation.set(null);
      this.scenario.set(null);
      this.observationError.set('');
      this.receipt.set(null);
      this.unsupported.set([]);
      this.error.set(
        'Host rejected the seat credential (401). End session and re-issue credentials using the operator setup form.',
      );
    } else {
      this.error.set(
        cause instanceof CampaignV2Error ? cause.message : 'Could not reach the host.',
      );
    }
  }
}
