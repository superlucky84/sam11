import { describe, expect, it } from 'vitest';
import {
  createInitialGameState,
  deserializeGameState,
  dispatchCommand,
  estimateUnitAttack,
  getActualStance,
  hexDistance,
  hexKey,
  judgeByDisposition,
  offsetToAxial,
  previewAutoSteps,
  previewConfuse,
  previewUnitAttack,
  previewUnitAttackAsKnown,
  serializeGameState,
  stanceCandidates,
  type CommandResult,
  type DefenseStance,
  type GameCommand,
  type GameState,
  type HexCoord,
  type UnitOrder,
  type UnitState,
} from '../../src/core';
import { DISPOSITIONS, loadZhongyuanScenario, OFFICERS } from '../../src/data';

// 둘레가 모두 평지인 곳에서 시험해 지형이 결과에 섞이지 않게 한다.
const CENTER = offsetToAxial(10, 12);
const at = (dq: number, dr: number): HexCoord => ({ q: CENTER.q + dq, r: CENTER.r + dr });
const TO_SHOUCHUN: UnitOrder = { kind: 'attack_city', targetCityId: 'shouchun' };

function field(): GameState {
  const state = createInitialGameState(loadZhongyuanScenario(), {
    seed: 424242,
    playerFactionId: 'wei',
  });
  const tiles = { ...state.map.tiles };
  for (let dq = -7; dq <= 7; dq += 1) {
    for (let dr = -7; dr <= 7; dr += 1) {
      const key = hexKey(at(dq, dr));
      if (tiles[key] && !tiles[key].cityId) tiles[key] = { coord: at(dq, dr), terrain: 'plain' };
    }
  }
  return { ...state, map: { ...state.map, tiles } };
}

function put(
  state: GameState,
  id: string,
  factionId: string,
  officerId: string,
  coord: HexCoord,
  extra: Partial<UnitState> = {},
): UnitState {
  const unit: UnitState = {
    id,
    factionId,
    homeCityId: 'xuchang',
    coord,
    branch: 'spear',
    officerIds: [officerId],
    troops: 4000,
    maxTroops: 4000,
    morale: 80,
    food: 3000,
    remainingMove: 16,
    acted: false,
    confusedTurns: 0,
    order: null,
    ...extra,
  };
  state.units[id] = unit;
  return unit;
}

function run(state: GameState, command: GameCommand): CommandResult {
  const res = dispatchCommand(state, command);
  expect(res.error).toBeUndefined();
  return res;
}

function duel(stance: DefenseStance | null, extra: Partial<UnitState> = {}): GameState {
  const state = field();
  put(state, 'me', 'wei', 'yue_jin', at(0, 0), extra);
  put(state, 'foe', 'lu', 'gao_shun', at(1, 0), { stance });
  return state;
}

describe('대응 태세', () => {
  it('모든 장수가 정의된 기질을 가지고 다섯 기질이 모두 쓰인다', () => {
    const ids = new Set(DISPOSITIONS.map((d) => d.id));
    expect(ids.size).toBe(5);
    expect(OFFICERS.every((o) => ids.has(o.disposition))).toBe(true);
    expect(new Set(OFFICERS.map((o) => o.disposition)).size).toBe(5);
  });

  it('태세마다 피해와 반격이 다르다', () => {
    const counter = previewUnitAttack(duel('counter'), 'me', 'foe');
    const hold = previewUnitAttack(duel('hold'), 'me', 'foe');
    const yielded = previewUnitAttack(duel('yield'), 'me', 'foe');
    expect(counter.expectedDamage).toBeGreaterThan(hold.expectedDamage);
    expect(hold.expectedDamage).toBeGreaterThan(yielded.expectedDamage);
    expect(counter.counterDamage).toBeGreaterThan(hold.counterDamage);
    expect(hold.counterDamage).toBeGreaterThan(0);
    expect(yielded.counterDamage).toBe(0);
  });

  it('맞받아치기는 전법에, 굳게 지키기는 불과 혼란에, 흘려 물러나기는 기병 전법에 약하다', () => {
    const damage = (stance: DefenseStance, branch: UnitState['branch'], tactic: 'push_lance' | 'fire_arrow' | 'heavy_charge'): number =>
      previewUnitAttack(duel(stance, { branch }), 'me', 'foe', tactic).expectedDamage;
    expect(damage('counter', 'spear', 'push_lance')).toBeGreaterThan(damage('yield', 'spear', 'push_lance'));
    expect(
      damage('counter', 'spear', 'push_lance') /
        previewUnitAttack(duel('counter'), 'me', 'foe').expectedDamage,
    ).toBeGreaterThan(1.3);
    // 불은 굳게 지켜도 줄지 않는다: 지키기와 물러날 곳이 막힌 경우의 피해가 같다.
    const cornered = duel('yield', { branch: 'bow' });
    cornered.units.foe!.yieldSpent = true;
    expect(damage('hold', 'bow', 'fire_arrow')).toBe(
      previewUnitAttack(cornered, 'me', 'foe', 'fire_arrow').expectedDamage,
    );
    expect(damage('yield', 'cavalry', 'heavy_charge')).toBeGreaterThan(
      damage('hold', 'cavalry', 'heavy_charge'),
    );
    expect(previewConfuse(duel('hold'), 'me', 'foe').successChance).toBeGreaterThan(
      previewConfuse(duel('counter'), 'me', 'foe').successChance,
    );
  });

  it('굳게 지키면 밀려나지 않는다', () => {
    expect(previewUnitAttack(duel('counter'), 'me', 'foe', 'push_lance').forcedMoveTo).not.toBeNull();
    expect(previewUnitAttack(duel('hold'), 'me', 'foe', 'push_lance').forcedMoveTo).toBeNull();
  });

  it('흘려 물러난 부대는 미리보기의 칸으로 한 칸 물러나고, 한 턴에 한 번만 된다', () => {
    const state = duel('yield');
    put(state, 'me2', 'wei', 'li_dian', at(1, -1));
    const preview = previewUnitAttack(state, 'me', 'foe');
    expect(preview.yieldTo).not.toBeNull();
    const after = run(state, { type: 'attack_unit', attackerId: 'me', defenderId: 'foe' }).state;
    const foe = after.units.foe!;
    expect(foe.coord).toEqual(preview.yieldTo);
    expect(hexDistance(foe.coord, after.units.me!.coord)).toBe(2);
    expect(after.units.me!.troops).toBe(4000);

    after.units.me2!.coord = { q: foe.coord.q + 1, r: foe.coord.r };
    const second = previewUnitAttack(after, 'me2', 'foe');
    expect(second.stanceEffect).toBe('yield_blocked');
    expect(second.yieldTo).toBeNull();
    expect(second.expectedDamage).toBeGreaterThan(preview.expectedDamage);
  });

  it('물러날 칸이 모두 막히면 흘려 물러나지 못한다', () => {
    const state = duel('yield');
    for (const [i, c] of [at(2, 0), at(2, -1), at(1, 1)].entries()) {
      put(state, `wall${i}`, 'wei', 'li_dian', c);
    }
    expect(previewUnitAttack(state, 'me', 'foe').stanceEffect).toBe('yield_blocked');
  });

  it('혼란에 빠진 부대는 태세를 취하지 못하고 반격하지 않는다', () => {
    const state = duel('hold');
    state.units.foe!.confusedTurns = 1;
    const preview = previewUnitAttack(state, 'me', 'foe');
    expect(preview.stance).toBeNull();
    expect(preview.counterDamage).toBe(0);
  });

  it('정하지 않은 부대는 주장의 기질과 병력 차이에 따라 대응한다', () => {
    const state = duel(null);
    const me = state.units.me!;
    const foe = state.units.foe!;
    const stanceOf = (officerId: string, troops: number): DefenseStance | null => {
      foe.officerIds = [officerId];
      foe.troops = troops;
      return getActualStance(state, me, foe);
    };
    expect(stanceOf('lu_bu', 1000)).toBe('counter');
    expect(stanceOf('gao_shun', 1000)).toBe('hold');
    expect(stanceOf('chen_gong', 9000)).toBe('yield');
    expect(stanceOf('wei_xu', 4000)).toBe('hold');
    expect(stanceOf('wei_xu', 3999)).toBe('yield');
    expect(stanceOf('cao_xing', 4000)).toBe('counter');
    expect(stanceOf('cao_xing', 3999)).toBe('hold');
  });

  it('태세를 정하는 것은 직접 명령이 아니며 상대 차례에도 남는다', () => {
    const state = duel(null);
    state.units.me!.order = TO_SHOUCHUN;
    const set = run(state, { type: 'set_unit_stance', unitId: 'me', stance: 'yield' }).state;
    expect(set.units.me!.stance).toBe('yield');
    expect(set.units.me!.acted).toBe(false);
    expect(previewAutoSteps(set, 'wei')).toHaveLength(1);
    expect(dispatchCommand(state, { type: 'set_unit_stance', unitId: 'foe', stance: 'hold' }).ok).toBe(
      false,
    );
  });
});

describe('적장의 기질을 읽고 속이기', () => {
  it('기질을 모르면 세 결과를, 싸운 뒤에는 예상 하나를 보여 준다', () => {
    const state = duel(null);
    expect(previewUnitAttackAsKnown(state, 'me', 'foe').map((p) => p.stance)).toEqual([
      'counter',
      'hold',
      'yield',
    ]);
    const after = run(state, { type: 'attack_unit', attackerId: 'me', defenderId: 'foe' }).state;
    expect(after.knownDispositions.wei).toEqual(['gao_shun']);
    expect(after.knownDispositions.lu).toEqual(['yue_jin']);
    expect(previewUnitAttackAsKnown(after, 'me', 'foe').map((p) => p.stance)).toEqual(['hold']);
  });

  it('따로 정한 태세는 상대의 예상에 드러나지 않는다', () => {
    const plain = duel(null);
    plain.knownDispositions = { lu: ['yue_jin'] };
    const disguised = structuredClone(plain);
    disguised.units.me!.stance = 'yield';
    const seen = (s: GameState): unknown => [
      stanceCandidates(s, s.units.foe!, s.units.me!),
      estimateUnitAttack(s, 'foe', 'me'),
    ];
    expect(seen(disguised)).toEqual(seen(plain));
    expect(previewUnitAttack(disguised, 'foe', 'me').stanceEffect).toBe('yield');
  });
});

describe('기질에 따라 오르내리는 기력', () => {
  it('가까운 아군이 무너지면 맹진은 오르고 견수는 그대로이며 신중은 떨어진다', () => {
    const state = field();
    put(state, 'foe', 'lu', 'lu_bu', at(0, 0));
    put(state, 'doomed', 'wei', 'guo_jia', at(1, 0), { troops: 50 });
    put(state, 'bold', 'wei', 'xu_chu', at(2, 0), { morale: 50 });
    put(state, 'steady', 'wei', 'cao_ren', at(1, 1), { morale: 50 });
    put(state, 'careful', 'wei', 'li_dian', at(2, -1), { morale: 50 });
    put(state, 'far', 'wei', 'xiahou_dun', at(6, 0), { morale: 50 });
    state.units.foe!.morale = 50;
    state.activeFactionIndex = state.factionOrder.indexOf('lu');
    const after = run(state, { type: 'attack_unit', attackerId: 'foe', defenderId: 'doomed' }).state;
    expect(after.units.doomed).toBeUndefined();
    expect(after.units.bold!.morale).toBe(60);
    expect(after.units.steady!.morale).toBe(50);
    expect(after.units.careful!.morale).toBe(38);
    expect(after.units.far!.morale).toBe(50);
    expect(after.units.foe!.morale).toBe(65);
  });

  it('같은 공격을 버텨도 견수는 신중보다 기력이 덜 꺾인다', () => {
    const moraleAfterHit = (officerId: string): number => {
      const state = duel('hold');
      state.units.foe!.officerIds = [officerId];
      return run(state, { type: 'attack_unit', attackerId: 'me', defenderId: 'foe' }).state.units.foe!
        .morale;
    };
    expect(moraleAfterHit('gao_shun')).toBeGreaterThan(moraleAfterHit('wei_xu'));
  });
});

describe('맡긴 부대는 기질대로 움직인다', () => {
  const scene = (officerId: string, enemyTroops: number, enemyAt = at(3, 0)): GameState => {
    const state = field();
    put(state, 'me', 'wei', officerId, at(0, 0), { order: TO_SHOUCHUN });
    put(state, 'foe', 'yuan', 'zhang_xun', enemyAt, { troops: enemyTroops });
    return state;
  };
  const judge = (state: GameState): string => judgeByDisposition(state, state.units.me!).kind;

  it('같은 상황에서 기질마다 다르게 판단한다', () => {
    expect(judge(scene('xu_chu', 2000))).toBe('chase');
    expect(judge(scene('xu_chu', 6000))).toBe('advance');
    expect(judge(scene('li_dian', 2000))).toBe('advance');
    expect(judge(scene('li_dian', 6000))).toBe('retreat');
    expect(judge(scene('cao_cao', 2000))).toBe('watch');
    expect(judge(scene('cao_ren', 6000, at(1, 0)))).toBe('stand');
    expect(judge(scene('guo_jia', 2000))).toBe('advance');
  });

  it('의심은 한 번 살핀 적 앞에서는 다시 멈추지 않는다', () => {
    const state = scene('cao_cao', 2000);
    const after = run(state, { type: 'execute_unit_order', unitId: 'me' }).state;
    expect(after.units.me!.coord).toEqual(state.units.me!.coord);
    expect(after.knownDispositions.wei).toEqual(['zhang_xun']);
    expect(judge(after)).toBe('advance');
  });

  it('신중은 적에게서 멀어지고, 가까운 아군이 충분하면 물러나지 않는다', () => {
    const state = scene('li_dian', 6000);
    const after = run(state, { type: 'execute_unit_order', unitId: 'me' }).state;
    expect(hexDistance(after.units.me!.coord, after.units.foe!.coord)).toBeGreaterThan(3);
    put(state, 'friend', 'wei', 'cao_ren', at(-1, 0));
    expect(judge(state)).toBe('advance');
  });

  it('진행 전 안내의 이유와 행동이 실제 진행 결과와 같다', () => {
    for (const officerId of ['xu_chu', 'cao_ren', 'li_dian', 'cao_cao', 'guo_jia']) {
      for (const troops of [2000, 6000]) {
        const state = scene(officerId, troops);
        const snapshot = serializeGameState(state);
        const [step] = previewAutoSteps(state, 'wei');
        expect(serializeGameState(state)).toBe(snapshot);
        expect(step!.reason.length).toBeGreaterThan(0);
        const res = run(state, { type: 'execute_unit_order', unitId: 'me' });
        const move = res.visuals.find((v) => v.kind === 'move');
        expect(Boolean(move)).toBe(step!.moves);
        if (move) expect(move.path.at(-1)).toEqual(step!.coord);
      }
    }
  });

  it('직접 명령은 기질과 상관없이 그대로 따른다', () => {
    const state = scene('li_dian', 6000, at(1, 0));
    const after = run(state, { type: 'attack_unit', attackerId: 'me', defenderId: 'foe' }).state;
    expect(after.units.me!.coord).toEqual(state.units.me!.coord);
    expect(after.units.foe!.troops).toBeLessThan(6000);
  });

  it('돌아가는 부대는 기질과 상관없이 길을 간다', () => {
    const state = scene('cao_cao', 2000);
    state.units.me!.order = { kind: 'enter_city', targetCityId: 'xuchang' };
    expect(judge(state)).toBe('advance');
  });
});

describe('저장 파일', () => {
  it('기질이 없던 저장 파일을 불러오면 장수 데이터로 채운다', () => {
    const raw = JSON.parse(serializeGameState(duel(null)));
    delete raw.knownDispositions;
    for (const officer of Object.values(raw.officers) as Array<Record<string, unknown>>) {
      delete officer.disposition;
    }
    const loaded = deserializeGameState(JSON.stringify(raw));
    expect(loaded.ok).toBe(true);
    if (!loaded.ok) return;
    expect(loaded.state.knownDispositions).toEqual({});
    expect(loaded.state.officers.lu_bu!.disposition).toBe('bold');
  });
});
