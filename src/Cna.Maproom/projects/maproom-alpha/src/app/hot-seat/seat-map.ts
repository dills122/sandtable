import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  input,
  output,
  signal,
} from '@angular/core';
import { AllowedDestination, HexLayout } from '../hex-map/hex-layout';
import { HexMap } from '../hex-map/hex-map';
import { describeOpening, mapMovementChoices } from '../v2/opening-model';
import { Audience } from '../v2/types';
import { FoundOpening } from './hot-seat.session';

interface Intent {
  readonly found: FoundOpening;
  readonly ref: string;
  readonly label: string;
  readonly details: readonly string[];
  readonly hexId?: string;
  readonly cost?: string;
}

@Component({
  selector: 'mr-seat-map',
  imports: [HexMap],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section aria-label="Seat map">
      <h2>Map</h2>
      <mr-hex-map
        [layout]="layout()"
        [ownSide]="audience()"
        [selectedUnitId]="selected()"
        [allowedDestinations]="destinations()"
        (unitSelected)="select($event)"
        (destinationChosen)="reviewDestination($event)"
      />
      @if (completion(); as intent) {
        <button
          type="button"
          [disabled]="busy()"
          (click)="review.set([intent]); pending.set(intent)"
        >
          End my moves
        </button>
      }
      @if (review().length) {
        <section aria-label="Review choice" class="review">
          <h3>Review before submitting</h3>
          @for (intent of review(); track intent.ref) {
            <div>
              <p>{{ intent.label }}</p>
              @if (intent.cost) {
                <p>Cost: {{ intent.cost }} CP</p>
              }
              <ul>
                @for (detail of intent.details; track $index) {
                  <li>{{ detail }}</li>
                }
              </ul>
              @if (review().length > 1) {
                <button type="button" [disabled]="busy()" (click)="pending.set(intent)">
                  Choose alternative {{ $index + 1 }}
                </button>
              }
            </div>
          }
          @if (pending(); as intent) {
            <p role="status">Selected choice: {{ intent.label }}</p>
          }
          <button type="button" [disabled]="busy() || !pending()" (click)="confirm()">
            Confirm choice
          </button>
          <button type="button" (click)="cancel()">Cancel review</button>
        </section>
      }
    </section>
  `,
  styles: [
    `
      .review {
        border: 1px solid var(--color-rule-strong);
        padding: var(--space-md);
        margin-top: var(--space-md);
      }
      button {
        margin: var(--space-xs);
      }
    `,
  ],
})
export class SeatMap {
  readonly layout = input.required<HexLayout>();
  readonly audience = input.required<Audience>();
  readonly openings = input.required<readonly FoundOpening[]>();
  readonly busy = input(false);
  readonly confirmed = output<{ found: FoundOpening; ref: string }>();
  protected readonly selected = signal<string | null>(null);
  protected readonly review = signal<readonly Intent[]>([]);
  protected readonly pending = signal<Intent | null>(null);
  protected readonly intents = computed<readonly Intent[]>(() => {
    const selected = this.selected();
    const layout = this.layout();
    if (
      !selected ||
      this.busy() ||
      !layout.units.some((u) => u.id === selected && u.side === this.audience())
    )
      return [];
    const visible = new Set(layout.hexes.map((h) => h.id));
    const origin = layout.units.find((u) => u.id === selected)?.hexId;
    return this.openings()
      .filter(
        (f) => f.opening.audience === this.audience() && f.opening.actingElementId === selected,
      )
      .flatMap((found) =>
        mapMovementChoices(found.opening)
          .filter((c) => visible.has(c.hexId) && c.originHexId === origin)
          .map((c) => ({
            found,
            ref: c.ref,
            label: c.label,
            hexId: c.hexId,
            cost: c.cost,
            details: c.costBreakdown,
          })),
      );
  });
  protected readonly destinations = computed<readonly AllowedDestination[]>(() => {
    const byHex = new Map<string, Intent[]>();
    for (const intent of this.intents()) {
      if (!intent.hexId) continue;
      byHex.set(intent.hexId, [...(byHex.get(intent.hexId) ?? []), intent]);
    }
    return [...byHex].map(([hexId, choices]) => ({
      hexId,
      cpCost: [...new Set(choices.map((c) => c.cost))].join(' or '),
      costBreakdown:
        choices.length === 1
          ? choices[0].details
          : [`${choices.length} offered alternatives; review to choose`],
    }));
  });
  protected readonly completion = computed<Intent | null>(() => {
    const candidates = this.openings().filter(
      (f) =>
        f.opening.audience === this.audience() &&
        ['movement-segment-completion', 'second-movement-completion'].includes(f.opening.stage),
    );
    if (candidates.length !== 1) return null;
    const found = candidates[0];
    const description = describeOpening(found.opening);
    if (!description.aligned || description.choices.length !== 1) return null;
    const choice = description.choices[0];
    return { found, ref: choice.ref, label: choice.label, details: [] };
  });
  constructor() {
    effect(() => {
      this.layout();
      this.openings();
      this.audience();
      this.selected.set(null);
      this.cancel();
    });
  }
  protected select(id: string): void {
    if (
      !this.busy() &&
      this.layout().units.some((u) => u.id === id && u.side === this.audience())
    ) {
      this.selected.set(id);
      this.cancel();
    }
  }
  protected reviewDestination(id: string): void {
    const choices = this.intents().filter((c) => c.hexId === id);
    this.review.set(choices);
    this.pending.set(choices.length === 1 ? choices[0] : null);
  }
  protected cancel(): void {
    this.review.set([]);
    this.pending.set(null);
  }
  protected confirm(): void {
    const choice = this.pending();
    if (!choice || this.busy()) return;
    const current = choice.hexId ? this.intents() : [this.completion()];
    if (!current.some((c) => c?.found === choice.found && c.ref === choice.ref)) {
      this.cancel();
      return;
    }
    this.cancel();
    this.selected.set(null);
    this.confirmed.emit(choice);
  }
}
