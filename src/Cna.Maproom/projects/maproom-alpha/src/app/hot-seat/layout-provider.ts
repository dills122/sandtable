import { InjectionToken } from '@angular/core';
import { HexCell, HexLayout, HexMarker, HexSide, layoutGeometry } from '../hex-map/hex-layout';
import { Audience, ObservationView, SeatCredential } from '../v2/types';

interface RevisionBinding {
  readonly version: 1;
  readonly campaignId: string;
  readonly audience: Audience;
  readonly observationRevision: string;
}
export interface LayoutEnvelope extends RevisionBinding {
  readonly layoutHash: string;
  readonly gridOrientation: 'pointy-odd-row-one-based';
  readonly hexes: readonly HexCell[];
  readonly hexsides: readonly HexSide[];
  readonly markers: readonly HexMarker[];
}
export type WellHolder = Audience | 'unheld' | 'unknown';
export interface SideTotals {
  readonly wellsHeld: number;
  readonly cumulativeLosses: number;
}
export interface TallyRow {
  readonly turn: number;
  readonly axis: SideTotals;
  readonly commonwealth: SideTotals;
}
export interface ScenarioTally extends RevisionBinding {
  readonly wells: readonly { readonly hexId: string; readonly holder: WellHolder }[];
  readonly current: TallyRow;
  readonly history: readonly TallyRow[];
  readonly endSummary: string | null;
}
export interface TurnCard extends RevisionBinding {
  readonly turn: number;
  readonly totalTurns: number;
  readonly initiative: string;
  readonly weather: string;
}
export interface LayoutResponse {
  readonly layout: LayoutEnvelope;
  readonly tally?: ScenarioTally;
  readonly turnCard?: TurnCard;
}
export interface LayoutProvider {
  load(observation: ObservationView, credential: SeatCredential): Promise<LayoutResponse | null>;
}
export class NotAvailableLayoutProvider implements LayoutProvider {
  async load(): Promise<null> {
    return null;
  }
}
export const LAYOUT_PROVIDER = new InjectionToken<LayoutProvider>('Layout provider', {
  factory: () => new NotAvailableLayoutProvider(),
});

/** Public, invented fixture geography only. Never reuse prototype counter placements. */
export class FixtureLayoutProvider implements LayoutProvider {
  async load(observation: ObservationView): Promise<LayoutResponse | null> {
    if (!observation.worldAvailable || observation.campaignId !== 'campaign-wells-fixture')
      return null;
    const { default: geography } = await import('../hex-map/wells-v2.development.json');
    const { campaignId, audience, observationRevision } = observation;
    const binding = { version: 1 as const, campaignId, audience, observationRevision };
    const turn = observation.position?.gameTurn;
    const layout: LayoutEnvelope = {
      ...binding,
      ...(geography as Pick<
        LayoutEnvelope,
        'gridOrientation' | 'layoutHash' | 'hexes' | 'hexsides' | 'markers'
      >),
    };
    if (!turn || turn < 1 || turn > 3) return { layout };
    // Sample display facts only, not a projection of the current game or opponent.
    const row = (n: number): TallyRow => ({
      turn: n,
      axis: { wellsHeld: n - 1, cumulativeLosses: n - 1 },
      commonwealth: { wellsHeld: n === 3 ? 1 : 0, cumulativeLosses: n - 1 },
    });
    const complete = turn === 3 && observation.position?.positionId === 'wells-fixture-complete';
    const holders: readonly WellHolder[] =
      turn === 1
        ? ['unheld', 'unheld', 'unheld']
        : turn === 2
          ? ['axis', 'unheld', 'unheld']
          : ['axis', 'axis', 'commonwealth'];
    return {
      layout,
      tally: {
        ...binding,
        wells: layout.markers.map((m, i) => ({ hexId: m.hexId, holder: holders[i] ?? 'unknown' })),
        current: row(turn),
        history: Array.from({ length: complete ? turn : turn - 1 }, (_, i) => row(i + 1)),
        endSummary: complete ? 'Sample result: North holds two wells; South holds one.' : null,
      },
      turnCard: {
        ...binding,
        turn,
        totalTurns: 3,
        initiative: turn === 2 ? 'Sample: South first' : 'Sample: North first',
        weather: turn === 2 ? 'Sample: sandstorm' : 'Sample: clear skies',
      },
    };
  }
}

const record = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value);
const id = (value: unknown): value is string =>
  typeof value === 'string' && value.trim().length > 0;
const coordinate = (value: unknown): value is number =>
  typeof value === 'number' && Number.isInteger(value) && value >= 1 && value <= 1000;
export function matchesObservation(value: unknown, observation: ObservationView): boolean {
  return (
    record(value) &&
    value['version'] === 1 &&
    value['campaignId'] === observation.campaignId &&
    value['audience'] === observation.audience &&
    value['observationRevision'] === observation.observationRevision
  );
}

/** Validate untrusted geometry before any render. No coordinate inference from IDs. */
export function validateLayout(
  value: unknown,
  observation: ObservationView,
): LayoutEnvelope | null {
  if (
    !observation.worldAvailable ||
    !record(value) ||
    !matchesObservation(value, observation) ||
    !id(value['layoutHash']) ||
    value['gridOrientation'] !== 'pointy-odd-row-one-based' ||
    !Array.isArray(value['hexes']) ||
    !Array.isArray(value['hexsides']) ||
    !Array.isArray(value['markers']) ||
    'units' in value
  )
    return null;
  const ids = new Set<string>();
  const coords = new Set<string>();
  for (const cell of value['hexes']) {
    if (
      !record(cell) ||
      !id(cell['id']) ||
      !coordinate(cell['col']) ||
      !coordinate(cell['row']) ||
      (cell['terrain'] !== 'clear' && cell['terrain'] !== 'desert') ||
      ids.has(cell['id'])
    )
      return null;
    const offset = `${cell['col']},${cell['row']}`;
    if (coords.has(offset)) return null;
    ids.add(cell['id']);
    coords.add(offset);
  }
  const edges = new Set<string>();
  for (const edge of value['hexsides']) {
    if (
      !record(edge) ||
      !id(edge['from']) ||
      !id(edge['to']) ||
      !ids.has(edge['from']) ||
      !ids.has(edge['to']) ||
      (edge['kind'] !== 'ridge' && edge['kind'] !== 'track' && edge['kind'] !== 'road')
    )
      return null;
    const key = JSON.stringify([edge['from'], edge['to']].sort().concat(String(edge['kind'])));
    if (edges.has(key)) return null;
    edges.add(key);
  }
  const markers = new Set<string>();
  for (const marker of value['markers']) {
    if (
      !record(marker) ||
      !id(marker['hexId']) ||
      !ids.has(marker['hexId']) ||
      markers.has(marker['hexId']) ||
      marker['kind'] !== 'well' ||
      !id(marker['label'])
    )
      return null;
    markers.add(marker['hexId']);
  }
  const layout = value as unknown as LayoutEnvelope;
  if (layoutGeometry({ ...layout, units: [] }).edges.length !== layout.hexsides.length) return null;
  const { version, campaignId, audience, observationRevision, layoutHash, gridOrientation } =
    layout;
  return {
    version,
    campaignId,
    audience,
    observationRevision,
    layoutHash,
    gridOrientation,
    hexes: layout.hexes.map(({ id, col, row, terrain }) => ({ id, col, row, terrain })),
    hexsides: layout.hexsides.map(({ from, to, kind }) => ({ from, to, kind })),
    markers: layout.markers.map(({ hexId, kind, label }) => ({ hexId, kind, label })),
  };
}

export function projectLayout(
  layout: LayoutEnvelope,
  observation: ObservationView,
  tally?: ScenarioTally,
): HexLayout {
  const visible = new Set(observation.visibleLocations.map((l) => l.locationId));
  const hexes = layout.hexes.filter((h) => visible.has(h.id));
  const ids = new Set(hexes.map((h) => h.id));
  return {
    version: 1,
    hexes,
    hexsides: layout.hexsides.filter((e) => ids.has(e.from) && ids.has(e.to)),
    markers: layout.markers
      .filter((m) => ids.has(m.hexId))
      .map((m) => {
        const holder = tally?.wells.find((w) => w.hexId === m.hexId)?.holder;
        return {
          ...m,
          label: holder
            ? `${m.label} · ${holder === 'axis' ? 'North' : holder === 'commonwealth' ? 'South' : holder}`
            : m.label,
        };
      }),
    contacts: (observation.apparentContacts ?? [])
      .filter((contact) => ids.has(contact.apparentLocationId))
      .map(({ handle, apparentLocationId, identification, isCurrent }) => ({
        hexId: apparentLocationId,
        handle,
        identification,
        isCurrent,
      })),
    units: observation.ownElements
      .filter((e) => ids.has(e.currentLocationId))
      .map((e) => ({
        id: e.elementId,
        hexId: e.currentLocationId,
        side: observation.audience,
        label: e.displayLabel,
        formationId: e.parentFormationId,
      })),
  };
}

const count = (value: unknown): value is number =>
  typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;
function totals(value: unknown): value is SideTotals {
  return (
    record(value) &&
    count(value['wellsHeld']) &&
    value['wellsHeld'] <= 3 &&
    count(value['cumulativeLosses'])
  );
}
function tallyRow(value: unknown): value is TallyRow {
  return (
    record(value) &&
    count(value['turn']) &&
    value['turn'] >= 0 &&
    value['turn'] <= 3 &&
    totals(value['axis']) &&
    totals(value['commonwealth'])
  );
}
export function validateScenario(
  response: LayoutResponse,
  observation: ObservationView,
): Pick<LayoutResponse, 'tally' | 'turnCard'> {
  const tally: unknown = response.tally;
  const card: unknown = response.turnCard;
  const turn = observation.position?.gameTurn;
  const visible = new Set(observation.visibleLocations.map((l) => l.locationId));
  const wells = new Set(response.layout.markers.map((m) => m.hexId));
  let validTally: ScenarioTally | undefined;
  let validCard: TurnCard | undefined;
  if (
    matchesObservation(tally, observation) &&
    record(tally) &&
    tallyRow(tally['current']) &&
    turn !== undefined &&
    tally['current'].turn <= turn &&
    Array.isArray(tally['history']) &&
    tally['history'].every((r, i) => tallyRow(r) && r.turn === i + 1 && r.turn <= turn) &&
    (tally['endSummary'] === null ||
      (id(tally['endSummary']) && tally['current'].turn === 3 && tally['history'].length === 3)) &&
    Array.isArray(tally['wells'])
  ) {
    const ids = new Set<string>();
    if (
      tally['wells'].every(
        (w) =>
          record(w) &&
          id(w['hexId']) &&
          wells.has(w['hexId']) &&
          !ids.has(w['hexId']) &&
          (w['holder'] === 'axis' ||
            w['holder'] === 'commonwealth' ||
            w['holder'] === 'unheld' ||
            w['holder'] === 'unknown') &&
          !!ids.add(w['hexId']),
      )
    ) {
      const typed = tally as unknown as ScenarioTally;
      validTally = { ...typed, wells: typed.wells.filter((w) => visible.has(w.hexId)) };
    }
  }
  if (
    matchesObservation(card, observation) &&
    record(card) &&
    count(card['turn']) &&
    card['turn'] === turn &&
    card['turn'] >= 1 &&
    card['turn'] <= 3 &&
    card['totalTurns'] === 3 &&
    id(card['initiative']) &&
    id(card['weather'])
  ) {
    validCard = card as unknown as TurnCard;
  }
  return { tally: validTally, turnCard: validCard };
}
