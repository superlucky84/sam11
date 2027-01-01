import { WIND_LABELS, type FactionState, type GameState, type TurnPlan } from '../../core';

const DECADE_LABELS: Record<1 | 2 | 3, string> = {
  1: '상순',
  2: '중순',
  3: '하순',
};

const WIND_ARROWS: Record<number, string> = {
  0: '→',
  1: '↗',
  2: '↖',
  3: '←',
  4: '↙',
  5: '↘',
};

interface TopBarProps {
  state: GameState;
  activeFaction: FactionState;
  isPlayerTurn: boolean;
  aiRunning: boolean;
  fastAi: boolean;
  turnPlan: TurnPlan | null;
  onSelectNextUnit: () => void;
  onToggleFastAi: () => void;
  onEndTurn: () => void;
  onSave: () => void;
  onLoad: () => void;
  onOpenNewGame: () => void;
}

export function TopBar({
  state,
  activeFaction,
  isPlayerTurn,
  aiRunning,
  fastAi,
  turnPlan,
  onSelectNextUnit,
  onToggleFastAi,
  onEndTurn,
  onSave,
  onLoad,
  onOpenNewGame,
}: TopBarProps) {
  const playerFaction = Object.values(state.factions).find((f) => f.isPlayer) ?? activeFaction;
  const waitingCount = turnPlan ? turnPlan.auto.length + turnPlan.idle.length : 0;
  const hasUnits = Boolean(
    turnPlan && waitingCount + turnPlan.commanded.length + turnPlan.disabled.length > 0,
  );
  const apPercent = Math.round((playerFaction.ap / playerFaction.maxAp) * 100);

  return (
    <header className="top-bar">
      <div className="top-bar-group">
        <div className="brand-badge serif-title">
          <span className="seal-mark">中原</span>
          <span>중원 수묵 전장</span>
        </div>

        <div className="pill" data-testid="calendar-pill">
          <strong>
            {state.year}년 {state.month}월 {DECADE_LABELS[state.decade]}
          </strong>
          <span style={{ opacity: 0.7 }}>· {state.turn}턴</span>
        </div>

        <div className="pill" style={{ borderColor: activeFaction.accentColor }}>
          <span
            style={{
              width: 10,
              height: 10,
              borderRadius: '50%',
              background: activeFaction.color,
              border: '1px solid #fff',
            }}
          />
          <strong>{activeFaction.name}</strong>
          <span style={{ opacity: 0.75 }}>{aiRunning ? 'AI 진행 중…' : '행동 차례'}</span>
        </div>

        <div className="pill" data-testid="ap-pill">
          <span>AP</span>
          <div className="ap-bar-wrap">
            <div className="ap-track">
              <div className="ap-fill" style={{ width: `${apPercent}%` }} />
            </div>
            <strong>
              {playerFaction.ap}/{playerFaction.maxAp}
            </strong>
          </div>
        </div>

        <div className="pill" title="화계 확산 풍향">
          <span>풍향</span>
          <strong>
            {WIND_LABELS[state.wind]} {WIND_ARROWS[state.wind]}
          </strong>
        </div>
      </div>

      <div className="top-bar-group">
        <button
          type="button"
          className={`btn btn-dark ${fastAi ? 'btn-active' : ''}`}
          onClick={onToggleFastAi}
          title="AI 턴 진행 속도 전환"
        >
          쾌속 AI: {fastAi ? 'ON' : 'OFF'}
        </button>
        <button type="button" className="btn btn-dark" onClick={onSave} disabled={aiRunning}>
          저장
        </button>
        <button type="button" className="btn btn-dark" onClick={onLoad} disabled={aiRunning}>
          불러오기
        </button>
        <button type="button" className="btn btn-dark" onClick={onOpenNewGame}>
          새 게임
        </button>
        {turnPlan && hasUnits && (
          <button
            type="button"
            className="btn btn-dark"
            onClick={onSelectNextUnit}
            disabled={waitingCount === 0}
            title="누르면 아직 명령하지 않은 부대를 차례로 고릅니다"
            data-testid="turn-plan-btn"
          >
            명령함 {turnPlan.commanded.length} · 자동 {turnPlan.auto.length} · 제자리{' '}
            {turnPlan.idle.length + turnPlan.disabled.length}
          </button>
        )}
        <button
          type="button"
          className="btn btn-primary"
          title="명령하지 않은 부대는 목표대로 움직이고 다음 순으로 넘어갑니다"
          onClick={onEndTurn}
          disabled={!isPlayerTurn || aiRunning}
          data-testid="end-turn-btn"
        >
          진행 ▸
        </button>
      </div>
    </header>
  );
}
