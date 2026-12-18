/** Optional N1 observation. Only the Host decides ties, even when the well counts match. */
export interface TerminalResult {
  readonly result: 'Axis win' | 'Commonwealth win' | 'Draw';
  readonly axisWells: number;
  readonly commonwealthWells: number;
  readonly turn: number;
}

function count(value: unknown): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;
}

/** A present but unreadable final result must never reopen play. */
export function terminalResult(raw: unknown): TerminalResult | 'unavailable' | undefined {
  if (raw == null) return undefined;
  if (typeof raw !== 'object' || Array.isArray(raw)) return 'unavailable';
  const { result, axisWells, commonwealthWells, turn } = raw as Record<string, unknown>;
  if (
    !count(axisWells) ||
    !count(commonwealthWells) ||
    !count(turn) ||
    !turn ||
    axisWells + commonwealthWells > 3 ||
    typeof result !== 'string'
  )
    return 'unavailable';
  const scores = { axisWells, commonwealthWells, turn };
  switch (result.toLowerCase().replace(/[-_ ]/g, '')) {
    case 'axis':
    case 'axiswin':
      return { result: 'Axis win', ...scores };
    case 'commonwealth':
    case 'commonwealthwin':
      return { result: 'Commonwealth win', ...scores };
    case 'draw':
      return { result: 'Draw', ...scores };
    default:
      return 'unavailable';
  }
}
