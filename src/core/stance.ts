import { getUnitDisposition, knowsUnitDisposition } from './disposition';
import type { DefenseStance, DispositionDefinition, GameState, UnitState } from './types';

export const DEFENSE_STANCES: readonly DefenseStance[] = ['counter', 'hold', 'yield'];

export const STANCE_LABELS: Record<DefenseStance, string> = {
  counter: '맞받아치기',
  hold: '굳게 지키기',
  yield: '흘려 물러나기',
};

export const STANCE_SUMMARIES: Record<DefenseStance, string> = {
  counter: '반격이 강합니다. 전법에 맞으면 더 크게 다칩니다.',
  hold: '피해가 줄고 밀려나지 않습니다. 반격이 약하고 불과 혼란에 약합니다.',
  yield: '한 칸 물러나 피해를 크게 줄입니다. 반격하지 못하고 기병 전법과 포위에 약합니다.',
};

/** 태세의 배율. 반격 배율은 같은 조건의 일반 공격에 대한 비율이다. */
export const STANCE_RULES = {
  counter: { counterMultiplier: 0.8, tacticDamageTaken: 1.15 },
  hold: { counterMultiplier: 0.3, damageTaken: 0.65, confuseBonus: 0.15 },
  yield: { damageTaken: 0.5, chasedDamageTaken: 1.15 },
} as const;

export type StanceEffect =
  | 'none'
  | 'counter'
  | 'counter_pierced'
  | 'hold'
  | 'hold_burned'
  | 'yield'
  | 'yield_chased'
  | 'yield_blocked';

export const STANCE_EFFECT_LABELS: Record<StanceEffect, string> = {
  none: '혼란에 빠져 대응하지 못함',
  counter: '강하게 반격함',
  counter_pierced: '맞받다가 전법에 크게 다침',
  hold: '버텨서 피해를 줄임',
  hold_burned: '불은 막지 못함',
  yield: '한 칸 물러나 피해를 줄임',
  yield_chased: '기병에게 따라잡힘',
  yield_blocked: '물러나지 못함',
};

export interface StanceOutcome {
  effect: StanceEffect;
  damageTaken: number;
  counterMultiplier: number;
  immovable: boolean;
}

export function resolveStanceOutcome(
  stance: DefenseStance | null,
  attack: { isTactic: boolean; isCavalryTactic: boolean; isFire: boolean; canYield: boolean },
): StanceOutcome {
  const outcome = (
    effect: StanceEffect,
    damageTaken: number,
    counterMultiplier: number,
    immovable = false,
  ): StanceOutcome => ({ effect, damageTaken, counterMultiplier, immovable });

  switch (stance) {
    case null:
      return outcome('none', 1, 0);
    case 'counter':
      return attack.isTactic
        ? outcome(
            'counter_pierced',
            STANCE_RULES.counter.tacticDamageTaken,
            STANCE_RULES.counter.counterMultiplier,
          )
        : outcome('counter', 1, STANCE_RULES.counter.counterMultiplier);
    case 'hold':
      return attack.isFire
        ? outcome('hold_burned', 1, STANCE_RULES.hold.counterMultiplier, true)
        : outcome(
            'hold',
            STANCE_RULES.hold.damageTaken,
            STANCE_RULES.hold.counterMultiplier,
            true,
          );
    case 'yield':
      if (attack.isCavalryTactic) {
        return outcome('yield_chased', STANCE_RULES.yield.chasedDamageTaken, 0);
      }
      return attack.canYield
        ? outcome('yield', STANCE_RULES.yield.damageTaken, 0)
        : outcome('yield_blocked', 1, 0);
  }
}

function dispositionStance(
  disposition: DispositionDefinition,
  attacker: UnitState,
  defender: UnitState,
): DefenseStance {
  return defender.troops < attacker.troops
    ? disposition.stance.outnumbered
    : disposition.stance.even;
}

/** 실제로 취하는 태세. 판정에만 쓰고, 화면과 AI는 stanceCandidates를 쓴다. 혼란이면 null. */
export function getActualStance(
  state: GameState,
  attacker: UnitState,
  defender: UnitState,
): DefenseStance | null {
  if (defender.confusedTurns > 0) return null;
  return (
    defender.stance ?? dispositionStance(getUnitDisposition(state, defender), attacker, defender)
  );
}

/**
 * 공격하는 쪽이 아는 정보로 예상한 태세. 기질을 알면 하나, 모르면 세 가지 모두다.
 * 적이 태세를 따로 정했는지는 알 수 없으므로 정한 태세(`defender.stance`)는 쓰지 않는다.
 */
export function stanceCandidates(
  state: GameState,
  attacker: UnitState,
  defender: UnitState,
): Array<DefenseStance | null> {
  if (defender.confusedTurns > 0) return [null];
  if (!knowsUnitDisposition(state, attacker.factionId, defender)) return [...DEFENSE_STANCES];
  return [dispositionStance(getUnitDisposition(state, defender), attacker, defender)];
}

/** 태세를 정하지 않은 부대가 어떻게 대응하는지 한 줄로 설명한다. */
export function describeDefaultStance(disposition: DispositionDefinition): string {
  const { even, outnumbered } = disposition.stance;
  return even === outnumbered
    ? STANCE_LABELS[even]
    : `${STANCE_LABELS[even]}, 병력이 밀리면 ${STANCE_LABELS[outnumbered]}`;
}
