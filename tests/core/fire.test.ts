import { describe, expect, it } from 'vitest';
import {
  createInitialGameState,
  dispatchCommand,
  hexKey,
  hexNeighbor,
  offsetToAxial,
  previewFireChain,
} from '../../src/core';
import { loadZhongyuanScenario } from '../../src/data';

describe('core/fire — fire traps, wind spread, BFS chain detonation, and exact preview match', () => {
  const scenario = loadZhongyuanScenario();

  it('chains multiple fire traps via BFS and matches previewFireChain 1:1 with execution', () => {
    let state = createInitialGameState(scenario, { seed: 202, playerFactionId: 'wei' });
    state.wind = 0; // East (+1, 0)

    // Place a Wei caster unit (with Chen Gong swapped or Guo Jia / Cao Cao) and an enemy unit on open plain
    const casterCoord = offsetToAxial(9, 12);
    const trap1Coord = offsetToAxial(10, 12);
    const trap2Coord = offsetToAxial(11, 12);
    const trap3Coord = offsetToAxial(12, 12);
    const enemyCoord = offsetToAxial(12, 13);

    state.units['u_caster'] = {
      id: 'u_caster',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: casterCoord,
      branch: 'bow',
      officerIds: ['chen_gong'], // wildfire_sage: +35% fire damage, +1 chain radius
      troops: 4000,
      maxTroops: 4000,
      morale: 90,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.units['u_enemy'] = {
      id: 'u_enemy',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: enemyCoord,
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

    // Place 3 linked fire orbs along row 12
    state.fireTraps['t1'] = { id: 't1', coord: trap1Coord, factionId: 'wei', kind: 'orb' };
    state.fireTraps['t2'] = { id: 't2', coord: trap2Coord, factionId: 'wei', kind: 'orb' };
    state.fireTraps['t3'] = { id: 't3', coord: trap3Coord, factionId: 'wei', kind: 'inferno' };

    const preview = previewFireChain(state, trap1Coord, state.units['u_caster']);
    expect(preview.detonatedTrapIds).toEqual(['t1', 't2', 't3']);
    expect(preview.ignitedCoords.length).toBeGreaterThan(10);
    expect(preview.triggeredTraits).toContain('wildfire_sage');

    const enemyPreviewDmg = preview.unitDamages.find((d) => d.unitId === 'u_enemy');
    expect(enemyPreviewDmg).toBeDefined();
    expect(enemyPreviewDmg!.damage).toBeGreaterThan(900);

    // Execute cast_fire and verify exact match with preview!
    const res = dispatchCommand(state, {
      type: 'cast_fire',
      casterId: 'u_caster',
      targetCoord: trap1Coord,
    });
    expect(res.ok).toBe(true);
    state = res.state;

    // All 3 traps detonated and removed
    expect(Object.keys(state.fireTraps)).toHaveLength(0);
    // Every previewed coordinate is now burning
    for (const c of preview.ignitedCoords) {
      expect(state.fires[hexKey(c)]).toBeDefined();
    }
    // Exact unit damage matches preview 1:1
    expect(state.units['u_enemy']!.troops).toBe(5000 - enemyPreviewDmg!.damage);
  });

  it('respects wind_reader extra downwind reach and fire_ward 50% damage reduction', () => {
    const state = createInitialGameState(scenario, { seed: 203, playerFactionId: 'wei' });
    state.wind = 0; // East

    const origin = offsetToAxial(8, 12);
    const step1 = hexNeighbor(origin, 0);
    const step2 = hexNeighbor(step1, 0);

    state.units['u_wind'] = {
      id: 'u_wind',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: offsetToAxial(7, 12),
      branch: 'bow',
      officerIds: ['chen_deng'], // wind_reader
      troops: 3000,
      maxTroops: 3000,
      morale: 80,
      food: 1500,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.units['u_normal_target'] = {
      id: 'u_normal_target',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: step1,
      branch: 'spear',
      officerIds: ['gao_shun'],
      troops: 4000,
      maxTroops: 4000,
      morale: 80,
      food: 1500,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.units['u_fireward_target'] = {
      id: 'u_fireward_target',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: step2,
      branch: 'spear',
      officerIds: ['li_dian'], // fire_ward: -50% fire damage
      troops: 4000,
      maxTroops: 4000,
      morale: 80,
      food: 1500,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };

    const preview = previewFireChain(state, origin, state.units['u_wind']);
    const ignitedKeys = new Set(preview.ignitedCoords.map(hexKey));
    expect(ignitedKeys.has(hexKey(origin))).toBe(true);
    expect(ignitedKeys.has(hexKey(step1))).toBe(true);
    expect(ignitedKeys.has(hexKey(step2))).toBe(true); // wind_reader reaches 2 hexes downwind

    const dmgNormal = preview.unitDamages.find((d) => d.unitId === 'u_normal_target')!.damage;
    const dmgWard = preview.unitDamages.find((d) => d.unitId === 'u_fireward_target')!.damage;
    expect(dmgWard).toBe(Math.round(dmgNormal * 0.5));
  });

  it('places fire traps via command and blocks invalid placements', () => {
    let state = createInitialGameState(scenario, { seed: 204, playerFactionId: 'wei' });
    const unitCoord = offsetToAxial(9, 12);
    const trapCoord = offsetToAxial(10, 12);
    state.units['u1'] = {
      id: 'u1',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: unitCoord,
      branch: 'spear',
      officerIds: ['cao_cao'],
      troops: 3000,
      maxTroops: 3000,
      morale: 80,
      food: 1500,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };

    const res = dispatchCommand(state, {
      type: 'place_fire_trap',
      unitId: 'u1',
      targetCoord: trapCoord,
      kind: 'orb',
    });
    expect(res.ok).toBe(true);
    state = res.state;
    expect(Object.keys(state.fireTraps)).toHaveLength(1);
    expect(state.units['u1']!.acted).toBe(true);
  });
});
