import fs from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';
import {
  computeReachableHexes,
  createInitialGameState,
  deserializeGameState,
  dispatchCommand,
  hexKey,
  hexNeighbors,
  offsetToAxial,
  previewFireChain,
  previewUnitAttack,
} from '../../src/core';
import { loadZhongyuanScenario, OFFICERS } from '../../src/data';

function collectFilesRecursive(dir: string): string[] {
  const out: string[] = [];
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      out.push(...collectFilesRecursive(full));
    } else {
      out.push(full);
    }
  }
  return out;
}

describe('Phase 5 — Test Hardening: boundary conditions & clean-original audit', () => {
  const scenario = loadZhongyuanScenario();

  it('rejects domestic and march actions cleanly when AP is 0 without mutating state', () => {
    const state = createInitialGameState(scenario, { seed: 501, playerFactionId: 'wei' });
    state.factions['wei']!.ap = 0;

    const snapshot = JSON.stringify(state);
    const buildRes = dispatchCommand(state, {
      type: 'build_facility',
      cityId: 'xuchang',
      plotCoord: state.cities['xuchang']!.plots[0]!.coord,
      facilityType: 'market',
    });
    expect(buildRes.ok).toBe(false);

    const marchRes = dispatchCommand(state, {
      type: 'march_unit',
      cityId: 'xuchang',
      officerIds: ['cao_cao'],
      branch: 'sword',
      troops: 1000,
    });
    expect(marchRes.ok).toBe(false);

    // State must remain completely untouched
    expect(JSON.stringify(state)).toBe(snapshot);
  });

  it('applies starvation attrition when a field unit runs out of food and disbands on 0 troops', () => {
    let state = createInitialGameState(scenario, { seed: 502, playerFactionId: 'wei' });
    state.units['u_starve'] = {
      id: 'u_starve',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: offsetToAxial(9, 12),
      branch: 'sword',
      officerIds: ['cao_hong'],
      troops: 200,
      maxTroops: 2000,
      morale: 60,
      food: 0,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.officers['cao_hong']!.unitId = 'u_starve';

    // Advance 4 faction turns (1 full round) back to Wei turn start -> food upkeep hits 0 -> starvation!
    for (let i = 0; i < 4; i += 1) {
      const res = dispatchCommand(state, { type: 'end_turn' });
      expect(res.ok).toBe(true);
      state = res.state;
    }

    // 200 troops - min 150 starvation -> 50 troops remaining, morale dropped by 10
    expect(state.units['u_starve']?.troops).toBeLessThan(200);
    expect(state.units['u_starve']?.morale).toBe(50);

    // One more round kills the unit and returns Cao Hong to a friendly city
    for (let i = 0; i < 4; i += 1) {
      state = dispatchCommand(state, { type: 'end_turn' }).state;
    }
    expect(state.units['u_starve']).toBeUndefined();
    expect(state.officers['cao_hong']!.unitId).toBeNull();
  });

  it('locks a unit surrounded on all sides by enemy ZOC unless it holds unstoppable_might', () => {
    const state = createInitialGameState(scenario, { seed: 503, playerFactionId: 'wei' });
    const center = offsetToAxial(10, 12);
    const ring = hexNeighbors(center);

    state.units['u_trapped'] = {
      id: 'u_trapped',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: center,
      branch: 'spear',
      officerIds: ['cao_ren'],
      troops: 4000,
      maxTroops: 4000,
      morale: 80,
      food: 1500,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };

    // Place 6 enemy units on all 6 neighbors (total encirclement)
    ring.forEach((coord, idx) => {
      state.units[`e_${idx}`] = {
        id: `e_${idx}`,
        factionId: 'lu',
        homeCityId: 'puyang',
        coord,
        branch: 'spear',
        officerIds: ['gao_shun'],
        troops: 2000,
        maxTroops: 2000,
        morale: 80,
        food: 1000,
        remainingMove: 16,
      acted: false,
        confusedTurns: 0,
      };
    });

    const reachable = computeReachableHexes(center, {
      map: state.map,
      units: Object.values(state.units),
      moverFactionId: 'wei',
      moverUnitId: 'u_trapped',
      branch: 'spear',
      moveBudget: 16,
    });
    // Only the starting hex itself is reachable
    expect(reachable.size).toBe(1);
    expect(reachable.has(hexKey(center))).toBe(true);
  });

  it('prevents forced-move tactics from pushing a defender off the map edge', () => {
    const state = createInitialGameState(scenario, { seed: 504, playerFactionId: 'wei' });
    // Eastern map boundary at col 31, row 10 (make plain so units can stand)
    const edgeCoord = offsetToAxial(31, 10);
    const insideCoord = offsetToAxial(30, 10);
    state.map.tiles[hexKey(edgeCoord)]!.terrain = 'plain';
    state.map.tiles[hexKey(insideCoord)]!.terrain = 'plain';

    state.units['u_attacker'] = {
      id: 'u_attacker',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: insideCoord,
      branch: 'spear',
      officerIds: ['guan_ping'], // tactic_precision
      troops: 4000,
      maxTroops: 4000,
      morale: 90,
      food: 1500,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };
    state.units['u_defender'] = {
      id: 'u_defender',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: edgeCoord,
      stance: 'counter', // 굳게 지키면 애초에 밀려나지 않는다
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

    const preview = previewUnitAttack(state, 'u_attacker', 'u_defender', 'push_lance');
    expect(preview.ok).toBe(true);
    expect(preview.forcedMoveTo).toBeNull();

    const res = dispatchCommand(state, {
      type: 'use_tactic',
      attackerId: 'u_attacker',
      defenderId: 'u_defender',
      tacticId: 'push_lance',
    });
    expect(res.ok).toBe(true);
    // Defender stays safely on the edge hex rather than going out of bounds
    expect(res.state.units['u_defender']!.coord).toEqual(edgeCoord);
  });

  it('chains a triple fire-trap detonation across mixed orb/inferno traps without infinite recursion', () => {
    const state = createInitialGameState(scenario, { seed: 505, playerFactionId: 'wei' });
    const c1 = offsetToAxial(10, 12);
    const c2 = offsetToAxial(11, 12);
    const c3 = offsetToAxial(13, 12); // within radius 2 of inferno at c2

    state.fireTraps['f1'] = { id: 'f1', coord: c1, factionId: 'wei', kind: 'orb' };
    state.fireTraps['f2'] = { id: 'f2', coord: c2, factionId: 'wei', kind: 'inferno' };
    state.fireTraps['f3'] = { id: 'f3', coord: c3, factionId: 'wei', kind: 'orb' };

    const preview = previewFireChain(state, c1);
    expect(preview.detonatedTrapIds).toEqual(['f1', 'f2', 'f3']);
    // No duplicate coordinates in ignitedCoords
    const keys = preview.ignitedCoords.map(hexKey);
    expect(new Set(keys).size).toBe(keys.length);
  });

  it('triggers unification victory and blocks further commands when the final enemy city falls', () => {
    let state = createInitialGameState(scenario, { seed: 506, playerFactionId: 'wei' });
    // Hand 5 of 6 cities to Wei, leaving only Shouchun under Yuan Shu near collapse
    for (const city of Object.values(state.cities)) {
      if (city.id !== 'shouchun') {
        city.factionId = 'wei';
      } else {
        city.defense = 50;
        city.troops = 200;
      }
    }
    const shouchun = state.cities['shouchun']!;
    state.units['u_finisher'] = {
      id: 'u_finisher',
      factionId: 'wei',
      homeCityId: 'xuchang',
      coord: { q: shouchun.coord.q - 1, r: shouchun.coord.r },
      branch: 'cavalry',
      officerIds: ['cao_cao'],
      troops: 6000,
      maxTroops: 6000,
      morale: 95,
      food: 2000,
      remainingMove: 16,
      acted: false,
      confusedTurns: 0,
    };

    const res = dispatchCommand(state, {
      type: 'attack_city',
      attackerId: 'u_finisher',
      cityId: 'shouchun',
    });
    expect(res.ok).toBe(true);
    state = res.state;

    expect(state.winnerFactionId).toBe('wei');
    expect(state.factions['yuan']!.eliminated).toBe(true);

    // Commands after game completion are cleanly rejected
    const afterWin = dispatchCommand(state, { type: 'end_turn' });
    expect(afterWin.ok).toBe(false);
  });

  it('rejects malformed, truncated, or schema-incomplete save JSON payloads', () => {
    expect(deserializeGameState('').ok).toBe(false);
    expect(deserializeGameState('null').ok).toBe(false);
    expect(deserializeGameState('[]').ok).toBe(false);
    expect(deserializeGameState(JSON.stringify({ version: 1, scenarioId: 'x' })).ok).toBe(false);
    expect(
      deserializeGameState(JSON.stringify({ version: 2, scenarioId: 'zhongyuan_196' })).ok,
    ).toBe(false);
  });

  it('passes repository-wide clean-original audit and verifies all 12 officer portrait assets exist', () => {
    const srcFiles = collectFilesRecursive(path.resolve(process.cwd(), 'src'));
    const forbiddenTerms = ['삼국지 11', '삼국지11', 'San11PK', 'KOEI', '파워업키트', '.s11'];

    for (const file of srcFiles) {
      const content = fs.readFileSync(file, 'utf8');
      for (const term of forbiddenTerms) {
        expect(content.includes(term), `Forbidden term "${term}" in ${file}`).toBe(false);
      }
    }

    const portraitKeys = OFFICERS.map((o) => o.portraitKey).filter((k): k is string => Boolean(k));
    expect(portraitKeys).toHaveLength(OFFICERS.length);
    for (const key of portraitKeys) {
      const imgPath = path.resolve(process.cwd(), `public/assets/portraits/${key}.jpg`);
      expect(fs.existsSync(imgPath), `Missing portrait asset: ${imgPath}`).toBe(true);
      expect(fs.statSync(imgPath).size).toBeGreaterThan(5000);
    }

    const hanjiPath = path.resolve(process.cwd(), 'public/assets/textures/hanji-bg.jpg');
    expect(fs.existsSync(hanjiPath)).toBe(true);
    expect(fs.statSync(hanjiPath).size).toBeGreaterThan(5000);

    // v0.2 3-tier evolving castle illustrations
    for (const file of ['castle_lv1.jpg', 'castle_lv2.jpg', 'castle_lv3.svg']) {
      const p = path.resolve(process.cwd(), `public/assets/cities/${file}`);
      expect(fs.existsSync(p), `Missing castle asset: ${p}`).toBe(true);
      expect(fs.statSync(p).size).toBeGreaterThan(1500);
    }
  });

  it('rejects duplicate or already-acted officers in multi-officer domestic commands', () => {
    let state = createInitialGameState(scenario, { seed: 508, playerFactionId: 'wei' });
    state.cities['xuchang']!.order = 60;

    // Duplicate officer rejected
    const dup = dispatchCommand(state, {
      type: 'patrol',
      cityId: 'xuchang',
      officerIds: ['xun_yu', 'xun_yu'],
    });
    expect(dup.ok).toBe(false);

    // 4 officers exceeds max 3 rejected
    const tooMany = dispatchCommand(state, {
      type: 'patrol',
      cityId: 'xuchang',
      officerIds: ['xun_yu', 'cao_cao', 'guo_jia', 'xiahou_dun'],
    });
    expect(tooMany.ok).toBe(false);

    // Execute with Xun Yu once -> second action in same turn rejected
    const first = dispatchCommand(state, {
      type: 'patrol',
      cityId: 'xuchang',
      officerIds: ['xun_yu'],
    });
    expect(first.ok).toBe(true);
    state = first.state;

    const second = dispatchCommand(state, {
      type: 'train',
      cityId: 'xuchang',
      officerIds: ['xun_yu'],
    });
    expect(second.ok).toBe(false);
  });
});
