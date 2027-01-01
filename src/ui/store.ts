import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import {
  createInitialGameState,
  deserializeGameState,
  dispatchCommand,
  getActiveFactionId,
  getTurnPlan,
  getUnitReachableHexes,
  previewAutoSteps,
  runAiFactionTurn,
  serializeGameState,
  type CommandVisualEvent,
  type GameCommand,
  type GameState,
  type HexCoord,
  type TacticId,
} from '../core';
import { loadZhongyuanScenario } from '../data';

export const SAVE_STORAGE_KEY = 'sam11_mvp_save_v1';

export type ActionMode =
  | { kind: 'idle' }
  | { kind: 'move' }
  | { kind: 'attack' }
  | { kind: 'tactic'; tacticId: TacticId }
  | { kind: 'attack_city' }
  | { kind: 'cast_fire' }
  | { kind: 'cast_confuse' }
  | { kind: 'place_trap'; trapKind: 'orb' | 'inferno' }
  | { kind: 'set_goal' };

/** 지도 시점을 옮겨 달라는 요청. 같은 칸을 다시 골라도 반응하도록 id를 둔다. */
export interface MapFocus {
  id: number;
  coord: HexCoord;
}

export interface VisualBatch {
  id: number;
  events: CommandVisualEvent[];
}

const SCENARIO = loadZhongyuanScenario();

export function useGameController() {
  const [state, setState] = useState<GameState>(() =>
    createInitialGameState(SCENARIO, { seed: 1960101, playerFactionId: 'wei' }),
  );
  // 명령은 항상 최신 상태에 적용한다 (연속 클릭에도 결과와 화면 상태가 어긋나지 않도록).
  const stateRef = useRef(state);
  useLayoutEffect(() => {
    stateRef.current = state;
  }, [state]);
  const [selectedCityId, setSelectedCityId] = useState<string | null>('xuchang');
  const [selectedUnitId, setSelectedUnitId] = useState<string | null>(null);
  const [actionMode, setActionMode] = useState<ActionMode>({ kind: 'idle' });
  const [fastAi, setFastAi] = useState<boolean>(true);
  const [aiRunning, setAiRunning] = useState<boolean>(false);
  const [toast, setToast] = useState<string | null>(null);
  const [visualBatch, setVisualBatch] = useState<VisualBatch | null>(null);
  const [mapFocus, setMapFocus] = useState<MapFocus | null>(null);

  const showToast = useCallback((message: string) => {
    setToast(message);
  }, []);

  useEffect(() => {
    if (!toast) return;
    const timer = window.setTimeout(() => setToast(null), 2600);
    return () => window.clearTimeout(timer);
  }, [toast]);

  const activeFactionId = getActiveFactionId(state);
  const activeFaction = state.factions[activeFactionId]!;
  const isPlayerTurn = activeFaction.isPlayer && state.winnerFactionId === null;

  const reachableHexes = useMemo(() => {
    if (!selectedUnitId || !isPlayerTurn) return new Map();
    const unit = state.units[selectedUnitId];
    if (
      !unit ||
      unit.factionId !== activeFactionId ||
      unit.acted ||
      unit.confusedTurns > 0 ||
      unit.remainingMove <= 0
    ) {
      return new Map();
    }
    if (actionMode.kind !== 'idle' && actionMode.kind !== 'move') {
      return new Map();
    }
    return getUnitReachableHexes(state, selectedUnitId);
  }, [state, selectedUnitId, isPlayerTurn, activeFactionId, actionMode.kind]);

  const turnPlan = useMemo(
    () => (isPlayerTurn ? getTurnPlan(state, activeFactionId) : null),
    [state, isPlayerTurn, activeFactionId],
  );
  const autoSteps = useMemo(
    () => (isPlayerTurn ? previewAutoSteps(state, activeFactionId) : []),
    [state, isPlayerTurn, activeFactionId],
  );

  const runCommand = useCallback(
    (command: GameCommand): boolean => {
      const prev = stateRef.current;
      const res = dispatchCommand(prev, command);
      if (!res.ok) {
        showToast(res.error ?? '명령을 실행할 수 없습니다.');
        return false;
      }
      stateRef.current = res.state;
      setState(res.state);
      if (command.type === 'march_unit') {
        const created = Object.keys(res.state.units).find((id) => !(id in prev.units));
        if (created) {
          setSelectedUnitId(created);
          setSelectedCityId(null);
        }
      }
      if (res.visuals.length > 0) {
        setVisualBatch((batch) => ({ id: (batch?.id ?? 0) + 1, events: res.visuals }));
      }
      setActionMode({ kind: 'idle' });
      return true;
    },
    [showToast],
  );

  // Automatic AI turn progression when active faction is not the player
  useEffect(() => {
    if (state.winnerFactionId !== null) {
      setAiRunning(false);
      return;
    }
    const currentId = getActiveFactionId(state);
    const current = state.factions[currentId];
    if (!current || current.isPlayer) {
      setAiRunning(false);
      return;
    }

    setAiRunning(true);
    const delayMs = fastAi ? 40 : 240;
    const timer = window.setTimeout(() => {
      setState((prev) => {
        if (prev.winnerFactionId !== null) return prev;
        const fid = getActiveFactionId(prev);
        if (prev.factions[fid]?.isPlayer) return prev;
        return runAiFactionTurn(prev).state;
      });
    }, delayMs);

    return () => window.clearTimeout(timer);
  }, [state, fastAi]);

  const selectCity = useCallback((cityId: string | null) => {
    setSelectedCityId(cityId);
    if (cityId) {
      setSelectedUnitId(null);
      setActionMode({ kind: 'idle' });
    }
  }, []);

  const selectUnit = useCallback((unitId: string | null) => {
    setSelectedUnitId(unitId);
    if (unitId) {
      setSelectedCityId(null);
      setActionMode({ kind: 'idle' });
    }
  }, []);

  const focusOn = useCallback((coord: HexCoord) => {
    setMapFocus((prev) => ({ id: (prev?.id ?? 0) + 1, coord }));
  }, []);

  const startNewGame = useCallback(
    (playerFactionId: string, seed?: number) => {
      const next = createInitialGameState(SCENARIO, {
        seed: seed ?? Math.floor(Math.random() * 900000 + 100000),
        playerFactionId,
      });
      const firstCity = Object.values(next.cities).find((c) => c.factionId === playerFactionId);
      setState(next);
      setSelectedCityId(firstCity?.id ?? null);
      setSelectedUnitId(null);
      setActionMode({ kind: 'idle' });
      setVisualBatch(null);
      showToast(`${next.factions[playerFactionId]?.name ?? ''} 세력으로 새 게임을 시작했습니다.`);
    },
    [showToast],
  );

  const saveGame = useCallback(() => {
    try {
      const json = serializeGameState(state);
      window.localStorage.setItem(SAVE_STORAGE_KEY, json);
      showToast(`현재 진행(${state.year}년 ${state.month}월)을 저장했습니다.`);
    } catch {
      showToast('저장에 실패했습니다.');
    }
  }, [state, showToast]);

  const loadGame = useCallback(() => {
    const raw = window.localStorage.getItem(SAVE_STORAGE_KEY);
    if (!raw) {
      showToast('저장된 게임이 없습니다.');
      return;
    }
    const parsed = deserializeGameState(raw);
    if (!parsed.ok) {
      showToast(parsed.error);
      return;
    }
    setState(parsed.state);
    const playerFaction = Object.values(parsed.state.factions).find((f) => f.isPlayer);
    const firstCity = Object.values(parsed.state.cities).find(
      (c) => c.factionId === playerFaction?.id,
    );
    setSelectedCityId(firstCity?.id ?? null);
    setSelectedUnitId(null);
    setActionMode({ kind: 'idle' });
    setVisualBatch(null);
    showToast(`저장된 게임(${parsed.state.year}년 ${parsed.state.month}월)을 불러왔습니다.`);
  }, [showToast]);

  const hasSavedGame =
    typeof window !== 'undefined' && Boolean(window.localStorage.getItem(SAVE_STORAGE_KEY));

  return {
    state,
    scenario: SCENARIO,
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
    hasSavedGame,
  };
}
