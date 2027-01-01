import { describe, expect, it } from 'vitest';
import { createInitialGameState, runHeadlessSimulation } from '../../src/core';
import { loadZhongyuanScenario } from '../../src/data';

describe('core/ai — multi-seed 50-turn headless AI vs AI simulation', () => {
  const scenario = loadZhongyuanScenario();
  const seeds = [1001, 2026, 31415, 77777, 99991];

  it('runs 50 full turns across 5 distinct seeds without crashes, NaN, or negative resources', () => {
    let aggregateBuilt = 0;
    let aggregateMerged = 0;
    let aggregateMarched = 0;
    let aggregateCombats = 0;
    let aggregateCaptures = 0;

    for (const seed of seeds) {
      const initial = createInitialGameState(scenario, { seed, playerFactionId: 'wei' });
      const summary = runHeadlessSimulation(initial, 50);

      // Must advance cleanly (either reached 50 rounds or achieved unification earlier)
      expect(
        summary.roundsSimulated >= 50 || summary.winnerFactionId !== null,
      ).toBe(true);

      // Verify state invariants: zero NaN, zero negative resources, valid coords
      const s = summary.finalState;
      for (const faction of Object.values(s.factions)) {
        expect(Number.isFinite(faction.ap)).toBe(true);
        expect(faction.ap).toBeGreaterThanOrEqual(0);
        expect(faction.ap).toBeLessThanOrEqual(faction.maxAp);
      }

      for (const city of Object.values(s.cities)) {
        expect(Number.isFinite(city.gold)).toBe(true);
        expect(Number.isFinite(city.food)).toBe(true);
        expect(Number.isFinite(city.troops)).toBe(true);
        expect(city.gold).toBeGreaterThanOrEqual(0);
        expect(city.food).toBeGreaterThanOrEqual(0);
        expect(city.troops).toBeGreaterThanOrEqual(0);
        expect(city.defense).toBeGreaterThanOrEqual(0);
        expect(city.order).toBeGreaterThanOrEqual(0);
        expect(city.order).toBeLessThanOrEqual(100);
        expect(city.morale).toBeGreaterThanOrEqual(0);
        expect(city.morale).toBeLessThanOrEqual(100);
      }

      for (const unit of Object.values(s.units)) {
        expect(unit.troops).toBeGreaterThan(0);
        expect(unit.food).toBeGreaterThanOrEqual(0);
        expect(unit.morale).toBeGreaterThanOrEqual(0);
        expect(unit.morale).toBeLessThanOrEqual(100);
      }

      aggregateBuilt += summary.totalBuilt;
      aggregateMerged += summary.totalMerged;
      aggregateMarched += summary.totalMarched;
      aggregateCombats += summary.totalCombats;
      aggregateCaptures += summary.totalCaptures;
    }

    // AI must genuinely build, absorb-merge, march, fight, and capture cities across seeds!
    expect(aggregateBuilt).toBeGreaterThan(20);
    expect(aggregateMerged).toBeGreaterThan(5);
    expect(aggregateMarched).toBeGreaterThan(20);
    expect(aggregateCombats).toBeGreaterThan(30);
    expect(aggregateCaptures).toBeGreaterThan(0);
  });

  it('produces 100% deterministic identical results for the same seed', () => {
    const a = runHeadlessSimulation(createInitialGameState(scenario, { seed: 4242 }), 15);
    const b = runHeadlessSimulation(createInitialGameState(scenario, { seed: 4242 }), 15);
    expect(a.finalState).toEqual(b.finalState);
  });
});
