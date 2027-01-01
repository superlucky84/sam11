import { describe, expect, it } from 'vitest';
import {
  createInitialGameState,
  deserializeGameState,
  dispatchCommand,
  hexDistance,
  hexNeighbors,
  serializeGameState,
} from '../../src/core';
import { loadZhongyuanScenario } from '../../src/data';

function freshState(seed = 202703) {
  return createInitialGameState(loadZhongyuanScenario(), {
    seed,
    playerFactionId: 'wei',
  });
}

describe('v0.3 core — unit mission orders & obstacle auto-combat', () => {
  it('marches immediately toward target city on dispatch and keeps advancing on end_turn', () => {
    const s0 = freshState();
    const xuchang = s0.cities.xuchang!;
    const shouchun = s0.cities.shouchun!;
    const startDist = hexDistance(xuchang.coord, shouchun.coord);

    const march = dispatchCommand(s0, {
      type: 'march_unit',
      cityId: 'xuchang',
      officerIds: ['cao_cao'],
      branch: 'cavalry',
      troops: 3500,
      order: { kind: 'attack_city', targetCityId: 'shouchun' },
    });
    expect(march.ok).toBe(true);
    const unit = Object.values(march.state.units)[0]!;
    expect(unit.order).toEqual({ kind: 'attack_city', targetCityId: 'shouchun' });
    // Immediately moved closer to Shouchun on dispatch and emitted move visual
    expect(hexDistance(unit.coord, shouchun.coord)).toBeLessThan(startDist - 1);
    expect(march.visuals.some((v) => v.kind === 'move' && v.unitId === unit.id)).toBe(true);

    // Simulate next player turn start with refreshed movement/acted flags, then end_turn auto-runs order
    const nextTurnState = structuredClone(march.state);
    const uNext = nextTurnState.units[unit.id]!;
    const coordBefore = { ...uNext.coord };
    uNext.acted = false;
    uNext.remainingMove = 24;

    const endTurn = dispatchCommand(nextTurnState, { type: 'end_turn' });
    expect(endTurn.ok).toBe(true);
    const uAfter = endTurn.state.units[unit.id];
    expect(uAfter).toBeDefined();
    expect(hexDistance(uAfter!.coord, shouchun.coord)).toBeLessThan(
      hexDistance(coordBefore, shouchun.coord),
    );
    expect(endTurn.visuals.some((v) => v.kind === 'move' && v.unitId === unit.id)).toBe(true);
  });

  it('treats an intercepting enemy unit along an attack_city route as an obstacle and auto-engages', () => {
    const s0 = freshState(202709);
    // Deploy a manual player cavalry unit near Xuchang first
    const march = dispatchCommand(s0, {
      type: 'march_unit',
      cityId: 'xuchang',
      officerIds: ['xiahou_dun'],
      branch: 'cavalry',
      troops: 3500,
    });
    expect(march.ok).toBe(true);
    const playerUnit = Object.values(march.state.units)[0]!;

    // Place a Yuan Shu enemy obstacle unit 2 hexes away directly toward Shouchun (far target)
    const s = structuredClone(march.state);
    const shouchunCoord = s.cities.shouchun!.coord;
    const step1 = hexNeighbors(playerUnit.coord)
      .filter((c) => {
        const t = s.map.tiles[`${c.q},${c.r}`];
        return t && t.terrain !== 'river' && t.terrain !== 'mountain';
      })
      .sort((a, b) => hexDistance(a, shouchunCoord) - hexDistance(b, shouchunCoord))[0]!;
    const obstacleCoord = hexNeighbors(step1)
      .filter((c) => {
        const t = s.map.tiles[`${c.q},${c.r}`];
        return (
          t &&
          t.terrain !== 'river' &&
          t.terrain !== 'mountain' &&
          hexDistance(c, playerUnit.coord) === 2
        );
      })
      .sort((a, b) => hexDistance(a, shouchunCoord) - hexDistance(b, shouchunCoord))[0]!;

    s.units.obstacle_enemy = {
      id: 'obstacle_enemy',
      factionId: 'yuan',
      homeCityId: 'shouchun',
      coord: obstacleCoord,
      branch: 'sword',
      officerIds: ['ji_ling'],
      troops: 2500,
      maxTroops: 2500,
      morale: 75,
      food: 2000,
      remainingMove: 18,
      acted: false,
      confusedTurns: 0,
      order: null,
    };

    // Assign attack_city order toward Shouchun, then execute the order
    const setOrder = dispatchCommand(s, {
      type: 'set_unit_order',
      unitId: playerUnit.id,
      order: { kind: 'attack_city', targetCityId: 'shouchun' },
    });
    expect(setOrder.ok).toBe(true);

    const exec = dispatchCommand(setOrder.state, {
      type: 'execute_unit_order',
      unitId: playerUnit.id,
    });
    expect(exec.ok).toBe(true);

    // Must have automatically engaged the obstacle unit!
    const obstacleAfter = exec.state.units.obstacle_enemy;
    expect(!obstacleAfter || obstacleAfter.troops < 2500).toBe(true);
    expect(exec.visuals.some((v) => v.kind === 'attack' && v.attackerId === playerUnit.id)).toBe(
      true,
    );
    expect(exec.events.some((e) => e.message.includes('장애물로 판단해 자동 교전'))).toBe(true);
    // Primary city order remains intact so the unit continues marching next turn!
    expect(exec.state.units[playerUnit.id]?.order).toEqual({
      kind: 'attack_city',
      targetCityId: 'shouchun',
    });
  });

  it('tracks and eliminates a target enemy unit on destroy_unit and clears order upon completion', () => {
    const s0 = freshState(202715);
    const march = dispatchCommand(s0, {
      type: 'march_unit',
      cityId: 'xuchang',
      officerIds: ['cao_cao', 'xiahou_dun'],
      branch: 'cavalry',
      troops: 3500,
    });
    expect(march.ok).toBe(true);
    const playerUnit = Object.values(march.state.units)[0]!;

    const s = structuredClone(march.state);
    const targetCoord = hexNeighbors(playerUnit.coord).find((c) => {
      const t = s.map.tiles[`${c.q},${c.r}`];
      return t && t.terrain !== 'river' && t.terrain !== 'mountain';
    })!;

    s.units.weak_enemy = {
      id: 'weak_enemy',
      factionId: 'lu',
      homeCityId: 'puyang',
      coord: targetCoord,
      branch: 'sword',
      officerIds: ['chen_gong'],
      troops: 300,
      maxTroops: 2000,
      morale: 40,
      food: 1000,
      remainingMove: 18,
      acted: false,
      confusedTurns: 0,
      order: null,
    };

    const setOrder = dispatchCommand(s, {
      type: 'set_unit_order',
      unitId: playerUnit.id,
      order: { kind: 'destroy_unit', targetUnitId: 'weak_enemy' },
    });
    expect(setOrder.ok).toBe(true);

    const exec = dispatchCommand(setOrder.state, {
      type: 'execute_unit_order',
      unitId: playerUnit.id,
    });
    expect(exec.ok).toBe(true);
    expect(exec.state.units.weak_enemy).toBeUndefined();
    expect(exec.state.units[playerUnit.id]?.order).toBeNull();
  });

  it('rejects invalid friendly orders and migrates legacy saves lacking unit.order', () => {
    const s0 = freshState();
    const march = dispatchCommand(s0, {
      type: 'march_unit',
      cityId: 'xuchang',
      officerIds: ['cao_cao'],
      branch: 'cavalry',
      troops: 3000,
      order: { kind: 'attack_city', targetCityId: 'chenliu' }, // Friendly city
    });
    expect(march.ok).toBe(false);

    const validMarch = dispatchCommand(s0, {
      type: 'march_unit',
      cityId: 'xuchang',
      officerIds: ['cao_cao'],
      branch: 'cavalry',
      troops: 3000,
    });
    const raw = JSON.parse(serializeGameState(validMarch.state));
    const uid = Object.keys(raw.units)[0]!;
    delete raw.units[uid].order;

    const restored = deserializeGameState(JSON.stringify(raw));
    expect(restored.ok).toBe(true);
    if (restored.ok) {
      expect(restored.state.units[uid]!.order).toBeNull();
    }
  });
});
