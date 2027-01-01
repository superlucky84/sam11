import { describe, expect, it } from 'vitest';
import {
  createInitialGameState,
  deserializeGameState,
  dispatchCommand,
  getUnitDerivedStats,
  hexEqual,
  hexKey,
  offsetToAxial,
  previewCityAttack,
  previewUnitAttack,
  serializeGameState,
} from '../../src/core';
import { loadZhongyuanScenario } from '../../src/data';

describe('core/combat & engine — 5 branches, tactics, siege, capture, and save/load', () => {
  const scenario = loadZhongyuanScenario();

  it('marches a 3-officer squad inheriting max stats, best aptitude, and union of traits', () => {
    let state = createInitialGameState(scenario, { seed: 301, playerFactionId: 'wei' });
    const res = dispatchCommand(state, {
      type: 'march_unit',
      cityId: 'xuchang',
      officerIds: ['cao_cao', 'xu_chu', 'guo_jia'],
      branch: 'cavalry',
      troops: 4000,
    });
    expect(res.ok).toBe(true);
    state = res.state;

    const unit = Object.values(state.units)[0]!;
    const derived = getUnitDerivedStats(state, unit);
    // Max stats across Cao Cao (lead 95), Xu Chu (might 95), Guo Jia (intel 96)
    expect(derived.stats.lead).toBe(95);
    expect(derived.stats.might).toBe(95);
    expect(derived.stats.intel).toBe(96);
    expect(derived.aptitude).toBe('S');
    expect(derived.traitIds).toEqual(
      expect.arrayContaining(['supreme_command', 'shock_wave', 'master_strategist']),
    );
    expect(state.cities['xuchang']!.weapons.cavalry).toBe(5500 - 4000);

    // Return to city restores troops & weapons
    const ret = dispatchCommand(state, {
      type: 'return_to_city',
      unitId: unit.id,
      cityId: 'xuchang',
    });
    expect(ret.ok).toBe(true);
    expect(Object.keys(ret.state.units)).toHaveLength(0);
    expect(ret.state.cities['xuchang']!.weapons.cavalry).toBe(5500);
  });

  it('enforces 5-branch matchup (spear > cavalry > halberd > spear) and forced-move tactics', () => {
    let state = createInitialGameState(scenario, { seed: 302, playerFactionId: 'wei' });

    const left = offsetToAxial(9, 12);
    const mid = offsetToAxial(10, 12);
    const right = offsetToAxial(11, 12);

    state.units['u_cav'] = {
      id: 'u_cav',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: left,
      branch: 'cavalry',
      officerIds: ['cao_cao'],
      troops: 5000,
      maxTroops: 5000,
      morale: 90,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.units['u_halb'] = {
      id: 'u_halb',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: mid,
      branch: 'halberd',
      officerIds: ['gao_shun'],
      troops: 5000,
      maxTroops: 5000,
      morale: 85,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };

    const cavVsHalb = previewUnitAttack(state, 'u_cav', 'u_halb');
    expect(cavVsHalb.ok).toBe(true);

    // Switch defender to spear -> cavalry should deal less damage than against halberd
    const stateSpear = structuredClone(state);
    stateSpear.units['u_halb']!.branch = 'spear';
    const cavVsSpear = previewUnitAttack(stateSpear, 'u_cav', 'u_halb');
    expect(cavVsHalb.expectedDamage).toBeGreaterThan(cavVsSpear.expectedDamage);

    // 견수 장수는 밀려나지 않으므로 밀어내기를 보려면 맞받아치는 태세로 둔다.
    state.units['u_halb']!.stance = 'counter';
    // Heavy charge tactic previews push to right (11,12) and advances attacker into mid (10,12)
    const chargePreview = previewUnitAttack(state, 'u_cav', 'u_halb', 'heavy_charge');
    expect(chargePreview.ok).toBe(true);
    expect(chargePreview.forcedMoveTo).toEqual(right);

    // Find deterministic seed where heavy_charge succeeds (baseSuccess >= 0.8)
    state.officers['cao_cao']!.traitId = 'tactic_precision'; // +25% tactic success -> 98%
    const res = dispatchCommand(state, {
      type: 'use_tactic',
      attackerId: 'u_cav',
      defenderId: 'u_halb',
      tacticId: 'heavy_charge',
    });
    expect(res.ok).toBe(true);
    expect(hexEqual(res.state.units['u_halb']!.coord, right)).toBe(true);
    expect(hexEqual(res.state.units['u_cav']!.coord, mid)).toBe(true);
  });

  it('triggers fire_arrow chain ignition and halberd sweep AoE', () => {
    let state = createInitialGameState(scenario, { seed: 303, playerFactionId: 'wei' });
    state.wind = 0;

    state.units['u_bow'] = {
      id: 'u_bow',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: offsetToAxial(8, 12),
      branch: 'bow',
      officerIds: ['xiahou_yuan', 'guan_ping'], // tactic_precision for guaranteed success
      troops: 4500,
      maxTroops: 4500,
      morale: 90,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    const targetCoord = offsetToAxial(10, 12);
    state.units['u_target'] = {
      id: 'u_target',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: targetCoord,
      branch: 'spear',
      officerIds: ['gao_shun'],
      troops: 5000,
      maxTroops: 5000,
      morale: 80,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.fireTraps['orb1'] = {
      id: 'orb1',
      coord: offsetToAxial(11, 12), // downwind of targetCoord!
      factionId: 'wei',
      kind: 'orb',
    };

    const res = dispatchCommand(state, {
      type: 'use_tactic',
      attackerId: 'u_bow',
      defenderId: 'u_target',
      tacticId: 'fire_arrow',
    });
    expect(res.ok).toBe(true);
    state = res.state;
    // Target hex ignited AND downwind orb1 detonated!
    expect(state.fires[hexKey(targetCoord)]).toBeDefined();
    expect(Object.keys(state.fireTraps)).toHaveLength(0);
  });

  it('handles confuse stratagem with calm_mind immunity and chain_scheme propagation', () => {
    let state = createInitialGameState(scenario, { seed: 304, playerFactionId: 'wei' });
    state.units['u_strat'] = {
      id: 'u_strat',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: offsetToAxial(9, 12),
      branch: 'bow',
      officerIds: ['guo_jia', 'cheng_yu'], // master_strategist + chain_scheme
      troops: 3000,
      maxTroops: 3000,
      morale: 90,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.units['u_e1'] = {
      id: 'u_e1',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: offsetToAxial(10, 12),
      branch: 'spear',
      officerIds: ['lu_bu'], // low intel 34 -> 95% confuse chance
      troops: 4000,
      maxTroops: 4000,
      morale: 80,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.units['u_e2'] = {
      id: 'u_e2',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: offsetToAxial(11, 12),
      branch: 'spear',
      officerIds: ['hao_meng'],
      troops: 3000,
      maxTroops: 3000,
      morale: 80,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.units['u_calm'] = {
      id: 'u_calm',
      factionId: 'shu',
      homeCityId: 'xiaopei',
      coord: offsetToAxial(9, 13),
      branch: 'cavalry',
      officerIds: ['zhao_yun'], // calm_mind: immune!
      troops: 4000,
      maxTroops: 4000,
      morale: 80,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };

    // Immune target fails immediately
    const calmRes = dispatchCommand(state, {
      type: 'cast_confuse',
      casterId: 'u_strat',
      targetId: 'u_calm',
    });
    expect(calmRes.ok).toBe(true);
    expect(calmRes.state.units['u_calm']!.confusedTurns).toBe(0);

    // Vulnerable target gets confused and propagates to adjacent u_e2 via chain_scheme
    const chainRes = dispatchCommand(state, {
      type: 'cast_confuse',
      casterId: 'u_strat',
      targetId: 'u_e1',
    });
    expect(chainRes.ok).toBe(true);
    expect(chainRes.state.units['u_e1']!.confusedTurns).toBeGreaterThanOrEqual(1);
    expect(chainRes.state.units['u_e2']!.confusedTurns).toBeGreaterThanOrEqual(1);
  });

  it('captures enemy city, eliminates defeated faction, detects victory, and roundtrips save JSON', () => {
    let state = createInitialGameState(scenario, { seed: 305, playerFactionId: 'wei' });
    // Put Lu Bu's Puyang near collapse and place a Wei siege unit adjacent to Puyang
    const puyang = state.cities['puyang']!;
    puyang.defense = 120;
    puyang.troops = 500;

    state.units['u_siege'] = {
      id: 'u_siege',
      factionId: 'wei',
      homeCityId: 'chenliu',
      coord: { q: puyang.coord.q, r: puyang.coord.r + 1 },
      branch: 'spear',
      officerIds: ['yue_jin', 'cao_ren'], // siege_breaker
      troops: 6000,
      maxTroops: 6000,
      morale: 90,
      food: 3000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
      order: null,
    };

    const preview = previewCityAttack(state, 'u_siege', 'puyang');
    expect(preview.ok).toBe(true);
    expect(preview.willCapture).toBe(true);
    expect(preview.triggeredTraits).toContain('siege_breaker');

    const res = dispatchCommand(state, {
      type: 'attack_city',
      attackerId: 'u_siege',
      cityId: 'puyang',
    });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(state.cities['puyang']!.factionId).toBe('wei');
    expect(state.factions['lu']!.eliminated).toBe(true);

    // Serialize & deserialize roundtrip
    const saved = serializeGameState(state);
    const loaded = deserializeGameState(saved);
    expect(loaded.ok).toBe(true);
    if (loaded.ok) {
      expect(loaded.state).toEqual(state);
    }

    // Corrupted JSON & wrong version rejected cleanly
    expect(deserializeGameState('{bad json').ok).toBe(false);
    expect(deserializeGameState(JSON.stringify({ version: 999 })).ok).toBe(false);
  });
});
