import { BRANCH_BASE_MOVE, hexDistance, hexEqual } from './hex';
import { nextInt } from './rng';
import {
  evaluateDomesticModifiers,
  evaluateMoveModifiers,
  evaluateTurnStartModifiers,
  getCityTraitIds,
  getUnitTraitIds,
} from './traits';
import type {
  CityState,
  DevelopmentPlot,
  FacilityType,
  GameLogEntry,
  GameState,
  HexCoord,
  OfficerState,
  UnitBranch,
  UnitState,
} from './types';

export const AP_COST = {
  buildFacility: 20,
  mergeFacilities: 20,
  recruit: 20,
  train: 15,
  patrol: 15,
  transport: 25,
  march: 15,
  transfer: 10,
  reward: 10,
  search: 15,
} as const;

export const FACILITY_BUILD_GOLD: Record<FacilityType, number> = {
  market: 300,
  farm: 300,
  barracks: 350,
  smith: 400,
  stable: 400,
};

export const MERGE_GOLD_COST = 200;
export const RECRUIT_GOLD_COST = 400;
export const TRAIN_GOLD_COST = 100;
export const PATROL_GOLD_COST = 150;
export const REWARD_GOLD_COST = 150;

export const FACILITY_LABELS: Record<FacilityType, string> = {
  market: '시장',
  farm: '농장',
  barracks: '병영',
  smith: '대장간',
  stable: '마구간',
};

const LEVEL_MARKET_YIELD: Record<1 | 2 | 3, number> = { 1: 240, 2: 460, 3: 780 };
const LEVEL_FARM_YIELD: Record<1 | 2 | 3, number> = { 1: 700, 2: 1350, 3: 2250 };
const LEVEL_SMITH_YIELD: Record<1 | 2 | 3, number> = { 1: 260, 2: 500, 3: 840 };
const LEVEL_STABLE_YIELD: Record<1 | 2 | 3, number> = { 1: 420, 2: 800, 3: 1350 };

export interface CityDevelopmentTierInfo {
  tier: 1 | 2 | 3;
  label: string;
  shortLabel: string;
  totalFacilityLevels: number;
  nextTierAt: number | null;
  castleAssetKey: 'castle_lv1' | 'castle_lv2' | 'castle_lv3';
}

/**
 * Computes visual & structural development tier of a city from its built facility levels.
 * Lv1 소성 (0~3) -> Lv2 중성 (4~8) -> Lv3 대성 (9+)
 */
export function getCityDevelopmentTier(city: CityState): CityDevelopmentTierInfo {
  let total = 0;
  for (const p of city.plots) {
    if (p.facility) {
      total += p.facility.level;
    }
  }
  if (total >= 9) {
    return {
      tier: 3,
      label: '대성 (大城)',
      shortLabel: '대성',
      totalFacilityLevels: total,
      nextTierAt: null,
      castleAssetKey: 'castle_lv3',
    };
  }
  if (total >= 4) {
    return {
      tier: 2,
      label: '중성 (中城)',
      shortLabel: '중성',
      totalFacilityLevels: total,
      nextTierAt: 9,
      castleAssetKey: 'castle_lv2',
    };
  }
  return {
    tier: 1,
    label: '소성 (小城)',
    shortLabel: '소성',
    totalFacilityLevels: total,
    nextTierAt: 4,
    castleAssetKey: 'castle_lv1',
  };
}

function findPlot(city: CityState, coord: HexCoord): DevelopmentPlot | undefined {
  return city.plots.find((p) => hexEqual(p.coord, coord));
}

export function getIdleOfficersInCityList(state: GameState, cityId: string): OfficerState[] {
  return Object.values(state.officers).filter(
    (o) => o.cityId === cityId && o.unitId === null && o.woundedTurns === 0 && !o.actedThisTurn,
  );
}

/**
 * Resolves 1~3 participating officers for a domestic/personnel action.
 * Supports explicit `officerIds`, legacy single `officerId`, or automatic best-officer fallback (for AI).
 */
function resolveDomesticOfficers(
  state: GameState,
  cityId: string,
  statKey: 'politics' | 'charm' | 'lead' | 'might' | 'intel',
  officerIds?: string[],
  officerId?: string,
): { ok: true; officers: OfficerState[] } | { ok: false; error: string } {
  const requested =
    officerIds && officerIds.length > 0
      ? officerIds
      : officerId
        ? [officerId]
        : null;

  if (requested) {
    if (requested.length > 3) {
      return { ok: false, error: '내정 담당 장수는 최대 3명까지 선택할 수 있습니다.' };
    }
    const seen = new Set<string>();
    const resolved: OfficerState[] = [];
    for (const id of requested) {
      if (seen.has(id)) {
        return { ok: false, error: '중복된 장수를 선택할 수 없습니다.' };
      }
      seen.add(id);
      const o = state.officers[id];
      if (!o || o.cityId !== cityId || o.unitId !== null || o.woundedTurns > 0 || o.actedThisTurn) {
        return { ok: false, error: '선택한 장수 중 현재 행동할 수 없는 장수가 있습니다.' };
      }
      resolved.push(o);
    }
    return { ok: true, officers: resolved };
  }

  const idle = getIdleOfficersInCityList(state, cityId);
  if (idle.length === 0) {
    return { ok: false, error: '행동 가능한 장수가 없습니다.' };
  }
  idle.sort((a, b) => b.stats[statKey] - a.stats[statKey]);
  return { ok: true, officers: [idle[0]!] };
}

/**
 * Cooperation formula: primary officer contributes 100% of their stat;
 * each cooperating deputy contributes 35% of theirs.
 */
function computeCoopStat(
  officers: readonly OfficerState[],
  extractor: (o: OfficerState) => number,
): number {
  const values = officers.map(extractor).sort((a, b) => b - a);
  if (values.length === 0) return 0;
  let sum = values[0]!;
  for (let i = 1; i < values.length; i += 1) {
    sum += values[i]! * 0.35;
  }
  return sum;
}

function getCombinedDomesticTraitIds(
  state: GameState,
  cityId: string,
  officers: readonly OfficerState[],
): string[] {
  const set = new Set<string>(getCityTraitIds(state, cityId));
  for (const o of officers) {
    if (o.traitId) set.add(o.traitId);
  }
  return Array.from(set);
}

function computeBuildDiscountedGold(baseGold: number, officers: readonly OfficerState[]): number {
  const coopPolitics = computeCoopStat(officers, (o) => o.stats.politics);
  // High politics discounts build/merge cost up to 30%
  const discountRate = Math.max(0, Math.min(0.3, (coopPolitics - 60) * 0.0028));
  return Math.max(80, Math.round(baseGold * (1 - discountRate)));
}

function computeRecruitResult(
  state: GameState,
  city: CityState,
  officers: readonly OfficerState[],
): { recruited: number; nextOrder: number; nextMorale: number; triggeredTraits: string[] } {
  const barracksPower = city.plots.reduce((acc, p) => {
    if (p.facility?.type === 'barracks') {
      return acc + (p.facility.level === 3 ? 3.2 : p.facility.level === 2 ? 1.9 : 1.0);
    }
    return acc;
  }, 0);

  const mods = evaluateDomesticModifiers(getCombinedDomesticTraitIds(state, city.id, officers));
  const coopCharm = computeCoopStat(officers, (o) => o.stats.charm);
  const baseRecruit = 700 + barracksPower * 550 + coopCharm * 14;
  const orderFactor = 0.65 + (city.order / 100) * 0.35;
  const recruited = Math.round(baseRecruit * orderFactor * mods.recruitMultiplier);

  const prevTroops = city.troops;
  const nextTroops = prevTroops + recruited;
  const blendedMorale = Math.round(
    (prevTroops * city.morale + recruited * 45) / Math.max(1, nextTroops),
  );

  return {
    recruited,
    nextOrder: Math.max(0, city.order - 5),
    nextMorale: Math.max(20, Math.min(100, blendedMorale)),
    triggeredTraits: mods.triggeredTraits,
  };
}

function computeTrainResult(
  state: GameState,
  city: CityState,
  officers: readonly OfficerState[],
): { moraleGain: number; nextMorale: number; triggeredTraits: string[] } {
  const mods = evaluateDomesticModifiers(getCombinedDomesticTraitIds(state, city.id, officers));
  const coopMartial = computeCoopStat(officers, (o) => (o.stats.lead + o.stats.might) / 2);
  const rawGain = (5 + coopMartial / 9.5) * mods.trainMultiplier;
  const moraleGain = Math.min(100 - city.morale, Math.max(4, Math.round(rawGain)));
  return {
    moraleGain,
    nextMorale: city.morale + moraleGain,
    triggeredTraits: mods.triggeredTraits,
  };
}

function computePatrolResult(
  state: GameState,
  city: CityState,
  officers: readonly OfficerState[],
): { orderGain: number; nextOrder: number; triggeredTraits: string[] } {
  const mods = evaluateDomesticModifiers(getCombinedDomesticTraitIds(state, city.id, officers));
  const coopCivic = computeCoopStat(officers, (o) => (o.stats.politics + o.stats.charm) / 2);
  const bonus = mods.cityOrderRegen > 0 ? 2 : 0;
  const rawGain = 4 + coopCivic / 10 + bonus;
  const orderGain = Math.min(100 - city.order, Math.max(5, Math.round(rawGain)));
  return {
    orderGain,
    nextOrder: city.order + orderGain,
    triggeredTraits: mods.triggeredTraits,
  };
}

function computeSearchPreviewMetrics(officers: readonly OfficerState[]): {
  expectedGoldMin: number;
  expectedGoldMax: number;
  expectedFoodMax: number;
  successRate: number;
} {
  const coopDetect = computeCoopStat(officers, (o) => o.stats.intel * 0.6 + o.stats.charm * 0.4);
  const successRate = Math.max(0.35, Math.min(0.96, 0.35 + coopDetect * 0.0045));
  const expectedGoldMin = Math.round(140 + coopDetect * 2.2);
  const expectedGoldMax = Math.round(280 + coopDetect * 4.5);
  const expectedFoodMax = Math.round(600 + coopDetect * 10);
  return { expectedGoldMin, expectedGoldMax, expectedFoodMax, successRate };
}

export type DomesticPreviewRequest =
  | {
      kind: 'build_facility';
      cityId: string;
      facilityType: FacilityType;
      officerIds: string[];
    }
  | {
      kind: 'merge_facilities';
      cityId: string;
      facilityType: FacilityType;
      resultLevel: 2 | 3;
      officerIds: string[];
    }
  | { kind: 'recruit'; cityId: string; officerIds: string[] }
  | { kind: 'train'; cityId: string; officerIds: string[] }
  | { kind: 'patrol'; cityId: string; officerIds: string[] }
  | { kind: 'search'; cityId: string; officerIds: string[] };

export interface DomesticActionPreview {
  ok: boolean;
  error?: string;
  apCost: number;
  goldCost: number;
  headline: string;
  details: string[];
  numericValue: number;
  triggeredTraits: string[];
}

/**
 * Shared domestic preview calculator used identically by UI comparison modals and core execution.
 */
export function previewDomesticAction(
  state: GameState,
  req: DomesticPreviewRequest,
): DomesticActionPreview {
  const city = state.cities[req.cityId];
  if (!city) {
    return {
      ok: false,
      error: '유효하지 않은 도시입니다.',
      apCost: 0,
      goldCost: 0,
      headline: '',
      details: [],
      numericValue: 0,
      triggeredTraits: [],
    };
  }

  const statKey =
    req.kind === 'recruit'
      ? 'charm'
      : req.kind === 'train'
        ? 'lead'
        : req.kind === 'search'
          ? 'intel'
          : 'politics';

  if (req.officerIds.length === 0) {
    return {
      ok: false,
      error: '담당 장수를 1~3명 선택하세요.',
      apCost: 0,
      goldCost: 0,
      headline: '장수를 선택하면 예상 효과가 표시됩니다.',
      details: [],
      numericValue: 0,
      triggeredTraits: [],
    };
  }

  const resolved = resolveDomesticOfficers(state, req.cityId, statKey, req.officerIds);
  if (!resolved.ok) {
    return {
      ok: false,
      error: resolved.error,
      apCost: 0,
      goldCost: 0,
      headline: '',
      details: [],
      numericValue: 0,
      triggeredTraits: [],
    };
  }

  const officers = resolved.officers;
  switch (req.kind) {
    case 'build_facility': {
      const baseGold = FACILITY_BUILD_GOLD[req.facilityType];
      const goldCost = computeBuildDiscountedGold(baseGold, officers);
      const saved = baseGold - goldCost;
      const yieldHint =
        req.facilityType === 'market'
          ? `월 금 수입 약 +${LEVEL_MARKET_YIELD[1]}`
          : req.facilityType === 'farm'
            ? `월 병량 수입 약 +${LEVEL_FARM_YIELD[1]}`
            : req.facilityType === 'barracks'
              ? '모병 효율 대폭 상승 (+550 기본)'
              : req.facilityType === 'smith'
                ? `월 창·극·노 각 +${LEVEL_SMITH_YIELD[1]}`
                : `월 군마 +${LEVEL_STABLE_YIELD[1]}`;
      return {
        ok: true,
        apCost: AP_COST.buildFacility,
        goldCost,
        headline: `${FACILITY_LABELS[req.facilityType]} Lv1 건설 · 비용 ${goldCost}금${saved > 0 ? ` (${saved}금 절감)` : ''}`,
        details: [yieldHint, `참여 장수 정치 합산 효율 반영 (${officers.map((o) => o.name).join('·')})`],
        numericValue: goldCost,
        triggeredTraits: [],
      };
    }

    case 'merge_facilities': {
      const goldCost = computeBuildDiscountedGold(MERGE_GOLD_COST, officers);
      const saved = MERGE_GOLD_COST - goldCost;
      return {
        ok: true,
        apCost: AP_COST.mergeFacilities,
        goldCost,
        headline: `${FACILITY_LABELS[req.facilityType]} Lv${req.resultLevel} 흡수 합병 · 비용 ${goldCost}금${saved > 0 ? ` (${saved}금 절감)` : ''}`,
        details: ['인접 동일 시설을 통합해 등급과 산출량을 끌어올리고 빈 구획 1칸을 확보합니다.'],
        numericValue: req.resultLevel,
        triggeredTraits: [],
      };
    }

    case 'recruit': {
      const res = computeRecruitResult(state, city, officers);
      return {
        ok: true,
        apCost: AP_COST.recruit,
        goldCost: RECRUIT_GOLD_COST,
        headline: `예상 모병 +${res.recruited.toLocaleString()}명`,
        details: [
          `병력 ${city.troops.toLocaleString()} → ${(city.troops + res.recruited).toLocaleString()}명`,
          `치안 ${city.order} → ${res.nextOrder} · 기력 ${city.morale} → ${res.nextMorale}`,
        ],
        numericValue: res.recruited,
        triggeredTraits: res.triggeredTraits,
      };
    }

    case 'train': {
      const res = computeTrainResult(state, city, officers);
      return {
        ok: true,
        apCost: AP_COST.train,
        goldCost: TRAIN_GOLD_COST,
        headline: `예상 기력 +${res.moraleGain} (${city.morale} → ${res.nextMorale})`,
        details: [`담당 장수 통솔·무력 협력 반영 (${officers.map((o) => o.name).join('·')})`],
        numericValue: res.moraleGain,
        triggeredTraits: res.triggeredTraits,
      };
    }

    case 'patrol': {
      const res = computePatrolResult(state, city, officers);
      return {
        ok: true,
        apCost: AP_COST.patrol,
        goldCost: PATROL_GOLD_COST,
        headline: `예상 치안 +${res.orderGain} (${city.order} → ${res.nextOrder})`,
        details: [`담당 장수 정치·매력 협력 반영 (${officers.map((o) => o.name).join('·')})`],
        numericValue: res.orderGain,
        triggeredTraits: res.triggeredTraits,
      };
    }

    case 'search': {
      const m = computeSearchPreviewMetrics(officers);
      return {
        ok: true,
        apCost: AP_COST.search,
        goldCost: 0,
        headline: `발견 확률 ${Math.round(m.successRate * 100)}% · 예상 금 ${m.expectedGoldMin}~${m.expectedGoldMax} 또는 병량 최대 ${m.expectedFoodMax}`,
        details: [`담당 장수 지력·매력 협력 반영 (${officers.map((o) => o.name).join('·')})`],
        numericValue: Math.round(m.successRate * 100),
        triggeredTraits: [],
      };
    }
  }
}

export interface MergePair {
  target: HexCoord;
  source: HexCoord;
  facilityType: FacilityType;
  resultLevel: 2 | 3;
}

export function getMergeablePlotPairs(city: CityState): MergePair[] {
  const pairs: MergePair[] = [];
  for (let i = 0; i < city.plots.length; i += 1) {
    const target = city.plots[i]!;
    if (!target.facility || target.facility.level >= 3) continue;

    for (let j = 0; j < city.plots.length; j += 1) {
      if (i === j) continue;
      const source = city.plots[j]!;
      if (!source.facility) continue;
      if (source.facility.type !== target.facility.type) continue;
      if (hexDistance(target.coord, source.coord) !== 1) continue;
      if (source.facility.level > target.facility.level) continue;

      const resultLevel = Math.min(3, target.facility.level + 1) as 2 | 3;
      pairs.push({
        target: target.coord,
        source: source.coord,
        facilityType: target.facility.type,
        resultLevel,
      });
    }
  }
  return pairs;
}

export function buildFacility(
  state: GameState,
  factionId: string,
  cityId: string,
  plotCoord: HexCoord,
  facilityType: FacilityType,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  officerIds?: string[],
): { ok: boolean; error?: string; goldSpent?: number } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (faction.ap < AP_COST.buildFacility) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.buildFacility}).` };
  }

  const plot = findPlot(city, plotCoord);
  if (!plot) {
    return { ok: false, error: '해당 도시의 개발 구획이 아닙니다.' };
  }
  if (plot.facility !== null) {
    return { ok: false, error: '이미 시설이 건설된 구획입니다.' };
  }

  const resolved = resolveDomesticOfficers(state, cityId, 'politics', officerIds, officerId);
  if (!resolved.ok) return { ok: false, error: resolved.error };

  const goldCost = computeBuildDiscountedGold(FACILITY_BUILD_GOLD[facilityType], resolved.officers);
  if (city.gold < goldCost) {
    return { ok: false, error: `금이 부족합니다 (필요: ${goldCost}).` };
  }

  faction.ap -= AP_COST.buildFacility;
  city.gold -= goldCost;
  plot.facility = { type: facilityType, level: 1 };
  for (const o of resolved.officers) {
    o.actedThisTurn = true;
  }

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}에 ${FACILITY_LABELS[facilityType]}(Lv1)을 건설했습니다. (담당: ${resolved.officers.map((o) => o.name).join('·')}, ${goldCost}금)`,
  );
  return { ok: true, goldSpent: goldCost };
}

export function mergeFacilities(
  state: GameState,
  factionId: string,
  cityId: string,
  targetCoord: HexCoord,
  sourceCoord: HexCoord,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  officerIds?: string[],
): { ok: boolean; error?: string; newLevel?: 2 | 3 } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (faction.ap < AP_COST.mergeFacilities) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.mergeFacilities}).` };
  }

  const targetPlot = findPlot(city, targetCoord);
  const sourcePlot = findPlot(city, sourceCoord);
  if (!targetPlot || !sourcePlot) {
    return { ok: false, error: '해당 도시의 개발 구획이 아닙니다.' };
  }
  if (hexEqual(targetCoord, sourceCoord) || hexDistance(targetCoord, sourceCoord) !== 1) {
    return { ok: false, error: '인접한 두 구획만 흡수 합병할 수 있습니다.' };
  }
  if (!targetPlot.facility || !sourcePlot.facility) {
    return { ok: false, error: '양쪽 구획 모두 시설이 있어야 합병할 수 있습니다.' };
  }
  if (targetPlot.facility.type !== sourcePlot.facility.type) {
    return { ok: false, error: '같은 종류의 시설만 흡수 합병할 수 있습니다.' };
  }
  if (targetPlot.facility.level >= 3) {
    return { ok: false, error: '이미 최고 등급(Lv3) 시설입니다.' };
  }
  if (sourcePlot.facility.level > targetPlot.facility.level) {
    return { ok: false, error: '더 높은 등급의 시설을 낮은 등급에 흡수할 수 없습니다.' };
  }

  const resolved = resolveDomesticOfficers(state, cityId, 'politics', officerIds, officerId);
  if (!resolved.ok) return { ok: false, error: resolved.error };

  const goldCost = computeBuildDiscountedGold(MERGE_GOLD_COST, resolved.officers);
  if (city.gold < goldCost) {
    return { ok: false, error: `금이 부족합니다 (필요: ${goldCost}).` };
  }

  const facilityType = targetPlot.facility.type;
  const newLevel = Math.min(3, targetPlot.facility.level + 1) as 2 | 3;

  faction.ap -= AP_COST.mergeFacilities;
  city.gold -= goldCost;
  targetPlot.facility = { type: facilityType, level: newLevel };
  sourcePlot.facility = null;
  for (const o of resolved.officers) {
    o.actedThisTurn = true;
  }

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}의 ${FACILITY_LABELS[facilityType]}을(를) Lv${newLevel}(으)로 흡수 합병했습니다. (담당: ${resolved.officers.map((o) => o.name).join('·')})`,
  );
  return { ok: true, newLevel };
}

export function recruitTroops(
  state: GameState,
  factionId: string,
  cityId: string,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  officerIds?: string[],
): { ok: boolean; error?: string; recruited?: number } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (faction.ap < AP_COST.recruit) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.recruit}).` };
  }
  if (city.gold < RECRUIT_GOLD_COST) {
    return { ok: false, error: `금이 부족합니다 (필요: ${RECRUIT_GOLD_COST}).` };
  }

  const resolved = resolveDomesticOfficers(state, cityId, 'charm', officerIds, officerId);
  if (!resolved.ok) return { ok: false, error: resolved.error };

  const calc = computeRecruitResult(state, city, resolved.officers);

  faction.ap -= AP_COST.recruit;
  city.gold -= RECRUIT_GOLD_COST;
  city.troops += calc.recruited;
  city.morale = calc.nextMorale;
  city.order = calc.nextOrder;
  for (const o of resolved.officers) {
    o.actedThisTurn = true;
  }

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}에서 병사 ${calc.recruited.toLocaleString()}명을 모집했습니다. (담당: ${resolved.officers.map((o) => o.name).join('·')})`,
  );
  return { ok: true, recruited: calc.recruited };
}

export function trainTroops(
  state: GameState,
  factionId: string,
  cityId: string,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  officerIds?: string[],
): { ok: boolean; error?: string; moraleGain?: number } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (faction.ap < AP_COST.train) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.train}).` };
  }
  if (city.gold < TRAIN_GOLD_COST) {
    return { ok: false, error: `금이 부족합니다 (필요: ${TRAIN_GOLD_COST}).` };
  }
  if (city.morale >= 100) {
    return { ok: false, error: '도시 기력이 이미 최대치(100)입니다.' };
  }

  const resolved = resolveDomesticOfficers(state, cityId, 'lead', officerIds, officerId);
  if (!resolved.ok) return { ok: false, error: resolved.error };

  const calc = computeTrainResult(state, city, resolved.officers);

  faction.ap -= AP_COST.train;
  city.gold -= TRAIN_GOLD_COST;
  city.morale = calc.nextMorale;
  for (const o of resolved.officers) {
    o.actedThisTurn = true;
  }

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}의 병사를 훈련하여 기력이 +${calc.moraleGain} 상승했습니다. (담당: ${resolved.officers.map((o) => o.name).join('·')})`,
  );
  return { ok: true, moraleGain: calc.moraleGain };
}

export function patrolCity(
  state: GameState,
  factionId: string,
  cityId: string,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  officerIds?: string[],
): { ok: boolean; error?: string; orderGain?: number } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (faction.ap < AP_COST.patrol) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.patrol}).` };
  }
  if (city.gold < PATROL_GOLD_COST) {
    return { ok: false, error: `금이 부족합니다 (필요: ${PATROL_GOLD_COST}).` };
  }
  if (city.order >= 100) {
    return { ok: false, error: '도시 치안이 이미 최대치(100)입니다.' };
  }

  const resolved = resolveDomesticOfficers(state, cityId, 'politics', officerIds, officerId);
  if (!resolved.ok) return { ok: false, error: resolved.error };

  const calc = computePatrolResult(state, city, resolved.officers);

  faction.ap -= AP_COST.patrol;
  city.gold -= PATROL_GOLD_COST;
  city.order = calc.nextOrder;
  for (const o of resolved.officers) {
    o.actedThisTurn = true;
  }

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}의 치안을 순찰하여 +${calc.orderGain} 회복했습니다. (담당: ${resolved.officers.map((o) => o.name).join('·')})`,
  );
  return { ok: true, orderGain: calc.orderGain };
}

export function transferOfficers(
  state: GameState,
  factionId: string,
  fromCityId: string,
  toCityId: string,
  officerIds: string[],
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string } {
  const faction = state.factions[factionId];
  const fromCity = state.cities[fromCityId];
  const toCity = state.cities[toCityId];
  if (!faction || !fromCity || !toCity) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (fromCityId === toCityId) {
    return { ok: false, error: '같은 도시로는 전출할 수 없습니다.' };
  }
  if (fromCity.factionId !== factionId || toCity.factionId !== factionId) {
    return { ok: false, error: '아군 도시 간에만 장수를 전출할 수 있습니다.' };
  }
  if (faction.ap < AP_COST.transfer) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.transfer}).` };
  }
  if (officerIds.length < 1 || officerIds.length > 3) {
    return { ok: false, error: '전출할 장수는 1~3명을 선택해야 합니다.' };
  }

  const resolved = resolveDomesticOfficers(state, fromCityId, 'lead', officerIds);
  if (!resolved.ok) return { ok: false, error: resolved.error };

  faction.ap -= AP_COST.transfer;
  for (const o of resolved.officers) {
    o.cityId = toCityId;
    o.actedThisTurn = true;
  }

  pushLog?.(
    'domestic',
    factionId,
    `${resolved.officers.map((o) => o.name).join('·')} 장수가 ${fromCity.name}에서 ${toCity.name}(으)로 전출했습니다.`,
  );
  return { ok: true };
}

export function rewardOfficer(
  state: GameState,
  factionId: string,
  cityId: string,
  targetOfficerId: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string; loyaltyGain?: number } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  const target = state.officers[targetOfficerId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (!target || target.factionId !== factionId || target.cityId !== cityId) {
    return { ok: false, error: '해당 도시에 소속된 아군 장수가 아닙니다.' };
  }
  if (target.loyalty >= 100) {
    return { ok: false, error: `${target.name}의 충성도가 이미 100입니다.` };
  }
  if (faction.ap < AP_COST.reward) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.reward}).` };
  }
  if (city.gold < REWARD_GOLD_COST) {
    return { ok: false, error: `금이 부족합니다 (필요: ${REWARD_GOLD_COST}).` };
  }

  const gain = Math.min(100 - target.loyalty, 12);
  faction.ap -= AP_COST.reward;
  city.gold -= REWARD_GOLD_COST;
  target.loyalty += gain;

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}에서 ${target.name}에게 포상(금 ${REWARD_GOLD_COST})을 내려 충성도가 +${gain} (${target.loyalty}) 상승했습니다.`,
  );
  return { ok: true, loyaltyGain: gain };
}

export function searchCity(
  state: GameState,
  factionId: string,
  cityId: string,
  officerIds?: string[],
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string; foundGold?: number; foundFood?: number } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (faction.ap < AP_COST.search) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.search}).` };
  }

  const resolved = resolveDomesticOfficers(state, cityId, 'intel', officerIds);
  if (!resolved.ok) return { ok: false, error: resolved.error };

  const preview = computeSearchPreviewMetrics(resolved.officers);
  const roll = nextInt(state.rngState, 1, 100);
  state.rngState = roll.nextState;

  faction.ap -= AP_COST.search;
  for (const o of resolved.officers) {
    o.actedThisTurn = true;
  }

  const names = resolved.officers.map((o) => o.name).join('·');
  if (roll.value > Math.round(preview.successRate * 100)) {
    pushLog?.('domestic', factionId, `${city.name} 탐색(${names}): 특별한 수확이 없었습니다.`);
    return { ok: true, foundGold: 0, foundFood: 0 };
  }

  const typeRoll = nextInt(state.rngState, 0, 1);
  state.rngState = typeRoll.nextState;
  if (typeRoll.value === 0) {
    const goldRoll = nextInt(state.rngState, preview.expectedGoldMin, preview.expectedGoldMax);
    state.rngState = goldRoll.nextState;
    city.gold += goldRoll.value;
    pushLog?.(
      'domestic',
      factionId,
      `${city.name} 탐색(${names}): 지방 호족의 헌납으로 금 ${goldRoll.value}을(를) 확보했습니다!`,
    );
    return { ok: true, foundGold: goldRoll.value, foundFood: 0 };
  }

  const foodRoll = nextInt(
    state.rngState,
    Math.round(preview.expectedFoodMax * 0.5),
    preview.expectedFoodMax,
  );
  state.rngState = foodRoll.nextState;
  city.food += foodRoll.value;
  pushLog?.(
    'domestic',
    factionId,
    `${city.name} 탐색(${names}): 숨겨진 군량고에서 병량 ${foodRoll.value}을(를) 확보했습니다!`,
  );
  return { ok: true, foundGold: 0, foundFood: foodRoll.value };
}

export interface TransportPayload {
  gold?: number;
  food?: number;
  troops?: number;
  weapons?: Partial<Record<Exclude<UnitBranch, 'sword'>, number>>;
}

export function transportResources(
  state: GameState,
  factionId: string,
  fromCityId: string,
  toCityId: string,
  payload: TransportPayload,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  officerIds?: string[],
): { ok: boolean; error?: string } {
  const faction = state.factions[factionId];
  const fromCity = state.cities[fromCityId];
  const toCity = state.cities[toCityId];
  if (!faction || !fromCity || !toCity) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (fromCity.id === toCity.id) {
    return { ok: false, error: '같은 도시로는 수송할 수 없습니다.' };
  }
  if (fromCity.factionId !== factionId || toCity.factionId !== factionId) {
    return { ok: false, error: '아군 도시 간에만 수송할 수 있습니다.' };
  }
  if (faction.ap < AP_COST.transport) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.transport}).` };
  }

  const resolved = resolveDomesticOfficers(state, fromCityId, 'politics', officerIds, officerId);
  if (!resolved.ok) return { ok: false, error: resolved.error };

  const gold = Math.max(0, Math.floor(payload.gold ?? 0));
  const food = Math.max(0, Math.floor(payload.food ?? 0));
  const troops = Math.max(0, Math.floor(payload.troops ?? 0));
  const weapons = {
    spear: Math.max(0, Math.floor(payload.weapons?.spear ?? 0)),
    halberd: Math.max(0, Math.floor(payload.weapons?.halberd ?? 0)),
    bow: Math.max(0, Math.floor(payload.weapons?.bow ?? 0)),
    cavalry: Math.max(0, Math.floor(payload.weapons?.cavalry ?? 0)),
  };

  if (
    gold === 0 &&
    food === 0 &&
    troops === 0 &&
    weapons.spear === 0 &&
    weapons.halberd === 0 &&
    weapons.bow === 0 &&
    weapons.cavalry === 0
  ) {
    return { ok: false, error: '수송할 자원을 1개 이상 지정해야 합니다.' };
  }

  if (
    gold > fromCity.gold ||
    food > fromCity.food ||
    troops > fromCity.troops ||
    weapons.spear > fromCity.weapons.spear ||
    weapons.halberd > fromCity.weapons.halberd ||
    weapons.bow > fromCity.weapons.bow ||
    weapons.cavalry > fromCity.weapons.cavalry
  ) {
    return { ok: false, error: '출발 도시의 보유 자원이 부족합니다.' };
  }

  const mods = evaluateDomesticModifiers(
    getCombinedDomesticTraitIds(state, fromCityId, resolved.officers),
  );
  const efficiency = mods.transportMultiplier > 1 ? 1.0 : 0.96;

  faction.ap -= AP_COST.transport;
  fromCity.gold -= gold;
  fromCity.food -= food;
  fromCity.troops -= troops;
  fromCity.weapons.spear -= weapons.spear;
  fromCity.weapons.halberd -= weapons.halberd;
  fromCity.weapons.bow -= weapons.bow;
  fromCity.weapons.cavalry -= weapons.cavalry;

  toCity.gold += Math.round(gold * efficiency);
  toCity.food += Math.round(food * efficiency);
  toCity.troops += troops;
  toCity.weapons.spear += weapons.spear;
  toCity.weapons.halberd += weapons.halberd;
  toCity.weapons.bow += weapons.bow;
  toCity.weapons.cavalry += weapons.cavalry;
  for (const o of resolved.officers) {
    o.actedThisTurn = true;
  }

  pushLog?.(
    'domestic',
    factionId,
    `${fromCity.name}에서 ${toCity.name}(으)로 물자를 수송했습니다. (담당: ${resolved.officers.map((o) => o.name).join('·')} · 금 ${gold}, 병량 ${food}, 병력 ${troops})`,
  );
  return { ok: true };
}

export interface CityMonthlyYield {
  gold: number;
  food: number;
  spear: number;
  halberd: number;
  bow: number;
  cavalry: number;
}

export function calculateCityMonthlyYield(state: GameState, city: CityState): CityMonthlyYield {
  const mods = evaluateDomesticModifiers(getCityTraitIds(state, city.id));
  const orderFactor = 0.6 + (city.order / 100) * 0.4;

  let gold = 300;
  let food = 900;
  let smithTotal = 0;
  let stableTotal = 0;

  for (const plot of city.plots) {
    if (!plot.facility) continue;
    switch (plot.facility.type) {
      case 'market':
        gold += LEVEL_MARKET_YIELD[plot.facility.level];
        break;
      case 'farm':
        food += LEVEL_FARM_YIELD[plot.facility.level];
        break;
      case 'smith':
        smithTotal += LEVEL_SMITH_YIELD[plot.facility.level];
        break;
      case 'stable':
        stableTotal += LEVEL_STABLE_YIELD[plot.facility.level];
        break;
      case 'barracks':
        break;
    }
  }

  return {
    gold: Math.round(gold * orderFactor * mods.goldFoodYieldMultiplier),
    food: Math.round(food * orderFactor * mods.goldFoodYieldMultiplier),
    spear: Math.round(smithTotal * mods.weaponYieldMultiplier),
    halberd: Math.round(smithTotal * mods.weaponYieldMultiplier),
    bow: Math.round(smithTotal * mods.weaponYieldMultiplier),
    cavalry: Math.round(stableTotal * mods.weaponYieldMultiplier),
  };
}

export function processFactionTurnStart(
  state: GameState,
  factionId: string,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  onUnitDestroyed: (unit: UnitState) => void,
): void {
  const faction = state.factions[factionId];
  if (!faction || faction.eliminated) return;

  const ownedCities = Object.values(state.cities).filter((c) => c.factionId === factionId);
  const apGain = 60 + Math.max(0, ownedCities.length - 1) * 15;
  faction.ap = Math.min(faction.maxAp, faction.ap + apGain);

  for (const officer of Object.values(state.officers)) {
    if (officer.factionId === factionId) {
      officer.actedThisTurn = false;
      if (officer.woundedTurns > 0) {
        officer.woundedTurns -= 1;
      }
    }
  }

  for (const city of ownedCities) {
    const cityMods = evaluateTurnStartModifiers(getCityTraitIds(state, city.id));
    if (cityMods.cityOrderRegen > 0) {
      city.order = Math.min(100, city.order + cityMods.cityOrderRegen);
    }

    if (state.decade === 1) {
      const y = calculateCityMonthlyYield(state, city);
      city.gold += y.gold;
      city.food += y.food;
      city.weapons.spear += y.spear;
      city.weapons.halberd += y.halberd;
      city.weapons.bow += y.bow;
      city.weapons.cavalry += y.cavalry;
    }

    if (city.defense < city.maxDefense) {
      city.defense = Math.min(city.maxDefense, city.defense + 40);
    }
  }

  if (state.decade === 1 && ownedCities.length > 0) {
    pushLog(
      'domestic',
      factionId,
      `${state.year}년 ${state.month}월 상순 정산: ${faction.name}의 ${ownedCities.length}개 도시 수입이 반영되었습니다.`,
    );
  }

  const factionUnits = Object.values(state.units).filter(
    (u) => u.factionId === factionId && u.troops > 0,
  );

  // Pass 1: morale aura & turn-start regen
  for (const unit of factionUnits) {
    const mods = evaluateTurnStartModifiers(getUnitTraitIds(state, unit));
    if (mods.selfMoraleRegen > 0) {
      unit.morale = Math.min(100, unit.morale + mods.selfMoraleRegen);
    }
    if (mods.auraMoraleRegen > 0) {
      for (const ally of factionUnits) {
        if (hexDistance(unit.coord, ally.coord) <= mods.auraRadius) {
          ally.morale = Math.min(100, ally.morale + mods.auraMoraleRegen);
        }
      }
    }
  }

  // Pass 2: reset acted + restore full remainingMove + food upkeep
  for (const unit of factionUnits) {
    unit.acted = false;
    unit.moveOrigin = null;
    unit.yieldSpent = false;
    const moveMods = evaluateMoveModifiers(getUnitTraitIds(state, unit), unit.branch);
    unit.remainingMove = BRANCH_BASE_MOVE[unit.branch] + moveMods.moveBudgetBonus;

    if (unit.confusedTurns > 0) {
      unit.confusedTurns -= 1;
    }

    const mods = evaluateTurnStartModifiers(getUnitTraitIds(state, unit));
    const foodNeed = Math.max(
      10,
      Math.round((unit.troops / 25) * mods.foodConsumptionMultiplier),
    );
    if (unit.food >= foodNeed) {
      unit.food -= foodNeed;
    } else {
      unit.food = 0;
      const starveLoss = Math.max(150, Math.round(unit.troops * 0.12));
      unit.troops = Math.max(0, unit.troops - starveLoss);
      unit.morale = Math.max(0, unit.morale - 10);
      pushLog('system', factionId, `병량이 고갈된 부대가 ${starveLoss}명의 탈영 피해를 입었습니다.`);
      if (unit.troops <= 0) {
        onUnitDestroyed(unit);
      }
    }
  }
}
