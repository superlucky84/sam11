import {
  BRANCH_BASE_MOVE,
  computeReachableHexes,
  findReachablePath,
  getTile,
  hexAdd,
  hexDirectionIndex,
  hexDistance,
  hexEqual,
  hexKey,
  hexNeighbors,
  hexSubtract,
  isInMap,
  type ReachableHexInfo,
} from './hex';
import {
  applyMoraleEvent,
  getAlliesNearFallen,
  getUnitDisposition,
  learnUnitDisposition,
} from './disposition';
import { AP_COST } from './domestic';
import { executeFireIgnite, previewFireChain, type FireChainPreview } from './fire';
import { rollChance } from './rng';
import {
  getActualStance,
  resolveStanceOutcome,
  STANCE_EFFECT_LABELS,
  STANCE_RULES,
  stanceCandidates,
  type StanceEffect,
} from './stance';
import {
  evaluateAttackModifiers,
  evaluateCaptureModifiers,
  evaluateDefenseModifiers,
  evaluateMoveModifiers,
  evaluateTacticModifiers,
  getUnitTraitIds,
} from './traits';
import type {
  AptitudeGrade,
  CityState,
  DefenseStance,
  GameLogEntry,
  GameState,
  HexCoord,
  OfficerStats,
  TerrainType,
  UnitBranch,
  UnitOrder,
  UnitState,
} from './types';

export type TacticId =
  | 'spiral_thrust'
  | 'push_lance'
  | 'bear_sweep'
  | 'hook_pull'
  | 'fire_arrow'
  | 'pierce_shot'
  | 'heavy_charge'
  | 'breakthrough';

export interface TacticDefinition {
  id: TacticId;
  name: string;
  branch: Exclude<UnitBranch, 'sword'>;
  moraleCost: number;
  damageMultiplier: number;
  baseSuccess: number;
  minRange: number;
  maxRange: number;
  forcedMove?: 'push' | 'pull' | 'charge';
  aoe?: 'sweep' | 'pierce';
  confuseChance?: number;
  ignitesFire?: boolean;
  extraMoraleDamage?: number;
  critBonus?: number;
  summary: string;
}

export const TACTIC_CATALOG: Record<TacticId, TacticDefinition> = {
  spiral_thrust: {
    id: 'spiral_thrust',
    name: '나선돌격',
    branch: 'spear',
    moraleCost: 20,
    damageMultiplier: 1.35,
    baseSuccess: 0.78,
    minRange: 1,
    maxRange: 1,
    confuseChance: 0.35,
    summary: '창병의 회전 찌르기로 큰 피해를 주고 일정 확률로 혼란을 유발합니다.',
  },
  push_lance: {
    id: 'push_lance',
    name: '창돌출',
    branch: 'spear',
    moraleCost: 15,
    damageMultiplier: 1.25,
    baseSuccess: 0.82,
    minRange: 1,
    maxRange: 1,
    forcedMove: 'push',
    summary: '적 부대를 1칸 뒤로 밀어내며 진형을 붕괴시킵니다.',
  },
  bear_sweep: {
    id: 'bear_sweep',
    name: '횡소',
    branch: 'halberd',
    moraleCost: 20,
    damageMultiplier: 1.22,
    baseSuccess: 0.8,
    minRange: 1,
    maxRange: 1,
    aoe: 'sweep',
    summary: '대상과 양쪽 인접 적 부대를 한꺼번에 베어냅니다.',
  },
  hook_pull: {
    id: 'hook_pull',
    name: '인인',
    branch: 'halberd',
    moraleCost: 15,
    damageMultiplier: 1.2,
    baseSuccess: 0.82,
    minRange: 1,
    maxRange: 1,
    forcedMove: 'pull',
    summary: '적 부대를 끌어당겨 위치를 맞바꾸며 포위망 안으로 끌어들입니다.',
  },
  fire_arrow: {
    id: 'fire_arrow',
    name: '화시',
    branch: 'bow',
    moraleCost: 15,
    damageMultiplier: 1.18,
    baseSuccess: 0.82,
    minRange: 1,
    maxRange: 2,
    ignitesFire: true,
    summary: '불화살을 쏘아 대상 칸에 불을 지르고 인접 화구를 연쇄 폭발시킵니다.',
  },
  pierce_shot: {
    id: 'pierce_shot',
    name: '관통시',
    branch: 'bow',
    moraleCost: 20,
    damageMultiplier: 1.25,
    baseSuccess: 0.78,
    minRange: 1,
    maxRange: 2,
    aoe: 'pierce',
    summary: '대상과 그 직선 뒤칸의 적 부대를 함께 관통합니다.',
  },
  heavy_charge: {
    id: 'heavy_charge',
    name: '돌격',
    branch: 'cavalry',
    moraleCost: 20,
    damageMultiplier: 1.42,
    baseSuccess: 0.8,
    minRange: 1,
    maxRange: 1,
    forcedMove: 'charge',
    summary: '기병 돌격으로 적을 밀어내고 비워진 칸으로 즉시 전진합니다.',
  },
  breakthrough: {
    id: 'breakthrough',
    name: '돌파',
    branch: 'cavalry',
    moraleCost: 25,
    damageMultiplier: 1.32,
    baseSuccess: 0.76,
    minRange: 1,
    maxRange: 1,
    critBonus: 0.2,
    extraMoraleDamage: 15,
    summary: '강력한 돌파로 높은 회심률과 함께 적 기력을 크게 꺾습니다.',
  },
};

export const BRANCH_LABELS: Record<UnitBranch, string> = {
  sword: '검병',
  spear: '창병',
  halberd: '극병',
  bow: '노병',
  cavalry: '기병',
};

const APTITUDE_RANK: Record<AptitudeGrade, number> = { S: 4, A: 3, B: 2, C: 1 };
const APTITUDE_MULTIPLIER: Record<AptitudeGrade, number> = {
  S: 1.2,
  A: 1.08,
  B: 0.96,
  C: 0.84,
};

const BRANCH_MATCHUP: Record<UnitBranch, Record<UnitBranch, number>> = {
  sword: { sword: 1.0, spear: 0.92, halberd: 0.92, bow: 0.95, cavalry: 0.9 },
  spear: { sword: 1.08, spear: 1.0, halberd: 0.86, bow: 1.04, cavalry: 1.22 },
  halberd: { sword: 1.08, spear: 1.22, halberd: 1.0, bow: 1.02, cavalry: 0.86 },
  bow: { sword: 1.04, spear: 1.0, halberd: 1.0, bow: 1.0, cavalry: 0.95 },
  cavalry: { sword: 1.12, spear: 0.86, halberd: 1.22, bow: 1.12, cavalry: 1.0 },
};

const TERRAIN_DEFENSE_MULT: Record<TerrainType, number> = {
  plain: 1.0,
  plot: 1.0,
  road: 1.04,
  forest: 0.88,
  ford: 1.16,
  city: 0.75,
  gate: 0.72,
  mountain: 0.82,
  river: 1.0,
};

export interface UnitDerivedStats {
  stats: OfficerStats;
  aptitude: AptitudeGrade;
  aptitudeMultiplier: number;
  moveBudget: number;
  attackRange: number;
  traitIds: string[];
  leaderName: string;
}

export function getUnitDerivedStats(state: GameState, unit: UnitState): UnitDerivedStats {
  const stats: OfficerStats = { lead: 1, might: 1, intel: 1, politics: 1, charm: 1 };
  let bestAptitude: AptitudeGrade = 'C';
  let leaderName = unit.id;

  for (let i = 0; i < unit.officerIds.length; i += 1) {
    const officer = state.officers[unit.officerIds[i]!];
    if (!officer) continue;
    if (i === 0) {
      leaderName = officer.name;
    }
    stats.lead = Math.max(stats.lead, officer.stats.lead);
    stats.might = Math.max(stats.might, officer.stats.might);
    stats.intel = Math.max(stats.intel, officer.stats.intel);
    stats.politics = Math.max(stats.politics, officer.stats.politics);
    stats.charm = Math.max(stats.charm, officer.stats.charm);

    const grade = officer.aptitudes[unit.branch];
    if (APTITUDE_RANK[grade] > APTITUDE_RANK[bestAptitude]) {
      bestAptitude = grade;
    }
  }

  const traitIds = getUnitTraitIds(state, unit);
  const moveMods = evaluateMoveModifiers(traitIds, unit.branch);

  return {
    stats,
    aptitude: bestAptitude,
    aptitudeMultiplier: APTITUDE_MULTIPLIER[bestAptitude],
    moveBudget: BRANCH_BASE_MOVE[unit.branch] + moveMods.moveBudgetBonus,
    attackRange: unit.branch === 'bow' ? 2 : 1,
    traitIds,
    leaderName,
  };
}

export function getAvailableTacticsForUnit(unit: UnitState): TacticDefinition[] {
  if (unit.branch === 'sword') return [];
  return Object.values(TACTIC_CATALOG).filter((t) => t.branch === unit.branch);
}

function getBlockedEnemyCityKeys(state: GameState, factionId: string): Set<string> {
  const keys = new Set<string>();
  for (const city of Object.values(state.cities)) {
    if (city.factionId !== factionId) {
      keys.add(hexKey(city.coord));
    }
  }
  return keys;
}

export function getUnitReachableHexes(
  state: GameState,
  unitId: string,
): Map<string, ReachableHexInfo> {
  const unit = state.units[unitId];
  if (
    !unit ||
    unit.troops <= 0 ||
    unit.acted ||
    unit.confusedTurns > 0 ||
    unit.moveOrigin ||
    unit.remainingMove <= 0
  ) {
    return new Map();
  }

  const derived = getUnitDerivedStats(state, unit);
  const moveMods = evaluateMoveModifiers(derived.traitIds, unit.branch);

  return computeReachableHexes(unit.coord, {
    map: state.map,
    units: Object.values(state.units),
    moverFactionId: unit.factionId,
    moverUnitId: unit.id,
    branch: unit.branch,
    moveBudget: unit.remainingMove,
    ignoreZoc: moveMods.ignoreZoc,
    ignoreForestPenalty: moveMods.ignoreForestPenalty,
    ignoreFordPenalty: moveMods.ignoreFordPenalty,
    allowMountain: moveMods.allowMountain,
    blockedEnemyCityCoords: getBlockedEnemyCityKeys(state, unit.factionId),
  });
}

function findUnitAt(state: GameState, coord: HexCoord): UnitState | undefined {
  const key = hexKey(coord);
  return Object.values(state.units).find((u) => u.troops > 0 && hexKey(u.coord) === key);
}

function isHexFreeForUnit(state: GameState, coord: HexCoord, moverFactionId: string): boolean {
  const tile = getTile(state.map, coord);
  if (!tile) return false;
  if (tile.terrain === 'river' || tile.terrain === 'mountain') return false;
  const key = hexKey(coord);
  if (getBlockedEnemyCityKeys(state, moverFactionId).has(key)) return false;
  return !findUnitAt(state, coord);
}

export interface MarchUnitParams {
  factionId: string;
  cityId: string;
  officerIds: string[];
  branch: UnitBranch;
  troops: number;
  food?: number;
  spawnCoord?: HexCoord;
  order?: UnitOrder | null;
}

export function marchUnit(
  state: GameState,
  params: MarchUnitParams,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string; unit?: UnitState } {
  const faction = state.factions[params.factionId];
  const city = state.cities[params.cityId];
  if (!faction || !city || city.factionId !== params.factionId) {
    return { ok: false, error: '유효하지 않은 출진 도시입니다.' };
  }
  if (faction.ap < AP_COST.march) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.march}).` };
  }
  if (params.officerIds.length < 1 || params.officerIds.length > 3) {
    return { ok: false, error: '부대 장수는 1~3명(주장+부장 최대 2명)이어야 합니다.' };
  }

  const uniqueOfficers = new Set(params.officerIds);
  if (uniqueOfficers.size !== params.officerIds.length) {
    return { ok: false, error: '중복된 장수를 편성할 수 없습니다.' };
  }

  for (const oid of params.officerIds) {
    const officer = state.officers[oid];
    if (
      !officer ||
      officer.factionId !== params.factionId ||
      officer.cityId !== params.cityId ||
      officer.unitId !== null ||
      officer.woundedTurns > 0 ||
      officer.actedThisTurn
    ) {
      return { ok: false, error: `출진할 수 없는 장수가 포함되어 있습니다 (${oid}).` };
    }
  }

  const troops = Math.floor(params.troops);
  if (troops < 500 || troops > 10000) {
    return { ok: false, error: '출진 병력은 500~10,000명 사이여야 합니다.' };
  }
  if (city.troops < troops) {
    return { ok: false, error: '도시 병력이 부족합니다.' };
  }
  if (params.branch !== 'sword' && city.weapons[params.branch] < troops) {
    return { ok: false, error: `${BRANCH_LABELS[params.branch]} 병장이 부족합니다.` };
  }

  const defaultFood = Math.min(city.food, Math.max(600, Math.round(troops * 0.6)));
  const food = Math.floor(params.food ?? defaultFood);
  if (food < 200 || food > city.food) {
    return { ok: false, error: '출진 병량이 부족합니다 (최소 200).' };
  }

  // Resolve target coordinate for target-facing spawn hex selection
  let orderTargetCoord: HexCoord | null = null;
  if (params.order?.kind === 'attack_city') {
    orderTargetCoord = state.cities[params.order.targetCityId]?.coord ?? null;
  } else if (params.order?.kind === 'destroy_unit') {
    orderTargetCoord = state.units[params.order.targetUnitId]?.coord ?? null;
  }

  // Choose spawn hex: requested valid adjacent/city hex or best free neighbor facing order target
  let chosenSpawn: HexCoord | null = null;
  if (params.spawnCoord) {
    const d = hexDistance(city.coord, params.spawnCoord);
    if (d <= 1 && isHexFreeForUnit(state, params.spawnCoord, params.factionId)) {
      chosenSpawn = { ...params.spawnCoord };
    }
  }
  if (!chosenSpawn) {
    const candidates = [...hexNeighbors(city.coord), city.coord];
    if (orderTargetCoord) {
      candidates.sort(
        (a, b) => hexDistance(a, orderTargetCoord!) - hexDistance(b, orderTargetCoord!),
      );
    }
    for (const c of candidates) {
      if (isHexFreeForUnit(state, c, params.factionId)) {
        chosenSpawn = { ...c };
        break;
      }
    }
  }
  if (!chosenSpawn) {
    return { ok: false, error: '도시 주변에 부대가 출진할 빈 칸이 없습니다.' };
  }

  const unitId = `unit_${state.nextEntityId}`;
  state.nextEntityId += 1;

  const squadTraitIds = Array.from(
    new Set(
      params.officerIds
        .map((oid) => state.officers[oid]?.traitId)
        .filter((tid): tid is string => Boolean(tid)),
    ),
  );
  const moveMods = evaluateMoveModifiers(squadTraitIds, params.branch);
  const initialMove = BRANCH_BASE_MOVE[params.branch] + moveMods.moveBudgetBonus;

  const unit: UnitState = {
    id: unitId,
    factionId: params.factionId,
    homeCityId: city.id,
    coord: chosenSpawn,
    branch: params.branch,
    officerIds: [...params.officerIds],
    troops,
    maxTroops: troops,
    morale: Math.max(40, city.morale),
    food,
    remainingMove: initialMove,
    acted: false,
    confusedTurns: 0,
    order: params.order ?? null,
    moveOrigin: null,
    stance: null,
    yieldSpent: false,
  };

  faction.ap -= AP_COST.march;
  city.troops -= troops;
  city.food -= food;
  if (params.branch !== 'sword') {
    city.weapons[params.branch] -= troops;
  }

  for (const oid of params.officerIds) {
    const officer = state.officers[oid]!;
    officer.unitId = unitId;
    officer.actedThisTurn = true;
  }

  state.units[unitId] = unit;
  const leaderName = state.officers[params.officerIds[0]!]?.name ?? unitId;
  let orderText = '';
  if (params.order?.kind === 'attack_city') {
    const targetCityName = state.cities[params.order.targetCityId]?.name ?? params.order.targetCityId;
    orderText = ` [목표: ${targetCityName} 공략]`;
  } else if (params.order?.kind === 'destroy_unit') {
    const tu = state.units[params.order.targetUnitId];
    const enemyLeader = tu ? (state.officers[tu.officerIds[0]!]?.name ?? tu.id) : params.order.targetUnitId;
    orderText = ` [목표: ${enemyLeader} 부대 섬멸]`;
  }
  pushLog?.(
    'combat',
    params.factionId,
    `${city.name}에서 ${leaderName} 부대(${BRANCH_LABELS[params.branch]} ${troops.toLocaleString()}명)가 출진했습니다.${orderText}`,
  );
  return { ok: true, unit };
}

export function moveUnit(
  state: GameState,
  unitId: string,
  destination: HexCoord,
): { ok: boolean; error?: string; stoppedByZoc?: boolean; path?: HexCoord[]; cost?: number } {
  const unit = state.units[unitId];
  if (!unit || unit.troops <= 0) {
    return { ok: false, error: '유효하지 않은 부대입니다.' };
  }
  if (unit.acted || unit.confusedTurns > 0) {
    return { ok: false, error: '이미 행동했거나 혼란 상태인 부대입니다.' };
  }
  if (hexEqual(unit.coord, destination)) {
    return { ok: true, stoppedByZoc: false, path: [{ ...unit.coord }], cost: 0 };
  }
  if (unit.remainingMove <= 0) {
    return { ok: false, error: '이번 턴의 이동력을 모두 소진했습니다.' };
  }

  const derived = getUnitDerivedStats(state, unit);
  const moveMods = evaluateMoveModifiers(derived.traitIds, unit.branch);

  const path = findReachablePath(unit.coord, destination, {
    map: state.map,
    units: Object.values(state.units),
    moverFactionId: unit.factionId,
    moverUnitId: unit.id,
    branch: unit.branch,
    moveBudget: unit.remainingMove,
    ignoreZoc: moveMods.ignoreZoc,
    ignoreForestPenalty: moveMods.ignoreForestPenalty,
    ignoreFordPenalty: moveMods.ignoreFordPenalty,
    allowMountain: moveMods.allowMountain,
    blockedEnemyCityCoords: getBlockedEnemyCityKeys(state, unit.factionId),
  });

  if (!path) {
    return { ok: false, error: '잔여 이동력으로 도달할 수 없는 위치입니다.' };
  }

  unit.coord = { ...destination };
  unit.remainingMove = path.stoppedByZoc ? 0 : Math.max(0, unit.remainingMove - path.cost);
  return { ok: true, stoppedByZoc: path.stoppedByZoc, path: path.path, cost: path.cost };
}

export function returnUnitToCity(
  state: GameState,
  unitId: string,
  cityId: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string } {
  const unit = state.units[unitId];
  const city = state.cities[cityId];
  if (!unit || unit.troops <= 0) {
    return { ok: false, error: '유효하지 않은 부대입니다.' };
  }
  if (!city || city.factionId !== unit.factionId) {
    return { ok: false, error: '아군 도시로만 귀환할 수 있습니다.' };
  }
  if (hexDistance(unit.coord, city.coord) > 1) {
    return { ok: false, error: '도시에 인접한 칸에서만 입성할 수 있습니다.' };
  }

  const leaderName = state.officers[unit.officerIds[0]!]?.name ?? unit.id;
  city.troops += unit.troops;
  city.food += unit.food;
  if (unit.branch !== 'sword') {
    city.weapons[unit.branch] += unit.troops;
  }

  for (const oid of unit.officerIds) {
    const officer = state.officers[oid];
    if (officer) {
      officer.unitId = null;
      officer.cityId = city.id;
      officer.actedThisTurn = true;
    }
  }
  delete state.units[unit.id];

  pushLog?.(
    'combat',
    city.factionId,
    `${leaderName} 부대(${unit.troops.toLocaleString()}명)가 ${city.name}에 입성했습니다.`,
  );
  return { ok: true };
}

export interface AttackPreview {
  ok: boolean;
  error?: string;
  tacticId?: TacticId;
  moraleCost: number;
  successChance: number;
  critChance: number;
  expectedDamage: number;
  critDamage: number;
  counterDamage: number;
  forcedMoveTo: HexCoord | null;
  secondaryTargetIds: string[];
  firePreview: FireChainPreview | null;
  triggeredTraits: string[];
  /** 이 계산에 쓴 상대의 대응 태세. 혼란이면 null. */
  stance: DefenseStance | null;
  stanceEffect: StanceEffect;
  /** 상대가 흘려 물러날 칸 */
  yieldTo: HexCoord | null;
}

/** 흘려 물러날 칸: 공격자에게서 한 칸 멀어지고, 다른 적과 떨어져 있고, 곧은 방향인 칸을 먼저 고른다. */
function computeYieldDestination(
  state: GameState,
  attacker: UnitState,
  defender: UnitState,
): HexCoord | null {
  if (defender.yieldSpent) return null;
  const dist = hexDistance(attacker.coord, defender.coord);
  const enemies = Object.values(state.units).filter(
    (u) => u.troops > 0 && u.factionId !== defender.factionId,
  );
  const score = (c: HexCoord): number => {
    const pressed = enemies.filter((e) => hexDistance(e.coord, c) <= 1).length;
    const straight = 2 * defender.coord.q - attacker.coord.q === c.q &&
      2 * defender.coord.r - attacker.coord.r === c.r;
    return pressed * 10 - (straight ? 1 : 0);
  };
  const candidates = hexNeighbors(defender.coord)
    .filter(
      (c) =>
        hexDistance(attacker.coord, c) === dist + 1 &&
        !state.fires[hexKey(c)] &&
        isHexFreeForUnit(state, c, defender.factionId),
    )
    .sort((a, b) => score(a) - score(b) || a.q - b.q || a.r - b.r);
  return candidates[0] ? { ...candidates[0] } : null;
}

function computePushDestination(
  state: GameState,
  fromCoord: HexCoord,
  targetCoord: HexCoord,
  targetFactionId: string,
): HexCoord | null {
  const delta = hexSubtract(targetCoord, fromCoord);
  const dir = hexDirectionIndex({ q: 0, r: 0 }, delta);
  if (dir === null) return null;
  const pushed = hexAdd(targetCoord, delta);
  if (!isInMap(state.map, pushed)) return null;
  if (!isHexFreeForUnit(state, pushed, targetFactionId)) return null;
  return pushed;
}

function computeSecondaryTargets(
  state: GameState,
  attacker: UnitState,
  defender: UnitState,
  aoe?: 'sweep' | 'pierce',
): string[] {
  if (!aoe) return [];
  const targets: string[] = [];

  if (aoe === 'sweep') {
    for (const unit of Object.values(state.units)) {
      if (unit.troops <= 0 || unit.factionId === attacker.factionId || unit.id === defender.id) {
        continue;
      }
      if (
        hexDistance(attacker.coord, unit.coord) === 1 &&
        hexDistance(defender.coord, unit.coord) === 1
      ) {
        targets.push(unit.id);
      }
    }
  } else if (aoe === 'pierce') {
    const dq = defender.coord.q - attacker.coord.q;
    const dr = defender.coord.r - attacker.coord.r;
    const stepQ = dq === 0 ? 0 : dq / Math.abs(dq);
    const stepR = dr === 0 ? 0 : dr / Math.abs(dr);
    if (Number.isInteger(stepQ) && Number.isInteger(stepR)) {
      const behind: HexCoord = {
        q: defender.coord.q + stepQ,
        r: defender.coord.r + stepR,
      };
      const behindUnit = findUnitAt(state, behind);
      if (behindUnit && behindUnit.factionId !== attacker.factionId) {
        targets.push(behindUnit.id);
      }
    }
  }

  return targets;
}

function computeRawDamage(
  attacker: UnitState,
  attackerDerived: UnitDerivedStats,
  defender: UnitState,
  defenderDerived: UnitDerivedStats,
  defenderTerrain: TerrainType,
  tacticMultiplier: number,
  isTactic: boolean,
  isFire: boolean,
): { damage: number; critChance: number; triggeredTraits: string[]; extraMoraleDamage: number; confuseChance: number } {
  const atkMods = evaluateAttackModifiers(attackerDerived.traitIds, {
    attackerBranch: attacker.branch,
    defenderBranch: defender.branch,
    attackerStats: attackerDerived.stats,
    defenderStats: defenderDerived.stats,
    terrain: defenderTerrain,
    isTactic,
    isSiege: false,
    isFire,
  });

  const defMods = evaluateDefenseModifiers(defenderDerived.traitIds, {
    defenderTroopsRatio: defender.troops / Math.max(1, defender.maxTroops),
    isFire,
  });

  const troopFactor = Math.sqrt(Math.max(200, attacker.troops)) * 11.5;
  const statPower =
    attackerDerived.stats.lead * 0.55 + attackerDerived.stats.might * 0.45;
  const defPower = Math.max(
    30,
    defenderDerived.stats.lead * 0.75 + defenderDerived.stats.might * 0.25,
  );
  const statRatio = Math.max(0.55, Math.min(1.85, statPower / defPower));
  const matchup = BRANCH_MATCHUP[attacker.branch][defender.branch];
  const moraleFactor = 0.75 + (attacker.morale / 100) * 0.35;
  const terrainDef = TERRAIN_DEFENSE_MULT[defenderTerrain];

  const base =
    troopFactor *
    statRatio *
    attackerDerived.aptitudeMultiplier *
    matchup *
    moraleFactor *
    terrainDef *
    tacticMultiplier;

  const finalDamage = Math.max(
    60,
    Math.round(base * atkMods.attackMultiplier * defMods.damageTakenMultiplier),
  );

  const baseCrit = 0.08 + Math.max(0, (attackerDerived.stats.might - defenderDerived.stats.might) * 0.003);
  const critChance = Math.max(0.02, Math.min(0.95, baseCrit + atkMods.critBonus));

  return {
    damage: finalDamage,
    critChance,
    triggeredTraits: Array.from(new Set([...atkMods.triggeredTraits, ...defMods.triggeredTraits])),
    extraMoraleDamage: atkMods.extraMoraleDamage,
    confuseChance: defMods.immuneConfusion ? 0 : atkMods.confuseChance,
  };
}

/**
 * Deterministic preview for normal attack or branch tactic.
 * Used identically by UI preview overlays and actual combat resolution.
 * `assumedStance`를 생략하면 상대의 실제 태세로 계산한다. 화면과 AI는 previewUnitAttackAsKnown을 쓴다.
 */
export function previewUnitAttack(
  state: GameState,
  attackerId: string,
  defenderId: string,
  tacticId?: TacticId,
  assumedStance?: DefenseStance | null,
): AttackPreview {
  const empty = (error: string): AttackPreview => ({
    ok: false,
    error,
    tacticId,
    moraleCost: 0,
    successChance: 0,
    critChance: 0,
    expectedDamage: 0,
    critDamage: 0,
    counterDamage: 0,
    forcedMoveTo: null,
    secondaryTargetIds: [],
    firePreview: null,
    triggeredTraits: [],
    stance: null,
    stanceEffect: 'none',
    yieldTo: null,
  });

  const attacker = state.units[attackerId];
  const defender = state.units[defenderId];
  if (!attacker || !defender || attacker.troops <= 0 || defender.troops <= 0) {
    return empty('유효하지 않은 전투 대상입니다.');
  }
  if (attacker.factionId === defender.factionId) {
    return empty('아군 부대는 공격할 수 없습니다.');
  }

  const dist = hexDistance(attacker.coord, defender.coord);
  const attackerDerived = getUnitDerivedStats(state, attacker);
  const defenderDerived = getUnitDerivedStats(state, defender);
  const defenderTile = getTile(state.map, defender.coord);
  const attackerTile = getTile(state.map, attacker.coord);
  if (!defenderTile || !attackerTile) {
    return empty('좌표가 맵 범위를 벗어났습니다.');
  }

  let moraleCost = 0;
  let successChance = 1;
  let tacticMult = 1;
  let extraCrit = 0;
  let forcedMoveTo: HexCoord | null = null;
  let secondaryTargetIds: string[] = [];
  let firePreview: FireChainPreview | null = null;
  const triggered = new Set<string>();

  if (tacticId) {
    const tactic = TACTIC_CATALOG[tacticId];
    if (!tactic || tactic.branch !== attacker.branch) {
      return empty('현재 병과가 사용할 수 없는 전법입니다.');
    }
    if (dist < tactic.minRange || dist > tactic.maxRange) {
      return empty('전법 사거리 밖의 대상입니다.');
    }

    const tacticMods = evaluateTacticModifiers(attackerDerived.traitIds, defenderDerived.traitIds, {
      attackerBranch: attacker.branch,
      attackerIntel: attackerDerived.stats.intel,
      defenderIntel: defenderDerived.stats.intel,
      terrain: defenderTile.terrain,
      isStratagem: false,
      isForcedMove: Boolean(tactic.forcedMove),
    });
    for (const t of tacticMods.triggeredTraits) triggered.add(t);

    moraleCost = Math.max(5, Math.round(tactic.moraleCost * tacticMods.moraleCostMultiplier));
    if (attacker.morale < moraleCost) {
      return empty(`기력이 부족합니다 (필요: ${moraleCost}).`);
    }

    const statEdge = (attackerDerived.stats.might - defenderDerived.stats.might) * 0.004;
    successChance = Math.max(
      0.25,
      Math.min(1.0, tactic.baseSuccess + statEdge + tacticMods.successBonus),
    );
    tacticMult = tactic.damageMultiplier;
    extraCrit = (tactic.critBonus ?? 0) + tacticMods.critBonus;

    if (tactic.forcedMove === 'push' || tactic.forcedMove === 'charge') {
      forcedMoveTo = computePushDestination(state, attacker.coord, defender.coord, defender.factionId);
    } else if (tactic.forcedMove === 'pull') {
      forcedMoveTo = { ...attacker.coord };
    }

    secondaryTargetIds = computeSecondaryTargets(state, attacker, defender, tactic.aoe);
    if (tactic.ignitesFire) {
      firePreview = previewFireChain(state, defender.coord, attacker);
      for (const t of firePreview.triggeredTraits) triggered.add(t);
    }
  } else {
    if (dist < 1 || dist > attackerDerived.attackRange) {
      return empty('공격 사거리 밖의 대상입니다.');
    }
    if (attacker.branch === 'bow' && dist === 1) {
      tacticMult = 0.85;
    }
  }

  const stance =
    assumedStance === undefined ? getActualStance(state, attacker, defender) : assumedStance;
  const yieldTo = stance === 'yield' ? computeYieldDestination(state, attacker, defender) : null;
  const outcome = resolveStanceOutcome(stance, {
    isTactic: Boolean(tacticId),
    isCavalryTactic: Boolean(tacticId && attacker.branch === 'cavalry'),
    isFire: Boolean(tacticId && TACTIC_CATALOG[tacticId].ignitesFire),
    canYield: yieldTo !== null,
  });
  const yields = outcome.effect === 'yield';
  if (outcome.immovable || yields) forcedMoveTo = null;

  const primary = computeRawDamage(
    attacker,
    attackerDerived,
    defender,
    defenderDerived,
    defenderTile.terrain,
    tacticMult * outcome.damageTaken,
    Boolean(tacticId),
    Boolean(tacticId && TACTIC_CATALOG[tacticId].ignitesFire),
  );
  for (const t of primary.triggeredTraits) triggered.add(t);

  const critChance = Math.max(0.02, Math.min(0.98, primary.critChance + extraCrit));
  const critDamage = Math.round(primary.damage * 1.45);

  // Counterattack strength follows the stance; attacker must be within the defender's range and the defender must survive
  let counterDamage = 0;
  const defenderSurvives = defender.troops > primary.damage;
  if (defenderSurvives && outcome.counterMultiplier > 0 && dist <= defenderDerived.attackRange) {
    const counter = computeRawDamage(
      defender,
      defenderDerived,
      attacker,
      attackerDerived,
      attackerTile.terrain,
      outcome.counterMultiplier,
      false,
      false,
    );
    counterDamage = counter.damage;
  }

  return {
    ok: true,
    tacticId,
    moraleCost,
    successChance,
    critChance,
    expectedDamage: primary.damage,
    critDamage,
    counterDamage,
    forcedMoveTo,
    secondaryTargetIds,
    firePreview,
    triggeredTraits: Array.from(triggered),
    stance,
    stanceEffect: outcome.effect,
    yieldTo: yields ? yieldTo : null,
  };
}

/** 공격하는 쪽이 아는 정보로 본 결과. 적장의 기질을 모르면 태세 세 가지의 결과가 모두 나온다. */
export function previewUnitAttackAsKnown(
  state: GameState,
  attackerId: string,
  defenderId: string,
  tacticId?: TacticId,
): AttackPreview[] {
  const attacker = state.units[attackerId];
  const defender = state.units[defenderId];
  if (!attacker || !defender) return [previewUnitAttack(state, attackerId, defenderId, tacticId)];
  return stanceCandidates(state, attacker, defender).map((stance) =>
    previewUnitAttack(state, attackerId, defenderId, tacticId, stance),
  );
}

export interface ExpectedAttack {
  ok: boolean;
  expectedDamage: number;
  counterDamage: number;
  successChance: number;
  moraleCost: number;
  secondaryTargetIds: string[];
  firePreview: FireChainPreview | null;
}

/** 자동 판단용: 아는 정보로 본 결과의 평균. */
export function estimateUnitAttack(
  state: GameState,
  attackerId: string,
  defenderId: string,
  tacticId?: TacticId,
): ExpectedAttack {
  const previews = previewUnitAttackAsKnown(state, attackerId, defenderId, tacticId);
  const first = previews[0]!;
  const mean = (pick: (p: AttackPreview) => number): number =>
    previews.reduce((sum, p) => sum + pick(p), 0) / previews.length;
  return {
    ok: first.ok,
    expectedDamage: mean((p) => p.expectedDamage),
    counterDamage: mean((p) => p.counterDamage),
    successChance: first.successChance,
    moraleCost: first.moraleCost,
    secondaryTargetIds: first.secondaryTargetIds,
    firePreview: first.firePreview,
  };
}

export function handleUnitDestroyed(
  state: GameState,
  unit: UnitState,
  destroyer: UnitState | undefined,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): void {
  // 불로 이미 무너진 부대를 공격 처리에서 한 번 더 무너뜨리지 않는다.
  if (!state.units[unit.id]) return;
  const leaderName = state.officers[unit.officerIds[0]!]?.name ?? unit.id;
  const fallbackCity = Object.values(state.cities).find((c) => c.factionId === unit.factionId);

  const captureMods = destroyer
    ? evaluateCaptureModifiers(getUnitTraitIds(state, destroyer))
    : { captureBonus: 0, triggeredTraits: [] };

  for (const oid of unit.officerIds) {
    const officer = state.officers[oid];
    if (!officer) continue;
    officer.unitId = null;

    // Check capture/wound chance if defeated by an enemy unit
    if (destroyer && captureMods.captureBonus > 0) {
      const capRoll = rollChance(state.rngState, 0.2 + captureMods.captureBonus);
      state.rngState = capRoll.nextState;
      if (capRoll.hit) {
        officer.woundedTurns = 3;
      }
    }

    if (fallbackCity) {
      officer.cityId = fallbackCity.id;
    }
  }

  delete state.units[unit.id];
  pushLog('combat', destroyer?.factionId ?? unit.factionId, `${leaderName} 부대가 괴멸했습니다!`);

  const shift = (target: UnitState, event: 'defeatEnemy' | 'allyFallen'): void => {
    const delta = applyMoraleEvent(state, target, event);
    if (delta === 0 || !state.factions[target.factionId]?.isPlayer) return;
    const name = state.officers[target.officerIds[0]!]?.name ?? target.id;
    const cause = event === 'defeatEnemy' ? '적을 무너뜨려' : '가까운 아군이 무너져';
    pushLog(
      'combat',
      target.factionId,
      `${cause} ${name} 부대(${getUnitDisposition(state, target).name})의 기력이 ${
        delta > 0 ? `${delta} 올랐습니다` : `${-delta} 떨어졌습니다`
      }.`,
    );
  };
  if (destroyer && destroyer.factionId !== unit.factionId && state.units[destroyer.id] && destroyer.troops > 0) {
    shift(destroyer, 'defeatEnemy');
  }
  for (const ally of getAlliesNearFallen(state, unit)) shift(ally, 'allyFallen');
}

/** 싸운 두 부대는 서로 주장의 기질을 알게 된다. */
function learnFromClash(
  state: GameState,
  a: UnitState,
  b: UnitState,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): void {
  for (const [viewer, seen] of [
    [a, b],
    [b, a],
  ] as const) {
    if (!learnUnitDisposition(state, viewer.factionId, seen)) continue;
    if (!state.factions[viewer.factionId]?.isPlayer) continue;
    const name = state.officers[seen.officerIds[0]!]?.name ?? seen.id;
    pushLog(
      'system',
      viewer.factionId,
      `싸워 보니 ${name}의 기질은 ${getUnitDisposition(state, seen).name}입니다.`,
    );
  }
}

export function executeUnitAttack(
  state: GameState,
  attackerId: string,
  defenderId: string,
  tacticId: TacticId | undefined,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string; damageDealt?: number; tacticSucceeded?: boolean; crit?: boolean } {
  const attacker = state.units[attackerId];
  const defender = state.units[defenderId];
  if (!attacker || !defender) {
    return { ok: false, error: '유효하지 않은 전투 대상입니다.' };
  }
  if (attacker.acted || attacker.confusedTurns > 0) {
    return { ok: false, error: '이미 행동했거나 혼란 상태인 부대입니다.' };
  }

  const preview = previewUnitAttack(state, attackerId, defenderId, tacticId);
  if (!preview.ok) {
    return { ok: false, error: preview.error };
  }

  const attackerDerived = getUnitDerivedStats(state, attacker);
  const defenderDerived = getUnitDerivedStats(state, defender);
  const defenderTile = getTile(state.map, defender.coord)!;

  attacker.acted = true;
  learnFromClash(state, attacker, defender, pushLog);
  if (preview.moraleCost > 0) {
    attacker.morale = Math.max(0, attacker.morale - preview.moraleCost);
  }

  let tacticSucceeded = true;
  if (tacticId) {
    const roll = rollChance(state.rngState, preview.successChance);
    state.rngState = roll.nextState;
    tacticSucceeded = roll.hit;
  }

  let crit = false;
  let actualDamage = preview.expectedDamage;
  if (tacticId && !tacticSucceeded) {
    // Failed tactic falls back to a glancing 45% normal strike
    actualDamage = Math.round(preview.expectedDamage * 0.45);
  } else {
    const critRoll = rollChance(state.rngState, preview.critChance);
    state.rngState = critRoll.nextState;
    crit = critRoll.hit;
    if (crit) {
      actualDamage = preview.critDamage;
    }
  }

  defender.troops = Math.max(0, defender.troops - actualDamage);

  // Morale loss & tactic side effects
  const defMods = evaluateDefenseModifiers(defenderDerived.traitIds, {
    defenderTroopsRatio: defender.troops / Math.max(1, defender.maxTroops),
    isFire: false,
  });

  let moraleDamage = crit ? 10 : 5;
  if (tacticId && tacticSucceeded) {
    const tactic = TACTIC_CATALOG[tacticId];
    applyMoraleEvent(state, attacker, 'tacticHit');
    moraleDamage += tactic.extraMoraleDamage ?? 0;

    const tacticMods = evaluateTacticModifiers(attackerDerived.traitIds, defenderDerived.traitIds, {
      attackerBranch: attacker.branch,
      attackerIntel: attackerDerived.stats.intel,
      defenderIntel: defenderDerived.stats.intel,
      terrain: defenderTile.terrain,
      isStratagem: false,
      isForcedMove: Boolean(tactic.forcedMove),
    });
    moraleDamage += tacticMods.extraMoraleDamage;

    // Confusion chance from tactic or ambush_forest
    const confuseProb = Math.max(tactic.confuseChance ?? 0, tacticMods.confuseChance);
    if (confuseProb > 0 && !defMods.immuneConfusion && defender.troops > 0) {
      const cRoll = rollChance(state.rngState, confuseProb);
      state.rngState = cRoll.nextState;
      if (cRoll.hit) {
        defender.confusedTurns = Math.max(defender.confusedTurns, 1);
      }
    }

    // Forced movement
    if (defender.troops > 0 && tactic.forcedMove && preview.forcedMoveTo) {
      if (tactic.forcedMove === 'push') {
        defender.coord = { ...preview.forcedMoveTo };
      } else if (tactic.forcedMove === 'charge') {
        const oldDefenderCoord = { ...defender.coord };
        defender.coord = { ...preview.forcedMoveTo };
        attacker.coord = oldDefenderCoord;
      } else if (tactic.forcedMove === 'pull') {
        const oldAttackerCoord = { ...attacker.coord };
        const oldDefenderCoord = { ...defender.coord };
        defender.coord = oldAttackerCoord;
        attacker.coord = oldDefenderCoord;
      }
    }

    // Secondary AoE targets (sweep / pierce)
    for (const secId of preview.secondaryTargetIds) {
      const sec = state.units[secId];
      if (!sec || sec.troops <= 0) continue;
      const secDmg = Math.round(actualDamage * 0.72);
      sec.troops = Math.max(0, sec.troops - secDmg);
      sec.morale = Math.max(0, sec.morale - 6);
      if (sec.troops <= 0) {
        handleUnitDestroyed(state, sec, attacker, pushLog);
      }
    }

    // Fire arrow ignition
    if (tactic.ignitesFire) {
      executeFireIgnite(
        state,
        defender.coord,
        attacker,
        pushLog,
        (u, d) => handleUnitDestroyed(state, u, d, pushLog),
      );
    }
  }

  defender.morale = Math.max(0, defender.morale - Math.round(moraleDamage * defMods.moraleLossMultiplier));
  if (defender.troops > 0) {
    applyMoraleEvent(state, defender, 'endureHit');
    if (preview.yieldTo) {
      defender.coord = { ...preview.yieldTo };
      defender.yieldSpent = true;
    }
  }

  const actionLabel = tacticId
    ? tacticSucceeded
      ? `[${TACTIC_CATALOG[tacticId].name}]`
      : `[${TACTIC_CATALOG[tacticId].name} 실패]`
    : '공격';
  const critLabel = crit ? ' 회심!' : '';
  pushLog(
    'combat',
    attacker.factionId,
    `${attackerDerived.leaderName} 부대의 ${actionLabel}${critLabel} → ${defenderDerived.leaderName} 부대에 ${actualDamage} 피해. (${STANCE_EFFECT_LABELS[preview.stanceEffect]})`,
  );

  if (defender.troops <= 0) {
    handleUnitDestroyed(state, defender, attacker, pushLog);
  } else if (preview.counterDamage > 0 && defender.confusedTurns === 0) {
    // Counterattack only if still in range after any forced movement
    const postDist = hexDistance(attacker.coord, defender.coord);
    if (postDist <= defenderDerived.attackRange) {
      attacker.troops = Math.max(0, attacker.troops - preview.counterDamage);
      if (attacker.troops <= 0) {
        handleUnitDestroyed(state, attacker, defender, pushLog);
      }
    }
  }

  return { ok: true, damageDealt: actualDamage, tacticSucceeded, crit };
}

export interface CityAttackPreview {
  ok: boolean;
  error?: string;
  defenseDamage: number;
  troopsDamage: number;
  counterDamage: number;
  willCapture: boolean;
  triggeredTraits: string[];
}

export function previewCityAttack(
  state: GameState,
  attackerId: string,
  cityId: string,
): CityAttackPreview {
  const empty = (error: string): CityAttackPreview => ({
    ok: false,
    error,
    defenseDamage: 0,
    troopsDamage: 0,
    counterDamage: 0,
    willCapture: false,
    triggeredTraits: [],
  });

  const attacker = state.units[attackerId];
  const city = state.cities[cityId];
  if (!attacker || attacker.troops <= 0 || !city) {
    return empty('유효하지 않은 공성 대상입니다.');
  }
  if (attacker.factionId === city.factionId) {
    return empty('아군 도시는 공격할 수 없습니다.');
  }

  const derived = getUnitDerivedStats(state, attacker);
  const dist = hexDistance(attacker.coord, city.coord);
  if (dist < 1 || dist > derived.attackRange) {
    return empty('도시 공성 사거리 밖입니다.');
  }

  const atkMods = evaluateAttackModifiers(derived.traitIds, {
    attackerBranch: attacker.branch,
    attackerStats: derived.stats,
    terrain: 'city',
    isTactic: false,
    isSiege: true,
    isFire: false,
  });

  const baseScale = Math.sqrt(Math.max(200, attacker.troops)) * 6.2;
  const statFactor = 0.65 + (derived.stats.lead * 0.6 + derived.stats.might * 0.4) / 140;
  const defenseDamage = Math.max(
    90,
    Math.round(baseScale * statFactor * derived.aptitudeMultiplier * atkMods.attackMultiplier),
  );
  const troopsDamage = Math.max(
    120,
    Math.round(defenseDamage * 1.45),
  );

  const willCapture = city.defense - defenseDamage <= 0 || city.troops - troopsDamage <= 0;
  const counterDamage =
    !willCapture && city.troops > 0
      ? Math.max(60, Math.round(Math.sqrt(Math.min(city.troops, 8000)) * 5.2))
      : 0;

  return {
    ok: true,
    defenseDamage,
    troopsDamage,
    counterDamage,
    willCapture,
    triggeredTraits: atkMods.triggeredTraits,
  };
}

export function captureCity(
  state: GameState,
  city: CityState,
  newFactionId: string,
  capturingUnit: UnitState | undefined,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): void {
  const oldFactionId = city.factionId;
  const newFaction = state.factions[newFactionId];
  const oldFaction = state.factions[oldFactionId];

  city.factionId = newFactionId;
  city.defense = Math.max(400, Math.round(city.maxDefense * 0.35));
  city.order = Math.max(40, city.order - 20);
  city.troops = Math.max(0, city.troops);

  // Relocate defending officers stationed in this city to another city of their faction, or capture/recruit
  const remainingOldCities = Object.values(state.cities).filter(
    (c) => c.factionId === oldFactionId && c.id !== city.id,
  );

  for (const officer of Object.values(state.officers)) {
    if (officer.cityId !== city.id || officer.factionId !== oldFactionId) continue;
    if (officer.unitId !== null) continue;

    if (remainingOldCities.length > 0) {
      officer.cityId = remainingOldCities[0]!.id;
    } else {
      // Old faction lost its last city: non-leader officers may defect to the victor
      if (oldFaction && officer.id !== oldFaction.leaderId) {
        officer.factionId = newFactionId;
        officer.cityId = city.id;
        officer.loyalty = 75;
      }
    }
  }

  // Move capturing unit garrison into the city if desired, or keep on field with city secured
  if (capturingUnit) {
    const bonusTroops = Math.min(1000, Math.round(capturingUnit.troops * 0.25));
    if (capturingUnit.troops > bonusTroops + 500) {
      capturingUnit.troops -= bonusTroops;
      city.troops += bonusTroops;
    }
  }

  pushLog(
    'capture',
    newFactionId,
    `${newFaction?.name ?? newFactionId}이(가) ${city.name}을(를) 함락했습니다!`,
  );

  // Check if old faction has zero cities left -> eliminated
  if (remainingOldCities.length === 0 && oldFaction && !oldFaction.eliminated) {
    oldFaction.eliminated = true;
    // Disband remaining field units of eliminated faction
    for (const unit of Object.values(state.units)) {
      if (unit.factionId === oldFactionId) {
        for (const oid of unit.officerIds) {
          const officer = state.officers[oid];
          if (officer) {
            officer.unitId = null;
          }
        }
        delete state.units[unit.id];
      }
    }
    pushLog('capture', newFactionId, `${oldFaction.name} 세력이 멸망했습니다!`);
  }
}

export function executeCityAttack(
  state: GameState,
  attackerId: string,
  cityId: string,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string; captured?: boolean; defenseDamage?: number } {
  const attacker = state.units[attackerId];
  const city = state.cities[cityId];
  if (!attacker || !city) {
    return { ok: false, error: '유효하지 않은 공성 대상입니다.' };
  }
  if (attacker.acted || attacker.confusedTurns > 0) {
    return { ok: false, error: '이미 행동했거나 혼란 상태인 부대입니다.' };
  }

  const preview = previewCityAttack(state, attackerId, cityId);
  if (!preview.ok) {
    return { ok: false, error: preview.error };
  }

  const derived = getUnitDerivedStats(state, attacker);
  attacker.acted = true;
  city.defense = Math.max(0, city.defense - preview.defenseDamage);
  city.troops = Math.max(0, city.troops - preview.troopsDamage);

  pushLog(
    'combat',
    attacker.factionId,
    `${derived.leaderName} 부대가 ${city.name}을(를) 공성하여 내구 -${preview.defenseDamage}, 수비병 -${preview.troopsDamage} 피해를 입혔습니다.`,
  );

  if (city.defense <= 0 || city.troops <= 0) {
    captureCity(state, city, attacker.factionId, attacker, pushLog);
    return { ok: true, captured: true, defenseDamage: preview.defenseDamage };
  }

  if (preview.counterDamage > 0) {
    attacker.troops = Math.max(0, attacker.troops - preview.counterDamage);
    if (attacker.troops <= 0) {
      handleUnitDestroyed(state, attacker, undefined, pushLog);
    }
  }

  return { ok: true, captured: false, defenseDamage: preview.defenseDamage };
}

export const CONFUSE_MORALE_COST = 15;

export interface ConfusePreview {
  ok: boolean;
  error?: string;
  moraleCost: number;
  successChance: number;
  immune: boolean;
  propagateTargetId: string | null;
  triggeredTraits: string[];
}

export function previewConfuse(
  state: GameState,
  casterId: string,
  targetId: string,
  assumedStance?: DefenseStance | null,
): ConfusePreview {
  const empty = (error: string): ConfusePreview => ({
    ok: false,
    error,
    moraleCost: 0,
    successChance: 0,
    immune: false,
    propagateTargetId: null,
    triggeredTraits: [],
  });

  const caster = state.units[casterId];
  const target = state.units[targetId];
  if (!caster || !target || caster.troops <= 0 || target.troops <= 0) {
    return empty('유효하지 않은 계략 대상입니다.');
  }
  if (caster.factionId === target.factionId) {
    return empty('아군 부대에는 혼란 계략을 사용할 수 없습니다.');
  }
  if (hexDistance(caster.coord, target.coord) > 2) {
    return empty('혼란 계략 사거리(2칸) 밖입니다.');
  }

  const casterDerived = getUnitDerivedStats(state, caster);
  const targetDerived = getUnitDerivedStats(state, target);
  const targetTile = getTile(state.map, target.coord)!;

  const mods = evaluateTacticModifiers(casterDerived.traitIds, targetDerived.traitIds, {
    attackerBranch: caster.branch,
    attackerIntel: casterDerived.stats.intel,
    defenderIntel: targetDerived.stats.intel,
    terrain: targetTile.terrain,
    isStratagem: true,
    isForcedMove: false,
  });

  const moraleCost = Math.max(5, Math.round(CONFUSE_MORALE_COST * mods.moraleCostMultiplier));
  if (caster.morale < moraleCost) {
    return empty(`기력이 부족합니다 (필요: ${moraleCost}).`);
  }

  if (mods.immuneConfusion) {
    return {
      ok: true,
      moraleCost,
      successChance: 0,
      immune: true,
      propagateTargetId: null,
      triggeredTraits: mods.triggeredTraits,
    };
  }

  const intelDiff = casterDerived.stats.intel - targetDerived.stats.intel;
  const stance =
    assumedStance === undefined ? getActualStance(state, caster, target) : assumedStance;
  const stanceBonus = stance === 'hold' ? STANCE_RULES.hold.confuseBonus : 0;
  const rawChance =
    0.52 + intelDiff * 0.008 + mods.successBonus + stanceBonus - mods.stratagemResist;
  const successChance = Math.max(0.1, Math.min(0.95, rawChance));

  let propagateTargetId: string | null = null;
  if (mods.propagateCount > 0) {
    const adjacentEnemy = Object.values(state.units).find(
      (u) =>
        u.troops > 0 &&
        u.factionId !== caster.factionId &&
        u.id !== target.id &&
        hexDistance(target.coord, u.coord) === 1,
    );
    propagateTargetId = adjacentEnemy?.id ?? null;
  }

  return {
    ok: true,
    moraleCost,
    successChance,
    immune: false,
    propagateTargetId,
    triggeredTraits: mods.triggeredTraits,
  };
}

/** 시전하는 쪽이 아는 정보로 본 혼란 계략의 결과. 기질을 모르면 가장 낮은 성공률을 쓴다. */
export function previewConfuseAsKnown(
  state: GameState,
  casterId: string,
  targetId: string,
): ConfusePreview {
  const caster = state.units[casterId];
  const target = state.units[targetId];
  if (!caster || !target) return previewConfuse(state, casterId, targetId);
  return stanceCandidates(state, caster, target)
    .map((stance) => previewConfuse(state, casterId, targetId, stance))
    .reduce((low, p) => (p.successChance < low.successChance ? p : low));
}

export function executeConfuse(
  state: GameState,
  casterId: string,
  targetId: string,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string; succeeded?: boolean; propagated?: boolean } {
  const caster = state.units[casterId];
  const target = state.units[targetId];
  if (!caster || !target) {
    return { ok: false, error: '유효하지 않은 계략 대상입니다.' };
  }
  if (caster.acted || caster.confusedTurns > 0) {
    return { ok: false, error: '이미 행동했거나 혼란 상태인 부대입니다.' };
  }

  const preview = previewConfuse(state, casterId, targetId);
  if (!preview.ok) {
    return { ok: false, error: preview.error };
  }

  const casterName = getUnitDerivedStats(state, caster).leaderName;
  const targetName = getUnitDerivedStats(state, target).leaderName;
  caster.acted = true;
  learnFromClash(state, caster, target, pushLog);
  caster.morale = Math.max(0, caster.morale - preview.moraleCost);

  if (preview.immune) {
    pushLog('combat', caster.factionId, `${targetName} 부대가 [청명]으로 혼란 계략을 무효화했습니다.`);
    return { ok: true, succeeded: false, propagated: false };
  }

  const roll = rollChance(state.rngState, preview.successChance);
  state.rngState = roll.nextState;
  if (!roll.hit) {
    pushLog('combat', caster.factionId, `${casterName} 부대의 혼란 계략이 실패했습니다.`);
    return { ok: true, succeeded: false, propagated: false };
  }

  target.confusedTurns = Math.max(target.confusedTurns, 1);
  applyMoraleEvent(state, caster, 'tacticHit');
  let propagated = false;
  if (preview.propagateTargetId) {
    const extra = state.units[preview.propagateTargetId];
    if (extra && extra.troops > 0) {
      const extraDef = evaluateDefenseModifiers(getUnitTraitIds(state, extra), {
        defenderTroopsRatio: 1,
        isFire: false,
      });
      if (!extraDef.immuneConfusion) {
        extra.confusedTurns = Math.max(extra.confusedTurns, 1);
        propagated = true;
      }
    }
  }

  pushLog(
    'combat',
    caster.factionId,
    `${casterName} 부대가 ${targetName} 부대를 혼란에 빠뜨렸습니다!${propagated ? ' (연쇄 전파!)' : ''}`,
  );
  return { ok: true, succeeded: true, propagated };
}
