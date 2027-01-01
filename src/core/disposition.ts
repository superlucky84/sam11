import { DISPOSITION_MAP } from '../data';
import { hexDistance } from './hex';
import type {
  DispositionDefinition,
  GameState,
  MoraleEvent,
  UnitState,
} from './types';

/** 무너진 부대에서 이 거리 안의 아군이 영향을 받는다. */
export const ALLY_FALLEN_RADIUS = 3;

export function getOfficerDisposition(state: GameState, officerId: string): DispositionDefinition {
  const id = state.officers[officerId]?.disposition ?? 'steadfast';
  return DISPOSITION_MAP.get(id) ?? DISPOSITION_MAP.get('steadfast')!;
}

/** 부대의 기질은 주장을 따른다. */
export function getUnitDisposition(state: GameState, unit: UnitState): DispositionDefinition {
  return getOfficerDisposition(state, unit.officerIds[0] ?? '');
}

export function knowsDisposition(
  state: GameState,
  viewerFactionId: string,
  officerId: string,
): boolean {
  if (state.officers[officerId]?.factionId === viewerFactionId) return true;
  return state.knownDispositions[viewerFactionId]?.includes(officerId) ?? false;
}

export function knowsUnitDisposition(
  state: GameState,
  viewerFactionId: string,
  unit: UnitState,
): boolean {
  return (
    unit.factionId === viewerFactionId ||
    knowsDisposition(state, viewerFactionId, unit.officerIds[0] ?? '')
  );
}

/** 적 주장의 기질을 새로 알아냈으면 true. */
export function learnUnitDisposition(
  state: GameState,
  viewerFactionId: string,
  unit: UnitState,
): boolean {
  const officerId = unit.officerIds[0];
  if (!officerId || knowsUnitDisposition(state, viewerFactionId, unit)) return false;
  (state.knownDispositions[viewerFactionId] ??= []).push(officerId);
  return true;
}

/** 기질에 따라 기력을 올리거나 내리고 실제로 바뀐 양을 돌려준다. */
export function applyMoraleEvent(state: GameState, unit: UnitState, event: MoraleEvent): number {
  const before = unit.morale;
  const delta = getUnitDisposition(state, unit).morale[event];
  unit.morale = Math.max(0, Math.min(100, before + delta));
  return unit.morale - before;
}

export function getAlliesNearFallen(state: GameState, fallen: UnitState): UnitState[] {
  return Object.values(state.units).filter(
    (u) =>
      u.id !== fallen.id &&
      u.troops > 0 &&
      u.factionId === fallen.factionId &&
      hexDistance(u.coord, fallen.coord) <= ALLY_FALLEN_RADIUS,
  );
}
