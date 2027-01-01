import {
  estimateUnitAttack,
  executeCityAttack,
  executeConfuse,
  executeUnitAttack,
  getAvailableTacticsForUnit,
  getUnitDerivedStats,
  getUnitReachableHexes,
  moveUnit,
  previewConfuseAsKnown,
  returnUnitToCity,
  TACTIC_CATALOG,
  type TacticId,
} from './combat';
import { getUnitDisposition, knowsUnitDisposition, learnUnitDisposition } from './disposition';
import { computeTravelCostField, getTile, hexDistance, hexKey } from './hex';
import { evaluateMoveModifiers } from './traits';
import type {
  CityState,
  CommandVisualEvent,
  GameLogEntry,
  GameState,
  HexCoord,
  UnitOrder,
  UnitState,
} from './types';

export interface UnitOrderSummary {
  valid: boolean;
  label: string;
  shortLabel: string;
  targetCoord: HexCoord | null;
}

export function validateUnitOrder(
  state: GameState,
  factionId: string,
  order: UnitOrder | null | undefined,
): { ok: boolean; error?: string } {
  if (!order) return { ok: true };
  switch (order.kind) {
    case 'attack_city': {
      const city = state.cities[order.targetCityId];
      if (!city) return { ok: false, error: '목표 거점을 찾을 수 없습니다.' };
      if (city.factionId === factionId) {
        return { ok: false, error: '아군 거점은 공략 목표로 지정할 수 없습니다.' };
      }
      return { ok: true };
    }
    case 'enter_city': {
      const city = state.cities[order.targetCityId];
      if (!city) return { ok: false, error: '목표 거점을 찾을 수 없습니다.' };
      if (city.factionId !== factionId) {
        return { ok: false, error: '입성 목표는 아군 거점만 지정할 수 있습니다.' };
      }
      return { ok: true };
    }
    case 'destroy_unit': {
      const target = state.units[order.targetUnitId];
      if (!target || target.troops <= 0) {
        return { ok: false, error: '목표 적 부대를 찾을 수 없습니다.' };
      }
      if (target.factionId === factionId) {
        return { ok: false, error: '아군 부대는 섬멸 목표로 지정할 수 없습니다.' };
      }
      return { ok: true };
    }
    case 'move_to': {
      const tile = getTile(state.map, order.coord);
      if (!tile) return { ok: false, error: '지도 밖은 목표로 지정할 수 없습니다.' };
      if (tile.terrain === 'mountain' || tile.terrain === 'river') {
        return { ok: false, error: '부대가 설 수 없는 지형입니다.' };
      }
      return { ok: true };
    }
    default:
      return { ok: false, error: '지원하지 않는 부대 목표입니다.' };
  }
}

/** 지도에서 누른 칸을 부대 목표로 바꾼다: 적 부대 → 섬멸, 적 거점 → 공략, 아군 거점 → 입성, 빈 칸 → 이동. */
export function resolveOrderForHex(
  state: GameState,
  factionId: string,
  coord: HexCoord,
): UnitOrder {
  const key = hexKey(coord);
  const unit = Object.values(state.units).find((u) => u.troops > 0 && hexKey(u.coord) === key);
  if (unit && unit.factionId !== factionId) {
    return { kind: 'destroy_unit', targetUnitId: unit.id };
  }
  const city = Object.values(state.cities).find((c) => hexKey(c.coord) === key);
  if (city) {
    return city.factionId === factionId
      ? { kind: 'enter_city', targetCityId: city.id }
      : { kind: 'attack_city', targetCityId: city.id };
  }
  return { kind: 'move_to', coord: { ...coord } };
}

export function getUnitOrderSummary(
  state: GameState,
  factionId: string,
  order: UnitOrder | null | undefined,
): UnitOrderSummary | null {
  if (!order) return null;
  const done = (label: string, targetCoord: HexCoord | null): UnitOrderSummary => ({
    valid: false,
    label,
    shortLabel: '목표 완료',
    targetCoord,
  });

  if (order.kind === 'move_to') {
    return {
      valid: true,
      label: '지정한 위치로 이동',
      shortLabel: '이동',
      targetCoord: { ...order.coord },
    };
  }

  if (order.kind === 'attack_city' || order.kind === 'enter_city') {
    const city = state.cities[order.targetCityId];
    const coord = city ? { ...city.coord } : null;
    const name = city?.name ?? '알 수 없음';
    const entering = order.kind === 'enter_city';
    if (!city || (city.factionId === factionId) !== entering) {
      return done(entering ? `${name} 입성 (불가)` : `${name} 거점 공략 (완료)`, coord);
    }
    return {
      valid: true,
      label: entering ? `${name} 입성` : `${name} 거점 공략`,
      shortLabel: entering ? `입성:${name}` : `공략:${name}`,
      targetCoord: coord,
    };
  }

  const targetUnit = state.units[order.targetUnitId];
  if (!targetUnit || targetUnit.troops <= 0 || targetUnit.factionId === factionId) {
    return done('적 부대 섬멸 (완료)', null);
  }
  const enemyLeader = state.officers[targetUnit.officerIds[0]!]?.name ?? targetUnit.id;
  return {
    valid: true,
    label: `${enemyLeader} 부대 섬멸`,
    shortLabel: `섬멸:${enemyLeader.slice(0, 2)}`,
    targetCoord: { ...targetUnit.coord },
  };
}

/** 기책은 통할 만하면 싸우기 전에 혼란 계략을 쓴다. */
const TRICK_MIN_CHANCE = 0.6;

function canTrick(state: GameState, attacker: UnitState, defender: UnitState): boolean {
  if (!getUnitDisposition(state, attacker).auto.trick || defender.confusedTurns > 0) return false;
  const preview = previewConfuseAsKnown(state, attacker.id, defender.id);
  return preview.ok && !preview.immune && preview.successChance >= TRICK_MIN_CHANCE;
}

function engageEnemyWithBestAction(
  state: GameState,
  attacker: UnitState,
  defender: UnitState,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  visuals: CommandVisualEvent[],
): boolean {
  const dist = hexDistance(attacker.coord, defender.coord);
  const derived = getUnitDerivedStats(state, attacker);
  if (dist < 1 || dist > derived.attackRange) return false;

  if (canTrick(state, attacker, defender)) {
    return executeConfuse(state, attacker.id, defender.id, pushLog).ok;
  }

  const normalPreview = estimateUnitAttack(state, attacker.id, defender.id);
  let chosenTactic: TacticId | undefined;
  let bestScore = normalPreview.ok ? normalPreview.expectedDamage : 0;

  for (const tactic of getAvailableTacticsForUnit(attacker)) {
    if (dist < tactic.minRange || dist > tactic.maxRange) continue;
    const prev = estimateUnitAttack(state, attacker.id, defender.id, tactic.id);
    if (!prev.ok) continue;
    // Value tactic by expected damage weighted by success chance, with slight preference for charge/confuse
    const bonus = tactic.forcedMove || tactic.confuseChance ? 1.08 : 1.0;
    const score = prev.expectedDamage * prev.successChance * bonus;
    if (score > bestScore * 1.04) {
      bestScore = score;
      chosenTactic = tactic.id;
    }
  }

  const atkCoordBefore = { ...attacker.coord };
  const defCoordBefore = { ...defender.coord };
  const atkTroopsBefore = attacker.troops;
  const leaderOfficerId = attacker.officerIds[0] ?? '';
  const leaderName = state.officers[leaderOfficerId]?.name ?? attacker.id;

  const res = executeUnitAttack(state, attacker.id, defender.id, chosenTactic, pushLog);
  if (!res.ok) return false;

  const postAttacker = state.units[attacker.id];
  const postDefender = state.units[defender.id];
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
    attackerId: attacker.id,
    attackerFactionId: attacker.factionId,
    attackerBranch: attacker.branch,
    leaderOfficerId,
    leaderName,
    attackerCoord: atkCoordBefore,
    defenderCoord: defCoordBefore,
    damage: res.damageDealt ?? 0,
    counterDamage,
    crit: Boolean(res.crit),
    tacticId: chosenTactic,
    tacticName: chosenTactic ? TACTIC_CATALOG[chosenTactic].name : undefined,
    tacticSucceeded: Boolean(res.tacticSucceeded),
    forcedMoveTo,
  });
  return true;
}

function siegeTargetCity(
  state: GameState,
  attacker: UnitState,
  city: CityState,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  visuals: CommandVisualEvent[],
): { ok: boolean; captured: boolean } {
  const atkCoord = { ...attacker.coord };
  const cityCoord = { ...city.coord };
  const cityName = city.name;
  const troopsBefore = city.troops;
  const leaderOfficerId = attacker.officerIds[0] ?? '';
  const leaderName = state.officers[leaderOfficerId]?.name ?? attacker.id;

  const res = executeCityAttack(state, attacker.id, city.id, pushLog);
  if (!res.ok) return { ok: false, captured: false };

  const troopsAfter = state.cities[city.id]?.troops ?? 0;
  const captured = Boolean(res.captured);
  visuals.push({
    kind: 'siege',
    attackerId: attacker.id,
    attackerFactionId: attacker.factionId,
    leaderOfficerId,
    leaderName,
    attackerCoord: atkCoord,
    cityCoord,
    cityName,
    defenseDamage: res.defenseDamage ?? 0,
    troopsDamage: Math.max(0, troopsBefore - troopsAfter),
    captured,
  });
  return { ok: true, captured };
}

export interface ExecuteUnitOrderResult {
  ok: boolean;
  error?: string;
  moved: boolean;
  engaged: boolean;
  obstacleEngaged: boolean;
  orderCleared: boolean;
  /** 무엇을 왜 하는지. 진행하기 전 안내에 그대로 쓴다. */
  reason?: string;
}

/** 신중이 병력을 견줄 때와 의심이 낯선 적을 살필 때 보는 거리 */
const THREAT_RADIUS = 3;
const WATCH_RADIUS = 4;

export type AutoJudgement =
  | { kind: 'advance' }
  | { kind: 'retreat'; threats: UnitState[] }
  | { kind: 'watch'; strangers: UnitState[] }
  | { kind: 'stand'; enemy: UnitState }
  | { kind: 'chase'; enemy: UnitState; coord: HexCoord };

/**
 * 맡긴 부대가 이번 턴에 목표를 따를지, 기질대로 다른 행동을 할지 정한다.
 * 돌아가는 길(입성 목표)에는 끼어들지 않는다.
 */
export function judgeByDisposition(state: GameState, unit: UnitState): AutoJudgement {
  const order = unit.order;
  if (!order || order.kind === 'enter_city') return { kind: 'advance' };
  const { auto } = getUnitDisposition(state, unit);
  const range = getUnitDerivedStats(state, unit).attackRange;
  const byDistance = (a: UnitState, b: UnitState): number =>
    hexDistance(unit.coord, a.coord) - hexDistance(unit.coord, b.coord) || a.troops - b.troops;
  const enemies = Object.values(state.units)
    .filter((u) => u.troops > 0 && u.factionId !== unit.factionId)
    .sort(byDistance);
  const inRange = enemies.filter((e) => hexDistance(unit.coord, e.coord) <= range);

  if (auto.retreatRatio > 0) {
    const threats = enemies.filter((e) => hexDistance(unit.coord, e.coord) <= THREAT_RADIUS);
    const friends = Object.values(state.units).filter(
      (u) =>
        u.troops > 0 &&
        u.factionId === unit.factionId &&
        hexDistance(unit.coord, u.coord) <= THREAT_RADIUS,
    );
    const sum = (list: UnitState[]): number => list.reduce((total, u) => total + u.troops, 0);
    if (threats.length > 0 && sum(threats) > sum(friends) * auto.retreatRatio) {
      return { kind: 'retreat', threats };
    }
  }

  if (auto.watch && inRange.length === 0) {
    const strangers = enemies.filter(
      (e) =>
        hexDistance(unit.coord, e.coord) <= WATCH_RADIUS &&
        !knowsUnitDisposition(state, unit.factionId, e),
    );
    if (strangers.length > 0) return { kind: 'watch', strangers };
  }

  // 이동 목표의 부대는 먼저 싸움을 걸지 않는다.
  if (order.kind === 'move_to') return { kind: 'advance' };
  const targetUnitId = order.kind === 'destroy_unit' ? order.targetUnitId : null;

  if (auto.stand) {
    const enemy = inRange.find((e) => e.id !== targetUnitId);
    const targetInRange = inRange.some((e) => e.id === targetUnitId);
    if (enemy && !targetInRange) return { kind: 'stand', enemy };
  }

  if (auto.chase) {
    const targetCity = order.kind === 'attack_city' ? state.cities[order.targetCityId] : undefined;
    if (targetCity && hexDistance(unit.coord, targetCity.coord) <= 1) return { kind: 'advance' };
    const spots = [
      { coord: unit.coord, cost: 0, canEndHere: true },
      ...getUnitReachableHexes(state, unit.id).values(),
    ].filter((spot) => spot.canEndHere && !state.fires[hexKey(spot.coord)]);
    const reach = (enemy: UnitState): { coord: HexCoord; cost: number } | undefined =>
      spots
        .filter((spot) => {
          const d = hexDistance(spot.coord, enemy.coord);
          return d >= 1 && d <= range;
        })
        .sort((a, b) => a.cost - b.cost)[0];
    const target = enemies.find((e) => e.id === targetUnitId);
    if (target && reach(target)) return { kind: 'advance' };
    for (const enemy of enemies.filter((e) => e.troops < unit.troops).sort((a, b) => a.troops - b.troops)) {
      const spot = reach(enemy);
      if (spot) return { kind: 'chase', enemy, coord: { ...spot.coord } };
    }
  }

  return { kind: 'advance' };
}

/** 적에게서 멀어지고 아군 거점에 가까워지는 칸. 지금보다 나은 칸이 없으면 null. */
function findRetreatHex(state: GameState, unit: UnitState, threats: UnitState[]): HexCoord | null {
  const homes = Object.values(state.cities).filter((c) => c.factionId === unit.factionId);
  const score = (coord: HexCoord): number => {
    const gap = Math.min(...threats.map((t) => hexDistance(coord, t.coord)));
    const home = homes.length ? Math.min(...homes.map((c) => hexDistance(coord, c.coord))) : 0;
    return gap * 3 - home;
  };
  let best: HexCoord | null = null;
  let bestScore = score(unit.coord);
  for (const info of getUnitReachableHexes(state, unit.id).values()) {
    if (!info.canEndHere || state.fires[hexKey(info.coord)]) continue;
    const s = score(info.coord);
    if (s > bestScore) {
      bestScore = s;
      best = info.coord;
    }
  }
  return best ? { ...best } : null;
}

/**
 * Executes one turn of a unit's assigned goal.
 * - Advances toward the target along the cheapest multi-turn route (around rivers and mountains).
 * - Attacks primary target when in range.
 * - Automatically treats any intercepting/adjacent enemy unit encountered along the route
 *   as an obstacle and fights through it. `move_to` and `enter_city` never pick fights.
 */
export function executeUnitOrder(
  state: GameState,
  unitId: string,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  visuals: CommandVisualEvent[],
): ExecuteUnitOrderResult {
  const unit = state.units[unitId];
  if (!unit || unit.troops <= 0) {
    return {
      ok: false,
      error: '유효하지 않은 부대입니다.',
      moved: false,
      engaged: false,
      obstacleEngaged: false,
      orderCleared: false,
    };
  }
  if (!unit.order) {
    return {
      ok: false,
      error: '설정된 목표가 없습니다.',
      moved: false,
      engaged: false,
      obstacleEngaged: false,
      orderCleared: false,
    };
  }
  if (unit.acted || unit.confusedTurns > 0) {
    return {
      ok: false,
      error: '이미 행동했거나 혼란 상태인 부대입니다.',
      moved: false,
      engaged: false,
      obstacleEngaged: false,
      orderCleared: false,
    };
  }

  const leaderName = state.officers[unit.officerIds[0]!]?.name ?? unit.id;
  const derived = getUnitDerivedStats(state, unit);
  const order = unit.order;

  let targetCity: CityState | null = null;
  let targetUnit: UnitState | null = null;
  let homeCity: CityState | null = null;
  let targetCoord: HexCoord;
  const peaceful = order.kind === 'move_to' || order.kind === 'enter_city';

  if (order.kind === 'move_to') {
    targetCoord = order.coord;
  } else if (order.kind === 'enter_city') {
    const city = state.cities[order.targetCityId];
    if (!city || city.factionId !== unit.factionId) {
      unit.order = null;
      pushLog(
        'system',
        unit.factionId,
        `${city?.name ?? '목표 거점'}을(를) 잃어 ${leaderName} 부대가 그 자리에 멈춥니다. 새 목표를 정해 주세요.`,
      );
      return { ok: true, moved: false, engaged: false, obstacleEngaged: false, orderCleared: true };
    }
    homeCity = city;
    targetCoord = city.coord;
  } else if (order.kind === 'attack_city') {
    const city = state.cities[order.targetCityId];
    if (!city || city.factionId === unit.factionId) {
      unit.order = null;
      pushLog(
        'system',
        unit.factionId,
        `${leaderName} 부대의 목표 거점(${city?.name ?? order.targetCityId})이 이미 확보되어 자유 행동으로 전환합니다.`,
      );
      return {
        ok: true,
        moved: false,
        engaged: false,
        obstacleEngaged: false,
        orderCleared: true,
      };
    }
    targetCity = city;
    targetCoord = city.coord;
  } else {
    const enemy = state.units[order.targetUnitId];
    if (!enemy || enemy.troops <= 0 || enemy.factionId === unit.factionId) {
      unit.order = null;
      pushLog(
        'system',
        unit.factionId,
        `${leaderName} 부대의 섬멸 목표 부대가 이미 소멸되어 자유 행동으로 전환합니다.`,
      );
      return {
        ok: true,
        moved: false,
        engaged: false,
        obstacleEngaged: false,
        orderCleared: true,
      };
    }
    targetUnit = enemy;
    targetCoord = enemy.coord;
  }

  let moved = false;
  let engaged = false;
  let obstacleEngaged = false;
  let orderCleared = false;
  const nameOf = (u: UnitState): string => state.officers[u.officerIds[0]!]?.name ?? u.id;
  const disposition = getUnitDisposition(state, unit);
  const marchTo = (coord: HexCoord): boolean => {
    const res = moveUnit(state, unit.id, coord);
    if (!res.ok || !res.path || res.path.length < 2) return false;
    visuals.push({
      kind: 'move',
      unitId: unit.id,
      factionId: unit.factionId,
      branch: unit.branch,
      leaderName,
      path: res.path,
      stoppedByZoc: Boolean(res.stoppedByZoc),
    });
    return true;
  };
  const engageReason = (enemy: UnitState, otherwise: string): string =>
    canTrick(state, unit, enemy) ? `${nameOf(enemy)} 부대를 계략으로 흔들려 합니다` : otherwise;

  /** 이동·입성 목표의 도착 처리. 목표 칸이 막혀 있으면 바로 옆 칸도 도착으로 본다. */
  const settlePeacefulArrival = (): boolean => {
    const self = state.units[unit.id];
    if (!self) return false;
    const dist = hexDistance(self.coord, targetCoord);
    if (homeCity) {
      return dist <= 1 && returnUnitToCity(state, self.id, homeCity.id, pushLog).ok;
    }
    const occupied = Object.values(state.units).some(
      (u) => u.id !== self.id && u.troops > 0 && hexKey(u.coord) === hexKey(targetCoord),
    );
    if (dist > 0 && !(dist === 1 && occupied)) return false;
    self.order = null;
    self.acted = true;
    pushLog('system', self.factionId, `${leaderName} 부대가 목표 위치에 도착했습니다.`);
    return true;
  };

  if (peaceful && settlePeacefulArrival()) {
    return {
      ok: true,
      moved,
      engaged,
      obstacleEngaged,
      orderCleared: true,
      reason: homeCity ? `${homeCity.name}에 들어가려 합니다` : '목표 위치에 도착했습니다',
    };
  }

  // Step 0: 기질에 따라 목표보다 먼저 할 일이 있는지 본다.
  const judgement = judgeByDisposition(state, unit);
  if (judgement.kind === 'retreat') {
    const retreat = findRetreatHex(state, unit, judgement.threats);
    if (retreat && marchTo(retreat)) {
      unit.acted = true;
      pushLog(
        'combat',
        unit.factionId,
        `${leaderName} 부대(${disposition.name})가 병력이 밀리는 것을 보고 물러났습니다.`,
      );
      return {
        ok: true,
        moved: true,
        engaged,
        obstacleEngaged,
        orderCleared,
        reason: '가까운 적의 병력이 많아 물러나려 합니다',
      };
    }
  } else if (judgement.kind === 'watch') {
    const learned = judgement.strangers
      .filter((s) => learnUnitDisposition(state, unit.factionId, s))
      .map((s) => `${nameOf(s)}: ${getUnitDisposition(state, s).name}`);
    unit.acted = true;
    pushLog(
      'system',
      unit.factionId,
      `${leaderName} 부대(${disposition.name})가 멈춰 적장의 기질을 알아냈습니다. (${learned.join(', ')})`,
    );
    return {
      ok: true,
      moved,
      engaged,
      obstacleEngaged,
      orderCleared,
      reason: `${nameOf(judgement.strangers[0]!)}의 속을 몰라 멈춰 살피려 합니다`,
    };
  } else if (judgement.kind === 'stand') {
    const reason = engageReason(
      judgement.enemy,
      `자리를 지키며 ${nameOf(judgement.enemy)} 부대와 맞서려 합니다`,
    );
    engaged = engageEnemyWithBestAction(state, unit, judgement.enemy, pushLog, visuals);
    return { ok: true, moved, engaged, obstacleEngaged: engaged, orderCleared, reason };
  } else if (judgement.kind === 'chase') {
    const reason = `약해 보이는 ${nameOf(judgement.enemy)} 부대를 쫓으려 합니다`;
    if (hexKey(judgement.coord) !== hexKey(unit.coord)) moved = marchTo(judgement.coord);
    pushLog(
      'combat',
      unit.factionId,
      `${leaderName} 부대(${disposition.name})가 ${nameOf(judgement.enemy)} 부대를 보고 쫓아갑니다!`,
    );
    engaged = engageEnemyWithBestAction(state, unit, judgement.enemy, pushLog, visuals);
    return { ok: true, moved, engaged, obstacleEngaged: engaged, orderCleared, reason };
  }

  // Step 1: Already in range of primary target? Attack immediately!
  if (targetUnit && hexDistance(unit.coord, targetUnit.coord) <= derived.attackRange) {
    const reason = engageReason(targetUnit, `${nameOf(targetUnit)} 부대를 공격하려 합니다`);
    engaged = engageEnemyWithBestAction(state, unit, targetUnit, pushLog, visuals);
    const postTarget = state.units[targetUnit.id];
    if (!postTarget || postTarget.troops <= 0) {
      const aliveSelf = state.units[unit.id];
      if (aliveSelf) aliveSelf.order = null;
      orderCleared = true;
      pushLog('combat', unit.factionId, `${leaderName} 부대가 섬멸 목표를 완수했습니다!`);
    }
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared, reason };
  }

  if (targetCity && hexDistance(unit.coord, targetCity.coord) === 1) {
    const siege = siegeTargetCity(state, unit, targetCity, pushLog, visuals);
    engaged = siege.ok;
    if (siege.captured) {
      const aliveSelf = state.units[unit.id];
      if (aliveSelf) aliveSelf.order = null;
      orderCleared = true;
    }
    return {
      ok: true,
      moved,
      engaged,
      obstacleEngaged,
      orderCleared,
      reason: `${targetCity.name}의 성벽을 공격하려 합니다`,
    };
  }

  // Step 2: March toward target using remainingMove
  if (unit.remainingMove > 0) {
    const reachable = getUnitReachableHexes(state, unit.id);
    const currentDist = hexDistance(unit.coord, targetCoord);
    const currentKey = hexKey(unit.coord);
    const moveMods = evaluateMoveModifiers(derived.traitIds, unit.branch);
    const blockedCoords = new Set(
      Object.values(state.cities)
        .filter((c) => c.factionId !== unit.factionId)
        .map((c) => hexKey(c.coord)),
    );
    const costField = computeTravelCostField(state.map, targetCoord, {
      branch: unit.branch,
      ignoreForestPenalty: moveMods.ignoreForestPenalty,
      ignoreFordPenalty: moveMods.ignoreFordPenalty,
      allowMountain: moveMods.allowMountain,
      blockedCoords,
    });
    const travelCost = (key: string): number => costField.get(key) ?? Infinity;
    const currentCost = travelCost(currentKey);

    // Enemy units standing along or near the path toward the objective act as obstacles
    const blockingEnemies = Object.values(state.units).filter(
      (enemy) =>
        !peaceful &&
        enemy.troops > 0 &&
        enemy.factionId !== unit.factionId &&
        (!targetUnit || enemy.id !== targetUnit.id) &&
        hexDistance(enemy.coord, targetCoord) <= currentDist,
    );

    // Staying put is the baseline: a unit never wanders to a worse position just to use up movement.
    let bestCoord: HexCoord | null = null;
    let bestScore = Number.isFinite(currentCost)
      ? -currentCost * 25 + (state.fires[currentKey] ? -125 : 0)
      : -Infinity;

    for (const [key, info] of reachable.entries()) {
      if (key === currentKey || !info.canEndHere) continue;
      const cost = travelCost(key);
      if (!Number.isFinite(cost)) continue;
      const dist = hexDistance(info.coord, targetCoord);
      const onFirePenalty = state.fires[key] ? -125 : 0;

      let score = -cost * 25 - info.cost * 0.5 + onFirePenalty;

      if (targetCity && dist === 1) {
        score += 1000;
      } else if (targetUnit && dist <= derived.attackRange) {
        // Bow units prefer firing from range 2 if possible
        score += derived.attackRange === 2 && dist === 2 ? 1020 : 1000;
      } else {
        // If we encounter an enemy blocking the route toward our target, engage it as an obstacle!
        const engagesObstacle = blockingEnemies.some(
          (e) => hexDistance(info.coord, e.coord) <= derived.attackRange,
        );
        // 견수는 길에서 만난 적과만 싸우고 일부러 찾아가지 않는다.
        if (engagesObstacle && cost <= currentCost && !disposition.auto.stand) {
          score += 450;
        }
        // 기책은 비슷한 길이면 숲으로 다닌다.
        if (disposition.auto.trick && getTile(state.map, info.coord)?.terrain === 'forest') {
          score += 60;
        }
      }

      if (score > bestScore) {
        bestScore = score;
        bestCoord = info.coord;
      }
    }

    if (bestCoord) {
      moved = marchTo(bestCoord);
    }
  }

  // Re-fetch unit in case anything changed
  const postMoveUnit = state.units[unit.id];
  if (!postMoveUnit || postMoveUnit.troops <= 0 || postMoveUnit.acted) {
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared };
  }
  const goalLabel = homeCity
    ? `${homeCity.name}(으)로 돌아가려 합니다`
    : targetCity
      ? `${targetCity.name}(으)로 나아가려 합니다`
      : targetUnit
        ? `${nameOf(targetUnit)} 부대에게 다가가려 합니다`
        : '지정한 칸으로 가려 합니다';
  const marchReason = moved ? goalLabel : '길이 막혀 제자리에 있으려 합니다';

  if (peaceful) {
    if (settlePeacefulArrival()) orderCleared = true;
    else if (moved) postMoveUnit.acted = true;
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared, reason: marchReason };
  }

  // Step 3: Post-march engagement — Priority 1: Primary Target
  if (targetUnit) {
    const freshTarget = state.units[targetUnit.id];
    if (
      freshTarget &&
      freshTarget.troops > 0 &&
      hexDistance(postMoveUnit.coord, freshTarget.coord) <= derived.attackRange
    ) {
      const reason = engageReason(freshTarget, `${nameOf(freshTarget)} 부대를 공격하려 합니다`);
      engaged = engageEnemyWithBestAction(state, postMoveUnit, freshTarget, pushLog, visuals);
      const afterTarget = state.units[targetUnit.id];
      if (!afterTarget || afterTarget.troops <= 0) {
        const aliveSelf = state.units[unit.id];
        if (aliveSelf) aliveSelf.order = null;
        orderCleared = true;
        pushLog('combat', unit.factionId, `${leaderName} 부대가 섬멸 목표를 완수했습니다!`);
      }
      return { ok: true, moved, engaged, obstacleEngaged, orderCleared, reason };
    }
  }

  if (targetCity && hexDistance(postMoveUnit.coord, targetCity.coord) === 1) {
    const siege = siegeTargetCity(state, postMoveUnit, targetCity, pushLog, visuals);
    engaged = siege.ok;
    if (siege.captured) {
      const aliveSelf = state.units[unit.id];
      if (aliveSelf) aliveSelf.order = null;
      orderCleared = true;
    }
    return {
      ok: true,
      moved,
      engaged,
      obstacleEngaged,
      orderCleared,
      reason: `${targetCity.name}의 성벽을 공격하려 합니다`,
    };
  }

  // Step 4: Obstacle Auto-Battle!
  // Any enemy unit encountered within attack range along the route is treated as an obstacle and fought automatically.
  const obstacles = Object.values(state.units)
    .filter(
      (enemy) =>
        enemy.troops > 0 &&
        enemy.factionId !== postMoveUnit.factionId &&
        hexDistance(postMoveUnit.coord, enemy.coord) <= derived.attackRange,
    )
    .sort((a, b) => {
      // Prioritize enemies blocking the route toward targetCoord, then weaker units for quicker breakthrough
      const distDiff = hexDistance(a.coord, targetCoord) - hexDistance(b.coord, targetCoord);
      if (distDiff !== 0) return distDiff;
      return a.troops - b.troops;
    });

  const obstacle = obstacles[0];
  if (obstacle) {
    const obstacleLeader = state.officers[obstacle.officerIds[0]!]?.name ?? obstacle.id;
    pushLog(
      'combat',
      postMoveUnit.factionId,
      `${leaderName} 부대가 진군 중 조우한 ${obstacleLeader} 부대를 장애물로 판단해 자동 교전합니다!`,
    );
    const reason = engageReason(obstacle, `길을 막는 ${obstacleLeader} 부대와 싸우려 합니다`);
    engaged = engageEnemyWithBestAction(state, postMoveUnit, obstacle, pushLog, visuals);
    obstacleEngaged = engaged;
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared, reason };
  }

  // Completed autonomous march step for this turn
  if (moved) {
    postMoveUnit.acted = true;
  }

  return { ok: true, moved, engaged, obstacleEngaged, orderCleared, reason: marchReason };
}

/** 이번 턴에 직접 명령(이동·행동·대기)을 받은 부대인지. 받은 부대는 [진행] 때 자동으로 움직이지 않는다. */
export function isUnitCommanded(unit: UnitState): boolean {
  return unit.acted || Boolean(unit.moveOrigin);
}

export interface TurnPlan {
  /** 직접 명령을 받은 부대 */
  commanded: string[];
  /** 명령을 받지 않아 [진행] 때 목표대로 움직일 부대 */
  auto: string[];
  /** 명령도 목표도 없어 제자리에 머무를 부대 */
  idle: string[];
  /** 혼란으로 움직일 수 없는 부대 */
  disabled: string[];
}

export function getTurnPlan(state: GameState, factionId: string): TurnPlan {
  const plan: TurnPlan = { commanded: [], auto: [], idle: [], disabled: [] };
  for (const unit of Object.values(state.units)) {
    if (unit.factionId !== factionId || unit.troops <= 0) continue;
    if (isUnitCommanded(unit)) plan.commanded.push(unit.id);
    else if (unit.confusedTurns > 0) plan.disabled.push(unit.id);
    else if (getUnitOrderSummary(state, factionId, unit.order)?.valid) plan.auto.push(unit.id);
    else plan.idle.push(unit.id);
  }
  return plan;
}

export interface AutoStepPreview {
  unitId: string;
  /** 자동 이동을 마칠 칸 (움직이지 않으면 현재 칸) */
  coord: HexCoord;
  moves: boolean;
  /** 도착 후 교전 또는 공성 여부 */
  fights: boolean;
  /** 무엇을 왜 하려는지 */
  reason: string;
}

/**
 * 지금 [진행]을 누르면 자동 부대가 어디까지 가는지 실제 실행 함수로 계산한다. 원본 상태는 바꾸지 않는다.
 */
export function previewAutoSteps(state: GameState, factionId: string): AutoStepPreview[] {
  const plan = getTurnPlan(state, factionId);
  if (plan.auto.length === 0) return [];
  const sim: GameState = { ...structuredClone({ ...state, map: null, logs: [] }), map: state.map, logs: [] };
  const previews: AutoStepPreview[] = [];
  for (const unitId of plan.auto) {
    const before = sim.units[unitId];
    if (!before) continue;
    const start = { ...before.coord };
    const visuals: CommandVisualEvent[] = [];
    const res = executeUnitOrder(sim, unitId, () => undefined, visuals);
    const move = visuals.find((v) => v.kind === 'move');
    previews.push({
      unitId,
      coord: move ? { ...move.path[move.path.length - 1]! } : start,
      moves: Boolean(move),
      fights: res.engaged,
      reason: res.reason ?? '제자리에 있으려 합니다',
    });
  }
  return previews;
}

export function runFactionOrderedUnits(
  state: GameState,
  factionId: string,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  visuals: CommandVisualEvent[],
): number {
  let executedCount = 0;
  const unitIds = Object.values(state.units)
    .filter(
      (u) =>
        u.factionId === factionId &&
        u.troops > 0 &&
        !isUnitCommanded(u) &&
        u.confusedTurns === 0 &&
        Boolean(u.order),
    )
    .map((u) => u.id);

  for (const unitId of unitIds) {
    const unit = state.units[unitId];
    if (!unit || unit.troops <= 0 || unit.acted || !unit.order) continue;
    const res = executeUnitOrder(state, unitId, pushLog, visuals);
    if (res.ok && (res.moved || res.engaged || res.orderCleared)) {
      executedCount += 1;
    }
  }
  return executedCount;
}
