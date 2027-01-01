import { useState } from 'react';
import type { ScenarioDefinition } from '../../core';
import { Portrait } from './Portrait';

interface NewGameModalProps {
  scenario: ScenarioDefinition;
  onClose: () => void;
  onStart: (factionId: string) => void;
}

export function NewGameModal({ scenario, onClose, onStart }: NewGameModalProps) {
  const [selectedFactionId, setSelectedFactionId] = useState<string>('wei');

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal-card" onClick={(e) => e.stopPropagation()}>
        <h2 className="serif-title">새 게임 · {scenario.name}</h2>
        <p style={{ margin: '0 0 14px', fontSize: 13, color: 'var(--ink-secondary)' }}>
          {scenario.description}
        </p>

        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, 1fr)', gap: 10, marginBottom: 16 }}>
          {scenario.factions.map((faction) => {
            const leader = scenario.officers.find((o) => o.id === faction.leaderId)!;
            const cities = scenario.cities.filter((c) => c.factionId === faction.id);
            const officerCount = scenario.officers.filter((o) => o.factionId === faction.id).length;
            const selected = selectedFactionId === faction.id;

            return (
              <button
                key={faction.id}
                type="button"
                className="officer-row"
                style={{
                  cursor: 'pointer',
                  textAlign: 'left',
                  padding: 10,
                  borderWidth: selected ? 2 : 1,
                  borderColor: selected ? faction.color : '#d7c9ae',
                  background: selected ? '#f2e8d2' : '#fcf8ee',
                }}
                onClick={() => setSelectedFactionId(faction.id)}
              >
                <Portrait officer={leader} factionColor={faction.color} size={56} />
                <div style={{ flex: 1, minWidth: 0 }}>
                  <div style={{ fontSize: 15, fontWeight: 700, color: faction.color }}>
                    {faction.name}
                  </div>
                  <div style={{ fontSize: 12, color: 'var(--ink-primary)' }}>
                    군주: {leader.name} ({leader.hanja})
                  </div>
                  <div style={{ fontSize: 11, color: 'var(--ink-secondary)', marginTop: 2 }}>
                    도시: {cities.map((c) => c.name).join('·')} · 장수 {officerCount}명
                  </div>
                </div>
              </button>
            );
          })}
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
          <button type="button" className="btn" onClick={onClose}>
            닫기
          </button>
          <button
            type="button"
            className="btn btn-primary"
            onClick={() => {
              onStart(selectedFactionId);
              onClose();
            }}
          >
            이 세력으로 출정
          </button>
        </div>
      </div>
    </div>
  );
}
