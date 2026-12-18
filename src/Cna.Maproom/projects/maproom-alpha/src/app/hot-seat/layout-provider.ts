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
/**
 * #748 inline v2 observation fields. Bind layout, tally and turnCard separately to the
 * outer campaignId, audience and observationRevision. layoutHash must match layout.layoutHash.
 * The Ledge is a ridge hexside. Only ownElements carry optional, nonnegative strength.
 */
export interface ScenarioFields extends LayoutResponse {
  readonly layoutVersion: 1;
  readonly layoutHash: string;
  readonly ownElements: ObservationView['ownElements'];
}

export function ownStrength(value: unknown): number | undefined {
  return typeof value === 'number' && Number.isFinite(value) && value >= 0 ? value : undefined;
}

/** Keep the coordinate-free observation usable when optional scenario data is missing or invalid. */
export function inlineScenario(
  raw: Record<string, unknown>,
  observation: ObservationView,
): LayoutResponse | undefined {
  if (raw['layoutVersion'] !== 1 || !id(raw['layoutHash'])) return undefined;
  const layout = validateLayout(raw['layout'], observation);
  if (!layout || layout.layoutHash !== raw['layoutHash']) return undefined;
  const facts = validateScenario(
    { layout, tally: raw['tally'], turnCard: raw['turnCard'] },
    observation,
  );
  return { layout, ...facts };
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
            ? `${m.label} · ${holder === 'axis' ? 'Axis' : holder === 'commonwealth' ? 'Commonwealth' : holder}`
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
        strength: e.strength,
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
// Do not retain extra Host fields on the live observation.
function displayRow({ turn, axis, commonwealth }: TallyRow): TallyRow {
  const side = ({ wellsHeld, cumulativeLosses }: SideTotals) => ({ wellsHeld, cumulativeLosses });
  return { turn, axis: side(axis), commonwealth: side(commonwealth) };
}

export function validateScenario(
  response: { layout: LayoutEnvelope; tally?: unknown; turnCard?: unknown },
  observation: ObservationView,
): Pick<LayoutResponse, 'tally' | 'turnCard'> {
  const { campaignId, audience, observationRevision } = observation;
  const binding = { version: 1 as const, campaignId, audience, observationRevision };
  const tally = response.tally;
  const card = response.turnCard;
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
      validTally = {
        ...binding,
        wells: typed.wells
          .filter((w) => visible.has(w.hexId))
          .map(({ hexId, holder }) => ({ hexId, holder })),
        current: displayRow(typed.current),
        history: typed.history.map(displayRow),
        endSummary: typed.endSummary,
      };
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
    validCard = {
      ...binding,
      turn,
      totalTurns: 3,
      initiative: card['initiative'],
      weather: card['weather'],
    };
  }
  return { tally: validTally, turnCard: validCard };
}
