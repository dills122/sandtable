import type { ObservationView } from '../v2/types';
import type {
  LayoutEnvelope,
  LayoutProvider,
  LayoutResponse,
  TallyRow,
  WellHolder,
} from './layout-provider';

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
