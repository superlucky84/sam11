import { hexDistance, hexEqual } from './hex';
import {
  evaluateDomesticModifiers,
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

function findPlot(city: CityState, coord: HexCoord): DevelopmentPlot | undefined {
  return city.plots.find((p) => hexEqual(p.coord, coord));
}

function getBestAvailableOfficer(
  state: GameState,
  cityId: string,
  statKey: 'politics' | 'charm' | 'lead' | 'might',
  requestedOfficerId?: string,
) {
  if (requestedOfficerId) {
    const officer = state.officers[requestedOfficerId];
    if (
      officer &&
      officer.cityId === cityId &&
      officer.unitId === null &&
      officer.woundedTurns === 0 &&
      !officer.actedThisTurn
    ) {
      return officer;
    }
    return null;
  }

  const candidates = Object.values(state.officers).filter(
    (o) => o.cityId === cityId && o.unitId === null && o.woundedTurns === 0 && !o.actedThisTurn,
  );
  if (candidates.length === 0) return null;
  candidates.sort((a, b) => b.stats[statKey] - a.stats[statKey]);
  return candidates[0] ?? null;
}

export interface MergePair {
  target: HexCoord;
  source: HexCoord;
  facilityType: FacilityType;
  resultLevel: 2 | 3;
}

/**
 * Lists all valid adjacent identical-facility merge pairs for a city (Lv1+Lv1->Lv2, Lv2+Lv1/2->Lv3).
 */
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
      // Only absorb an equal-or-lower level facility into the target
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
): { ok: boolean; error?: string } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (faction.ap < AP_COST.buildFacility) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.buildFacility}).` };
  }
  const goldCost = FACILITY_BUILD_GOLD[facilityType];
  if (city.gold < goldCost) {
    return { ok: false, error: `금이 부족합니다 (필요: ${goldCost}).` };
  }

  const plot = findPlot(city, plotCoord);
  if (!plot) {
    return { ok: false, error: '해당 도시의 개발 구획이 아닙니다.' };
  }
  if (plot.facility !== null) {
    return { ok: false, error: '이미 시설이 건설된 구획입니다.' };
  }

  const officer = getBestAvailableOfficer(state, cityId, 'politics', officerId);
  if (!officer) {
    return { ok: false, error: '행동 가능한 장수가 없습니다.' };
  }

  faction.ap -= AP_COST.buildFacility;
  city.gold -= goldCost;
  plot.facility = { type: facilityType, level: 1 };
  officer.actedThisTurn = true;

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}에 ${FACILITY_LABELS[facilityType]}(Lv1)을 건설했습니다. (담당: ${officer.name})`,
  );
  return { ok: true };
}

export function mergeFacilities(
  state: GameState,
  factionId: string,
  cityId: string,
  targetCoord: HexCoord,
  sourceCoord: HexCoord,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
): { ok: boolean; error?: string; newLevel?: 2 | 3 } {
  const faction = state.factions[factionId];
  const city = state.cities[cityId];
  if (!faction || !city || city.factionId !== factionId) {
    return { ok: false, error: '유효하지 않은 도시입니다.' };
  }
  if (faction.ap < AP_COST.mergeFacilities) {
    return { ok: false, error: `행동력이 부족합니다 (필요: ${AP_COST.mergeFacilities}).` };
  }
  if (city.gold < MERGE_GOLD_COST) {
    return { ok: false, error: `금이 부족합니다 (필요: ${MERGE_GOLD_COST}).` };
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

  const officer = getBestAvailableOfficer(state, cityId, 'politics', officerId);
  if (!officer) {
    return { ok: false, error: '행동 가능한 장수가 없습니다.' };
  }

  const facilityType = targetPlot.facility.type;
  const newLevel = Math.min(3, targetPlot.facility.level + 1) as 2 | 3;

  faction.ap -= AP_COST.mergeFacilities;
  city.gold -= MERGE_GOLD_COST;
  targetPlot.facility = { type: facilityType, level: newLevel };
  sourcePlot.facility = null;
  officer.actedThisTurn = true;

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}의 ${FACILITY_LABELS[facilityType]}을(를) Lv${newLevel}(으)로 흡수 합병했습니다. (담당: ${officer.name})`,
  );
  return { ok: true, newLevel };
}

export function recruitTroops(
  state: GameState,
  factionId: string,
  cityId: string,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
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

  const officer = getBestAvailableOfficer(state, cityId, 'charm', officerId);
  if (!officer) {
    return { ok: false, error: '행동 가능한 장수가 없습니다.' };
  }

  const barracksPower = city.plots.reduce((acc, p) => {
    if (p.facility?.type === 'barracks') {
      return acc + (p.facility.level === 3 ? 3.2 : p.facility.level === 2 ? 1.9 : 1.0);
    }
    return acc;
  }, 0);

  const mods = evaluateDomesticModifiers(getCityTraitIds(state, cityId));
  const baseRecruit = 900 + barracksPower * 550 + officer.stats.charm * 12;
  const orderFactor = 0.65 + (city.order / 100) * 0.35;
  const recruited = Math.round(baseRecruit * orderFactor * mods.recruitMultiplier);

  const prevTroops = city.troops;
  const nextTroops = prevTroops + recruited;
  // Blend morale slightly downward with fresh recruits (base recruit morale 45)
  const blendedMorale = Math.round((prevTroops * city.morale + recruited * 45) / Math.max(1, nextTroops));

  faction.ap -= AP_COST.recruit;
  city.gold -= RECRUIT_GOLD_COST;
  city.troops = nextTroops;
  city.morale = Math.max(20, Math.min(100, blendedMorale));
  city.order = Math.max(0, city.order - 5);
  officer.actedThisTurn = true;

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}에서 병사 ${recruited.toLocaleString()}명을 모집했습니다. (담당: ${officer.name})`,
  );
  return { ok: true, recruited };
}

export function trainTroops(
  state: GameState,
  factionId: string,
  cityId: string,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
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

  const officer = getBestAvailableOfficer(state, cityId, 'lead', officerId);
  if (!officer) {
    return { ok: false, error: '행동 가능한 장수가 없습니다.' };
  }

  const mods = evaluateDomesticModifiers(getCityTraitIds(state, cityId));
  const rawGain = (8 + Math.round((officer.stats.lead + officer.stats.might) / 22)) * mods.trainMultiplier;
  const gain = Math.min(100 - city.morale, Math.max(4, Math.round(rawGain)));

  faction.ap -= AP_COST.train;
  city.gold -= TRAIN_GOLD_COST;
  city.morale += gain;
  officer.actedThisTurn = true;

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}의 병사를 훈련하여 기력이 +${gain} 상승했습니다. (담당: ${officer.name})`,
  );
  return { ok: true, moraleGain: gain };
}

export function patrolCity(
  state: GameState,
  factionId: string,
  cityId: string,
  officerId?: string,
  pushLog?: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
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

  const officer = getBestAvailableOfficer(state, cityId, 'politics', officerId);
  if (!officer) {
    return { ok: false, error: '행동 가능한 장수가 없습니다.' };
  }

  const gain = Math.min(100 - city.order, Math.max(6, Math.round(6 + (officer.stats.politics + officer.stats.charm) / 24)));

  faction.ap -= AP_COST.patrol;
  city.gold -= PATROL_GOLD_COST;
  city.order += gain;
  officer.actedThisTurn = true;

  pushLog?.(
    'domestic',
    factionId,
    `${city.name}의 치안을 순찰하여 +${gain} 회복했습니다. (담당: ${officer.name})`,
  );
  return { ok: true, orderGain: gain };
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

  const officer = getBestAvailableOfficer(state, fromCityId, 'politics', officerId);
  if (!officer) {
    return { ok: false, error: '행동 가능한 장수가 없습니다.' };
  }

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

  const mods = evaluateDomesticModifiers(getCityTraitIds(state, fromCityId));
  // Small logistics bonus on food/gold delivery when supply_master is present (capped cleanly)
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
  officer.actedThisTurn = true;

  pushLog?.(
    'domestic',
    factionId,
    `${fromCity.name}에서 ${toCity.name}(으)로 물자를 수송했습니다. (금 ${gold}, 병량 ${food}, 병력 ${troops})`,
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

/**
 * Applies start-of-turn AP recovery, officer turn reset, trait turn-start hooks,
 * field unit food consumption, and (on decade === 1) monthly city income settlement.
 */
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

  // Reset officer action flags & decrement wound timers
  for (const officer of Object.values(state.officers)) {
    if (officer.factionId === factionId) {
      officer.actedThisTurn = false;
      if (officer.woundedTurns > 0) {
        officer.woundedTurns -= 1;
      }
    }
  }

  // City turn-start passive trait effects & monthly settlement (decade === 1)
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

    // Small passive city defense repair if not full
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

  // Field units: reset acted, decrement confusion, apply aura/regen, consume food
  const factionUnits = Object.values(state.units).filter(
    (u) => u.factionId === factionId && u.troops > 0,
  );

  // Pass 1: morale aura from morale_banner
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

  // Pass 2: food upkeep & confusion decay
  for (const unit of factionUnits) {
    unit.acted = false;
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
