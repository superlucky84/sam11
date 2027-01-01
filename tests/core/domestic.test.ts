import { describe, expect, it } from 'vitest';
import {
  calculateCityMonthlyYield,
  createInitialGameState,
  dispatchCommand,
  getMergeablePlotPairs,
  hexDistance,
} from '../../src/core';
import { loadZhongyuanScenario } from '../../src/data';

describe('core/domestic — 10-day turns, AP, plot absorb-merge Lv1->Lv3, recruit/train/patrol/transport', () => {
  const scenario = loadZhongyuanScenario();

  it('builds adjacent facilities and absorb-merges Lv1 -> Lv2 -> Lv3 cleanly', () => {
    let state = createInitialGameState(scenario, { seed: 101, playerFactionId: 'wei' });
    const city = state.cities['xuchang']!;

    // Find 3 plots where plotB and plotC are adjacent to plotA
    const plotA = city.plots[0]!;
    const adjPlots = city.plots.filter((p) => hexDistance(plotA.coord, p.coord) === 1);
    expect(adjPlots.length).toBeGreaterThanOrEqual(2);
    const plotB = adjPlots[0]!;
    const plotC = adjPlots[1]!;

    const yieldBefore = calculateCityMonthlyYield(state, state.cities['xuchang']!);

    // Build 2 adjacent markets (Lv1 each)
    let res = dispatchCommand(state, {
      type: 'build_facility',
      cityId: 'xuchang',
      plotCoord: plotA.coord,
      facilityType: 'market',
    });
    expect(res.ok).toBe(true);
    state = res.state;

    res = dispatchCommand(state, {
      type: 'build_facility',
      cityId: 'xuchang',
      plotCoord: plotB.coord,
      facilityType: 'market',
    });
    expect(res.ok).toBe(true);
    state = res.state;

    const pairsLv1 = getMergeablePlotPairs(state.cities['xuchang']!);
    expect(pairsLv1.length).toBeGreaterThanOrEqual(2);

    // Absorb plotB into plotA -> plotA becomes Lv2, plotB becomes empty
    res = dispatchCommand(state, {
      type: 'merge_facilities',
      cityId: 'xuchang',
      targetCoord: plotA.coord,
      sourceCoord: plotB.coord,
    });
    expect(res.ok).toBe(true);
    state = res.state;

    const updatedA = state.cities['xuchang']!.plots.find(
      (p) => p.coord.q === plotA.coord.q && p.coord.r === plotA.coord.r,
    )!;
    const updatedB = state.cities['xuchang']!.plots.find(
      (p) => p.coord.q === plotB.coord.q && p.coord.r === plotB.coord.r,
    )!;
    expect(updatedA.facility).toEqual({ type: 'market', level: 2 });
    expect(updatedB.facility).toBeNull();

    // Build another market on plotC and absorb into plotA -> Lv3!
    res = dispatchCommand(state, {
      type: 'build_facility',
      cityId: 'xuchang',
      plotCoord: plotC.coord,
      facilityType: 'market',
    });
    expect(res.ok).toBe(true);
    state = res.state;

    res = dispatchCommand(state, {
      type: 'merge_facilities',
      cityId: 'xuchang',
      targetCoord: plotA.coord,
      sourceCoord: plotC.coord,
    });
    expect(res.ok).toBe(true);
    state = res.state;

    const lv3A = state.cities['xuchang']!.plots.find(
      (p) => p.coord.q === plotA.coord.q && p.coord.r === plotA.coord.r,
    )!;
    expect(lv3A.facility).toEqual({ type: 'market', level: 3 });

    const yieldAfter = calculateCityMonthlyYield(state, state.cities['xuchang']!);
    expect(yieldAfter.gold).toBeGreaterThan(yieldBefore.gold + 700);
  });

  it('rejects merging mismatched facility types or non-adjacent plots', () => {
    let state = createInitialGameState(scenario, { seed: 102, playerFactionId: 'wei' });
    const city = state.cities['xuchang']!;
    const p1 = city.plots[0]!;
    const pAdj = city.plots.find((p) => hexDistance(p1.coord, p.coord) === 1)!;
    const pFar = city.plots.find((p) => hexDistance(p1.coord, p.coord) >= 2)!;

    state = dispatchCommand(state, {
      type: 'build_facility',
      cityId: 'xuchang',
      plotCoord: p1.coord,
      facilityType: 'market',
    }).state;
    state = dispatchCommand(state, {
      type: 'build_facility',
      cityId: 'xuchang',
      plotCoord: pAdj.coord,
      facilityType: 'farm',
    }).state;
    state = dispatchCommand(state, {
      type: 'build_facility',
      cityId: 'xuchang',
      plotCoord: pFar.coord,
      facilityType: 'market',
    }).state;

    // Mismatched type
    const mismatch = dispatchCommand(state, {
      type: 'merge_facilities',
      cityId: 'xuchang',
      targetCoord: p1.coord,
      sourceCoord: pAdj.coord,
    });
    expect(mismatch.ok).toBe(false);

    // Non-adjacent same type
    const nonAdj = dispatchCommand(state, {
      type: 'merge_facilities',
      cityId: 'xuchang',
      targetCoord: p1.coord,
      sourceCoord: pFar.coord,
    });
    expect(nonAdj.ok).toBe(false);
  });

  it('executes recruit, train, patrol, transport, and monthly settlement on decade 1', () => {
    let state = createInitialGameState(scenario, { seed: 103, playerFactionId: 'wei' });
    const initTroops = state.cities['xuchang']!.troops;
    const initOrder = state.cities['xuchang']!.order;
    const initMorale = state.cities['xuchang']!.morale;

    // Recruit
    let res = dispatchCommand(state, { type: 'recruit', cityId: 'xuchang' });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(state.cities['xuchang']!.troops).toBeGreaterThan(initTroops);
    expect(state.cities['xuchang']!.order).toBe(initOrder - 5);

    // Patrol
    res = dispatchCommand(state, { type: 'patrol', cityId: 'xuchang' });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(state.cities['xuchang']!.order).toBeGreaterThan(initOrder - 5);

    // Train
    res = dispatchCommand(state, { type: 'train', cityId: 'xuchang' });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(state.cities['xuchang']!.morale).toBeGreaterThanOrEqual(initMorale);

    // Transport Xuchang -> Chenliu
    const chenliuGoldBefore = state.cities['chenliu']!.gold;
    const chenliuTroopsBefore = state.cities['chenliu']!.troops;
    res = dispatchCommand(state, {
      type: 'transport',
      fromCityId: 'xuchang',
      toCityId: 'chenliu',
      payload: { gold: 500, troops: 1000, food: 1000 },
    });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(state.cities['chenliu']!.gold).toBeGreaterThan(chenliuGoldBefore);
    expect(state.cities['chenliu']!.troops).toBe(chenliuTroopsBefore + 1000);

    // Advance 3 full rounds (12 faction turns) to reach Month 2, Decade 1 monthly settlement
    const goldBeforeMonth2 = state.cities['xuchang']!.gold;
    for (let i = 0; i < 12; i += 1) {
      const endRes = dispatchCommand(state, { type: 'end_turn' });
      expect(endRes.ok).toBe(true);
      state = endRes.state;
    }
    expect(state.month).toBe(2);
    expect(state.decade).toBe(1);
    expect(state.cities['xuchang']!.gold).toBeGreaterThan(goldBeforeMonth2);
  });
});
