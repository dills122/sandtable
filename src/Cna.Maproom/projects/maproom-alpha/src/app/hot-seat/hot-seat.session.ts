import { Injectable, computed, inject, signal } from '@angular/core';
import { CampaignV2Client } from '../v2/campaign-v2.client';
import { STAGE_CATALOG } from '../v2/stage-catalog';
import {
  LAYOUT_PROVIDER,
  LayoutResponse,
  projectLayout,
  validateLayout,
  validateScenario,
} from './layout-provider';
import { humanize } from '../v2/opening-model';
import {
  ActionOutcome,
  Audience,
  CampaignV2Error,
  ObservationView,
  OpeningView,
  SeatCredential,
} from '../v2/types';

export type HotSeatPhase = 'setup' | 'handoff' | 'seat';

export interface FoundOpening {
  readonly entry: { title: string; actionStage: string };
  readonly opening: OpeningView;
}

const OTHER: Record<Audience, Audience> = { axis: 'commonwealth', commonwealth: 'axis' };
export const seatLabel = (seat: Audience): string => (seat === 'axis' ? 'Axis' : 'Commonwealth');

/**
 * Hot-seat state for two players sharing one browser. The invariant: at most one seat's decision
 * data exists in memory or in the DOM at a time, and it is destroyed before the hand-off screen
 * renders. Nothing here is written to storage, cookies or the URL.
 *
 * - Both credentials live in a true private field (`#seats`), never exposed to templates.
 * - Every asynchronous result is tagged with a generation; a reply that lands after a hand-off
 *   (or reset) belongs to the previous seat and is discarded unseen.
 * - Opening queries are not read-only on the Host (they upsert opening refs and may commit a
 *   timeout), so decisions are only fetched on an explicit player action, never on a timer.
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

  readonly phase = signal<HotSeatPhase>('setup');
  /** The seat the device is handed to (handoff phase) or the seat in front of the screen (seat phase). */
  readonly seat = signal<Audience | null>(null);
  readonly openings = signal<readonly FoundOpening[]>([]);
  readonly observation = signal<ObservationView | null>(null);
  readonly observationError = signal('');
  readonly outcome = signal<{ opening: OpeningView; result: ActionOutcome } | null>(null);
  /** Action receipt survives automatic rediscovery, not handoff or a new manual lookup. */
  readonly mapReceipt = signal<ActionOutcome | null>(null);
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
  configure(axis: SeatCredential, commonwealth: SeatCredential): void {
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
    this.handoffTo('axis');
  }

  campaignId(): string | null {
    return this.#seats.axis?.campaignId ?? null;
  }

  /** Destroys everything the active seat could see, then shows the neutral hand-off screen. */
  handoffTo(seat: Audience): void {
    this.#generation++;
    this.openings.set([]);
    this.observation.set(null);
    this.scenario.set(null);
    this.observationError.set('');
    this.outcome.set(null);
    this.mapReceipt.set(null);
    this.error.set('');
    this.busy.set(false);
    this.searched.set(false);
    this.unsupported.set([]);
    this.seat.set(seat);
    this.phase.set('handoff');
  }

  /** The seat holder confirms they are at the screen. Shows nothing until they ask for decisions. */
  reveal(): void {
    if (this.phase() !== 'handoff') return;
    this.phase.set('seat');
  }

  /** Ends the session and forgets both credentials. */
  reset(): void {
    this.wipe();
    this.#seats = {};
    this.phase.set('setup');
  }

  private wipe(): void {
    this.#generation++;
    this.openings.set([]);
    this.observation.set(null);
    this.scenario.set(null);
    this.observationError.set('');
    this.outcome.set(null);
    this.mapReceipt.set(null);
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
  async findDecisions(preserveMapReceipt = false): Promise<void> {
    const credential = this.credential();
    if (!credential || this.busy()) return;
    const generation = this.#generation;
    this.busy.set(true);
    this.error.set('');
    this.outcome.set(null);
    if (!preserveMapReceipt) this.mapReceipt.set(null);
    this.openings.set([]);
    this.observation.set(null);
    this.scenario.set(null);
    this.observationError.set('');
    this.unsupported.set([]);
    this.searched.set(false);
    const found: FoundOpening[] = [];
    const unsupported: string[] = [];
    try {
      const discovered = await this.client.discoverOpenings(credential);
      if (generation !== this.#generation) return;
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
      await this.refreshObservation(credential, generation);
      if (generation !== this.#generation) return;
      this.openings.set(found);
      this.unsupported.set([...new Set(unsupported)]);
      this.searched.set(true);
    } catch (cause) {
      if (generation !== this.#generation) return;
      this.recordError(cause);
    } finally {
      if (generation === this.#generation) this.busy.set(false);
    }
  }

  /** Submits one choice for the active seat. Reply for a prior seat is discarded. */
  async choose(found: FoundOpening, publicActionRef: string, rediscover = false): Promise<void> {
    const credential = this.credential();
    if (
      !credential ||
      this.busy() ||
      found.opening.audience !== credential.audience ||
      found.opening.campaignId !== credential.campaignId ||
      !this.openings().includes(found) ||
      !found.opening.publicActionRefs.includes(publicActionRef)
    )
      return;
    const generation = this.#generation;
    this.busy.set(true);
    this.error.set('');
    const refreshOpenings = rediscover || this.map() !== null;
    this.mapReceipt.set(null);
    let accepted = false;
    try {
      const result = await this.client.submitAction(
        credential,
        found.opening,
        publicActionRef,
        found.entry.actionStage,
      );
      if (generation !== this.#generation) return;
      if (refreshOpenings) this.mapReceipt.set(result);
      else this.outcome.set({ opening: found.opening, result });
      if (result.kind === 'accepted') {
        accepted = true;
        if (!refreshOpenings) await this.refreshObservation(credential, generation);
      }
    } catch (cause) {
      if (generation !== this.#generation) return;
      this.recordError(cause);
    } finally {
      if (generation === this.#generation) this.busy.set(false);
    }
    if (refreshOpenings && generation === this.#generation) {
      if (accepted) await this.findDecisions(true);
      else {
        this.openings.set([]);
        this.searched.set(false);
        if (!this.mapReceipt())
          this.error.set(this.error() || 'Choice unavailable. Find your decisions again.');
      }
    }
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
      this.observation.set(observation);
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
      this.openings.set([]);
      this.observation.set(null);
      this.scenario.set(null);
      this.observationError.set('');
      this.outcome.set(null);
      this.mapReceipt.set(null);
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
