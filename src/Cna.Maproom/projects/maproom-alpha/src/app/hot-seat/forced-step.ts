import { ObservationView, OpeningView } from '../v2/types';

export const postCombatPhases = [
  'commonwealth-rail-movement',
  'repair.towing',
  'repair.maintenance',
  'patrol',
] as const;

/** Match only the owner-cut layouts observed in the technical preview. */
export function forcedStep(opening: OpeningView, observation: ObservationView | null) {
  const cut = opening.visibleCut;
  const position = observation?.position;
  if (
    opening.publicActionRefs.length !== 1 ||
    !cut ||
    typeof cut !== 'object' ||
    Array.isArray(cut) ||
    !position ||
    observation.audience !== opening.audience ||
    observation.campaignId !== opening.campaignId ||
    cut['campaignId'] !== opening.campaignId ||
    // Cycle control carries the cycle ordinal. Its phase comes from the seat observation.
    ((opening.stage !== 'cycle-control' || 'positionId' in cut) &&
      cut['positionId'] !== position.positionId)
  )
    return null;
  const match = /^land\.position\.operation-([1-3])\.(first-player|second-player)\.(.+)$/.exec(
    position.positionId,
  );
  if (!match || Number(match[1]) !== position.operationStage) return null;
  const phase = match[3];
  const choices = cut['choices'];
  if ('choices' in cut && ('choice' in cut || !Array.isArray(choices) || choices.length !== 1))
    return null;
  const only = Array.isArray(choices) ? choices[0] : null;
  let passIndex = -1;
  switch (opening.stage) {
    case 'cycle-control':
      if (phase !== 'movement-and-combat.reserve-release' || only !== 'Finish') return null;
      break;
    case 'truck-convoy-pass':
      if (phase !== 'truck-convoy-movement' || cut['choice'] !== 'pass') return null;
      break;
    case 'post-combat-pass':
      passIndex = postCombatPhases.findIndex((candidate) => candidate === phase);
      if (passIndex < 0 || cut['choice'] !== 'finish-without-activity') return null;
      break;
    case 'stage-entry-movement-completion':
    case 'second-movement-completion':
      if (phase !== 'movement-and-combat.movement' || cut['choice'] !== 'complete-movement')
        return null;
      break;
    case 'second-reserve':
    case 'stage-entry-reserve':
    case 'reserve-designation':
      if (
        (opening.stage === 'second-reserve' &&
          (match[2] !== 'second-player' ||
            position.operationStage !== 1 ||
            position.gameTurn !== 1 ||
            opening.actingElementId !== 'land.second-reserve' ||
            cut['side'] !== (opening.audience === 'axis' ? 'Axis' : 'Commonwealth'))) ||
        phase !== 'reserve-designation' ||
        !only ||
        typeof only !== 'object' ||
        Array.isArray(only) ||
        only['kind'] !== 'complete' ||
        only['elementId'] !== null
      )
        return null;
      break;
    default:
      return null;
  }
  return {
    turn: position.gameTurn,
    stage: position.operationStage,
    player: match[2],
    phase,
    passIndex,
  };
}
