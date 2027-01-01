import { useMemo, useState } from 'react';
import {
  BRANCH_LABELS,
  getTraitDefinition,
  type AptitudeGrade,
  type CityState,
  type GameCommand,
  type GameState,
  type UnitBranch,
} from '../../core';
import { Portrait } from './Portrait';

const BRANCHES: UnitBranch[] = ['cavalry', 'spear', 'halberd', 'bow', 'sword'];
const APT_RANK: Record<AptitudeGrade, number> = { S: 4, A: 3, B: 2, C: 1 };

interface MarchModalProps {
  state: GameState;
  city: CityState;
  onClose: () => void;
  onConfirm: (cmd: GameCommand) => void;
}

export function MarchModal({ state, city, onClose, onConfirm }: MarchModalProps) {
  const faction = state.factions[city.factionId]!;
  const availableOfficers = useMemo(
    () =>
      Object.values(state.officers)
        .filter(
          (o) =>
            o.cityId === city.id &&
            o.unitId === null &&
            o.woundedTurns === 0 &&
            !o.actedThisTurn,
        )
        .sort((a, b) => b.stats.lead + b.stats.might - (a.stats.lead + a.stats.might)),
    [state.officers, city.id],
  );

  const [selectedIds, setSelectedIds] = useState<string[]>(() =>
    availableOfficers[0] ? [availableOfficers[0].id] : [],
  );
  const [branch, setBranch] = useState<UnitBranch>(() => {
    if (city.weapons.cavalry >= 3000) return 'cavalry';
    if (city.weapons.spear >= 3000) return 'spear';
    return 'sword';
  });

  const maxTroopsForBranch = Math.min(
    10000,
    city.troops,
    branch === 'sword' ? city.troops : city.weapons[branch],
  );
  const [troops, setTroops] = useState<number>(() =>
    Math.max(500, Math.min(4000, Math.floor(maxTroopsForBranch / 500) * 500)),
  );
  const clampedTroops = Math.min(troops, maxTroopsForBranch);
  const recommendedFood = Math.min(city.food, Math.max(400, Math.round(clampedTroops * 0.65)));

  const toggleOfficer = (id: string) => {
    setSelectedIds((prev) => {
      if (prev.includes(id)) return prev.filter((x) => x !== id);
      if (prev.length >= 3) return prev;
      return [...prev, id];
    });
  };

  const preview = useMemo(() => {
    const officers = selectedIds
      .map((id) => state.officers[id])
      .filter((o): o is NonNullable<typeof o> => Boolean(o));
    let lead = 0;
    let might = 0;
    let intel = 0;
    let bestApt: AptitudeGrade = 'C';
    const traitIds: string[] = [];

    for (const o of officers) {
      lead = Math.max(lead, o.stats.lead);
      might = Math.max(might, o.stats.might);
      intel = Math.max(intel, o.stats.intel);
      if (APT_RANK[o.aptitudes[branch]] > APT_RANK[bestApt]) {
        bestApt = o.aptitudes[branch];
      }
      if (!traitIds.includes(o.traitId)) {
        traitIds.push(o.traitId);
      }
    }
    return { lead, might, intel, bestApt, traitIds };
  }, [selectedIds, state.officers, branch]);

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal-card" onClick={(e) => e.stopPropagation()}>
        <h2 className="serif-title">{city.name} 부대 출진 편성</h2>

        <div style={{ marginBottom: 12 }}>
          <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 6 }}>
            1. 장수 편성 (주장 1 + 부장 최대 2명 · 선택 {selectedIds.length}/3)
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, 1fr)', gap: 6, maxHeight: 200, overflowY: 'auto' }}>
            {availableOfficers.map((officer) => {
              const selectedIdx = selectedIds.indexOf(officer.id);
              const selected = selectedIdx >= 0;
              const trait = getTraitDefinition(officer.traitId);
              return (
                <button
                  key={officer.id}
                  type="button"
                  className="officer-row"
                  style={{
                    cursor: 'pointer',
                    textAlign: 'left',
                    borderColor: selected ? faction.color : '#dfd2b8',
                    background: selected ? '#efe5ce' : '#faf5e9',
                  }}
                  onClick={() => toggleOfficer(officer.id)}
                >
                  <Portrait officer={officer} factionColor={faction.color} size={36} />
                  <div style={{ flex: 1, minWidth: 0 }}>
                    <div style={{ fontWeight: 700, fontSize: 12 }}>
                      {selectedIdx === 0 ? '[주장] ' : selectedIdx > 0 ? '[부장] ' : ''}
                      {officer.name}
                    </div>
                    <div style={{ fontSize: 10.5, color: 'var(--ink-secondary)' }}>
                      통{officer.stats.lead} 무{officer.stats.might} 지{officer.stats.intel} ·{' '}
                      {trait?.name}
                    </div>
                  </div>
                </button>
              );
            })}
          </div>
        </div>

        <div style={{ marginBottom: 12 }}>
          <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 6 }}>2. 병과 선택</div>
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            {BRANCHES.map((b) => {
              const stock = b === 'sword' ? city.troops : city.weapons[b];
              return (
                <button
                  key={b}
                  type="button"
                  className={`btn ${branch === b ? 'btn-active' : ''}`}
                  disabled={stock < 500}
                  onClick={() => {
                    setBranch(b);
                    const cap = Math.min(10000, city.troops, stock);
                    if (troops > cap) setTroops(Math.max(500, Math.floor(cap / 500) * 500));
                  }}
                >
                  {BRANCH_LABELS[b]} ({b === 'sword' ? '무제한' : stock.toLocaleString()})
                </button>
              );
            })}
          </div>
        </div>

        <div style={{ marginBottom: 12 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12, fontWeight: 700 }}>
            <span>3. 출진 병력: {clampedTroops.toLocaleString()}명</span>
            <span>보급 병량: {recommendedFood.toLocaleString()}</span>
          </div>
          <input
            type="range"
            min={500}
            max={Math.max(500, Math.floor(maxTroopsForBranch / 500) * 500)}
            step={500}
            value={clampedTroops}
            onChange={(e) => setTroops(Number(e.target.value))}
            style={{ width: '100%', marginTop: 6 }}
          />
        </div>

        <div className="panel-section" style={{ marginBottom: 14 }}>
          <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 4 }}>
            부대 합산 미리보기 ({BRANCH_LABELS[branch]} 적성 {preview.bestApt})
          </div>
          <div style={{ fontSize: 12, color: 'var(--ink-secondary)' }}>
            통솔 {preview.lead} · 무력 {preview.might} · 지력 {preview.intel}
          </div>
          <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap', marginTop: 6 }}>
            {preview.traitIds.map((tid) => {
              const t = getTraitDefinition(tid);
              return t ? (
                <span key={tid} className="trait-chip">
                  {t.name}: {t.summary}
                </span>
              ) : null;
            })}
          </div>
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
          <button type="button" className="btn" onClick={onClose}>
            취소
          </button>
          <button
            type="button"
            className="btn btn-primary"
            disabled={selectedIds.length === 0 || clampedTroops < 500 || recommendedFood < 200}
            data-testid="confirm-march-btn"
            onClick={() => {
              onConfirm({
                type: 'march_unit',
                cityId: city.id,
                officerIds: selectedIds,
                branch,
                troops: clampedTroops,
                food: recommendedFood,
              });
              onClose();
            }}
          >
            출진 확정
          </button>
        </div>
      </div>
    </div>
  );
}
