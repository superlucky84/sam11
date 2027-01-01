import { describe, expect, it } from 'vitest';
import {
  evaluateAttackModifiers,
  evaluateCaptureModifiers,
  evaluateDefenseModifiers,
  evaluateDomesticModifiers,
  evaluateFireModifiers,
  evaluateMoveModifiers,
  evaluateTacticModifiers,
  evaluateTurnStartModifiers,
  getRegisteredTraitIds,
} from '../../src/core/traits';
import { TRAITS } from '../../src/data';

const HIGH_STATS = { lead: 95, might: 95, intel: 95, politics: 90, charm: 90 };
const LOW_STATS = { lead: 60, might: 60, intel: 60, politics: 60, charm: 60 };

describe('core/traits — all 30 original traits regression suite', () => {
  it('registers exact handler coverage for all 30 traits in traits.json', () => {
    const jsonIds = TRAITS.map((t) => t.id).sort();
    const registeredIds = getRegisteredTraitIds().sort();
    expect(registeredIds).toEqual(jsonIds);
    expect(registeredIds).toHaveLength(30);
  });

  it('verifies every combat trait (7 traits)', () => {
    const sup = evaluateAttackModifiers(['supreme_command'], {
      attackerBranch: 'cavalry',
      defenderBranch: 'spear',
      attackerStats: HIGH_STATS,
      defenderStats: LOW_STATS,
      terrain: 'plain',
      isTactic: false,
      isSiege: false,
      isFire: false,
    });
    expect(sup.attackMultiplier).toBeGreaterThan(1.15);
    expect(sup.triggeredTraits).toContain('supreme_command');

    const val = evaluateAttackModifiers(['valiant_charge'], {
      attackerBranch: 'cavalry',
      defenderBranch: 'halberd',
      attackerStats: HIGH_STATS,
      defenderStats: LOW_STATS,
      terrain: 'plain',
      isTactic: true,
      isSiege: false,
      isFire: false,
    });
    expect(val.attackMultiplier).toBeCloseTo(1.25);
    expect(val.critBonus).toBeCloseTo(0.2);

    const pike = evaluateAttackModifiers(['pike_mastery'], {
      attackerBranch: 'spear',
      defenderBranch: 'cavalry',
      attackerStats: HIGH_STATS,
      defenderStats: LOW_STATS,
      terrain: 'plain',
      isTactic: false,
      isSiege: false,
      isFire: false,
    });
    expect(pike.attackMultiplier).toBeCloseTo(1.15 * 1.15);

    const bow = evaluateAttackModifiers(['eagle_eye'], {
      attackerBranch: 'bow',
      defenderBranch: 'spear',
      attackerStats: HIGH_STATS,
      defenderStats: LOW_STATS,
      terrain: 'forest',
      isTactic: false,
      isSiege: false,
      isFire: false,
    });
    expect(bow.attackMultiplier).toBeCloseTo(1.2);

    const duel = evaluateAttackModifiers(['fierce_duelist'], {
      attackerBranch: 'halberd',
      defenderBranch: 'spear',
      attackerStats: HIGH_STATS,
      defenderStats: LOW_STATS,
      terrain: 'plain',
      isTactic: false,
      isSiege: false,
      isFire: false,
    });
    expect(duel.attackMultiplier).toBeCloseTo(1.18);
    expect(duel.critBonus).toBeCloseTo(0.15);

    const siege = evaluateAttackModifiers(['siege_breaker'], {
      attackerBranch: 'spear',
      attackerStats: HIGH_STATS,
      terrain: 'city',
      isTactic: false,
      isSiege: true,
      isFire: false,
    });
    expect(siege.attackMultiplier).toBeCloseTo(1.35);

    const unstoppableAtk = evaluateAttackModifiers(['unstoppable_might'], {
      attackerBranch: 'cavalry',
      attackerStats: HIGH_STATS,
      terrain: 'plain',
      isTactic: false,
      isSiege: false,
      isFire: false,
    });
    const unstoppableMove = evaluateMoveModifiers(['unstoppable_might'], 'cavalry');
    expect(unstoppableAtk.attackMultiplier).toBeCloseTo(1.2);
    expect(unstoppableMove.ignoreZoc).toBe(true);
  });

  it('verifies every tactic trait (5 traits)', () => {
    const prec = evaluateTacticModifiers(['tactic_precision'], [], {
      attackerBranch: 'spear',
      attackerIntel: 70,
      defenderIntel: 70,
      terrain: 'plain',
      isStratagem: false,
      isForcedMove: false,
    });
    expect(prec.successBonus).toBeCloseTo(0.25);
    expect(prec.critBonus).toBeCloseTo(0.15);

    const disc = evaluateTacticModifiers(['iron_discipline'], [], {
      attackerBranch: 'spear',
      attackerIntel: 70,
      defenderIntel: 70,
      terrain: 'plain',
      isStratagem: false,
      isForcedMove: false,
    });
    expect(disc.moraleCostMultiplier).toBeCloseTo(0.75);

    const shock = evaluateTacticModifiers(['shock_wave'], [], {
      attackerBranch: 'spear',
      attackerIntel: 50,
      defenderIntel: 70,
      terrain: 'plain',
      isStratagem: false,
      isForcedMove: true,
    });
    expect(shock.extraMoraleDamage).toBe(12);

    const ambush = evaluateAttackModifiers(['ambush_forest'], {
      attackerBranch: 'spear',
      attackerStats: HIGH_STATS,
      terrain: 'forest',
      isTactic: false,
      isSiege: false,
      isFire: false,
    });
    expect(ambush.attackMultiplier).toBeCloseTo(1.2);
    expect(ambush.confuseChance).toBeCloseTo(0.2);

    const capture = evaluateCaptureModifiers(['capture_net']);
    expect(capture.captureBonus).toBeCloseTo(0.35);
  });

  it('verifies every strategy trait (5 traits)', () => {
    const strat = evaluateTacticModifiers(['master_strategist'], [], {
      attackerBranch: 'bow',
      attackerIntel: 96,
      defenderIntel: 60,
      terrain: 'plain',
      isStratagem: true,
      isForcedMove: false,
    });
    expect(strat.successBonus).toBeCloseTo(0.3);

    const wild = evaluateFireModifiers(['wildfire_sage'], []);
    expect(wild.fireDamageMultiplier).toBeCloseTo(1.35);
    expect(wild.chainRadiusBonus).toBe(1);

    const calm = evaluateTacticModifiers([], ['calm_mind'], {
      attackerBranch: 'bow',
      attackerIntel: 95,
      defenderIntel: 75,
      terrain: 'plain',
      isStratagem: true,
      isForcedMove: false,
    });
    expect(calm.immuneConfusion).toBe(true);
    expect(calm.stratagemResist).toBeCloseTo(0.3);

    const chain = evaluateTacticModifiers(['chain_scheme'], [], {
      attackerBranch: 'bow',
      attackerIntel: 90,
      defenderIntel: 70,
      terrain: 'plain',
      isStratagem: true,
      isForcedMove: false,
    });
    expect(chain.propagateCount).toBe(1);

    const windFire = evaluateFireModifiers(['wind_reader'], []);
    const windTurn = evaluateTurnStartModifiers(['wind_reader']);
    expect(windFire.windSpreadBonus).toBe(1);
    expect(windTurn.selfMoraleRegen).toBe(4);
  });

  it('verifies every defense/support trait (5 traits)', () => {
    const wall = evaluateDefenseModifiers(['iron_wall'], {
      defenderTroopsRatio: 0.9,
      isFire: false,
    });
    expect(wall.damageTakenMultiplier).toBeCloseTo(0.8);

    const unyieldingHigh = evaluateDefenseModifiers(['unyielding'], {
      defenderTroopsRatio: 0.8,
      isFire: false,
    });
    const unyieldingLow = evaluateDefenseModifiers(['unyielding'], {
      defenderTroopsRatio: 0.35,
      isFire: false,
    });
    expect(unyieldingHigh.damageTakenMultiplier).toBe(1);
    expect(unyieldingLow.damageTakenMultiplier).toBeCloseTo(0.65);

    const ward = evaluateFireModifiers([], ['fire_ward']);
    expect(ward.fireDamageTakenMultiplier).toBeCloseTo(0.5);

    const banner = evaluateTurnStartModifiers(['morale_banner']);
    expect(banner.auraMoraleRegen).toBe(6);
    expect(banner.auraRadius).toBe(1);

    const benevTurn = evaluateTurnStartModifiers(['benevolent_aura']);
    const benevDef = evaluateDefenseModifiers(['benevolent_aura'], {
      defenderTroopsRatio: 0.8,
      isFire: false,
    });
    expect(benevTurn.cityOrderRegen).toBe(3);
    expect(benevDef.moraleLossMultiplier).toBeCloseTo(0.7);
  });

  it('verifies every mobility trait (4 traits)', () => {
    expect(evaluateMoveModifiers(['swift_march'], 'spear').moveBudgetBonus).toBe(4);
    expect(evaluateMoveModifiers(['forest_stride'], 'cavalry').ignoreForestPenalty).toBe(true);
    expect(evaluateMoveModifiers(['river_crossing'], 'spear').ignoreFordPenalty).toBe(true);
    expect(
      evaluateAttackModifiers(['river_crossing'], {
        attackerBranch: 'spear',
        attackerStats: HIGH_STATS,
        terrain: 'ford',
        isTactic: false,
        isSiege: false,
        isFire: false,
      }).attackMultiplier,
    ).toBeCloseTo(1.15);
    expect(evaluateMoveModifiers(['mountain_path'], 'spear').allowMountain).toBe(true);
  });

  it('verifies every domestic trait (4 traits)', () => {
    expect(evaluateDomesticModifiers(['grand_steward']).goldFoodYieldMultiplier).toBeCloseTo(1.2);
    expect(evaluateDomesticModifiers(['master_artisan']).weaponYieldMultiplier).toBeCloseTo(1.3);
    const rec = evaluateDomesticModifiers(['recruiter']);
    expect(rec.recruitMultiplier).toBeCloseTo(1.25);
    expect(rec.trainMultiplier).toBeCloseTo(1.15);
    const supTurn = evaluateTurnStartModifiers(['supply_master']);
    const supDom = evaluateDomesticModifiers(['supply_master']);
    expect(supTurn.foodConsumptionMultiplier).toBeCloseTo(0.7);
    expect(supDom.transportMultiplier).toBeCloseTo(1.25);
  });
});
