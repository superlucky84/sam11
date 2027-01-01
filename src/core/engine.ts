import { buildHexMapData } from '../data';
import {
  executeCityAttack,
  executeConfuse,
  executeUnitAttack,
  handleUnitDestroyed,
  marchUnit,
  moveUnit,
  returnUnitToCity,
  type TacticId,
} from './combat';
import {
  buildFacility,
  mergeFacilities,
  patrolCity,
  processFactionTurnStart,
  recruitTroops,
  trainTroops,
  transportResources,
  type TransportPayload,
} from './domestic';
import {
  advanceFiresOnRoundEnd,
  executeFireIgnite,
  FIRE_CAST_MORALE_COST,
  isFlammableTerrain,
  placeFireTrap,
} from './fire';
import { getTile, hexDistance, WIND_LABELS } from './hex';
import { createRngState, nextInt } from './rng';
import type {
  CityState,
  FacilityType,
  FactionState,
  GameLogEntry,
  GameState,
  HexCoord,
  OfficerState,
  ScenarioDefinition,
  UnitBranch,
  WindDirection,
} from './types';

export const GAME_STATE_VERSION = 1;
const MAX_LOG_ENTRIES = 120;

export interface CreateGameOptions {
  seed?: number;
  playerFactionId?: string;
}

export function createInitialGameState(
  scenario: ScenarioDefinition,
  options: CreateGameOptions = {},
): GameState {
  const seed = options.seed ?? 1960101;
  const rngState = createRngState(seed);
  const playerFactionId =
    options.playerFactionId ??
    scenario.factions.find((f) => f.isPlayerDefault)?.id ??
    scenario.factions[0]!.id;

  const factions: Record<string, FactionState> = {};
  const factionOrder: string[] = [];
  for (const f of scenario.factions) {
    factionOrder.push(f.id);
    factions[f.id] = {
      ...f,
      ap: 120,
      maxAp: 200,
      isPlayer: f.id === playerFactionId,
      eliminated: false,
    };
  }

  const cities: Record<string, CityState> = {};
  for (const c of scenario.cities) {
    cities[c.id] = {
      id: c.id,
      name: c.name,
      hanja: c.hanja,
      coord: { ...c.coord },
      factionId: c.factionId,
      gold: c.gold,
      food: c.food,
      troops: c.troops,
      morale: c.morale,
      order: c.order,
      defense: c.defense,
      maxDefense: c.maxDefense,
      weapons: { ...c.weapons },
      plots: c.plotCoords.map((coord) => ({ coord: { ...coord }, facility: null })),
    };
  }

  const officers: Record<string, OfficerState> = {};
  for (const o of scenario.officers) {
    officers[o.id] = {
      ...o,
      stats: { ...o.stats },
      aptitudes: { ...o.aptitudes },
      actedThisTurn: false,
      unitId: null,
      woundedTurns: 0,
    };
  }

  const windRoll = nextInt(rngState, 0, 5);
  const activeFactionIndex = Math.max(0, factionOrder.indexOf(playerFactionId));

  const state: GameState = {
    version: GAME_STATE_VERSION,
    scenarioId: scenario.id,
    seed,
    rngState: windRoll.nextState,
    turn: 1,
    year: scenario.year,
    month: scenario.month,
    decade: scenario.decade,
    wind: windRoll.value as WindDirection,
    activeFactionIndex,
    factionOrder,
    map: buildHexMapData(scenario),
    factions,
    cities,
    officers,
    units: {},
    fires: {},
    fireTraps: {},
    winnerFactionId: null,
    nextEntityId: 1,
    logs: [],
  };

  appendLog(
    state,
    'system',
    playerFactionId,
    `${scenario.year}년 ${scenario.month}월 상순, ${scenario.name} 시나리오가 시작되었습니다. (풍향: ${WIND_LABELS[state.wind]})`,
  );

  return state;
}

export function getActiveFactionId(state: GameState): string {
  return state.factionOrder[state.activeFactionIndex]!;
}

export function appendLog(
  state: GameState,
  category: GameLogEntry['category'],
  factionId: string | null,
  message: string,
): GameLogEntry {
  const entry: GameLogEntry = {
    id: state.nextEntityId,
    turn: state.turn,
    year: state.year,
    month: state.month,
    decade: state.decade,
    factionId,
    category,
    message,
  };
  state.nextEntityId += 1;
  state.logs.push(entry);
  if (state.logs.length > MAX_LOG_ENTRIES) {
    state.logs.splice(0, state.logs.length - MAX_LOG_ENTRIES);
  }
  return entry;
}

export function checkVictoryCondition(state: GameState): string | null {
  const aliveFactions = new Set<string>();
  for (const city of Object.values(state.cities)) {
    aliveFactions.add(city.factionId);
  }

  for (const faction of Object.values(state.factions)) {
    if (!aliveFactions.has(faction.id)) {
      faction.eliminated = true;
    }
  }

  if (aliveFactions.size === 1) {
    const winner = Array.from(aliveFactions)[0]!;
    if (state.winnerFactionId !== winner) {
      state.winnerFactionId = winner;
      appendLog(
        state,
        'capture',
        winner,
        `${state.factions[winner]?.name ?? winner}이(가) 중원을 통일했습니다!`,
      );
    }
    return winner;
  }

  return state.winnerFactionId;
}

export type GameCommand =
  | {
      type: 'build_facility';
      cityId: string;
      plotCoord: HexCoord;
      facilityType: FacilityType;
      officerId?: string;
    }
  | {
      type: 'merge_facilities';
      cityId: string;
      targetCoord: HexCoord;
      sourceCoord: HexCoord;
      officerId?: string;
    }
  | { type: 'recruit'; cityId: string; officerId?: string }
  | { type: 'train'; cityId: string; officerId?: string }
  | { type: 'patrol'; cityId: string; officerId?: string }
  | {
      type: 'transport';
      fromCityId: string;
      toCityId: string;
      payload: TransportPayload;
      officerId?: string;
    }
  | {
      type: 'march_unit';
      cityId: string;
      officerIds: string[];
      branch: UnitBranch;
      troops: number;
      food?: number;
      spawnCoord?: HexCoord;
    }
  | { type: 'move_unit'; unitId: string; destination: HexCoord }
  | { type: 'attack_unit'; attackerId: string; defenderId: string }
  | { type: 'use_tactic'; attackerId: string; defenderId: string; tacticId: TacticId }
  | { type: 'attack_city'; attackerId: string; cityId: string }
  | { type: 'cast_fire'; casterId: string; targetCoord: HexCoord }
  | { type: 'cast_confuse'; casterId: string; targetId: string }
  | { type: 'place_fire_trap'; unitId: string; targetCoord: HexCoord; kind: 'orb' | 'inferno' }
  | { type: 'return_to_city'; unitId: string; cityId: string }
  | { type: 'wait_unit'; unitId: string }
  | { type: 'end_turn' };

export interface CommandResult {
  ok: boolean;
  state: GameState;
  error?: string;
  events: GameLogEntry[];
}

function advanceCalendar(state: GameState): void {
  state.turn += 1;
  if (state.decade < 3) {
    state.decade = (state.decade + 1) as 1 | 2 | 3;
  } else {
    state.decade = 1;
    if (state.month < 12) {
      state.month += 1;
    } else {
      state.month = 1;
      state.year += 1;
    }
  }

  // Wind shifts slowly (60% stay, 40% shift by -1 or +1 direction)
  const roll = nextInt(state.rngState, 0, 9);
  state.rngState = roll.nextState;
  if (roll.value >= 6) {
    const delta = roll.value % 2 === 0 ? 1 : 5;
    state.wind = ((state.wind + delta) % 6) as WindDirection;
  }
}

function advanceToNextFactionTurn(
  state: GameState,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): void {
  const count = state.factionOrder.length;
  let wrapped = false;
  let nextIdx = state.activeFactionIndex;

  for (let step = 0; step < count; step += 1) {
    nextIdx = (nextIdx + 1) % count;
    if (nextIdx === 0) {
      wrapped = true;
    }
    const candidateId = state.factionOrder[nextIdx]!;
    const candidate = state.factions[candidateId];
    if (candidate && !candidate.eliminated) {
      break;
    }
  }

  state.activeFactionIndex = nextIdx;

  if (wrapped) {
    advanceFiresOnRoundEnd(state, pushLog, (u, d) => handleUnitDestroyed(state, u, d, pushLog));
    advanceCalendar(state);
  }

  const nextFactionId = getActiveFactionId(state);
  processFactionTurnStart(state, nextFactionId, pushLog, (u) =>
    handleUnitDestroyed(state, u, undefined, pushLog),
  );
  checkVictoryCondition(state);
}

function cloneMutableGameState(state: GameState): GameState {
  return {
    ...state,
    factionOrder: [...state.factionOrder],
    // state.map is immutable after scenario creation; share by reference for fast simulation
    map: state.map,
    factions: structuredClone(state.factions),
    cities: structuredClone(state.cities),
    officers: structuredClone(state.officers),
    units: structuredClone(state.units),
    fires: structuredClone(state.fires),
    fireTraps: structuredClone(state.fireTraps),
    logs: state.logs.slice(),
  };
}

/**
 * Pure, immutable-style command dispatcher.
 * Clones mutable state before mutation so rejected commands never corrupt caller state.
 */
export function dispatchCommand(currentState: GameState, command: GameCommand): CommandResult {
  if (currentState.winnerFactionId !== null) {
    return {
      ok: false,
      state: currentState,
      error: '이미 승패가 결정된 게임입니다.',
      events: [],
    };
  }

  const next = cloneMutableGameState(currentState);
  const activeFactionId = getActiveFactionId(next);
  const newEvents: GameLogEntry[] = [];
  const pushLog = (
    category: GameLogEntry['category'],
    factionId: string | null,
    message: string,
  ): void => {
    newEvents.push(appendLog(next, category, factionId, message));
  };

  const fail = (error?: string): CommandResult => ({
    ok: false,
    state: currentState,
    error: error ?? '명령을 실행할 수 없습니다.',
    events: [],
  });

  switch (command.type) {
    case 'build_facility': {
      const res = buildFacility(
        next,
        activeFactionId,
        command.cityId,
        command.plotCoord,
        command.facilityType,
        command.officerId,
        pushLog,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'merge_facilities': {
      const res = mergeFacilities(
        next,
        activeFactionId,
        command.cityId,
        command.targetCoord,
        command.sourceCoord,
        command.officerId,
        pushLog,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'recruit': {
      const res = recruitTroops(next, activeFactionId, command.cityId, command.officerId, pushLog);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'train': {
      const res = trainTroops(next, activeFactionId, command.cityId, command.officerId, pushLog);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'patrol': {
      const res = patrolCity(next, activeFactionId, command.cityId, command.officerId, pushLog);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'transport': {
      const res = transportResources(
        next,
        activeFactionId,
        command.fromCityId,
        command.toCityId,
        command.payload,
        command.officerId,
        pushLog,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'march_unit': {
      const res = marchUnit(
        next,
        {
          factionId: activeFactionId,
          cityId: command.cityId,
          officerIds: command.officerIds,
          branch: command.branch,
          troops: command.troops,
          food: command.food,
          spawnCoord: command.spawnCoord,
        },
        pushLog,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'move_unit': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const res = moveUnit(next, command.unitId, command.destination);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'attack_unit': {
      const unit = next.units[command.attackerId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const res = executeUnitAttack(next, command.attackerId, command.defenderId, undefined, pushLog);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'use_tactic': {
      const unit = next.units[command.attackerId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const res = executeUnitAttack(
        next,
        command.attackerId,
        command.defenderId,
        command.tacticId,
        pushLog,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'attack_city': {
      const unit = next.units[command.attackerId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const res = executeCityAttack(next, command.attackerId, command.cityId, pushLog);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'cast_fire': {
      const caster = next.units[command.casterId];
      if (!caster || caster.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      if (caster.acted || caster.confusedTurns > 0) {
        return fail('이미 행동했거나 혼란 상태인 부대입니다.');
      }
      if (hexDistance(caster.coord, command.targetCoord) > 2) {
        return fail('화계 사거리(2칸) 밖입니다.');
      }
      if (caster.morale < FIRE_CAST_MORALE_COST) {
        return fail(`기력이 부족합니다 (필요: ${FIRE_CAST_MORALE_COST}).`);
      }
      const tile = getTile(next.map, command.targetCoord);
      if (!tile || !isFlammableTerrain(tile.terrain)) {
        return fail('화계를 걸 수 없는 지형입니다.');
      }
      caster.morale -= FIRE_CAST_MORALE_COST;
      caster.acted = true;
      executeFireIgnite(
        next,
        command.targetCoord,
        caster,
        pushLog,
        (u, d) => handleUnitDestroyed(next, u, d, pushLog),
      );
      break;
    }

    case 'cast_confuse': {
      const caster = next.units[command.casterId];
      if (!caster || caster.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const res = executeConfuse(next, command.casterId, command.targetId, pushLog);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'place_fire_trap': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const res = placeFireTrap(next, command.unitId, command.targetCoord, command.kind);
      if (!res.ok) return fail(res.error);
      pushLog(
        'fire',
        activeFactionId,
        `${command.kind === 'inferno' ? '업화구' : '화구'}를 설치했습니다.`,
      );
      break;
    }

    case 'return_to_city': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const res = returnUnitToCity(next, command.unitId, command.cityId, pushLog);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'wait_unit': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      unit.acted = true;
      break;
    }

    case 'end_turn': {
      advanceToNextFactionTurn(next, pushLog);
      break;
    }
  }

  checkVictoryCondition(next);

  return {
    ok: true,
    state: next,
    events: newEvents,
  };
}

export function serializeGameState(state: GameState): string {
  return JSON.stringify(state);
}

export function deserializeGameState(json: string): { ok: true; state: GameState } | { ok: false; error: string } {
  let parsed: unknown;
  try {
    parsed = JSON.parse(json);
  } catch {
    return { ok: false, error: '저장 데이터가 올바른 JSON 형식이 아닙니다.' };
  }

  if (!parsed || typeof parsed !== 'object') {
    return { ok: false, error: '저장 데이터 형식이 손상되었습니다.' };
  }

  const candidate = parsed as Partial<GameState>;
  if (candidate.version !== GAME_STATE_VERSION) {
    return { ok: false, error: `지원하지 않는 저장 버전입니다 (${String(candidate.version)}).` };
  }
  if (
    typeof candidate.scenarioId !== 'string' ||
    typeof candidate.turn !== 'number' ||
    typeof candidate.rngState !== 'number' ||
    !Array.isArray(candidate.factionOrder) ||
    candidate.factionOrder.length === 0 ||
    !candidate.map ||
    typeof candidate.map !== 'object' ||
    !candidate.factions ||
    !candidate.cities ||
    !candidate.officers ||
    !candidate.units ||
    !candidate.fires ||
    !candidate.fireTraps
  ) {
    return { ok: false, error: '저장 데이터에 필수 게임 상태 필드가 누락되었습니다.' };
  }

  return { ok: true, state: candidate as GameState };
}
