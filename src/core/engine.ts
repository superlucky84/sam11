import { buildHexMapData, OFFICER_MAP } from '../data';
import { applyMoraleEvent } from './disposition';
import {
  executeCityAttack,
  executeConfuse,
  executeUnitAttack,
  getUnitDerivedStats,
  handleUnitDestroyed,
  marchUnit,
  moveUnit,
  returnUnitToCity,
  TACTIC_CATALOG,
  type TacticId,
} from './combat';
import {
  buildFacility,
  mergeFacilities,
  patrolCity,
  processFactionTurnStart,
  recruitTroops,
  rewardOfficer,
  searchCity,
  trainTroops,
  transferOfficers,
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
import {
  executeUnitOrder,
  getUnitOrderSummary,
  runFactionOrderedUnits,
  validateUnitOrder,
} from './orders';
import { getTile, hexDistance, hexKey, WIND_LABELS } from './hex';
import { createRngState, nextInt } from './rng';
import type {
  CityState,
  CommandVisualEvent,
  DefenseStance,
  FacilityType,
  FactionState,
  GameLogEntry,
  GameState,
  HexCoord,
  OfficerState,
  ScenarioDefinition,
  UnitBranch,
  UnitOrder,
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
    knownDispositions: {},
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
      officerIds?: string[];
    }
  | {
      type: 'merge_facilities';
      cityId: string;
      targetCoord: HexCoord;
      sourceCoord: HexCoord;
      officerId?: string;
      officerIds?: string[];
    }
  | { type: 'recruit'; cityId: string; officerId?: string; officerIds?: string[] }
  | { type: 'train'; cityId: string; officerId?: string; officerIds?: string[] }
  | { type: 'patrol'; cityId: string; officerId?: string; officerIds?: string[] }
  | {
      type: 'transport';
      fromCityId: string;
      toCityId: string;
      payload: TransportPayload;
      officerId?: string;
      officerIds?: string[];
    }
  | { type: 'transfer_officer'; fromCityId: string; toCityId: string; officerIds: string[] }
  | { type: 'reward_officer'; cityId: string; targetOfficerId: string }
  | { type: 'search_city'; cityId: string; officerIds?: string[] }
  | {
      type: 'march_unit';
      cityId: string;
      officerIds: string[];
      branch: UnitBranch;
      troops: number;
      food?: number;
      spawnCoord?: HexCoord;
      order?: UnitOrder | null;
    }
  | { type: 'set_unit_order'; unitId: string; order: UnitOrder | null }
  | { type: 'set_unit_stance'; unitId: string; stance: DefenseStance | null }
  | { type: 'execute_unit_order'; unitId: string }
  | { type: 'move_unit'; unitId: string; destination: HexCoord }
  | { type: 'undo_move'; unitId: string }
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
  visuals: CommandVisualEvent[];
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
    map: state.map,
    factions: structuredClone(state.factions),
    cities: structuredClone(state.cities),
    officers: structuredClone(state.officers),
    units: structuredClone(state.units),
    fires: structuredClone(state.fires),
    fireTraps: structuredClone(state.fireTraps),
    knownDispositions: structuredClone(state.knownDispositions),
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
      visuals: [],
    };
  }

  const next = cloneMutableGameState(currentState);
  const activeFactionId = getActiveFactionId(next);
  const newEvents: GameLogEntry[] = [];
  const visuals: CommandVisualEvent[] = [];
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
    visuals: [],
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
        command.officerIds,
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
        command.officerIds,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'recruit': {
      const res = recruitTroops(
        next,
        activeFactionId,
        command.cityId,
        command.officerId,
        pushLog,
        command.officerIds,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'train': {
      const res = trainTroops(
        next,
        activeFactionId,
        command.cityId,
        command.officerId,
        pushLog,
        command.officerIds,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'patrol': {
      const res = patrolCity(
        next,
        activeFactionId,
        command.cityId,
        command.officerId,
        pushLog,
        command.officerIds,
      );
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
        command.officerIds,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'transfer_officer': {
      const res = transferOfficers(
        next,
        activeFactionId,
        command.fromCityId,
        command.toCityId,
        command.officerIds,
        pushLog,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'reward_officer': {
      const res = rewardOfficer(
        next,
        activeFactionId,
        command.cityId,
        command.targetOfficerId,
        pushLog,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'search_city': {
      const res = searchCity(next, activeFactionId, command.cityId, command.officerIds, pushLog);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'march_unit': {
      if (command.order) {
        const orderCheck = validateUnitOrder(next, activeFactionId, command.order);
        if (!orderCheck.ok) return fail(orderCheck.error);
      }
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
          order: command.order ?? null,
        },
        pushLog,
      );
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'set_unit_order': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      if (command.order) {
        const orderCheck = validateUnitOrder(next, activeFactionId, command.order);
        if (!orderCheck.ok) return fail(orderCheck.error);
      }
      unit.order = command.order;
      const leaderName = next.officers[unit.officerIds[0]!]?.name ?? unit.id;
      const summary = getUnitOrderSummary(next, activeFactionId, command.order);
      pushLog(
        'system',
        activeFactionId,
        summary
          ? `${leaderName} 부대의 목표: ${summary.label}`
          : `${leaderName} 부대의 목표를 해제했습니다.`,
      );
      break;
    }

    case 'set_unit_stance': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      unit.stance = command.stance;
      break;
    }

    case 'execute_unit_order': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const res = executeUnitOrder(next, command.unitId, pushLog, visuals);
      if (!res.ok) return fail(res.error);
      break;
    }

    case 'move_unit': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const leaderName = next.officers[unit.officerIds[0]!]?.name ?? unit.id;
      if (unit.moveOrigin) {
        return fail('이번 턴에 이미 이동했습니다. 행동을 고르거나 이동을 취소하세요.');
      }
      const origin = { coord: { ...unit.coord }, remainingMove: unit.remainingMove };
      const res = moveUnit(next, command.unitId, command.destination);
      if (!res.ok) return fail(res.error);
      if (res.path && res.path.length >= 2) {
        unit.moveOrigin = origin;
        visuals.push({
          kind: 'move',
          unitId: unit.id,
          factionId: unit.factionId,
          branch: unit.branch,
          leaderName,
          path: res.path,
          stoppedByZoc: Boolean(res.stoppedByZoc),
        });
      }
      break;
    }

    case 'undo_move': {
      const unit = next.units[command.unitId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      if (!unit.moveOrigin || unit.acted) {
        return fail('취소할 이동이 없습니다.');
      }
      const originKey = hexKey(unit.moveOrigin.coord);
      const occupied = Object.values(next.units).some(
        (u) => u.id !== unit.id && u.troops > 0 && hexKey(u.coord) === originKey,
      );
      if (occupied) {
        return fail('원래 자리에 다른 부대가 있어 이동을 취소할 수 없습니다.');
      }
      unit.coord = { ...unit.moveOrigin.coord };
      unit.remainingMove = unit.moveOrigin.remainingMove;
      unit.moveOrigin = null;
      break;
    }

    case 'attack_unit':
    case 'use_tactic': {
      const attacker = next.units[command.attackerId];
      const defender = next.units[command.defenderId];
      if (!attacker || attacker.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const atkCoordBefore = { ...attacker.coord };
      const defCoordBefore = defender ? { ...defender.coord } : { ...attacker.coord };
      const atkTroopsBefore = attacker.troops;
      const leaderOfficerId = attacker.officerIds[0] ?? '';
      const leaderName = next.officers[leaderOfficerId]?.name ?? attacker.id;
      const tacticId = command.type === 'use_tactic' ? command.tacticId : undefined;

      const res = executeUnitAttack(
        next,
        command.attackerId,
        command.defenderId,
        tacticId,
        pushLog,
      );
      if (!res.ok) return fail(res.error);

      const postAttacker = next.units[command.attackerId];
      const postDefender = next.units[command.defenderId];
      const counterDamage = postAttacker
        ? Math.max(0, atkTroopsBefore - postAttacker.troops)
        : atkTroopsBefore;
      const forcedMoveTo =
        postDefender &&
        (postDefender.coord.q !== defCoordBefore.q || postDefender.coord.r !== defCoordBefore.r)
          ? { ...postDefender.coord }
          : null;

      visuals.push({
        kind: 'attack',
        attackerId: command.attackerId,
        attackerFactionId: activeFactionId,
        attackerBranch: attacker.branch,
        leaderOfficerId,
        leaderName,
        attackerCoord: atkCoordBefore,
        defenderCoord: defCoordBefore,
        damage: res.damageDealt ?? 0,
        counterDamage,
        crit: Boolean(res.crit),
        tacticId,
        tacticName: tacticId ? TACTIC_CATALOG[tacticId].name : undefined,
        tacticSucceeded: Boolean(res.tacticSucceeded),
        forcedMoveTo,
      });
      break;
    }

    case 'attack_city': {
      const unit = next.units[command.attackerId];
      const city = next.cities[command.cityId];
      if (!unit || unit.factionId !== activeFactionId) {
        return fail('현재 턴 세력의 부대가 아닙니다.');
      }
      const atkCoord = { ...unit.coord };
      const cityCoord = city ? { ...city.coord } : atkCoord;
      const cityName = city?.name ?? command.cityId;
      const troopsBefore = city?.troops ?? 0;
      const leaderOfficerId = unit.officerIds[0] ?? '';
      const leaderName = next.officers[leaderOfficerId]?.name ?? unit.id;

      const res = executeCityAttack(next, command.attackerId, command.cityId, pushLog);
      if (!res.ok) return fail(res.error);

      const troopsAfter = next.cities[command.cityId]?.troops ?? 0;
      visuals.push({
        kind: 'siege',
        attackerId: command.attackerId,
        attackerFactionId: activeFactionId,
        leaderOfficerId,
        leaderName,
        attackerCoord: atkCoord,
        cityCoord,
        cityName,
        defenseDamage: res.defenseDamage ?? 0,
        troopsDamage: Math.max(0, troopsBefore - troopsAfter),
        captured: Boolean(res.captured),
      });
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
      const trapCoordsBefore = new Map(
        Object.values(next.fireTraps).map((t) => [t.id, { ...t.coord }]),
      );
      const fireResult = executeFireIgnite(
        next,
        command.targetCoord,
        caster,
        pushLog,
        (u, d) => handleUnitDestroyed(next, u, d, pushLog),
      );
      if (
        next.units[caster.id] &&
        fireResult.unitDamages.some((d) => {
          const hit = currentState.units[d.unitId];
          return hit !== undefined && hit.factionId !== activeFactionId;
        })
      ) {
        applyMoraleEvent(next, caster, 'tacticHit');
      }
      visuals.push({
        kind: 'fire',
        origin: { ...command.targetCoord },
        ignitedCoords: fireResult.ignitedCoords,
        detonatedTraps: fireResult.detonatedTrapIds
          .map((id) => trapCoordsBefore.get(id))
          .filter((c): c is HexCoord => Boolean(c)),
        factionId: activeFactionId,
      });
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
      if (unit.acted) {
        return fail('이번 턴 행동을 마친 부대입니다.');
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
      unit.remainingMove = 0;
      break;
    }

    case 'end_turn': {
      if (next.factions[activeFactionId]?.isPlayer) {
        runFactionOrderedUnits(next, activeFactionId, pushLog, visuals);
        checkVictoryCondition(next);
        if (next.winnerFactionId !== null) {
          break;
        }
      }
      advanceToNextFactionTurn(next, pushLog);
      break;
    }
  }

  checkVictoryCondition(next);

  return {
    ok: true,
    state: next,
    events: newEvents,
    visuals,
  };
}

export function serializeGameState(state: GameState): string {
  return JSON.stringify(state);
}

export function deserializeGameState(
  json: string,
): { ok: true; state: GameState } | { ok: false; error: string } {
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

  const hydrated = candidate as GameState;
  // 기질이 없던 저장 파일은 장수 데이터의 기질로 채운다.
  hydrated.knownDispositions ??= {};
  for (const officer of Object.values(hydrated.officers)) {
    officer.disposition ??= OFFICER_MAP.get(officer.id)?.disposition ?? 'steadfast';
  }
  // Backward-compatible migration for v0.1/v0.2 saves lacking remainingMove or order
  for (const unit of Object.values(hydrated.units)) {
    if (typeof unit.remainingMove !== 'number') {
      unit.remainingMove = unit.acted ? 0 : getUnitDerivedStats(hydrated, unit).moveBudget;
    }
    if (unit.order === undefined) {
      unit.order = null;
    }
  }

  return { ok: true, state: hydrated };
}
