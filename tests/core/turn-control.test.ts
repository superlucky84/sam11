import { describe, expect, it } from 'vitest';
import {
  createInitialGameState,
  dispatchCommand,
  executeUnitOrder,
  getTurnPlan,
  getUnitReachableHexes,
  hexDistance,
  hexKey,
  hexNeighbors,
  previewAutoSteps,
  resolveOrderForHex,
  type CommandResult,
  type GameCommand,
  type GameState,
  type HexCoord,
  type UnitOrder,
  type UnitState,
} from '../../src/core';
import { loadZhongyuanScenario } from '../../src/data';

const TO_SHOUCHUN: UnitOrder = { kind: 'attack_city', targetCityId: 'shouchun' };

function freshState(seed = 202801): GameState {
  return createInitialGameState(loadZhongyuanScenario(), { seed, playerFactionId: 'wei' });
}

function run(state: GameState, command: GameCommand): CommandResult {
  const res = dispatchCommand(state, command);
  expect(res.error).toBeUndefined();
  expect(res.ok).toBe(true);
  return res;
}

function sortie(
  state: GameState,
  officerId: string,
  order: UnitOrder | null,
): { state: GameState; unit: UnitState; result: CommandResult } {
  const known = new Set(Object.keys(state.units));
  const result = run(state, {
    type: 'march_unit',
    cityId: 'xuchang',
    officerIds: [officerId],
    branch: 'cavalry',
    troops: 1000,
    order,
  });
  const unit = Object.values(result.state.units).find((u) => !known.has(u.id))!;
  return { state: result.state, unit, result };
}

/** 목표와 반대 방향으로 가는 칸을 골라, 자동 이동과 직접 이동의 결과가 섞이지 않게 한다. */
function farthestHexFrom(state: GameState, unitId: string, target: HexCoord): HexCoord {
  const here = state.units[unitId]!.coord;
  return [...getUnitReachableHexes(state, unitId).values()]
    .filter((h) => h.canEndHere && hexKey(h.coord) !== hexKey(here))
    .sort((a, b) => hexDistance(b.coord, target) - hexDistance(a.coord, target))[0]!.coord;
}

describe('턴 조작 — 직접 명령 우선, 명령이 없으면 목표로 자동 진행', () => {
  it('목표를 정하고 출진해도 그 자리에 서서 직접 명령을 기다린다', () => {
    const s0 = freshState();
    const { state, unit, result } = sortie(s0, 'cao_cao', TO_SHOUCHUN);
    expect(hexDistance(unit.coord, state.cities.xuchang!.coord)).toBeLessThanOrEqual(1);
    expect(result.visuals.some((v) => v.kind === 'move')).toBe(false);
    expect(unit.acted).toBe(false);
    expect(getUnitReachableHexes(state, unit.id).size).toBeGreaterThan(1);
  });

  it('명령 없이 진행하면 목표로 다가가고, 미리보기가 실제 결과와 같다', () => {
    const { state, unit } = sortie(freshState(), 'cao_cao', TO_SHOUCHUN);
    const target = state.cities.shouchun!.coord;
    const snapshot = JSON.stringify(state);
    const preview = previewAutoSteps(state, 'wei');
    expect(JSON.stringify(state)).toBe(snapshot);
    expect(preview).toHaveLength(1);
    expect(preview[0]).toMatchObject({ unitId: unit.id, moves: true, fights: false });

    const after = run(state, { type: 'end_turn' }).state.units[unit.id]!;
    expect(after.coord).toEqual(preview[0]!.coord);
    expect(hexDistance(after.coord, target)).toBeLessThan(hexDistance(unit.coord, target));
    expect(after.order).toEqual(TO_SHOUCHUN);
  });

  it('직접 옮긴 부대는 진행해도 다시 움직이지 않고 목표는 다음 턴까지 유지된다', () => {
    const { state, unit } = sortie(freshState(), 'cao_cao', TO_SHOUCHUN);
    const dest = farthestHexFrom(state, unit.id, state.cities.shouchun!.coord);
    const moved = run(state, { type: 'move_unit', unitId: unit.id, destination: dest }).state;
    expect(getTurnPlan(moved, 'wei')).toMatchObject({ commanded: [unit.id], auto: [] });
    expect(previewAutoSteps(moved, 'wei')).toEqual([]);

    const ended = run(moved, { type: 'end_turn' });
    expect(ended.state.units[unit.id]!.coord).toEqual(dest);
    expect(ended.state.units[unit.id]!.order).toEqual(TO_SHOUCHUN);
    expect(ended.visuals.some((v) => v.kind === 'move')).toBe(false);

    // 다른 세력이 차례를 넘겨 다시 내 차례가 되면 새로 움직일 수 있다.
    let s = ended.state;
    while (s.factionOrder[s.activeFactionIndex] !== 'wei') s = run(s, { type: 'end_turn' }).state;
    expect(getTurnPlan(s, 'wei').auto).toEqual([unit.id]);
    expect(run(s, { type: 'end_turn' }).state.units[unit.id]!.coord).not.toEqual(dest);
  });

  it('대기시킨 부대도 직접 명령을 받은 것으로 본다', () => {
    const { state, unit } = sortie(freshState(), 'cao_cao', TO_SHOUCHUN);
    const waited = run(state, { type: 'wait_unit', unitId: unit.id }).state;
    expect(run(waited, { type: 'end_turn' }).state.units[unit.id]!.coord).toEqual(unit.coord);
  });

  it('한 턴에 이동은 한 번이며, 행동 전에는 취소하고 다시 고를 수 있다', () => {
    const { state, unit } = sortie(freshState(), 'cao_cao', null);
    const dest = farthestHexFrom(state, unit.id, state.cities.shouchun!.coord);
    const moved = run(state, { type: 'move_unit', unitId: unit.id, destination: dest }).state;
    const next = hexNeighbors(dest).find((c) => state.map.tiles[hexKey(c)]?.terrain === 'plain')!;
    expect(
      dispatchCommand(moved, { type: 'move_unit', unitId: unit.id, destination: next }).ok,
    ).toBe(false);

    const undone = run(moved, { type: 'undo_move', unitId: unit.id }).state;
    expect(undone.units[unit.id]).toEqual(unit);
    expect(dispatchCommand(undone, { type: 'undo_move', unitId: unit.id }).ok).toBe(false);

    const waited = run(moved, { type: 'wait_unit', unitId: unit.id }).state;
    expect(dispatchCommand(waited, { type: 'undo_move', unitId: unit.id }).ok).toBe(false);
  });

  it('원래 자리에 다른 부대가 들어섰으면 이동을 취소할 수 없다', () => {
    const { state, unit } = sortie(freshState(), 'cao_cao', null);
    const dest = farthestHexFrom(state, unit.id, state.cities.shouchun!.coord);
    const moved = run(state, { type: 'move_unit', unitId: unit.id, destination: dest }).state;
    moved.units.blocker = { ...structuredClone(unit), id: 'blocker', officerIds: ['xiahou_dun'] };
    expect(dispatchCommand(moved, { type: 'undo_move', unitId: unit.id }).ok).toBe(false);
  });

  it('같은 목표로 가는 부대끼리 서로 막지 않고 함께 나아간다', () => {
    const a = sortie(freshState(), 'cao_cao', TO_SHOUCHUN);
    const b = sortie(a.state, 'xiahou_dun', TO_SHOUCHUN);
    const c = sortie(b.state, 'dian_wei', TO_SHOUCHUN);
    const target = c.state.cities.shouchun!.coord;
    const after = run(c.state, { type: 'end_turn' }).state;
    for (const { unit } of [a, b, c]) {
      expect(hexDistance(after.units[unit.id]!.coord, target)).toBeLessThan(
        hexDistance(unit.coord, target) - 2,
      );
    }
  });

  it('직접 명령·자동·제자리·혼란 부대를 나눠 센다', () => {
    let s = freshState();
    const a = sortie(s, 'cao_cao', TO_SHOUCHUN);
    const b = sortie(a.state, 'xiahou_dun', null);
    const c = sortie(b.state, 'dian_wei', TO_SHOUCHUN);
    const d = sortie(c.state, 'xu_chu', TO_SHOUCHUN);
    s = run(d.state, { type: 'wait_unit', unitId: c.unit.id }).state;
    s.units[d.unit.id]!.confusedTurns = 2;
    expect(getTurnPlan(s, 'wei')).toEqual({
      commanded: [c.unit.id],
      auto: [a.unit.id],
      idle: [b.unit.id],
      disabled: [d.unit.id],
    });
  });
});

describe('부대 목표 — 지도에서 누른 칸으로 정하기', () => {
  it('누른 칸에 따라 공략·입성·섬멸·이동 목표가 된다', () => {
    const { state, unit } = sortie(freshState(), 'cao_cao', null);
    const foe: UnitState = {
      ...structuredClone(unit),
      id: 'foe',
      factionId: 'yuan',
      officerIds: ['ji_ling'],
      coord: { q: 4, r: 12 },
    };
    state.units.foe = foe;
    expect(resolveOrderForHex(state, 'wei', state.cities.shouchun!.coord)).toEqual(TO_SHOUCHUN);
    expect(resolveOrderForHex(state, 'wei', state.cities.chenliu!.coord)).toEqual({
      kind: 'enter_city',
      targetCityId: 'chenliu',
    });
    expect(resolveOrderForHex(state, 'wei', foe.coord)).toEqual({
      kind: 'destroy_unit',
      targetUnitId: 'foe',
    });
    expect(resolveOrderForHex(state, 'wei', { q: 5, r: 12 })).toEqual({
      kind: 'move_to',
      coord: { q: 5, r: 12 },
    });
  });

  it('강과 산은 이동 목표로 받지 않는다', () => {
    const { state, unit } = sortie(freshState(), 'cao_cao', null);
    for (const terrain of ['river', 'mountain']) {
      const tile = Object.values(state.map.tiles).find((t) => t.terrain === terrain)!;
      const order: UnitOrder = { kind: 'move_to', coord: tile.coord };
      expect(dispatchCommand(state, { type: 'set_unit_order', unitId: unit.id, order }).ok).toBe(
        false,
      );
    }
  });

  it('이동 목표는 도착하면 풀리고, 입성 목표는 병력을 거점에 넣는다', () => {
    const { state, unit } = sortie(freshState(), 'cao_cao', null);
    const dest = farthestHexFrom(state, unit.id, state.cities.shouchun!.coord);
    const going = run(state, {
      type: 'set_unit_order',
      unitId: unit.id,
      order: { kind: 'move_to', coord: dest },
    }).state;
    const arrived = run(going, { type: 'end_turn' }).state.units[unit.id]!;
    expect(arrived.coord).toEqual(dest);
    expect(arrived.order).toBeNull();

    let s = run(state, {
      type: 'set_unit_order',
      unitId: unit.id,
      order: { kind: 'enter_city', targetCityId: 'chenliu' },
    }).state;
    const troops = s.cities.chenliu!.troops;
    for (let turn = 0; turn < 40 && s.units[unit.id]; turn += 1) s = run(s, { type: 'end_turn' }).state;
    expect(s.units[unit.id]).toBeUndefined();
    expect(s.cities.chenliu!.troops).toBe(troops + 1000);
    expect(s.officers.cao_cao!.cityId).toBe('chenliu');
  });

  it('어느 도시에서 어느 도시로 가든 강과 산을 돌아 목표에 닿는다', () => {
    const base = freshState();
    const cities = Object.values(base.cities);
    for (const from of cities) {
      for (const to of cities) {
        if (from.id === to.id) continue;
        const s = freshState();
        for (const c of Object.values(s.cities)) c.factionId = c.id === to.id ? 'yuan' : 'wei';
        const { unit } = sortie(freshState(), 'dian_wei', null);
        const start = hexNeighbors(from.coord).find((c) =>
          ['plain', 'plot', 'road'].includes(s.map.tiles[hexKey(c)]?.terrain ?? ''),
        )!;
        const mover: UnitState = {
          ...structuredClone(unit),
          coord: start,
          order: { kind: 'attack_city', targetCityId: to.id },
        };
        s.units = { [mover.id]: mover };
        let turns = 0;
        while (hexDistance(mover.coord, to.coord) > 1 && turns < 15) {
          mover.acted = false;
          mover.remainingMove = 24;
          executeUnitOrder(s, mover.id, () => undefined, []);
          turns += 1;
        }
        expect(hexDistance(mover.coord, to.coord), `${from.name} → ${to.name}`).toBe(1);
      }
    }
  });
});
