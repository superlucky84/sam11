import {
  BRANCH_LABELS,
  estimateUnitAttack,
  getAvailableTacticsForUnit,
  getUnitDerivedStats,
  getUnitReachableHexes,
  previewCityAttack,
  previewConfuseAsKnown,
  type TacticId,
} from './combat';
import {
  AP_COST,
  FACILITY_BUILD_GOLD,
  getMergeablePlotPairs,
  MERGE_GOLD_COST,
  PATROL_GOLD_COST,
  RECRUIT_GOLD_COST,
  TRAIN_GOLD_COST,
} from './domestic';
import { dispatchCommand, getActiveFactionId } from './engine';
import { FIRE_CAST_MORALE_COST, isFlammableTerrain, previewFireChain } from './fire';
import { findShortestPath, getTile, hexDistance, hexEqual, hexKey } from './hex';
import type {
  CityState,
  FacilityType,
  GameState,
  HexCoord,
  OfficerState,
  UnitBranch,
  UnitState,
} from './types';

export interface AiTurnReport {
  factionId: string;
  commandsExecuted: number;
  builtFacilities: number;
  mergedFacilities: number;
  marchedUnits: number;
  combatActions: number;
  citiesCaptured: number;
}

const APTITUDE_SCORE: Record<'S' | 'A' | 'B' | 'C', number> = { S: 4, A: 3, B: 2, C: 1 };

function getIdleOfficersInCity(state: GameState, cityId: string): OfficerState[] {
  return Object.values(state.officers).filter(
    (o) => o.cityId === cityId && o.unitId === null && o.woundedTurns === 0 && !o.actedThisTurn,
  );
}

function getEnemyCities(state: GameState, factionId: string): CityState[] {
  return Object.values(state.cities).filter((c) => c.factionId !== factionId);
}

function getEnemyUnits(state: GameState, factionId: string): UnitState[] {
  return Object.values(state.units).filter((u) => u.troops > 0 && u.factionId !== factionId);
}

function findNearestEnemyCity(state: GameState, from: HexCoord, factionId: string): CityState | null {
  const enemies = getEnemyCities(state, factionId);
  if (enemies.length === 0) return null;
  enemies.sort((a, b) => {
    const scoreA = hexDistance(from, a.coord) * 10 + (a.defense + a.troops * 0.2) * 0.004;
    const scoreB = hexDistance(from, b.coord) * 10 + (b.defense + b.troops * 0.2) * 0.004;
    return scoreA - scoreB;
  });
  return enemies[0] ?? null;
}

function pickBestFacilityToBuild(city: CityState): { plotCoord: HexCoord; type: FacilityType } | null {
  const emptyPlots = city.plots.filter((p) => p.facility === null);
  if (emptyPlots.length === 0) return null;

  const counts: Record<FacilityType, number> = {
    market: 0,
    farm: 0,
    barracks: 0,
    smith: 0,
    stable: 0,
  };
  for (const p of city.plots) {
    if (p.facility) {
      counts[p.facility.type] += p.facility.level;
    }
  }

  // Prioritize balanced economy & military production
  let chosenType: FacilityType = 'market';
  if (counts.market < 3) chosenType = 'market';
  else if (counts.farm < 3) chosenType = 'farm';
  else if (counts.barracks < 2) chosenType = 'barracks';
  else if (counts.smith < 2) chosenType = 'smith';
  else if (counts.stable < 2) chosenType = 'stable';
  else chosenType = counts.market <= counts.farm ? 'market' : 'farm';

  // Prefer an empty plot adjacent to an existing Lv1/Lv2 facility of the same type to set up merges!
  const mergeSetupPlot = emptyPlots.find((empty) =>
    city.plots.some(
      (existing) =>
        existing.facility &&
        existing.facility.type === chosenType &&
        existing.facility.level < 3 &&
        hexDistance(empty.coord, existing.coord) === 1,
    ),
  );

  return {
    plotCoord: (mergeSetupPlot ?? emptyPlots[0]!).coord,
    type: chosenType,
  };
}

function pickBestBranchForSquad(city: CityState, officers: OfficerState[], troops: number): UnitBranch {
  const branches: UnitBranch[] = ['cavalry', 'spear', 'halberd', 'bow', 'sword'];
  let bestBranch: UnitBranch = 'sword';
  let bestScore = -1;

  for (const branch of branches) {
    if (branch !== 'sword' && city.weapons[branch] < troops) continue;
    let bestApt = 1;
    for (const o of officers) {
      bestApt = Math.max(bestApt, APTITUDE_SCORE[o.aptitudes[branch]]);
    }
    const branchBonus = branch === 'sword' ? 0 : 2;
    const score = bestApt * 3 + branchBonus;
    if (score > bestScore) {
      bestScore = score;
      bestBranch = branch;
    }
  }
  return bestBranch;
}

function tryMarchFromCity(
  state: GameState,
  factionId: string,
  cityId: string,
  urgentDefense: boolean,
): { state: GameState; marched: boolean } {
  const city = state.cities[cityId];
  const faction = state.factions[factionId];
  if (!city || !faction || faction.ap < AP_COST.march) {
    return { state, marched: false };
  }

  const idle = getIdleOfficersInCity(state, cityId);
  if (idle.length === 0) return { state, marched: false };

  const minTroops = urgentDefense ? 2200 : 4200;
  const reserveTroops = urgentDefense ? 1200 : 2500;
  if (city.troops < minTroops + reserveTroops || city.food < 2500) {
    return { state, marched: false };
  }

  // Sort by combat effectiveness
  const sorted = [...idle].sort(
    (a, b) => b.stats.lead * 0.6 + b.stats.might * 0.4 - (a.stats.lead * 0.6 + a.stats.might * 0.4),
  );
  const leader = sorted[0]!;
  if (!urgentDefense && leader.stats.lead < 55 && leader.stats.might < 60) {
    return { state, marched: false };
  }

  const squadOfficers: OfficerState[] = [leader];
  // Pair a deputy with complementary high stat if spare officers remain in city
  if (sorted.length >= 3) {
    const deputy = sorted
      .slice(1)
      .sort((a, b) => Math.max(b.stats.might, b.stats.intel) - Math.max(a.stats.might, a.stats.intel))[0];
    if (deputy) {
      squadOfficers.push(deputy);
    }
  }

  const troops = Math.min(6000, Math.max(minTroops, Math.floor((city.troops - reserveTroops) / 500) * 500));
  const branch = pickBestBranchForSquad(city, squadOfficers, troops);
  const food = Math.min(Math.floor(city.food * 0.55), Math.max(1200, Math.round(troops * 0.7)));
  if (food < 400) return { state, marched: false };

  const res = dispatchCommand(state, {
    type: 'march_unit',
    cityId,
    officerIds: squadOfficers.map((o) => o.id),
    branch,
    troops,
    food,
  });

  void BRANCH_LABELS;
  return res.ok ? { state: res.state, marched: true } : { state, marched: false };
}

function runAiDomesticAndMarch(
  initialState: GameState,
  factionId: string,
  report: AiTurnReport,
): GameState {
  let state = initialState;
  const ownedCityIds = Object.values(state.cities)
    .filter((c) => c.factionId === factionId)
    .map((c) => c.id);

  // Bounded iterations prevent any infinite loop
  for (const cityId of ownedCityIds) {
    let safety = 0;
    while (safety < 8 && state.winnerFactionId === null) {
      safety += 1;
      const faction = state.factions[factionId];
      const city = state.cities[cityId];
      if (!faction || !city || faction.ap < 15) break;
      const idle = getIdleOfficersInCity(state, cityId);
      if (idle.length === 0) break;

      const enemyUnits = getEnemyUnits(state, factionId);
      const threatened = enemyUnits.some((u) => hexDistance(u.coord, city.coord) <= 5);
      const activeUnitsCount = Object.values(state.units).filter(
        (u) => u.factionId === factionId && u.troops > 0,
      ).length;
      const unitCap = Math.max(3, ownedCityIds.length * 2 + 1);

      // 1. Urgent defensive march if enemy is near city walls
      if (threatened && activeUnitsCount < unitCap + 1) {
        const marched = tryMarchFromCity(state, factionId, cityId, true);
        if (marched.marched) {
          state = marched.state;
          report.commandsExecuted += 1;
          report.marchedUnits += 1;
          continue;
        }
      }

      // 2. Absorb-merge adjacent identical facilities (Lv1 -> Lv2 -> Lv3)
      const mergePairs = getMergeablePlotPairs(city);
      if (mergePairs.length > 0 && city.gold >= MERGE_GOLD_COST && faction.ap >= AP_COST.mergeFacilities) {
        const pair = mergePairs[0]!;
        const res = dispatchCommand(state, {
          type: 'merge_facilities',
          cityId,
          targetCoord: pair.target,
          sourceCoord: pair.source,
        });
        if (res.ok) {
          state = res.state;
          report.commandsExecuted += 1;
          report.mergedFacilities += 1;
          continue;
        }
      }

      // 3. Offensive march when well-supplied
      if (activeUnitsCount < unitCap && city.troops >= 7000 && city.food >= 4000) {
        const marched = tryMarchFromCity(state, factionId, cityId, false);
        if (marched.marched) {
          state = marched.state;
          report.commandsExecuted += 1;
          report.marchedUnits += 1;
          continue;
        }
      }

      // 4. Build facilities (up to 6 occupied plots per city to preserve merge room & gold)
      const builtCount = city.plots.filter((p) => p.facility !== null).length;
      if (builtCount < 6 && faction.ap >= AP_COST.buildFacility) {
        const plan = pickBestFacilityToBuild(city);
        if (plan && city.gold >= FACILITY_BUILD_GOLD[plan.type] + 300) {
          const res = dispatchCommand(state, {
            type: 'build_facility',
            cityId,
            plotCoord: plan.plotCoord,
            facilityType: plan.type,
          });
          if (res.ok) {
            state = res.state;
            report.commandsExecuted += 1;
            report.builtFacilities += 1;
            continue;
          }
        }
      }

      // 5. Patrol low order
      if (city.order < 72 && city.gold >= PATROL_GOLD_COST + 200 && faction.ap >= AP_COST.patrol) {
        const res = dispatchCommand(state, { type: 'patrol', cityId });
        if (res.ok) {
          state = res.state;
          report.commandsExecuted += 1;
          continue;
        }
      }

      // 6. Recruit troops if below target garrison
      if (city.troops < 13000 && city.gold >= RECRUIT_GOLD_COST + 300 && faction.ap >= AP_COST.recruit) {
        const res = dispatchCommand(state, { type: 'recruit', cityId });
        if (res.ok) {
          state = res.state;
          report.commandsExecuted += 1;
          continue;
        }
      }

      // 7. Train morale if below 82
      if (city.morale < 82 && city.gold >= TRAIN_GOLD_COST + 200 && faction.ap >= AP_COST.train) {
        const res = dispatchCommand(state, { type: 'train', cityId });
        if (res.ok) {
          state = res.state;
          report.commandsExecuted += 1;
          continue;
        }
      }

      break;
    }
  }

  return state;
}

interface ScoredUnitAction {
  score: number;
  kind: 'attack_unit' | 'use_tactic' | 'attack_city' | 'cast_fire' | 'cast_confuse';
  targetUnitId?: string;
  targetCityId?: string;
  targetCoord?: HexCoord;
  tacticId?: TacticId;
}

function pickBestActionFromCurrentPos(state: GameState, unit: UnitState): ScoredUnitAction | null {
  let best: ScoredUnitAction | null = null;
  const consider = (candidate: ScoredUnitAction): void => {
    if (!best || candidate.score > best.score) {
      best = candidate;
    }
  };

  // 1. Evaluate enemy cities in range
  for (const city of getEnemyCities(state, unit.factionId)) {
    const preview = previewCityAttack(state, unit.id, city.id);
    if (!preview.ok) continue;
    const score =
      preview.defenseDamage * 1.4 +
      preview.troopsDamage * 0.5 -
      preview.counterDamage * 0.35 +
      (preview.willCapture ? 5000 : 250);
    consider({ score, kind: 'attack_city', targetCityId: city.id });
  }

  // 2. Evaluate enemy units in range (normal attack + tactics + confuse)
  const tactics = getAvailableTacticsForUnit(unit);
  for (const enemy of getEnemyUnits(state, unit.factionId)) {
    const normal = estimateUnitAttack(state, unit.id, enemy.id);
    if (normal.ok) {
      const killBonus = enemy.troops <= normal.expectedDamage ? 1200 : 0;
      const score = normal.expectedDamage - normal.counterDamage * 0.4 + killBonus;
      consider({ score, kind: 'attack_unit', targetUnitId: enemy.id });
    }

    for (const tactic of tactics) {
      const prev = estimateUnitAttack(state, unit.id, enemy.id, tactic.id);
      if (!prev.ok) continue;
      const expectedEff = prev.expectedDamage * prev.successChance;
      const fireBonus = prev.firePreview
        ? prev.firePreview.unitDamages.reduce((s, d) => {
            const u = state.units[d.unitId];
            return s + (u && u.factionId !== unit.factionId ? d.damage : -d.damage * 1.5);
          }, 0)
        : 0;
      const aoeBonus = prev.secondaryTargetIds.length * 450;
      const killBonus = enemy.troops <= prev.expectedDamage ? 1300 : 0;
      const score =
        expectedEff + fireBonus + aoeBonus + killBonus - prev.counterDamage * 0.35 - prev.moraleCost * 4;
      consider({ score, kind: 'use_tactic', targetUnitId: enemy.id, tacticId: tactic.id });
    }

    // High-intel confuse check against strong unconfused enemy
    if (enemy.confusedTurns === 0 && enemy.troops >= 2500) {
      const conf = previewConfuseAsKnown(state, unit.id, enemy.id);
      if (conf.ok && !conf.immune && conf.successChance >= 0.65) {
        const score = conf.successChance * 950 + (conf.propagateTargetId ? 450 : 0);
        consider({ score, kind: 'cast_confuse', targetUnitId: enemy.id });
      }
    }
  }

  // 3. Evaluate cast_fire on enemy hexes or armed traps within range 2
  if (unit.morale >= FIRE_CAST_MORALE_COST) {
    for (const enemy of getEnemyUnits(state, unit.factionId)) {
      if (hexDistance(unit.coord, enemy.coord) > 2) continue;
      const tile = getTile(state.map, enemy.coord);
      if (!tile || !isFlammableTerrain(tile.terrain)) continue;
      const firePrev = previewFireChain(state, enemy.coord, unit);
      let netScore = 0;
      for (const dmg of firePrev.unitDamages) {
        const u = state.units[dmg.unitId];
        if (!u) continue;
        netScore += u.factionId !== unit.factionId ? dmg.damage * 1.1 : -dmg.damage * 1.8;
      }
      if (netScore > 550) {
        consider({ score: netScore, kind: 'cast_fire', targetCoord: enemy.coord });
      }
    }
  }

  return best;
}

function executeScoredAction(
  state: GameState,
  unitId: string,
  action: ScoredUnitAction,
  report: AiTurnReport,
): GameState {
  const citiesBefore = Object.values(state.cities).filter(
    (c) => c.factionId === state.units[unitId]?.factionId,
  ).length;

  let res;
  switch (action.kind) {
    case 'attack_city':
      res = dispatchCommand(state, {
        type: 'attack_city',
        attackerId: unitId,
        cityId: action.targetCityId!,
      });
      break;
    case 'attack_unit':
      res = dispatchCommand(state, {
        type: 'attack_unit',
        attackerId: unitId,
        defenderId: action.targetUnitId!,
      });
      break;
    case 'use_tactic':
      res = dispatchCommand(state, {
        type: 'use_tactic',
        attackerId: unitId,
        defenderId: action.targetUnitId!,
        tacticId: action.tacticId!,
      });
      break;
    case 'cast_confuse':
      res = dispatchCommand(state, {
        type: 'cast_confuse',
        casterId: unitId,
        targetId: action.targetUnitId!,
      });
      break;
    case 'cast_fire':
      res = dispatchCommand(state, {
        type: 'cast_fire',
        casterId: unitId,
        targetCoord: action.targetCoord!,
      });
      break;
  }

  if (res.ok) {
    report.commandsExecuted += 1;
    report.combatActions += 1;
    const ownerFaction = state.units[unitId]?.factionId;
    if (ownerFaction) {
      const citiesAfter = Object.values(res.state.cities).filter(
        (c) => c.factionId === ownerFaction,
      ).length;
      if (citiesAfter > citiesBefore) {
        report.citiesCaptured += citiesAfter - citiesBefore;
      }
    }
    return res.state;
  }
  return state;
}

function runAiUnitTactics(
  initialState: GameState,
  factionId: string,
  report: AiTurnReport,
): GameState {
  let state = initialState;
  const unitIds = Object.values(state.units)
    .filter((u) => u.factionId === factionId && u.troops > 0 && !u.acted && u.confusedTurns === 0)
    .map((u) => u.id);

  for (const unitId of unitIds) {
    if (state.winnerFactionId !== null) break;
    const unit = state.units[unitId];
    if (!unit || unit.troops <= 0 || unit.acted || unit.confusedTurns > 0) continue;

    // 1. Retreat to friendly city if critically low on troops or food
    if (unit.troops < 900 || unit.food < 160) {
      const friendlyCities = Object.values(state.cities).filter((c) => c.factionId === factionId);
      if (friendlyCities.length > 0) {
        friendlyCities.sort(
          (a, b) => hexDistance(unit.coord, a.coord) - hexDistance(unit.coord, b.coord),
        );
        const home = friendlyCities[0]!;
        if (hexDistance(unit.coord, home.coord) <= 1) {
          const ret = dispatchCommand(state, {
            type: 'return_to_city',
            unitId,
            cityId: home.id,
          });
          if (ret.ok) {
            state = ret.state;
            report.commandsExecuted += 1;
            continue;
          }
        } else {
          const reachable = getUnitReachableHexes(state, unitId);
          let bestRetreat: HexCoord | null = null;
          let bestDist = hexDistance(unit.coord, home.coord);
          for (const node of reachable.values()) {
            if (!node.canEndHere) continue;
            const d = hexDistance(node.coord, home.coord);
            if (d < bestDist) {
              bestDist = d;
              bestRetreat = node.coord;
            }
          }
          if (bestRetreat) {
            const mv = dispatchCommand(state, {
              type: 'move_unit',
              unitId,
              destination: bestRetreat,
            });
            if (mv.ok) {
              state = mv.state;
              report.commandsExecuted += 1;
            }
          }
          const movedUnit = state.units[unitId];
          if (movedUnit && hexDistance(movedUnit.coord, home.coord) <= 1) {
            const ret = dispatchCommand(state, {
              type: 'return_to_city',
              unitId,
              cityId: home.id,
            });
            if (ret.ok) {
              state = ret.state;
              report.commandsExecuted += 1;
              continue;
            }
          }
        }
      }
    }

    // 2. Check if we can already act from current position, or move to an optimal attack hex
    const reachable = getUnitReachableHexes(state, unitId);
    const derived = getUnitDerivedStats(state, unit);
    const targetCity = findNearestEnemyCity(state, unit.coord, factionId);
    const enemyUnits = getEnemyUnits(state, factionId);

    // Find candidate hexes within attack range of any enemy unit or target enemy city
    const attackPositions: Array<{ coord: HexCoord; priority: number }> = [];
    for (const node of reachable.values()) {
      if (!node.canEndHere) continue;
      let priority = 0;
      if (targetCity && hexDistance(node.coord, targetCity.coord) <= derived.attackRange) {
        priority += 100;
      }
      for (const e of enemyUnits) {
        const d = hexDistance(node.coord, e.coord);
        if (d <= derived.attackRange) {
          priority += 60 + (e.troops < 2000 ? 40 : 0);
        }
      }
      if (priority > 0) {
        attackPositions.push({ coord: node.coord, priority });
      }
    }

    attackPositions.sort((a, b) => b.priority - a.priority);

    let chosenDest: HexCoord | null = null;
    let chosenAction: ScoredUnitAction | null = null;

    // Evaluate staying + top 5 candidate attack hexes without expensive deep clones
    const candidates = [unit.coord, ...attackPositions.slice(0, 5).map((p) => p.coord)];
    for (const pos of candidates) {
      const simUnit: UnitState = hexEqual(pos, unit.coord)
        ? unit
        : { ...unit, coord: pos };
      const simState: GameState = hexEqual(pos, unit.coord)
        ? state
        : { ...state, units: { ...state.units, [unitId]: simUnit } };
      const action = pickBestActionFromCurrentPos(simState, simUnit);
      if (action && (!chosenAction || action.score > chosenAction.score)) {
        chosenAction = action;
        chosenDest = pos;
      }
    }

    if (chosenAction && chosenDest) {
      if (!hexEqual(chosenDest, unit.coord)) {
        const mv = dispatchCommand(state, { type: 'move_unit', unitId, destination: chosenDest });
        if (mv.ok) {
          state = mv.state;
          report.commandsExecuted += 1;
        }
      }
      state = executeScoredAction(state, unitId, chosenAction, report);
      continue;
    }

    // 3. No immediate attack possible: advance along A* path toward target enemy city or closest enemy
    const goalCoord =
      targetCity?.coord ??
      enemyUnits.sort(
        (a, b) => hexDistance(unit.coord, a.coord) - hexDistance(unit.coord, b.coord),
      )[0]?.coord;

    if (goalCoord) {
      const shortest = findShortestPath(unit.coord, goalCoord, {
        map: state.map,
        units: Object.values(state.units),
        moverFactionId: factionId,
        moverUnitId: unitId,
        branch: unit.branch,
        allowOccupiedGoal: true,
      });

      let bestStep: HexCoord | null = null;
      if (shortest) {
        // Walk backwards from goal along A* path to find the farthest reachable stoppable hex
        for (let i = shortest.path.length - 1; i >= 1; i -= 1) {
          const step = shortest.path[i]!;
          const node = reachable.get(hexKey(step));
          if (node && node.canEndHere) {
            bestStep = step;
            break;
          }
        }
      }

      // Fallback greedy step minimizing hexDistance to goalCoord
      if (!bestStep) {
        let bestDist = hexDistance(unit.coord, goalCoord);
        for (const node of reachable.values()) {
          if (!node.canEndHere) continue;
          const d = hexDistance(node.coord, goalCoord);
          if (d < bestDist) {
            bestDist = d;
            bestStep = node.coord;
          }
        }
      }

      if (bestStep && !hexEqual(bestStep, unit.coord)) {
        const mv = dispatchCommand(state, { type: 'move_unit', unitId, destination: bestStep });
        if (mv.ok) {
          state = mv.state;
          report.commandsExecuted += 1;
        }
      }
    }

    // Mark unit waited if still unacted
    if (state.units[unitId] && !state.units[unitId]!.acted) {
      const waitRes = dispatchCommand(state, { type: 'wait_unit', unitId });
      if (waitRes.ok) {
        state = waitRes.state;
      }
    }
  }

  return state;
}

/**
 * Executes a full turn for the currently active AI faction and ends its turn.
 */
export function runAiFactionTurn(initialState: GameState): {
  state: GameState;
  report: AiTurnReport;
} {
  const factionId = getActiveFactionId(initialState);
  const report: AiTurnReport = {
    factionId,
    commandsExecuted: 0,
    builtFacilities: 0,
    mergedFacilities: 0,
    marchedUnits: 0,
    combatActions: 0,
    citiesCaptured: 0,
  };

  if (initialState.winnerFactionId !== null) {
    return { state: initialState, report };
  }

  let state = runAiDomesticAndMarch(initialState, factionId, report);
  if (state.winnerFactionId === null) {
    state = runAiUnitTactics(state, factionId, report);
  }
  if (state.winnerFactionId === null) {
    const endRes = dispatchCommand(state, { type: 'end_turn' });
    if (endRes.ok) {
      state = endRes.state;
    }
  }

  return { state, report };
}

export interface HeadlessSimSummary {
  finalState: GameState;
  roundsSimulated: number;
  totalBuilt: number;
  totalMerged: number;
  totalMarched: number;
  totalCombats: number;
  totalCaptures: number;
  winnerFactionId: string | null;
}

/**
 * Runs a headless AI-vs-AI simulation for up to `maxRounds` full rounds (or until unification).
 */
export function runHeadlessSimulation(
  initialState: GameState,
  maxRounds: number,
): HeadlessSimSummary {
  let state = initialState;
  let totalBuilt = 0;
  let totalMerged = 0;
  let totalMarched = 0;
  let totalCombats = 0;
  let totalCaptures = 0;
  const startTurn = state.turn;

  const maxFactionTurns = maxRounds * state.factionOrder.length;
  for (let step = 0; step < maxFactionTurns; step += 1) {
    if (state.winnerFactionId !== null) break;
    if (state.turn - startTurn >= maxRounds) break;

    const { state: next, report } = runAiFactionTurn(state);
    state = next;
    totalBuilt += report.builtFacilities;
    totalMerged += report.mergedFacilities;
    totalMarched += report.marchedUnits;
    totalCombats += report.combatActions;
    totalCaptures += report.citiesCaptured;
  }

  return {
    finalState: state,
    roundsSimulated: state.turn - startTurn,
    totalBuilt,
    totalMerged,
    totalMarched,
    totalCombats,
    totalCaptures,
    winnerFactionId: state.winnerFactionId,
  };
}
