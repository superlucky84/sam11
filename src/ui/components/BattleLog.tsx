import type { GameLogEntry } from '../../core';

const DECADE_SHORT: Record<1 | 2 | 3, string> = { 1: '상', 2: '중', 3: '하' };

interface BattleLogProps {
  logs: readonly GameLogEntry[];
}

export function BattleLog({ logs }: BattleLogProps) {
  const recent = [...logs].reverse().slice(0, 40);

  return (
    <section className="battle-log" aria-label="전황 기록">
      <div className="battle-log-header">
        <span>전황 기록</span>
        <span>최근 {recent.length}건</span>
      </div>
      <div className="battle-log-list">
        {recent.map((entry) => (
          <div key={entry.id} className={`log-${entry.category}`}>
            <span style={{ opacity: 0.55, marginRight: 6 }}>
              [{entry.month}월{DECADE_SHORT[entry.decade]}]
            </span>
            {entry.message}
          </div>
        ))}
      </div>
    </section>
  );
}
