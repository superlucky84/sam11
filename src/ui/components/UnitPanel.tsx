import {
  BRANCH_LABELS,
  CONFUSE_MORALE_COST,
  FIRE_CAST_MORALE_COST,
  FIRE_TRAP_MORALE_COST,
  getAvailableTacticsForUnit,
  getTraitDefinition,
  getUnitDerivedStats,
  hexDistance,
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

  const adjacentFriendlyCity = Object.values(state.cities).find(
    (c) => c.factionId === unit.factionId && hexDistance(c.coord, unit.coord) <= 1,
  );

  const canAct = isOwnerTurn && !unit.acted && unit.confusedTurns === 0;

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
