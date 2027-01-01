import { TRAIT_MAP, TRAITS } from '../data';
import type {
  GameState,
  OfficerStats,
  TerrainType,
  TraitDefinition,
  UnitBranch,
  UnitState,
} from './types';

export interface MoveModifiers {
  moveBudgetBonus: number;
  ignoreZoc: boolean;
  ignoreForestPenalty: boolean;
  ignoreFordPenalty: boolean;
  allowMountain: boolean;
  triggeredTraits: string[];
}

export interface DomesticModifiers {
  goldFoodYieldMultiplier: number;
  weaponYieldMultiplier: number;
  recruitMultiplier: number;
  trainMultiplier: number;
  transportMultiplier: number;
  cityOrderRegen: number;
  triggeredTraits: string[];
}

export interface AttackCalcInput {
  attackerBranch: UnitBranch;
  defenderBranch?: UnitBranch;
  attackerStats: OfficerStats;
  defenderStats?: OfficerStats;
  terrain: TerrainType;
  isTactic: boolean;
  isSiege: boolean;
  isFire: boolean;
}

export interface AttackModifiers {
  attackMultiplier: number;
  critBonus: number;
  extraMoraleDamage: number;
  confuseChance: number;
  triggeredTraits: string[];
}

export interface DefenseCalcInput {
  defenderTroopsRatio: number;
  isFire: boolean;
}

export interface DefenseModifiers {
  damageTakenMultiplier: number;
  fireDamageTakenMultiplier: number;
  immuneConfusion: boolean;
  moraleLossMultiplier: number;
  triggeredTraits: string[];
}

export interface TacticCheckInput {
  attackerBranch: UnitBranch;
  attackerIntel: number;
  defenderIntel: number;
  terrain: TerrainType;
  isStratagem: boolean;
  isForcedMove: boolean;
}

export interface TacticModifiers {
  successBonus: number;
  critBonus: number;
  moraleCostMultiplier: number;
  stratagemResist: number;
  immuneConfusion: boolean;
  confuseChance: number;
  extraMoraleDamage: number;
  propagateCount: number;
  triggeredTraits: string[];
}

export interface FireModifiers {
  fireDamageMultiplier: number;
  fireDamageTakenMultiplier: number;
  chainRadiusBonus: number;
  windSpreadBonus: number;
  propagateCount: number;
  triggeredTraits: string[];
}

export interface TurnStartModifiers {
  selfMoraleRegen: number;
  auraMoraleRegen: number;
  auraRadius: number;
  cityOrderRegen: number;
  foodConsumptionMultiplier: number;
  triggeredTraits: string[];
}

export interface CaptureModifiers {
  captureBonus: number;
  triggeredTraits: string[];
}

export interface TraitHookHandlers {
  onMoveCost?: (mods: MoveModifiers, branch: UnitBranch) => void;
  onDomesticYield?: (mods: DomesticModifiers) => void;
  onAttackCalc?: (mods: AttackModifiers, input: AttackCalcInput) => void;
  onDefenseCalc?: (mods: DefenseModifiers, input: DefenseCalcInput) => void;
  onTacticCheck?: (
    mods: TacticModifiers,
    input: TacticCheckInput,
    role: 'attacker' | 'defender',
  ) => void;
  onFireSpread?: (mods: FireModifiers, role: 'attacker' | 'defender') => void;
  onTurnStart?: (mods: TurnStartModifiers) => void;
  onCapture?: (mods: CaptureModifiers) => void;
}

function record(list: string[], traitId: string): void {
  if (!list.includes(traitId)) {
    list.push(traitId);
  }
}

/**
 * Event-hook handler registry covering all 30 original traits.
 * Adding new traits (up to 80~100+) only requires appending definitions to traits.json + handlers here.
 */
export const TRAIT_HOOK_REGISTRY: Record<string, TraitHookHandlers> = {
  // === Combat (7) ===
  supreme_command: {
    onAttackCalc: (mods, input) => {
      const leadDiff = input.defenderStats
        ? Math.max(0, input.attackerStats.lead - input.defenderStats.lead)
        : 0;
      mods.attackMultiplier *= 1.15 + leadDiff * 0.004;
      record(mods.triggeredTraits, 'supreme_command');
    },
  },
  valiant_charge: {
    onAttackCalc: (mods, input) => {
      if (input.attackerBranch === 'cavalry' && input.isTactic) {
        mods.attackMultiplier *= 1.25;
        mods.critBonus += 0.2;
        record(mods.triggeredTraits, 'valiant_charge');
      }
    },
    onTacticCheck: (mods, input, role) => {
      if (role === 'attacker' && input.attackerBranch === 'cavalry' && !input.isStratagem) {
        mods.critBonus += 0.2;
        record(mods.triggeredTraits, 'valiant_charge');
      }
    },
  },
  pike_mastery: {
    onAttackCalc: (mods, input) => {
      if (input.attackerBranch === 'spear' || input.attackerBranch === 'halberd') {
        mods.attackMultiplier *= 1.15;
        if (input.defenderBranch === 'cavalry') {
          mods.attackMultiplier *= 1.15;
        }
        record(mods.triggeredTraits, 'pike_mastery');
      }
    },
  },
  eagle_eye: {
    onAttackCalc: (mods, input) => {
      if (input.attackerBranch === 'bow') {
        mods.attackMultiplier *= 1.2;
        record(mods.triggeredTraits, 'eagle_eye');
      }
    },
  },
  fierce_duelist: {
    onAttackCalc: (mods, input) => {
      if (input.defenderStats && input.attackerStats.might > input.defenderStats.might) {
        mods.attackMultiplier *= 1.18;
        mods.critBonus += 0.15;
        record(mods.triggeredTraits, 'fierce_duelist');
      }
    },
  },
  siege_breaker: {
    onAttackCalc: (mods, input) => {
      if (input.isSiege) {
        mods.attackMultiplier *= 1.35;
        record(mods.triggeredTraits, 'siege_breaker');
      }
    },
  },
  unstoppable_might: {
    onAttackCalc: (mods) => {
      mods.attackMultiplier *= 1.2;
      record(mods.triggeredTraits, 'unstoppable_might');
    },
    onMoveCost: (mods) => {
      mods.ignoreZoc = true;
      record(mods.triggeredTraits, 'unstoppable_might');
    },
  },

  // === Tactic (5) ===
  tactic_precision: {
    onTacticCheck: (mods, input, role) => {
      if (role === 'attacker' && !input.isStratagem) {
        mods.successBonus += 0.25;
        mods.critBonus += 0.15;
        record(mods.triggeredTraits, 'tactic_precision');
      }
    },
  },
  iron_discipline: {
    onTacticCheck: (mods, _input, role) => {
      if (role === 'attacker') {
        mods.moraleCostMultiplier *= 0.75;
        record(mods.triggeredTraits, 'iron_discipline');
      }
    },
  },
  shock_wave: {
    onTacticCheck: (mods, input, role) => {
      if (role === 'attacker' && input.isForcedMove) {
        mods.extraMoraleDamage += 12;
        record(mods.triggeredTraits, 'shock_wave');
      }
    },
    onAttackCalc: (mods, input) => {
      if (input.isTactic) {
        mods.extraMoraleDamage += 6;
        record(mods.triggeredTraits, 'shock_wave');
      }
    },
  },
  ambush_forest: {
    onAttackCalc: (mods, input) => {
      if (input.terrain === 'forest') {
        mods.attackMultiplier *= 1.2;
        mods.confuseChance = Math.max(mods.confuseChance, 0.2);
        record(mods.triggeredTraits, 'ambush_forest');
      }
    },
    onTacticCheck: (mods, input, role) => {
      if (role === 'attacker' && input.terrain === 'forest') {
        mods.confuseChance = Math.max(mods.confuseChance, 0.2);
        record(mods.triggeredTraits, 'ambush_forest');
      }
    },
  },
  capture_net: {
    onCapture: (mods) => {
      mods.captureBonus += 0.35;
      record(mods.triggeredTraits, 'capture_net');
    },
  },

  // === Strategy (5) ===
  master_strategist: {
    onTacticCheck: (mods, input, role) => {
      if (role === 'attacker' && input.isStratagem && input.attackerIntel > input.defenderIntel) {
        mods.successBonus += 0.3;
        record(mods.triggeredTraits, 'master_strategist');
      }
    },
  },
  wildfire_sage: {
    onFireSpread: (mods, role) => {
      if (role === 'attacker') {
        mods.fireDamageMultiplier *= 1.35;
        mods.chainRadiusBonus += 1;
        record(mods.triggeredTraits, 'wildfire_sage');
      }
    },
    onAttackCalc: (mods, input) => {
      if (input.isFire) {
        mods.attackMultiplier *= 1.35;
        record(mods.triggeredTraits, 'wildfire_sage');
      }
    },
  },
  calm_mind: {
    onDefenseCalc: (mods) => {
      mods.immuneConfusion = true;
      record(mods.triggeredTraits, 'calm_mind');
    },
    onTacticCheck: (mods, input, role) => {
      if (role === 'defender' && input.isStratagem) {
        mods.immuneConfusion = true;
        mods.stratagemResist += 0.3;
        record(mods.triggeredTraits, 'calm_mind');
      }
    },
  },
  chain_scheme: {
    onFireSpread: (mods, role) => {
      if (role === 'attacker') {
        mods.propagateCount += 1;
        record(mods.triggeredTraits, 'chain_scheme');
      }
    },
    onTacticCheck: (mods, input, role) => {
      if (role === 'attacker' && input.isStratagem) {
        mods.propagateCount += 1;
        record(mods.triggeredTraits, 'chain_scheme');
      }
    },
  },
  wind_reader: {
    onFireSpread: (mods, role) => {
      if (role === 'attacker') {
        mods.windSpreadBonus += 1;
        record(mods.triggeredTraits, 'wind_reader');
      }
    },
    onTurnStart: (mods) => {
      mods.selfMoraleRegen += 4;
      record(mods.triggeredTraits, 'wind_reader');
    },
  },

  // === Support / Defense (5) ===
  iron_wall: {
    onDefenseCalc: (mods, input) => {
      if (!input.isFire) {
        mods.damageTakenMultiplier *= 0.8;
        record(mods.triggeredTraits, 'iron_wall');
      }
    },
  },
  unyielding: {
    onDefenseCalc: (mods, input) => {
      if (input.defenderTroopsRatio <= 0.4) {
        mods.damageTakenMultiplier *= 0.65;
        mods.moraleLossMultiplier *= 0.5;
        record(mods.triggeredTraits, 'unyielding');
      }
    },
  },
  fire_ward: {
    onDefenseCalc: (mods, input) => {
      if (input.isFire) {
        mods.fireDamageTakenMultiplier *= 0.5;
        record(mods.triggeredTraits, 'fire_ward');
      }
    },
    onFireSpread: (mods, role) => {
      if (role === 'defender') {
        mods.fireDamageTakenMultiplier *= 0.5;
        record(mods.triggeredTraits, 'fire_ward');
      }
    },
  },
  morale_banner: {
    onTurnStart: (mods) => {
      mods.auraMoraleRegen += 6;
      mods.auraRadius = Math.max(mods.auraRadius, 1);
      record(mods.triggeredTraits, 'morale_banner');
    },
  },
  benevolent_aura: {
    onTurnStart: (mods) => {
      mods.cityOrderRegen += 3;
      record(mods.triggeredTraits, 'benevolent_aura');
    },
    onDomesticYield: (mods) => {
      mods.cityOrderRegen += 3;
      record(mods.triggeredTraits, 'benevolent_aura');
    },
    onDefenseCalc: (mods) => {
      mods.moraleLossMultiplier *= 0.7;
      record(mods.triggeredTraits, 'benevolent_aura');
    },
  },

  // === Mobility (4) ===
  swift_march: {
    onMoveCost: (mods) => {
      mods.moveBudgetBonus += 4;
      record(mods.triggeredTraits, 'swift_march');
    },
  },
  forest_stride: {
    onMoveCost: (mods) => {
      mods.ignoreForestPenalty = true;
      record(mods.triggeredTraits, 'forest_stride');
    },
  },
  river_crossing: {
    onMoveCost: (mods) => {
      mods.ignoreFordPenalty = true;
      record(mods.triggeredTraits, 'river_crossing');
    },
    onAttackCalc: (mods, input) => {
      if (input.terrain === 'ford') {
        mods.attackMultiplier *= 1.15;
        record(mods.triggeredTraits, 'river_crossing');
      }
    },
  },
  mountain_path: {
    onMoveCost: (mods) => {
      mods.allowMountain = true;
      record(mods.triggeredTraits, 'mountain_path');
    },
  },

  // === Domestic (4) ===
  grand_steward: {
    onDomesticYield: (mods) => {
      mods.goldFoodYieldMultiplier *= 1.2;
      record(mods.triggeredTraits, 'grand_steward');
    },
  },
  master_artisan: {
    onDomesticYield: (mods) => {
      mods.weaponYieldMultiplier *= 1.3;
      record(mods.triggeredTraits, 'master_artisan');
    },
  },
  recruiter: {
    onDomesticYield: (mods) => {
      mods.recruitMultiplier *= 1.25;
      mods.trainMultiplier *= 1.15;
      record(mods.triggeredTraits, 'recruiter');
    },
  },
  supply_master: {
    onTurnStart: (mods) => {
      mods.foodConsumptionMultiplier *= 0.7;
      record(mods.triggeredTraits, 'supply_master');
    },
    onDomesticYield: (mods) => {
      mods.transportMultiplier *= 1.25;
      record(mods.triggeredTraits, 'supply_master');
    },
  },
};

export function getRegisteredTraitIds(): string[] {
  return Object.keys(TRAIT_HOOK_REGISTRY);
}

export function getTraitDefinition(traitId: string): TraitDefinition | undefined {
  return TRAIT_MAP.get(traitId);
}

export function getAllTraitDefinitions(): readonly TraitDefinition[] {
  return TRAITS;
}

export function getUnitTraitIds(state: GameState, unit: UnitState): string[] {
  const seen = new Set<string>();
  for (const officerId of unit.officerIds) {
    const officer = state.officers[officerId];
    if (officer && officer.traitId) {
      seen.add(officer.traitId);
    }
  }
  return Array.from(seen);
}

export function getCityTraitIds(state: GameState, cityId: string): string[] {
  const seen = new Set<string>();
  for (const officer of Object.values(state.officers)) {
    if (officer.cityId === cityId && officer.unitId === null && officer.woundedTurns === 0) {
      seen.add(officer.traitId);
    }
  }
  return Array.from(seen);
}

export function evaluateMoveModifiers(
  traitIds: readonly string[],
  branch: UnitBranch,
): MoveModifiers {
  const mods: MoveModifiers = {
    moveBudgetBonus: 0,
    ignoreZoc: false,
    ignoreForestPenalty: false,
    ignoreFordPenalty: false,
    allowMountain: false,
    triggeredTraits: [],
  };
  for (const id of traitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onMoveCost?.(mods, branch);
  }
  return mods;
}

export function evaluateDomesticModifiers(traitIds: readonly string[]): DomesticModifiers {
  const mods: DomesticModifiers = {
    goldFoodYieldMultiplier: 1,
    weaponYieldMultiplier: 1,
    recruitMultiplier: 1,
    trainMultiplier: 1,
    transportMultiplier: 1,
    cityOrderRegen: 0,
    triggeredTraits: [],
  };
  for (const id of traitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onDomesticYield?.(mods);
  }
  return mods;
}

export function evaluateAttackModifiers(
  traitIds: readonly string[],
  input: AttackCalcInput,
): AttackModifiers {
  const mods: AttackModifiers = {
    attackMultiplier: 1,
    critBonus: 0,
    extraMoraleDamage: 0,
    confuseChance: 0,
    triggeredTraits: [],
  };
  for (const id of traitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onAttackCalc?.(mods, input);
  }
  return mods;
}

export function evaluateDefenseModifiers(
  traitIds: readonly string[],
  input: DefenseCalcInput,
): DefenseModifiers {
  const mods: DefenseModifiers = {
    damageTakenMultiplier: 1,
    fireDamageTakenMultiplier: 1,
    immuneConfusion: false,
    moraleLossMultiplier: 1,
    triggeredTraits: [],
  };
  for (const id of traitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onDefenseCalc?.(mods, input);
  }
  return mods;
}

export function evaluateTacticModifiers(
  attackerTraitIds: readonly string[],
  defenderTraitIds: readonly string[],
  input: TacticCheckInput,
): TacticModifiers {
  const mods: TacticModifiers = {
    successBonus: 0,
    critBonus: 0,
    moraleCostMultiplier: 1,
    stratagemResist: 0,
    immuneConfusion: false,
    confuseChance: 0,
    extraMoraleDamage: 0,
    propagateCount: 0,
    triggeredTraits: [],
  };
  for (const id of attackerTraitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onTacticCheck?.(mods, input, 'attacker');
  }
  for (const id of defenderTraitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onTacticCheck?.(mods, input, 'defender');
  }
  return mods;
}

export function evaluateFireModifiers(
  attackerTraitIds: readonly string[],
  defenderTraitIds: readonly string[],
): FireModifiers {
  const mods: FireModifiers = {
    fireDamageMultiplier: 1,
    fireDamageTakenMultiplier: 1,
    chainRadiusBonus: 0,
    windSpreadBonus: 0,
    propagateCount: 0,
    triggeredTraits: [],
  };
  for (const id of attackerTraitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onFireSpread?.(mods, 'attacker');
  }
  for (const id of defenderTraitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onFireSpread?.(mods, 'defender');
  }
  return mods;
}

export function evaluateTurnStartModifiers(traitIds: readonly string[]): TurnStartModifiers {
  const mods: TurnStartModifiers = {
    selfMoraleRegen: 0,
    auraMoraleRegen: 0,
    auraRadius: 0,
    cityOrderRegen: 0,
    foodConsumptionMultiplier: 1,
    triggeredTraits: [],
  };
  for (const id of traitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onTurnStart?.(mods);
  }
  return mods;
}

export function evaluateCaptureModifiers(traitIds: readonly string[]): CaptureModifiers {
  const mods: CaptureModifiers = {
    captureBonus: 0,
    triggeredTraits: [],
  };
  for (const id of traitIds) {
    TRAIT_HOOK_REGISTRY[id]?.onCapture?.(mods);
  }
  return mods;
}
