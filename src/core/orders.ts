import {
  executeCityAttack,
  executeUnitAttack,
  getAvailableTacticsForUnit,
  getUnitDerivedStats,
  getUnitReachableHexes,
  moveUnit,
  previewUnitAttack,
  TACTIC_CATALOG,
  type TacticId,
} from './combat';
import { hexDistance, hexKey } from './hex';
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
  if (order.kind === 'attack_city') {
    const city = state.cities[order.targetCityId];
    if (!city) return { ok: false, error: '목표 거점을 찾을 수 없습니다.' };
    if (city.factionId === factionId) {
      return { ok: false, error: '아군 거점은 공략 목표로 지정할 수 없습니다.' };
    }
    return { ok: true };
  }
  if (order.kind === 'destroy_unit') {
    const target = state.units[order.targetUnitId];
    if (!target || target.troops <= 0) {
      return { ok: false, error: '목표 적 부대를 찾을 수 없습니다.' };
    }
    if (target.factionId === factionId) {
      return { ok: false, error: '아군 부대는 섬멸 목표로 지정할 수 없습니다.' };
    }
    return { ok: true };
  }
  return { ok: false, error: '지원하지 않는 부대 목표입니다.' };
}

export function getUnitOrderSummary(
  state: GameState,
  factionId: string,
  order: UnitOrder | null | undefined,
): UnitOrderSummary | null {
  if (!order) return null;
  if (order.kind === 'attack_city') {
    const city = state.cities[order.targetCityId];
    if (!city || city.factionId === factionId) {
      return {
        valid: false,
        label: `${city?.name ?? '알 수 없음'} 거점 공략 (완료)`,
        shortLabel: '목표 완료',
        targetCoord: city ? { ...city.coord } : null,
      };
    }
    return {
      valid: true,
      label: `${city.name} 거점 공략`,
      shortLabel: `공략:${city.name}`,
      targetCoord: { ...city.coord },
    };
  }

  const targetUnit = state.units[order.targetUnitId];
  if (!targetUnit || targetUnit.troops <= 0 || targetUnit.factionId === factionId) {
    return {
      valid: false,
      label: '적 부대 섬멸 (완료)',
      shortLabel: '목표 완료',
      targetCoord: null,
    };
  }
  const enemyLeader = state.officers[targetUnit.officerIds[0]!]?.name ?? targetUnit.id;
  return {
    valid: true,
    label: `${enemyLeader} 부대 섬멸`,
    shortLabel: `섬멸:${enemyLeader.slice(0, 2)}`,
    targetCoord: { ...targetUnit.coord },
  };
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

  const normalPreview = previewUnitAttack(state, attacker.id, defender.id);
  let chosenTactic: TacticId | undefined;
  let bestScore = normalPreview.ok ? normalPreview.expectedDamage : 0;

  for (const tactic of getAvailableTacticsForUnit(attacker)) {
    if (dist < tactic.minRange || dist > tactic.maxRange) continue;
    const prev = previewUnitAttack(state, attacker.id, defender.id, tactic.id);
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
}

/**
 * Executes one turn of a unit's assigned mission (`attack_city` or `destroy_unit`).
 * - Advances toward the target along reachable hexes.
 * - Attacks primary target when in range.
 * - Automatically treats any intercepting/adjacent enemy unit encountered along the route
 *   as an obstacle and fights through it (RTK11-style autonomous march & combat).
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
  let targetCoord: HexCoord;

  if (order.kind === 'attack_city') {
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

  // Step 1: Already in range of primary target? Attack immediately!
  if (targetUnit && hexDistance(unit.coord, targetUnit.coord) <= derived.attackRange) {
    engaged = engageEnemyWithBestAction(state, unit, targetUnit, pushLog, visuals);
    const postTarget = state.units[targetUnit.id];
    if (!postTarget || postTarget.troops <= 0) {
      const aliveSelf = state.units[unit.id];
      if (aliveSelf) aliveSelf.order = null;
      orderCleared = true;
      pushLog('combat', unit.factionId, `${leaderName} 부대가 섬멸 목표를 완수했습니다!`);
    }
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared };
  }

  if (targetCity && hexDistance(unit.coord, targetCity.coord) === 1) {
    const siege = siegeTargetCity(state, unit, targetCity, pushLog, visuals);
    engaged = siege.ok;
    if (siege.captured) {
      const aliveSelf = state.units[unit.id];
      if (aliveSelf) aliveSelf.order = null;
      orderCleared = true;
    }
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared };
  }

  // Step 2: March toward target using remainingMove
  if (unit.remainingMove > 0) {
    const reachable = getUnitReachableHexes(state, unit.id);
    const currentDist = hexDistance(unit.coord, targetCoord);
    const currentKey = hexKey(unit.coord);

    // Enemy units standing along or near the path toward the objective act as obstacles
    const blockingEnemies = Object.values(state.units).filter(
      (enemy) =>
        enemy.troops > 0 &&
        enemy.factionId !== unit.factionId &&
        (!targetUnit || enemy.id !== targetUnit.id) &&
        hexDistance(enemy.coord, targetCoord) <= currentDist,
    );

    let bestCoord: HexCoord | null = null;
    let bestScore = -Infinity;

    for (const [key, info] of reachable.entries()) {
      if (key === currentKey) continue;
      const dist = hexDistance(info.coord, targetCoord);
      const onFirePenalty = state.fires[key] ? -25 : 0;

      let score = -dist * 100 - info.cost * 1.5 + onFirePenalty;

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
        if (engagesObstacle && dist <= currentDist) {
          score += 450;
        }
        if (dist >= currentDist && !engagesObstacle) {
          // Avoid wandering away unless escaping fire
          if (!state.fires[currentKey]) {
            score -= 500;
          }
        }
      }

      if (score > bestScore) {
        bestScore = score;
        bestCoord = info.coord;
      }
    }

    if (bestCoord) {
      const moveRes = moveUnit(state, unit.id, bestCoord);
      if (moveRes.ok && moveRes.path && moveRes.path.length >= 2) {
        moved = true;
        visuals.push({
          kind: 'move',
          unitId: unit.id,
          factionId: unit.factionId,
          branch: unit.branch,
          leaderName,
          path: moveRes.path,
          stoppedByZoc: Boolean(moveRes.stoppedByZoc),
        });
      }
    }
  }

  // Re-fetch unit in case anything changed
  const postMoveUnit = state.units[unit.id];
  if (!postMoveUnit || postMoveUnit.troops <= 0 || postMoveUnit.acted) {
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared };
  }

  // Step 3: Post-march engagement — Priority 1: Primary Target
  if (targetUnit) {
    const freshTarget = state.units[targetUnit.id];
    if (
      freshTarget &&
      freshTarget.troops > 0 &&
      hexDistance(postMoveUnit.coord, freshTarget.coord) <= derived.attackRange
    ) {
      engaged = engageEnemyWithBestAction(state, postMoveUnit, freshTarget, pushLog, visuals);
      const afterTarget = state.units[targetUnit.id];
      if (!afterTarget || afterTarget.troops <= 0) {
        const aliveSelf = state.units[unit.id];
        if (aliveSelf) aliveSelf.order = null;
        orderCleared = true;
        pushLog('combat', unit.factionId, `${leaderName} 부대가 섬멸 목표를 완수했습니다!`);
      }
      return { ok: true, moved, engaged, obstacleEngaged, orderCleared };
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
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared };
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
    engaged = engageEnemyWithBestAction(state, postMoveUnit, obstacle, pushLog, visuals);
    obstacleEngaged = engaged;
    return { ok: true, moved, engaged, obstacleEngaged, orderCleared };
  }

  // Completed autonomous march step for this turn
  if (moved) {
    postMoveUnit.acted = true;
  }

  return { ok: true, moved, engaged, obstacleEngaged, orderCleared };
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
        !u.acted &&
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
