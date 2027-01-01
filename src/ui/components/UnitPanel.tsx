import {
  BRANCH_LABELS,
  CONFUSE_MORALE_COST,
  DEFENSE_STANCES,
  describeDefaultStance,
  FIRE_CAST_MORALE_COST,
  FIRE_TRAP_MORALE_COST,
  getAvailableTacticsForUnit,
  getTraitDefinition,
  getUnitDerivedStats,
  getUnitDisposition,
  getUnitOrderSummary,
  hexDistance,
  knowsUnitDisposition,
  STANCE_LABELS,
  STANCE_SUMMARIES,
  type AutoStepPreview,
  type GameCommand,
  type GameState,
  type UnitState,
} from '../../core';
import type { ActionMode } from '../store';
import { Portrait } from './Portrait';

interface UnitPanelProps {
  state: GameState;
  unit: UnitState;
  isOwnerTurn: boolean;
  actionMode: ActionMode;
  /** 명령 없이 진행할 때의 자동 이동 결과 (자동 대상 부대만) */
  autoStep?: AutoStepPreview;
  onSetActionMode: (mode: ActionMode) => void;
  onCommand: (cmd: GameCommand) => void;
}

export function UnitPanel({
  state,
  unit,
  isOwnerTurn,
  actionMode,
  autoStep,
  onSetActionMode,
  onCommand,
}: UnitPanelProps) {
  const faction = state.factions[unit.factionId]!;
  const derived = getUnitDerivedStats(state, unit);
  const commander = state.officers[unit.officerIds[0]!]!;
  const deputies = unit.officerIds.slice(1).map((id) => state.officers[id]).filter(Boolean);
  const tactics = getAvailableTacticsForUnit(unit);
  const orderSummary = getUnitOrderSummary(state, unit.factionId, unit.order);

  const disposition = getUnitDisposition(state, unit);
  const viewer = Object.values(state.factions).find((f) => f.isPlayer);
  const isOwn = unit.factionId === viewer?.id;
  const dispositionKnown = Boolean(viewer && knowsUnitDisposition(state, viewer.id, unit));

  const adjacentFriendlyCity = Object.values(state.cities).find(
    (c) => c.factionId === unit.factionId && hexDistance(c.coord, unit.coord) <= 1,
  );

  const canAct = isOwnerTurn && !unit.acted && unit.confusedTurns === 0;

  const hasMoved = Boolean(unit.moveOrigin);

  // 지금 [진행]을 누르면 이 부대가 어떻게 되는지 한 줄로 알려 준다.
  const autoHint = !isOwnerTurn
    ? '다른 세력의 부대입니다.'
    : unit.acted || hasMoved
      ? orderSummary?.valid
        ? '이번 턴은 직접 명령했습니다. 목표는 다음 턴부터 다시 따릅니다.'
        : '이번 턴은 직접 명령했습니다.'
      : unit.confusedTurns > 0
        ? '혼란이 풀릴 때까지 움직이지 못합니다.'
        : !orderSummary?.valid
          ? '목표가 없어 진행해도 제자리에 있습니다.'
          : `그냥 진행하면: ${autoStep?.reason ?? '제자리에 있으려 합니다'}.`;

  return (
    <>
      <div className="panel-section">
        <div style={{ display: 'flex', gap: 10, alignItems: 'center', marginBottom: 10 }}>
          <Portrait officer={commander} factionColor={faction.color} size={64} />
          <div style={{ flex: 1, minWidth: 0 }}>
            <div style={{ fontSize: 11, fontWeight: 700, color: faction.color }}>
              {faction.name} · {BRANCH_LABELS[unit.branch]} (적성 {derived.aptitude})
            </div>
            <h2 className="serif-title" style={{ margin: '2px 0', fontSize: 19 }}>
              {commander.name} 부대
            </h2>
            {deputies.length > 0 && (
              <div style={{ fontSize: 11, color: 'var(--ink-secondary)' }}>
                부장: {deputies.map((d) => d!.name).join(', ')}
              </div>
            )}
            <div style={{ fontSize: 11, marginTop: 2 }}>
              {unit.confusedTurns > 0 ? (
                <span style={{ color: 'var(--cinnabar)', fontWeight: 700 }}>
                  혼란 상태 ({unit.confusedTurns}턴)
                </span>
              ) : unit.acted ? (
                <span style={{ color: 'var(--ink-muted)' }}>이번 턴 명령 완료</span>
              ) : hasMoved ? (
                <span style={{ color: 'var(--jade)', fontWeight: 700 }}>
                  이동 완료 · 행동을 고르세요
                </span>
              ) : (
                <span style={{ color: 'var(--jade)', fontWeight: 700 }}>명령 대기 중</span>
              )}
            </div>
          </div>
        </div>

        <div className="stat-grid">
          <div className="stat-box">
            <span>병력</span>
            <strong>
              {unit.troops.toLocaleString()}/{unit.maxTroops.toLocaleString()}
            </strong>
          </div>
          <div className="stat-box">
            <span>기력</span>
            <strong>{unit.morale}/100</strong>
          </div>
          <div className="stat-box">
            <span>병량</span>
            <strong>{unit.food.toLocaleString()}</strong>
          </div>
          <div className="stat-box">
            <span>통솔 / 무력</span>
            <strong>
              {derived.stats.lead} / {derived.stats.might}
            </strong>
          </div>
          <div className="stat-box">
            <span>지력</span>
            <strong>{derived.stats.intel}</strong>
          </div>
          <div className="stat-box" data-testid="unit-move-stat">
            <span>잔여 이동력 / 사거리</span>
            <strong>
              {unit.remainingMove}/{derived.moveBudget} · {derived.attackRange}칸
            </strong>
          </div>
        </div>

        <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap', marginTop: 8 }}>
          <span
            className="trait-chip"
            data-testid="unit-disposition"
            title={dispositionKnown ? disposition.summary : '싸우거나 살펴보면 알 수 있습니다.'}
          >
            기질: {dispositionKnown ? `${disposition.name} (${disposition.hanja})` : '알 수 없음'}
          </span>
          {derived.traitIds.map((tid) => {
            const t = getTraitDefinition(tid);
            if (!t) return null;
            return (
              <span key={tid} className="trait-chip" title={t.summary}>
                {t.name} ({t.hanja})
              </span>
            );
          })}
        </div>
      </div>

      {/* 대응 태세: 정해 두면 적의 차례에 쓰인다. 행동을 쓰지 않는다. */}
      <div className="panel-section" data-testid="unit-stance-panel">
        <h3>
          <span>대응 태세</span>
          <span style={{ fontWeight: 400, fontSize: 11 }}>
            {isOwn ? '공격받을 때 · 행동을 쓰지 않음' : '예상'}
          </span>
        </h3>
        {isOwn && (
          <div className="btn-grid" style={{ marginBottom: 6 }}>
            {([null, ...DEFENSE_STANCES] as const).map((stance) => (
              <button
                key={stance ?? 'default'}
                type="button"
                className={`btn ${(unit.stance ?? null) === stance ? 'btn-active' : ''}`}
                style={{ padding: '4px 6px', fontSize: 11.5 }}
                disabled={!isOwnerTurn}
                aria-pressed={(unit.stance ?? null) === stance}
                onClick={() => onCommand({ type: 'set_unit_stance', unitId: unit.id, stance })}
              >
                {stance ? STANCE_LABELS[stance] : '기질대로'}
              </button>
            ))}
          </div>
        )}
        <div style={{ fontSize: 11.5, color: 'var(--ink-secondary)' }} data-testid="unit-stance-hint">
          {isOwn && unit.stance
            ? STANCE_SUMMARIES[unit.stance]
            : dispositionKnown
              ? `${disposition.name}: ${describeDefaultStance(disposition)}`
              : '적장의 기질을 모릅니다. 한 번 싸우면 알 수 있습니다.'}
          {isOwn && unit.yieldSpent && ' 이번 턴에는 이미 한 번 물러났습니다.'}
        </div>
      </div>

      {/* 목표: 직접 명령하지 않은 턴에만 쓰인다 */}
      <div className="panel-section" data-testid="unit-order-panel">
        <h3>
          <span>부대 목표</span>
          <span
            style={{
              fontWeight: 700,
              fontSize: 11,
              color: orderSummary?.valid ? 'var(--cinnabar)' : 'var(--ink-muted)',
            }}
          >
            {orderSummary?.valid ? orderSummary.label : '없음'}
          </span>
        </h3>
        <div
          style={{ fontSize: 11.5, color: 'var(--ink-secondary)', marginBottom: 8 }}
          data-testid="unit-auto-hint"
        >
          {autoHint}
        </div>
        {isOwnerTurn && (
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            <button
              type="button"
              className={`btn ${actionMode.kind === 'set_goal' ? 'btn-active' : ''}`}
              style={{ padding: '4px 9px', fontSize: 11.5 }}
              data-testid="set-goal-btn"
              onClick={() =>
                onSetActionMode(
                  actionMode.kind === 'set_goal' ? { kind: 'idle' } : { kind: 'set_goal' },
                )
              }
            >
              {orderSummary?.valid ? '지도에서 목표 변경' : '지도에서 목표 지정'}
            </button>
            {orderSummary?.valid && (
              <button
                type="button"
                className="btn"
                style={{ padding: '4px 9px', fontSize: 11.5 }}
                onClick={() => onCommand({ type: 'set_unit_order', unitId: unit.id, order: null })}
              >
                목표 해제
              </button>
            )}
          </div>
        )}
      </div>

      {isOwnerTurn && (
        <div className="panel-section">
          <h3>
            <span>직접 명령</span>
            <span style={{ fontWeight: 400, fontSize: 11 }}>이동 1번 → 행동 1번</span>
          </h3>
          <div className="btn-grid">
            <button
              type="button"
              className={`btn ${actionMode.kind === 'move' ? 'btn-active' : ''}`}
              disabled={!canAct || hasMoved || unit.remainingMove <= 0}
              onClick={() =>
                onSetActionMode(actionMode.kind === 'move' ? { kind: 'idle' } : { kind: 'move' })
              }
            >
              {hasMoved ? '이동 완료' : '이동'}
            </button>
            {canAct && hasMoved && (
              <button
                type="button"
                className="btn"
                data-testid="undo-move-btn"
                onClick={() => onCommand({ type: 'undo_move', unitId: unit.id })}
              >
                이동 취소
              </button>
            )}
            <button
              type="button"
              className={`btn ${actionMode.kind === 'attack' ? 'btn-active' : ''}`}
              disabled={!canAct}
              onClick={() =>
                onSetActionMode(
                  actionMode.kind === 'attack' ? { kind: 'idle' } : { kind: 'attack' },
                )
              }
            >
              일반 공격
            </button>

            {tactics.map((tactic) => (
              <button
                key={tactic.id}
                type="button"
                className={`btn ${
                  actionMode.kind === 'tactic' && actionMode.tacticId === tactic.id
                    ? 'btn-active'
                    : ''
                }`}
                disabled={!canAct || unit.morale < Math.round(tactic.moraleCost * 0.75)}
                title={tactic.summary}
                onClick={() =>
                  onSetActionMode(
                    actionMode.kind === 'tactic' && actionMode.tacticId === tactic.id
                      ? { kind: 'idle' }
                      : { kind: 'tactic', tacticId: tactic.id },
                  )
                }
              >
                {tactic.name} (기력 {tactic.moraleCost})
              </button>
            ))}

            <button
              type="button"
              className={`btn ${actionMode.kind === 'attack_city' ? 'btn-active' : ''}`}
              disabled={!canAct}
              onClick={() =>
                onSetActionMode(
                  actionMode.kind === 'attack_city' ? { kind: 'idle' } : { kind: 'attack_city' },
                )
              }
            >
              도시 공성
            </button>
            <button
              type="button"
              className={`btn ${actionMode.kind === 'cast_fire' ? 'btn-active' : ''}`}
              disabled={!canAct || unit.morale < FIRE_CAST_MORALE_COST}
              onClick={() =>
                onSetActionMode(
                  actionMode.kind === 'cast_fire' ? { kind: 'idle' } : { kind: 'cast_fire' },
                )
              }
            >
              화계 (기력 {FIRE_CAST_MORALE_COST})
            </button>
            <button
              type="button"
              className={`btn ${actionMode.kind === 'cast_confuse' ? 'btn-active' : ''}`}
              disabled={!canAct || unit.morale < Math.round(CONFUSE_MORALE_COST * 0.75)}
              onClick={() =>
                onSetActionMode(
                  actionMode.kind === 'cast_confuse' ? { kind: 'idle' } : { kind: 'cast_confuse' },
                )
              }
            >
              혼란 계략 (기력 {CONFUSE_MORALE_COST})
            </button>
            <button
              type="button"
              className={`btn ${
                actionMode.kind === 'place_trap' && actionMode.trapKind === 'orb'
                  ? 'btn-active'
                  : ''
              }`}
              disabled={!canAct || unit.morale < FIRE_TRAP_MORALE_COST}
              onClick={() =>
                onSetActionMode(
                  actionMode.kind === 'place_trap' && actionMode.trapKind === 'orb'
                    ? { kind: 'idle' }
                    : { kind: 'place_trap', trapKind: 'orb' },
                )
              }
            >
              화구 설치 ({FIRE_TRAP_MORALE_COST})
            </button>
            <button
              type="button"
              className={`btn ${
                actionMode.kind === 'place_trap' && actionMode.trapKind === 'inferno'
                  ? 'btn-active'
                  : ''
              }`}
              disabled={!canAct || unit.morale < FIRE_TRAP_MORALE_COST + 5}
              onClick={() =>
                onSetActionMode(
                  actionMode.kind === 'place_trap' && actionMode.trapKind === 'inferno'
                    ? { kind: 'idle' }
                    : { kind: 'place_trap', trapKind: 'inferno' },
                )
              }
            >
              업화구 설치 ({FIRE_TRAP_MORALE_COST + 5})
            </button>

            {adjacentFriendlyCity && canAct && (
              <button
                type="button"
                className="btn"
                onClick={() =>
                  onCommand({
                    type: 'return_to_city',
                    unitId: unit.id,
                    cityId: adjacentFriendlyCity.id,
                  })
                }
              >
                {adjacentFriendlyCity.name} 입성
              </button>
            )}

            <button
              type="button"
              className="btn"
              disabled={!canAct}
              onClick={() => onCommand({ type: 'wait_unit', unitId: unit.id })}
            >
              대기
            </button>
          </div>
        </div>
      )}
    </>
  );
}
