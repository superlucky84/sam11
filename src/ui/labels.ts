import { TACTIC_CATALOG } from '../core';
import type { ActionMode } from './store';

/** 지도 위에 띄우는 현재 조작 안내. 기본 상태에서는 안내하지 않는다. */
export function actionModeLabel(mode: ActionMode): string | null {
  switch (mode.kind) {
    case 'idle':
      return null;
    case 'move':
      return '이동할 칸을 누르세요 (붉은 칸은 적 옆이라 멈춤)';
    case 'attack':
      return '공격할 적 부대를 누르세요';
    case 'tactic':
      return `[${TACTIC_CATALOG[mode.tacticId].name}] 대상 적 부대를 누르세요`;
    case 'attack_city':
      return '공격할 적 도시를 누르세요';
    case 'cast_fire':
      return '불을 지를 칸을 누르세요';
    case 'cast_confuse':
      return '혼란을 걸 적 부대를 누르세요';
    case 'place_trap':
      return `${mode.trapKind === 'inferno' ? '업화구' : '화구'}를 설치할 옆 칸을 누르세요`;
    case 'set_goal':
      return '목표를 누르세요: 적 도시·적 부대·아군 도시·빈 칸';
  }
}
