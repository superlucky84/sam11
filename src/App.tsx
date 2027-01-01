import { useState } from 'react';
import { getUnitDisposition } from './core';
import { InkMap3DCanvas } from './ui/canvas/InkMap3DCanvas';
import { InkMapCanvas } from './ui/canvas/InkMapCanvas';
import { BattleLog } from './ui/components/BattleLog';
import { CityPanel } from './ui/components/CityPanel';
import { DomesticModal, type DomesticModalKind } from './ui/components/DomesticModal';
import { MarchModal } from './ui/components/MarchModal';
import { NewGameModal } from './ui/components/NewGameModal';
import { PersonnelModal } from './ui/components/PersonnelModal';
import { TopBar } from './ui/components/TopBar';
import { TransportModal } from './ui/components/TransportModal';
import { UnitPanel } from './ui/components/UnitPanel';
import { useGameController } from './ui/store';

export function App() {
  const {
    state,
    scenario,
    activeFaction,
    activeFactionId,
    isPlayerTurn,
    aiRunning,
    selectedCityId,
    selectedUnitId,
    actionMode,
    setActionMode,
    reachableHexes,
    turnPlan,
    autoSteps,
    fastAi,
    setFastAi,
    toast,
    showToast,
    visualBatch,
    selectCity,
    selectUnit,
    mapFocus,
    focusOn,
    runCommand,
    startNewGame,
    saveGame,
    loadGame,
  } = useGameController();

  const [mapMode, setMapMode] = useState<'3d' | '2d'>('3d');
  const [domesticModalKind, setDomesticModalKind] = useState<DomesticModalKind | null>(null);
  const [showPersonnelModal, setShowPersonnelModal] = useState(false);
  const [showMarchModal, setShowMarchModal] = useState(false);
  const [showTransportModal, setShowTransportModal] = useState(false);
  const [showNewGameModal, setShowNewGameModal] = useState(false);

  const selectedCity = selectedCityId ? state.cities[selectedCityId] : undefined;
  const selectedUnit = selectedUnitId ? state.units[selectedUnitId] : undefined;

  const playerFaction = Object.values(state.factions).find((f) => f.isPlayer);
  const playerDefeated = Boolean(playerFaction?.eliminated);
  const winnerFaction = state.winnerFactionId ? state.factions[state.winnerFactionId] : undefined;

  return (
    <div className="app-shell">
      <TopBar
        state={state}
        activeFaction={activeFaction}
        isPlayerTurn={isPlayerTurn}
        aiRunning={aiRunning}
        fastAi={fastAi}
        turnPlan={turnPlan}
        onSelectNextUnit={() => {
          const waiting = turnPlan ? [...turnPlan.idle, ...turnPlan.auto] : [];
          if (waiting.length === 0) return;
          const at = selectedUnitId ? waiting.indexOf(selectedUnitId) : -1;
          const nextId = waiting[(at + 1) % waiting.length]!;
          selectUnit(nextId);
          focusOn(state.units[nextId]!.coord);
        }}
        onToggleFastAi={() => setFastAi((v) => !v)}
        onEndTurn={() => runCommand({ type: 'end_turn' })}
        onSave={saveGame}
        onLoad={loadGame}
        onOpenNewGame={() => setShowNewGameModal(true)}
      />

      <div className="workspace">
        {mapMode === '3d' ? (
          <InkMap3DCanvas
            state={state}
            selectedCityId={selectedCityId}
            selectedUnitId={selectedUnitId}
            actionMode={actionMode}
            reachableHexes={reachableHexes}
            autoSteps={autoSteps}
            isPlayerTurn={isPlayerTurn}
            visualBatch={visualBatch}
            focus={mapFocus}
            onSelectCity={selectCity}
            onSelectUnit={selectUnit}
            onCancelMode={() => setActionMode({ kind: 'idle' })}
            onCommand={runCommand}
            onSwitchTo2D={() => setMapMode('2d')}
            onFallbackTo2D={() => {
              setMapMode('2d');
              showToast('WebGL을 사용할 수 없어 2D 수묵화 지도로 전환했습니다.');
            }}
          />
        ) : (
          <InkMapCanvas
            state={state}
            selectedCityId={selectedCityId}
            selectedUnitId={selectedUnitId}
            actionMode={actionMode}
            reachableHexes={reachableHexes}
            autoSteps={autoSteps}
            isPlayerTurn={isPlayerTurn}
            visualBatch={visualBatch}
            focus={mapFocus}
            onSelectCity={selectCity}
            onSelectUnit={selectUnit}
            onCancelMode={() => setActionMode({ kind: 'idle' })}
            onCommand={runCommand}
            onSwitchTo3D={() => setMapMode('3d')}
          />
        )}

        <aside className="sidebar">
          <div className="sidebar-scroll">
            <div className="panel-section" style={{ padding: '8px 10px' }}>
              <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                {Object.values(state.cities)
                  .filter((c) => c.factionId === playerFaction?.id)
                  .map((c) => (
                    <button
                      key={c.id}
                      type="button"
                      className={`btn ${selectedCityId === c.id ? 'btn-active' : ''}`}
                      style={{ padding: '3px 8px', fontSize: 11 }}
                      onClick={() => {
                        selectCity(c.id);
                        focusOn(c.coord);
                      }}
                    >
                      {c.name}
                    </button>
                  ))}
                {Object.values(state.units)
                  .filter((u) => u.factionId === playerFaction?.id && u.troops > 0)
                  .map((u) => {
                    const leader = state.officers[u.officerIds[0]!];
                    return (
                      <button
                        key={u.id}
                        type="button"
                        className={`btn ${selectedUnitId === u.id ? 'btn-primary' : ''}`}
                        style={{ padding: '3px 8px', fontSize: 11 }}
                        onClick={() => {
                          selectUnit(u.id);
                          focusOn(u.coord);
                        }}
                      >
                        ⚔ {leader?.name ?? u.id}
                      </button>
                    );
                  })}
              </div>
            </div>

            {autoSteps.length > 0 && (
              <div className="panel-section" data-testid="auto-plan">
                <h3>
                  <span>[진행]하면</span>
                  <span style={{ fontWeight: 400, fontSize: 11 }}>직접 명령하지 않은 부대</span>
                </h3>
                {autoSteps.map((step) => {
                  const unit = state.units[step.unitId];
                  if (!unit) return null;
                  return (
                    <button
                      key={step.unitId}
                      type="button"
                      className="auto-plan-row"
                      onClick={() => {
                        selectUnit(unit.id);
                        focusOn(unit.coord);
                      }}
                    >
                      <strong>{state.officers[unit.officerIds[0]!]?.name}</strong>{' '}
                      <span className="auto-plan-disposition">{getUnitDisposition(state, unit).name}</span>{' '}
                      {step.reason}
                    </button>
                  );
                })}
              </div>
            )}

            {selectedUnit ? (
              <UnitPanel
                state={state}
                unit={selectedUnit}
                isOwnerTurn={isPlayerTurn && selectedUnit.factionId === activeFactionId}
                actionMode={actionMode}
                autoStep={autoSteps.find((a) => a.unitId === selectedUnit.id)}
                onSetActionMode={setActionMode}
                onCommand={runCommand}
              />
            ) : selectedCity ? (
              <CityPanel
                state={state}
                city={selectedCity}
                isOwnerTurn={isPlayerTurn && selectedCity.factionId === activeFactionId}
                onOpenDomestic={(kind) => setDomesticModalKind(kind)}
                onOpenPersonnel={() => setShowPersonnelModal(true)}
                onOpenMarch={() => setShowMarchModal(true)}
                onOpenTransport={() => setShowTransportModal(true)}
              />
            ) : (
              <div className="panel-section">
                <p style={{ margin: 0, fontSize: 13, color: 'var(--ink-secondary)' }}>
                  지도에서 도시나 부대를 클릭해 내정·출진·전술 명령을 내려보세요.
                </p>
              </div>
            )}
          </div>

          <BattleLog logs={state.logs} />
        </aside>
      </div>

      {toast && (
        <div className="toast-banner" role="status" data-testid="toast-banner">
          {toast}
        </div>
      )}

      {domesticModalKind && selectedCity && (
        <DomesticModal
          state={state}
          city={selectedCity}
          kind={domesticModalKind}
          onClose={() => setDomesticModalKind(null)}
          onConfirm={runCommand}
        />
      )}

      {showPersonnelModal && selectedCity && (
        <PersonnelModal
          state={state}
          city={selectedCity}
          onClose={() => setShowPersonnelModal(false)}
          onConfirm={runCommand}
        />
      )}

      {showMarchModal && selectedCity && (
        <MarchModal
          state={state}
          city={selectedCity}
          onClose={() => setShowMarchModal(false)}
          onConfirm={runCommand}
        />
      )}

      {showTransportModal && selectedCity && (
        <TransportModal
          state={state}
          fromCity={selectedCity}
          onClose={() => setShowTransportModal(false)}
          onConfirm={runCommand}
        />
      )}

      {showNewGameModal && (
        <NewGameModal
          scenario={scenario}
          onClose={() => setShowNewGameModal(false)}
          onStart={(factionId) => startNewGame(factionId)}
        />
      )}

      {(winnerFaction || playerDefeated) && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 420, textAlign: 'center' }}>
            <h2 className="serif-title" style={{ fontSize: 24 }}>
              {winnerFaction?.isPlayer
                ? '중원 통일 달성!'
                : playerDefeated
                  ? '세력 멸망…'
                  : `${winnerFaction?.name} 중원 통일`}
            </h2>
            <p style={{ fontSize: 14, color: 'var(--ink-secondary)', marginBottom: 18 }}>
              {state.year}년 {state.month}월 ({state.turn}턴)에 중원 패권의 향방이 결정되었습니다.
            </p>
            <button
              type="button"
              className="btn btn-primary"
              onClick={() => setShowNewGameModal(true)}
            >
              새 게임 시작
            </button>
          </div>
        </div>
      )}
    </div>
  );
}
