import { ChangeDetectionStrategy, Component, computed, signal } from '@angular/core';
import { HexMap } from './hex-map';
import { AllowedDestination, HexLayout } from './hex-layout';
import { wellsLayout } from './wells-fixture';

// Explicit canned offers, not inferred from grid geometry or terrain.
const demoOffers: Readonly<Record<string, readonly AllowedDestination[]>> = {
  'north-rifle-01': [
    { hexId: 'c02-r04', cpCost: 1, costBreakdown: ['Fixture clear: 1 CP'] },
    { hexId: 'c03-r04', cpCost: 2, costBreakdown: ['Fixture terrain: 2 CP'] },
  ],
  'north-rifle-02': [{ hexId: 'c06-r04', cpCost: 2, costBreakdown: ['Fixture terrain: 2 CP'] }],
  'north-rifle-03': [{ hexId: 'c10-r04', cpCost: 2, costBreakdown: ['Fixture terrain: 2 CP'] }],
};

export function benchmarkLayout(): HexLayout {
  return {
    version: 1,
    hexes: Array.from({ length: 7000 }, (_, i) => ({
      id: `lab-${i}`,
      col: (i % 100) + 1,
      row: Math.floor(i / 100) + 1,
      terrain: i % 3 ? 'desert' : 'clear',
    })),
    hexsides: [],
    markers: [{ hexId: 'lab-3500', kind: 'well', label: 'Lab well' }],
    units: [{ id: 'lab-unit', hexId: 'lab-3530', side: 'axis', label: 'Lab-01' }],
  };
}

@Component({
  selector: 'mr-hex-lab',
  imports: [HexMap],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main>
      <h1>Hex lab · {{ large() ? '7,000-cell benchmark' : 'Race to the Wells' }}</h1>
      <p>Invented fixture · North seat · No Host connection or game turn submission.</p>
      <button type="button" (click)="switchLayout()">
        {{ large() ? 'Show Wells fixture' : 'Show 7,000 hexes' }}
      </button>
      <mr-hex-map
        [layout]="layout()"
        ownSide="axis"
        [selectedUnitId]="selected()"
        [allowedDestinations]="offers()"
        (unitSelected)="selected.set($event); chosen.set(null)"
        (destinationChosen)="chosen.set($event)"
      />
      <p role="status">
        {{
          chosen()
            ? 'Demo destination chosen: ' + chosen()
            : 'Choose a forward counter to see canned offers.'
        }}
      </p>
    </main>
  `,
  styles: `
    main {
      max-width: 65rem;
      margin: auto;
      padding: 1rem;
    }
    h1 {
      margin-block: 0.5rem;
    }
  `,
})
export class HexLab {
  protected readonly large = signal(false);
  protected readonly layout = computed(() => (this.large() ? benchmarkLayout() : wellsLayout));
  protected readonly selected = signal<string | null>(null);
  protected readonly chosen = signal<string | null>(null);
  protected readonly offers = computed(() => {
    const id = this.selected();
    if (id === 'lab-unit')
      return [{ hexId: 'lab-3531', cpCost: 1, costBreakdown: ['Fixture offer: 1 CP'] }];
    return id ? (demoOffers[id] ?? []) : [];
  });
  protected switchLayout(): void {
    this.selected.set(null);
    this.chosen.set(null);
    this.large.update((value) => !value);
  }
}
