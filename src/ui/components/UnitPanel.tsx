import { useMemo, useState } from 'react';
import {
  BRANCH_LABELS,
  CONFUSE_MORALE_COST,
  FIRE_CAST_MORALE_COST,
  FIRE_TRAP_MORALE_COST,
  getAvailableTacticsForUnit,
  getTraitDefinition,
  getUnitDerivedStats,
  getUnitOrderSummary,
  hexDistance,
  type GameCommand,
  type GameState,
  type UnitOrder,
  type UnitState,
} from '../../core';
import type { ActionMode } from '../store';
import { Portrait } from './Portrait';

interface UnitPanelProps {
  state: GameState;
  unit: UnitState;
  isOwnerTurn: boolean;
  actionMode: ActionMode;
  onSetActionMode: (mode: ActionMode) => void;
  onCommand: (cmd: GameCommand) => void;
}

export function UnitPanel({
  state,
  unit,
  isOwnerTurn,
  actionMode,
  onSetActionMode,
  onCommand,
}: UnitPanelProps) {
  const faction = state.factions[unit.factionId]!;
  const derived = getUnitDerivedStats(state, unit);
  const commander = state.officers[unit.officerIds[0]!]!;
  const deputies = unit.officerIds.slice(1).map((id) => state.officers[id]).filter(Boolean);
  const tactics = getAvailableTacticsForUnit(unit);
  const orderSummary = getUnitOrderSummary(state, unit.factionId, unit.order);

  const [editingOrder, setEditingOrder] = useState(false);

  const enemyCities = useMemo(
    () =>
      Object.values(state.cities)
        .filter((c) => c.factionId !== unit.factionId)
        .sort((a, b) => hexDistance(unit.coord, a.coord) - hexDistance(unit.coord, b.coord)),
    [state.cities, unit.factionId, unit.coord],
  );

  const enemyUnits = useMemo(
    () =>
      Object.values(state.units)
        .filter((u) => u.troops > 0 && u.factionId !== unit.factionId)
        .sort((a, b) => hexDistance(unit.coord, a.coord) - hexDistance(unit.coord, b.coord)),
    [state.units, unit.factionId, unit.coord],
  );

  const adjacentFriendlyCity = Object.values(state.cities).find(
    (c) => c.factionId === unit.factionId && hexDistance(c.coord, unit.coord) <= 1,
  );

  const canAct = isOwnerTurn && !unit.acted && unit.confusedTurns === 0;

  const applyOrder = (order: UnitOrder | null) => {
    onCommand({ type: 'set_unit_order', unitId: unit.id, order });
    setEditingOrder(false);
  };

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
                <span style={{ color: 'var(--ink-muted)' }}>이번 턴 행동 완료</span>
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

      {/* Mission / Order Management Panel */}
      <div className="panel-section" data-testid="unit-order-panel">
        <h3>
          <span>부대 목표 (자동 행군 · 교전)</span>
          <span
            style={{
              fontWeight: 700,
              fontSize: 11,
              color: orderSummary?.valid ? 'var(--cinnabar)' : 'var(--ink-muted)',
            }}
          >
            {orderSummary?.valid ? orderSummary.label : '수동 지휘'}
          </span>
        </h3>
        <div style={{ fontSize: 11, color: 'var(--ink-secondary)', marginBottom: 8 }}>
          {orderSummary?.valid
            ? '턴 종료 시 자동 진군하며, 경로에서 조우한 적 부대는 장애물로 판단해 자동 교전합니다.'
            : '목표를 지정하면 매 턴 자동으로 진군하며 만나는 적과 자동 전투를 벌입니다.'}
        </div>
        {isOwnerTurn && (
          <>
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
              <button
                type="button"
                className={`btn ${editingOrder ? 'btn-active' : ''}`}
                style={{ padding: '4px 9px', fontSize: 11.5 }}
                onClick={() => setEditingOrder((v) => !v)}
              >
                {editingOrder ? '선택 닫기' : orderSummary?.valid ? '목표 변경' : '목표 설정'}
              </button>
              {orderSummary?.valid && (
                <>
                  <button
                    type="button"
                    className="btn btn-primary"
                    style={{ padding: '4px 9px', fontSize: 11.5 }}
                    disabled={!canAct}
                    data-testid="execute-order-btn"
                    onClick={() => onCommand({ type: 'execute_unit_order', unitId: unit.id })}
                  >
                    즉시 임무 수행
                  </button>
                  <button
                    type="button"
                    className="btn"
                    style={{ padding: '4px 9px', fontSize: 11.5 }}
                    onClick={() => applyOrder(null)}
                  >
                    목표 해제
                  </button>
                </>
              )}
            </div>

            {editingOrder && (
              <div
                style={{
                  marginTop: 8,
                  padding: 8,
                  borderRadius: 5,
                  background: '#f7efdc',
                  border: '1px solid #cbb58d',
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 6,
                }}
              >
                <div style={{ fontSize: 11, fontWeight: 700, color: 'var(--ink-primary)' }}>
                  거점 공략 (타국 도시 선택)
                </div>
                <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                  {enemyCities.map((c) => {
                    const cf = state.factions[c.factionId]!;
                    const active =
                      unit.order?.kind === 'attack_city' && unit.order.targetCityId === c.id;
                    return (
                      <button
                        key={c.id}
                        type="button"
                        className={`btn ${active ? 'btn-active' : ''}`}
                        style={{ padding: '3px 7px', fontSize: 11 }}
                        onClick={() => applyOrder({ kind: 'attack_city', targetCityId: c.id })}
                      >
                        <span style={{ color: cf.color }}>●</span> {c.name} (
                        {hexDistance(unit.coord, c.coord)}칸)
                      </button>
                    );
                  })}
                </div>

                <div style={{ fontSize: 11, fontWeight: 700, color: 'var(--ink-primary)', marginTop: 2 }}>
                  부대 섬멸 (타국 야전 부대 선택)
                </div>
                {enemyUnits.length === 0 ? (
                  <div style={{ fontSize: 11, color: 'var(--ink-muted)' }}>
                    출진 중인 적 부대가 없습니다.
                  </div>
                ) : (
                  <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                    {enemyUnits.map((eu) => {
                      const ef = state.factions[eu.factionId]!;
                      const eLeader = state.officers[eu.officerIds[0]!]?.name ?? eu.id;
                      const active =
                        unit.order?.kind === 'destroy_unit' && unit.order.targetUnitId === eu.id;
                      return (
                        <button
                          key={eu.id}
                          type="button"
                          className={`btn ${active ? 'btn-active' : ''}`}
                          style={{ padding: '3px 7px', fontSize: 11 }}
                          onClick={() => applyOrder({ kind: 'destroy_unit', targetUnitId: eu.id })}
                        >
                          <span style={{ color: ef.color }}>●</span> {eLeader} (
                          {eu.troops.toLocaleString()} · {hexDistance(unit.coord, eu.coord)}칸)
                        </button>
                      );
                    })}
                  </div>
                )}
              </div>
            )}
          </>
        )}
      </div>

      {isOwnerTurn && (
        <div className="panel-section">
          <h3>
            <span>전술 명령</span>
            <span style={{ fontWeight: 400, fontSize: 11 }}>대상 헥스 클릭</span>
          </h3>
          <div className="btn-grid">
            <button
              type="button"
              className={`btn ${actionMode.kind === 'move' ? 'btn-active' : ''}`}
              disabled={!canAct || unit.remainingMove <= 0}
              onClick={() =>
                onSetActionMode(actionMode.kind === 'move' ? { kind: 'idle' } : { kind: 'move' })
              }
            >
              이동 ({unit.remainingMove} 남음)
            </button>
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

            {adjacentFriendlyCity && (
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
