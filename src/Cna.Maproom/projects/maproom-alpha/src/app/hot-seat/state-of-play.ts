import { JsonValue, ObservationView, OpeningView } from '../v2/types';

export interface StateOfPlay {
  readonly turn: number | null;
  readonly operationStage: number | null;
  readonly actingSide: string | null;
  readonly positionId: string | null;
  readonly owner: string;
  readonly element: string | null;
  readonly locations: readonly { element: string; location: string; strength?: number }[];
  readonly deadlineUnixMs: number | null;
}

type RecordValue = Record<string, JsonValue>;
const record = (value: JsonValue | undefined): RecordValue | undefined =>
  typeof value === 'object' && value !== null && !Array.isArray(value) ? value : undefined;
const text = (value: JsonValue | undefined): string | null =>
  typeof value === 'string' && value.length > 0 ? value : null;
const positiveInt = (value: JsonValue | undefined): number | null =>
  typeof value === 'number' && Number.isSafeInteger(value) && value > 0 ? value : null;

/** Nothing is inferred from prior-seat data, offered destinations, or hidden host state. */
export function stateOfPlay(opening: OpeningView): StateOfPlay {
  const cut = record(opening.visibleCut);
  const nested = record(cut?.['observation']);
  const observation = nested?.['observer'] === opening.audience ? nested : cut;
  const position = record(observation?.['position']) ?? record(cut?.['position']);
  const positionId = text(position?.['positionId']) ?? text(cut?.['positionId']);
  const stageFromPosition = positionId?.match(/^land\.position\.operation-([1-3])\./);
  const locations: { element: string; location: string }[] = [];
  const own = observation?.['ownElements'];
  if (Array.isArray(own)) {
    for (const value of own) {
      const item = record(value);
      const element = text(item?.['elementId']);
      const location = text(item?.['currentLocationId']);
      if (element && location) locations.push({ element, location });
    }
  }
  const location = text(cut?.['currentLocationId']);
  if (location && locations.length === 0)
    locations.push({ element: opening.actingElementId, location });
  return {
    turn:
      positiveInt(position?.['gameTurn']) ??
      positiveInt(cut?.['gameTurn']) ??
      positiveInt(cut?.['turn']),
    operationStage:
      positiveInt(position?.['operationStage']) ??
      positiveInt(cut?.['operationStage']) ??
      (stageFromPosition ? Number(stageFromPosition[1]) : null),
    actingSide:
      text(position?.['activeSide']) ?? text(position?.['actingSide']) ?? text(cut?.['actingSide']),
    positionId,
    owner: opening.audience,
    element: opening.actingElementId,
    locations,
    deadlineUnixMs:
      positiveInt(cut?.['deadlineUnixMilliseconds']) ?? positiveInt(cut?.['deadlineUnixMs']),
  };
}

/** Current Host observation takes precedence over earlier opening-specific facts. */
export function observedStateOfPlay(observation: ObservationView): StateOfPlay {
  const position = observation.position;
  const labels = new Map(
    observation.visibleLocations.map((location) => [location.locationId, location.label]),
  );
  return {
    turn: position?.gameTurn ?? null,
    operationStage: position?.operationStage ?? null,
    actingSide: position?.activeSide ?? null,
    positionId: position?.positionId ?? null,
    owner: observation.audience,
    element: null,
    locations: observation.ownElements.map((element) => ({
      element: element.displayLabel,
      strength: element.strength,
      location: labels.get(element.currentLocationId) ?? element.currentLocationId,
    })),
    deadlineUnixMs: observation.deadline,
  };
}
