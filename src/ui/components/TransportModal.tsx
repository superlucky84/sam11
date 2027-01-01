import { useState } from 'react';
import type { CityState, GameCommand, GameState } from '../../core';

interface TransportModalProps {
  state: GameState;
  fromCity: CityState;
  onClose: () => void;
  onConfirm: (cmd: GameCommand) => void;
}

export function TransportModal({ state, fromCity, onClose, onConfirm }: TransportModalProps) {
  const friendlyTargets = Object.values(state.cities).filter(
    (c) => c.factionId === fromCity.factionId && c.id !== fromCity.id,
  );
  const [toCityId, setToCityId] = useState<string>(friendlyTargets[0]?.id ?? '');
  const [gold, setGold] = useState<number>(Math.min(1000, Math.floor(fromCity.gold / 2)));
  const [food, setFood] = useState<number>(Math.min(3000, Math.floor(fromCity.food / 3)));
  const [troops, setTroops] = useState<number>(Math.min(2000, Math.floor(fromCity.troops / 3)));

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal-card" style={{ maxWidth: 440 }} onClick={(e) => e.stopPropagation()}>
        <h2 className="serif-title">{fromCity.name} 물자 수송</h2>

        <div style={{ display: 'flex', flexDirection: 'column', gap: 10, marginBottom: 14 }}>
          <label style={{ fontSize: 12, fontWeight: 700 }}>
            목적지 도시
            <select
              value={toCityId}
              onChange={(e) => setToCityId(e.target.value)}
              style={{ width: '100%', marginTop: 4, padding: '6px 8px', fontSize: 13 }}
            >
              {friendlyTargets.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name} ({c.hanja}) — 병력 {c.troops.toLocaleString()}
                </option>
              ))}
            </select>
          </label>

          <label style={{ fontSize: 12 }}>
            금: <strong>{gold.toLocaleString()}</strong> / {fromCity.gold.toLocaleString()}
            <input
              type="range"
              min={0}
              max={fromCity.gold}
              step={100}
              value={gold}
              onChange={(e) => setGold(Number(e.target.value))}
              style={{ width: '100%' }}
            />
          </label>

          <label style={{ fontSize: 12 }}>
            병량: <strong>{food.toLocaleString()}</strong> / {fromCity.food.toLocaleString()}
            <input
              type="range"
              min={0}
              max={fromCity.food}
              step={500}
              value={food}
              onChange={(e) => setFood(Number(e.target.value))}
              style={{ width: '100%' }}
            />
          </label>

          <label style={{ fontSize: 12 }}>
            병력: <strong>{troops.toLocaleString()}</strong> / {fromCity.troops.toLocaleString()}
            <input
              type="range"
              min={0}
              max={fromCity.troops}
              step={500}
              value={troops}
              onChange={(e) => setTroops(Number(e.target.value))}
              style={{ width: '100%' }}
            />
          </label>
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
          <button type="button" className="btn" onClick={onClose}>
            취소
          </button>
          <button
            type="button"
            className="btn btn-primary"
            disabled={!toCityId || gold + food + troops === 0}
            onClick={() => {
              onConfirm({
                type: 'transport',
                fromCityId: fromCity.id,
                toCityId,
                payload: { gold, food, troops },
              });
              onClose();
            }}
          >
            수송 실행
          </button>
        </div>
      </div>
    </div>
  );
}
