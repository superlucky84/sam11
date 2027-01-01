import { describe, expect, it } from 'vitest';
import {
  createInitialGameState,
  deserializeGameState,
  dispatchCommand,
  getCityDevelopmentTier,
  getUnitReachableHexes,
  hexKey,
  offsetToAxial,
  previewDomesticAction,
  serializeGameState,
} from '../../src/core';
import { loadZhongyuanScenario } from '../../src/data';

describe('v0.2 core — remainingMove, multi-officer domestic preview, personnel, city tiers & visuals', () => {
  const scenario = loadZhongyuanScenario();

  it('deducts remainingMove across split moves, blocks infinite movement, and resets next turn', () => {
    let state = createInitialGameState(scenario, { seed: 701, playerFactionId: 'wei' });
    const start = offsetToAxial(8, 12);
    const step1 = offsetToAxial(10, 12); // 2 plains = cost 8
    const step2 = offsetToAxial(12, 12); // 2 plains = cost 8 -> remaining 0
    const step3 = offsetToAxial(13, 12); // exceeds budget!

    // Ensure plain corridor
    for (let col = 8; col <= 13; col += 1) {
      state.map.tiles[hexKey(offsetToAxial(col, 12))]!.terrain = 'plain';
    }

    state.units['u_spear'] = {
      id: 'u_spear',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: start,
      branch: 'spear',
      officerIds: ['cao_ren'], // base move 16, no move bonus
      troops: 4000,
      maxTroops: 4000,
      morale: 85,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };

    // Move 1: cost 8 -> remainingMove becomes 8, emits move visual with exact path
    let res = dispatchCommand(state, {
      type: 'move_unit',
      unitId: 'u_spear',
      destination: step1,
    });
    expect(res.ok).toBe(true);
    expect(res.state.units['u_spear']!.remainingMove).toBe(8);
    expect(res.visuals).toHaveLength(1);
    expect(res.visuals[0]!.kind).toBe('move');
    state = res.state;

    // Move 2: cost 8 -> remainingMove becomes 0
    res = dispatchCommand(state, {
      type: 'move_unit',
      unitId: 'u_spear',
      destination: step2,
    });
    expect(res.ok).toBe(true);
    expect(res.state.units['u_spear']!.remainingMove).toBe(0);
    state = res.state;

    // Reachable hexes must now be empty and Move 3 MUST be rejected!
    expect(getUnitReachableHexes(state, 'u_spear').size).toBe(0);
    const blocked = dispatchCommand(state, {
      type: 'move_unit',
      unitId: 'u_spear',
      destination: step3,
    });
    expect(blocked.ok).toBe(false);

    // Advance 4 faction turns (1 round) -> remainingMove resets back to 16!
    for (let i = 0; i < 4; i += 1) {
      state = dispatchCommand(state, { type: 'end_turn' }).state;
    }
    expect(state.units['u_spear']!.remainingMove).toBe(16);
    expect(getUnitReachableHexes(state, 'u_spear').size).toBeGreaterThan(1);
  });

  it('zeroes remainingMove upon entering enemy ZOC even with movement left over', () => {
    let state = createInitialGameState(scenario, { seed: 702, playerFactionId: 'wei' });
    for (let col = 8; col <= 13; col += 1) {
      state.map.tiles[hexKey(offsetToAxial(col, 12))]!.terrain = 'plain';
    }

    state.units['u_cav'] = {
      id: 'u_cav',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: offsetToAxial(8, 12),
      branch: 'cavalry',
      officerIds: ['cao_cao'],
      troops: 4000,
      maxTroops: 4000,
      morale: 85,
      food: 2000,
      remainingMove: 24,
      acted: false,
      confusedTurns: 0,
    };
    state.units['e_block'] = {
      id: 'e_block',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: offsetToAxial(10, 12),
      branch: 'spear',
      officerIds: ['gao_shun'],
      troops: 4000,
      maxTroops: 4000,
      morale: 80,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };

    // Move 1 hex into enemy ZOC at (9,12) -> cost 4, but ZOC zeroes remainingMove!
    const res = dispatchCommand(state, {
      type: 'move_unit',
      unitId: 'u_cav',
      destination: offsetToAxial(9, 12),
    });
    expect(res.ok).toBe(true);
    expect(res.state.units['u_cav']!.remainingMove).toBe(0);
    expect(getUnitReachableHexes(res.state, 'u_cav').size).toBe(0);
  });

  it('compares officer combinations accurately in previewDomesticAction and matches execution 1:1', () => {
    let state = createInitialGameState(scenario, { seed: 703, playerFactionId: 'wei' });
    state.cities['xuchang']!.order = 60;

    // Compare high-politics Xun Yu (pol 97, charm 92) vs low-politics Dian Wei (pol 32, charm 64) vs 3-officer team
    const previewDian = previewDomesticAction(state, {
      kind: 'patrol',
      cityId: 'xuchang',
      officerIds: ['dian_wei'],
    });
    const previewXun = previewDomesticAction(state, {
      kind: 'patrol',
      cityId: 'xuchang',
      officerIds: ['xun_yu'],
    });
    const previewTeam = previewDomesticAction(state, {
      kind: 'patrol',
      cityId: 'xuchang',
      officerIds: ['xun_yu', 'cao_cao', 'guo_jia'],
    });

    expect(previewDian.ok).toBe(true);
    expect(previewXun.ok).toBe(true);
    expect(previewTeam.ok).toBe(true);
    expect(previewXun.numericValue).toBeGreaterThan(previewDian.numericValue);
    expect(previewTeam.numericValue).toBeGreaterThan(previewXun.numericValue);

    // Execute with the 3-officer team and verify exact 1:1 match with preview!
    const res = dispatchCommand(state, {
      type: 'patrol',
      cityId: 'xuchang',
      officerIds: ['xun_yu', 'cao_cao', 'guo_jia'],
    });
    expect(res.ok).toBe(true);
    expect(res.state.cities['xuchang']!.order).toBe(60 + previewTeam.numericValue);
    expect(res.state.officers['xun_yu']!.actedThisTurn).toBe(true);
    expect(res.state.officers['cao_cao']!.actedThisTurn).toBe(true);
    expect(res.state.officers['guo_jia']!.actedThisTurn).toBe(true);

    // High-politics build discount preview matches actual gold deduction
    state = res.state;
    const plot = state.cities['xuchang']!.plots[0]!;
    const buildPrev = previewDomesticAction(state, {
      kind: 'build_facility',
      cityId: 'xuchang',
      facilityType: 'market',
      officerIds: ['xiahou_dun'],
    });
    const goldBefore = state.cities['xuchang']!.gold;
    const buildRes = dispatchCommand(state, {
      type: 'build_facility',
      cityId: 'xuchang',
      plotCoord: plot.coord,
      facilityType: 'market',
      officerIds: ['xiahou_dun'],
    });
    expect(buildRes.ok).toBe(true);
    expect(goldBefore - buildRes.state.cities['xuchang']!.gold).toBe(buildPrev.goldCost);
  });

  it('executes personnel commands (transfer, reward, search) and computes city development tiers Lv1->Lv3', () => {
    let state = createInitialGameState(scenario, { seed: 704, playerFactionId: 'wei' });
    // Transfer Dian Wei from Xuchang to Chenliu
    let res = dispatchCommand(state, {
      type: 'transfer_officer',
      fromCityId: 'xuchang',
      toCityId: 'chenliu',
      officerIds: ['dian_wei'],
    });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(state.officers['dian_wei']!.cityId).toBe('chenliu');

    // Reward Cao Hong (loyalty 94 -> capped at 100)
    res = dispatchCommand(state, {
      type: 'reward_officer',
      cityId: 'xuchang',
      targetOfficerId: 'cao_hong',
    });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(state.officers['cao_hong']!.loyalty).toBe(100);

    // Reject reward when loyalty is already 100
    const dupReward = dispatchCommand(state, {
      type: 'reward_officer',
      cityId: 'xuchang',
      targetOfficerId: 'cao_hong',
    });
    expect(dupReward.ok).toBe(false);

    // Search city with Guo Jia & Xun Yu
    const goldBefore = state.cities['xuchang']!.gold;
    const foodBefore = state.cities['xuchang']!.food;
    res = dispatchCommand(state, {
      type: 'search_city',
      cityId: 'xuchang',
      officerIds: ['guo_jia', 'xun_yu'],
    });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(
      state.cities['xuchang']!.gold >= goldBefore && state.cities['xuchang']!.food >= foodBefore,
    ).toBe(true);

    // City development tier progression Lv1 -> Lv2 -> Lv3
    const xuchang = state.cities['xuchang']!;
    expect(getCityDevelopmentTier(xuchang).tier).toBe(1);
    xuchang.plots[0]!.facility = { type: 'market', level: 2 };
    xuchang.plots[1]!.facility = { type: 'farm', level: 2 };
    expect(getCityDevelopmentTier(xuchang).tier).toBe(2);
    xuchang.plots[2]!.facility = { type: 'barracks', level: 3 };
    xuchang.plots[3]!.facility = { type: 'smith', level: 2 };
    expect(getCityDevelopmentTier(xuchang).tier).toBe(3);

    // Backward-compatible v0.1 save migration restores missing remainingMove
    state.units['legacy_u'] = {
      id: 'legacy_u',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: offsetToAxial(8, 12),
      branch: 'cavalry',
      officerIds: ['cao_cao'],
      troops: 3000,
      maxTroops: 3000,
      morale: 80,
      food: 1500,
      remainingMove: 24,
      acted: false,
      confusedTurns: 0,
    };
    const raw = JSON.parse(serializeGameState(state));
    delete raw.units.legacy_u.remainingMove;
    const migrated = deserializeGameState(JSON.stringify(raw));
    expect(migrated.ok).toBe(true);
    if (migrated.ok) {
      expect(migrated.state.units['legacy_u']!.remainingMove).toBe(24);
    }
  });
});
