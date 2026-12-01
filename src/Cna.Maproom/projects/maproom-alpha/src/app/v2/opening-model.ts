import { JsonValue, OpeningView } from './types';

/**
 * Turns any opening's visible cut into a renderable description without knowing its kind.
 * The Host's cuts differ per stage (`choices: string[]`, `movementOffers: object[]`, ...), but the
 * action refs are positionally parallel to the choice-bearing array, so we find that array by
 * shape instead of by stage name. If nothing aligns, choices fall back to "Option N" and every
 * fact in the cut is still shown, so no opening kind can render empty or silently lose a choice.
 */
export interface Fact {
  readonly label: string;
  /** Scalar value, already formatted. Absent when the fact has children or items. */
  readonly value?: string;
  readonly children?: readonly Fact[];
  readonly items?: readonly string[];
}

export interface ChoiceView {
  readonly ref: string;
  readonly label: string;
  readonly details: readonly Fact[];
}

export interface OpeningDescription {
  readonly facts: readonly Fact[];
  readonly choices: readonly ChoiceView[];
  /** True when each ref was matched to a described entry of the cut. */
  readonly aligned: boolean;
  readonly truncated: boolean;
}

const HIDDEN_KEYS = new Set(['contractVersion', 'campaignId']);
const PREFERRED_CHOICE_KEYS = ['movementOffers', 'choices', 'options', 'offers'];
const LABEL_KEYS = ['label', 'title', 'name', 'description', 'summary', 'action', 'kind'];
const MAX_DEPTH = 6;
const MAX_NODES = 1500;

export function humanize(key: string): string {
  const spaced = key
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/[_.-]+/g, ' ')
    .trim()
    .toLowerCase();
  return spaced.charAt(0).toUpperCase() + spaced.slice(1);
}

function scalarText(value: JsonValue): string {
  if (value === null) return 'None';
  if (typeof value === 'boolean') return value ? 'Yes' : 'No';
  return String(value);
}

const isScalar = (v: JsonValue): v is null | boolean | number | string =>
  v === null || typeof v !== 'object';
const isRecord = (v: JsonValue): v is { [key: string]: JsonValue } =>
  typeof v === 'object' && v !== null && !Array.isArray(v);

class Budget {
  nodes = 0;
  truncated = false;
}

function factsOf(
  record: { [key: string]: JsonValue },
  depth: number,
  budget: Budget,
  skip: readonly string[] = [],
): Fact[] {
  const entries = Object.entries(record).filter(([k]) => !skip.includes(k) && !HIDDEN_KEYS.has(k));
  const keys = new Set(entries.map(([k]) => k));
  const facts: Fact[] = [];
  for (const [key, value] of entries) {
    // Fold FooNumerator/FooDenominator into one readable fraction.
    if (key.endsWith('Denominator') && keys.has(key.slice(0, -'Denominator'.length) + 'Numerator'))
      continue;
    if (key.endsWith('Numerator')) {
      const base = key.slice(0, -'Numerator'.length);
      const den = record[base + 'Denominator'];
      if (den !== undefined && isScalar(value) && isScalar(den)) {
        facts.push({ label: humanize(base), value: `${scalarText(value)}/${scalarText(den)}` });
        continue;
      }
    }
    const fact = factOf(humanize(key), value, depth, budget);
    if (fact) facts.push(fact);
  }
  return facts;
}

function factOf(label: string, value: JsonValue, depth: number, budget: Budget): Fact | undefined {
  if (++budget.nodes > MAX_NODES || depth > MAX_DEPTH) {
    budget.truncated = true;
    return undefined;
  }
  if (isScalar(value)) return { label, value: scalarText(value) };
  if (Array.isArray(value)) {
    if (value.length === 0) return { label, value: 'None' };
    if (value.every(isScalar)) return { label, items: value.map(scalarText) };
    const children = value
      .map((entry, i) => factOf(`${i + 1}`, entry, depth + 1, budget))
      .filter((f): f is Fact => f !== undefined);
    return { label, children };
  }
  return { label, children: factsOf(value, depth + 1, budget) };
}

function findChoiceKey(cut: { [key: string]: JsonValue }, refCount: number): string | undefined {
  const matches = (k: string) => {
    const v = cut[k];
    return Array.isArray(v) && v.length === refCount;
  };
  for (const key of PREFERRED_CHOICE_KEYS) if (matches(key)) return key;
  if (refCount === 1 && typeof cut['choice'] === 'string' && cut['choice'].length > 0)
    return 'choice';
  const suffixed = Object.keys(cut).filter(
    (k) => /(Offers|Choices|Options)$/.test(k) && matches(k),
  );
  if (suffixed.length === 1) return suffixed[0];
  // Last resort: exactly one top-level array of the right length is unambiguous.
  const arrays = Object.keys(cut).filter(matches);
  return arrays.length === 1 ? arrays[0] : undefined;
}

/**
 * These explicitly named owner cut layouts follow Host reference order:
 * ordered array entries, then the separately serialized final offer.
 * Do not infer choices from unrelated own-element or topology arrays.
 */
function explicitOfferLayout(
  cut: Record<string, JsonValue>,
): { keys: readonly string[]; entries: readonly JsonValue[] } | undefined {
  const pairs = [
    ['assaultOffers', 'finishOffer'],
    ['moveOffers', 'declineOffer'],
    ['moveOffers', 'refuseOffer'],
  ] as const;
  for (const [list, final] of pairs) {
    if (!(list in cut) || !(final in cut)) continue;
    const offers = cut[list];
    const tail = cut[final];
    const entries =
      Array.isArray(offers) && (tail === null || isRecord(tail))
        ? [...offers, ...(tail === null ? [] : [tail])]
        : [];
    return { keys: [list, final], entries };
  }
  for (const key of ['sealOffer', 'declineOffer']) {
    if (key in cut) return { keys: [key], entries: isRecord(cut[key]) ? [cut[key]] : [] };
  }
  return undefined;
}

/**
 * Returns the label key whose string values are non-empty and pairwise distinct across every
 * entry, so a constant like `kind: "move-element"` is never used as the only visible label.
 */
function uniqueLabelKey(entries: readonly JsonValue[]): string | undefined {
  const records = entries.filter(isRecord);
  if (records.length !== entries.length) return undefined;
  return LABEL_KEYS.find((key) => {
    const values = records.map((r) => r[key]);
    return (
      values.every((v) => typeof v === 'string' && v !== '') &&
      new Set(values).size === values.length
    );
  });
}

function choiceLabel(
  entry: JsonValue,
  details: readonly Fact[],
  index: number,
  labelKey: string | undefined,
): string {
  if (isScalar(entry)) return scalarText(entry);
  if (isRecord(entry)) {
    const primary = labelKey ? (entry[labelKey] as string) : undefined;
    // Keep the other populated scalars so "designate" is not shown without its element.
    const rest = details
      .filter(
        (f) => f.value !== undefined && f.value !== 'None' && f.label !== humanize(labelKey ?? ''),
      )
      .slice(0, primary ? 3 : 4)
      .map((f) => `${f.label} ${f.value}`);
    const parts = primary ? [primary, ...rest] : rest;
    if (parts.length > 0) return parts.join(' · ');
  }
  return `Option ${index + 1}`;
}

export function describeOpening(opening: OpeningView): OpeningDescription {
  const budget = new Budget();
  const cut = opening.visibleCut;
  const refs = opening.publicActionRefs;
  const record = isRecord(cut) ? cut : undefined;
  const layout = record && refs.length > 0 ? explicitOfferLayout(record) : undefined;
  const choiceKey =
    record && refs.length > 0 && !layout ? findChoiceKey(record, refs.length) : undefined;
  const entryValue = choiceKey ? record![choiceKey] : undefined;
  const entries = layout
    ? layout.entries.length === refs.length
      ? layout.entries
      : undefined
    : Array.isArray(entryValue)
      ? entryValue
      : entryValue === undefined
        ? undefined
        : [entryValue];
  const choiceKeys = entries ? (layout?.keys ?? (choiceKey ? [choiceKey] : [])) : [];

  const labelKey = entries ? uniqueLabelKey(entries) : undefined;
  const choices: ChoiceView[] = refs.map((ref, i) => {
    const entry = entries?.[i];
    if (entry === undefined) return { ref, label: `Option ${i + 1}`, details: [] };
    const details = isRecord(entry) ? factsOf(entry, 1, budget) : [];
    return { ref, label: choiceLabel(entry, details, i, labelKey), details };
  });

  let facts: Fact[];
  if (record) facts = factsOf(record, 0, budget, choiceKeys);
  else {
    const fact = factOf('Visible state', cut, 0, budget);
    facts = fact ? [fact] : [];
  }
  return {
    facts,
    choices,
    aligned: entries !== undefined || refs.length === 0,
    truncated: budget.truncated,
  };
}

function exactCost(entry: Record<string, JsonValue>): string | undefined {
  const num = entry['totalCostNumerator'];
  const den = entry['totalCostDenominator'];
  if (
    typeof num !== 'number' ||
    !Number.isSafeInteger(num) ||
    num < 0 ||
    typeof den !== 'number' ||
    !Number.isSafeInteger(den) ||
    den <= 0
  )
    return undefined;
  return den === 1 ? String(num) : `${num}/${den}`;
}

/** Explicit movement shape only. Generic array heuristics are not sufficient for map intent. */
export interface MapMovementChoice extends ChoiceView {
  readonly hexId: string;
  readonly originHexId: string;
  readonly cost: string;
  readonly costBreakdown: readonly string[];
}
export function mapMovementChoices(opening: OpeningView): readonly MapMovementChoice[] {
  if (!['movement', 'second-movement'].includes(opening.stage) || !isRecord(opening.visibleCut))
    return [];
  const entries = opening.visibleCut['movementOffers'];
  if (
    !Array.isArray(entries) ||
    entries.length !== opening.publicActionRefs.length ||
    new Set(opening.publicActionRefs).size !== entries.length
  )
    return [];
  const description = describeOpening(opening);
  if (!description.aligned || description.truncated) return [];
  return entries.flatMap((entry, index) => {
    if (
      !isRecord(entry) ||
      entry['elementId'] !== opening.actingElementId ||
      typeof entry['destinationLocationId'] !== 'string' ||
      typeof entry['originLocationId'] !== 'string'
    )
      return [];
    const cost = exactCost(entry);
    if (cost === undefined) return [];
    const choice = description.choices[index];
    const displayFacts = (facts: readonly Fact[]): string[] =>
      facts.flatMap((f) => [
        ...(f.value === undefined ? [] : [`${f.label}: ${f.value}`]),
        ...(f.items?.map((item) => `${f.label}: ${item}`) ?? []),
        ...displayFacts(f.children ?? []),
      ]);
    return [
      {
        ...choice,
        hexId: entry['destinationLocationId'],
        originHexId: entry['originLocationId'],
        cost,
        costBreakdown: displayFacts(choice.details),
      },
    ];
  });
}

const spatialOffers = new Map<string, readonly [string, string, string]>([
  ['combat-selection', ['assaultOffers', 'finishOffer', 'select-contact-assault']],
  ['repeat-combat-selection', ['assaultOffers', 'finishOffer', 'select-contact-assault']],
  ['retreat-before-assault', ['moveOffers', 'declineOffer', 'retreat-before-assault-move']],
  ['post-assault-retreat', ['moveOffers', 'refuseOffer', 'retreat-after-assault-move']],
]);

/** Only named spatial entries are mappable. The separate finish/decline/refuse ref stays in the form. */
export function mapDecisionLocations(opening: OpeningView) {
  const cut = opening.visibleCut;
  if (!isRecord(cut)) return [];
  const shape = spatialOffers.get(opening.stage);
  if (!shape) return mapMovementChoices(opening).map((choice) => ({ ...choice, target: false }));
  const [list, tail, kind] = shape;
  const offers = cut[list];
  const final = cut[tail];
  if (
    !Array.isArray(offers) ||
    !(final === null || isRecord(final)) ||
    new Set(opening.publicActionRefs).size !== opening.publicActionRefs.length ||
    offers.length + Number(final !== null) !== opening.publicActionRefs.length
  )
    return [];
  const target = list === 'assaultOffers';
  return offers.flatMap((offer, i) => {
    if (!isRecord(offer) || offer['kind'] !== kind) return [];
    const element = offer[target ? 'actingElementId' : 'elementId'];
    const hexId = offer[target ? 'apparentLocationId' : 'destinationLocationId'];
    const origin = offer['originLocationId'];
    if (
      element !== opening.actingElementId ||
      typeof hexId !== 'string' ||
      (!target && typeof origin !== 'string')
    )
      return [];
    const handle = offer['contactHandle'];
    if (target && (typeof handle !== 'string' || !handle)) return [];
    const cost = exactCost(offer);
    if (opening.stage === 'retreat-before-assault' && cost === undefined) return [];
    return [
      {
        hexId,
        target,
        cost,
        originHexId: typeof origin === 'string' ? origin : undefined,
        ref: opening.publicActionRefs[i],
        costBreakdown: [] as string[],
        label: target ? `Select contact ${handle} at ${hexId}` : `Retreat to ${hexId}`,
      },
    ];
  });
}
