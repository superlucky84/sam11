import { useMemo, useState } from 'react';
import {
  BRANCH_BASE_MOVE,
  BRANCH_LABELS,
  evaluateMoveModifiers,
  getOfficerDisposition,
  getTraitDefinition,
  hexDistance,
  TACTIC_CATALOG,
  type AptitudeGrade,
  type CityState,
  type GameCommand,
  type GameState,
  type UnitBranch,
  type UnitOrder,
} from '../../core';
import { Portrait } from './Portrait';

const BRANCHES: UnitBranch[] = ['cavalry', 'spear', 'halberd', 'bow', 'sword'];
const APT_RANK: Record<AptitudeGrade, number> = { S: 4, A: 3, B: 2, C: 1 };

type MarchSortKey = 'lead' | 'might' | 'intel' | 'aptitude';
type OrderMode = 'none' | 'attack_city' | 'destroy_unit';

interface MarchModalProps {
  state: GameState;
  city: CityState;
  onClose: () => void;
  onConfirm: (cmd: GameCommand) => void;
}

export function MarchModal({ state, city, onClose, onConfirm }: MarchModalProps) {
  const faction = state.factions[city.factionId]!;
  const [sortKey, setSortKey] = useState<MarchSortKey>('lead');
  const [branch, setBranch] = useState<UnitBranch>(() => {
    if (city.weapons.cavalry >= 3000) return 'cavalry';
    if (city.weapons.spear >= 3000) return 'spear';
    return 'sword';
  });

  const enemyCities = useMemo(
    () =>
      Object.values(state.cities)
        .filter((c) => c.factionId !== city.factionId)
        .sort((a, b) => hexDistance(city.coord, a.coord) - hexDistance(city.coord, b.coord)),
    [state.cities, city.factionId, city.coord],
  );

  const enemyUnits = useMemo(
    () =>
      Object.values(state.units)
        .filter((u) => u.troops > 0 && u.factionId !== city.factionId)
        .sort((a, b) => hexDistance(city.coord, a.coord) - hexDistance(city.coord, b.coord)),
    [state.units, city.factionId, city.coord],
  );

  const [orderMode, setOrderMode] = useState<OrderMode>('none');
  const [targetCityId, setTargetCityId] = useState<string>(() => enemyCities[0]?.id ?? '');
  const [targetUnitId, setTargetUnitId] = useState<string>(() => enemyUnits[0]?.id ?? '');

  const resolvedOrder: UnitOrder | null = useMemo(() => {
    if (orderMode === 'attack_city' && targetCityId) {
      return { kind: 'attack_city', targetCityId };
    }
    if (orderMode === 'destroy_unit' && targetUnitId) {
      return { kind: 'destroy_unit', targetUnitId };
    }
    return null;
  }, [orderMode, targetCityId, targetUnitId]);

  const availableOfficers = useMemo(() => {
    const list = Object.values(state.officers).filter(
      (o) =>
        o.cityId === city.id &&
        o.unitId === null &&
        o.woundedTurns === 0 &&
        !o.actedThisTurn,
    );
    return list.sort((a, b) => {
      if (sortKey === 'aptitude') {
        const diff = APT_RANK[b.aptitudes[branch]] - APT_RANK[a.aptitudes[branch]];
        return diff !== 0 ? diff : b.stats.lead - a.stats.lead;
      }
      return b.stats[sortKey] - a.stats[sortKey];
    });
  }, [state.officers, city.id, sortKey, branch]);

  const [selectedIds, setSelectedIds] = useState<string[]>(() =>
    availableOfficers[0] ? [availableOfficers[0].id] : [],
  );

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

  const selectedOfficers = selectedIds
    .map((id) => state.officers[id])
    .filter((o): o is NonNullable<typeof o> => Boolean(o));

  const preview = useMemo(() => {
    let lead = 0;
    let might = 0;
    let intel = 0;
    let bestApt: AptitudeGrade = 'C';
    const traitIds: string[] = [];

    for (const o of selectedOfficers) {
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
    const moveMods = evaluateMoveModifiers(traitIds, branch);
    const moveBudget = BRANCH_BASE_MOVE[branch] + moveMods.moveBudgetBonus;
    const tactics = Object.values(TACTIC_CATALOG).filter((t) => t.branch === branch);
    return { lead, might, intel, bestApt, traitIds, moveBudget, tactics };
  }, [selectedOfficers, branch]);

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div
        className="modal-card"
        style={{ maxWidth: 700 }}
        onClick={(e) => e.stopPropagation()}
        data-testid="march-modal"
      >
        <h2 className="serif-title" style={{ marginBottom: 10 }}>
          {city.name} 부대 출진 편성
        </h2>

        {/* Selected Squad Slots Visual Header */}
        <div
          className="panel-section"
          style={{
            marginBottom: 10,
            background: '#f5ebd4',
            borderColor: '#9c7d48',
          }}
        >
          <div style={{ display: 'flex', gap: 10, alignItems: 'center', marginBottom: 8 }}>
            {[0, 1, 2].map((slotIdx) => {
              const off = selectedOfficers[slotIdx];
              return (
                <div
                  key={slotIdx}
                  style={{
                    flex: 1,
                    display: 'flex',
                    alignItems: 'center',
                    gap: 8,
                    padding: 6,
                    borderRadius: 5,
                    background: off ? '#fcf8ee' : 'rgba(255,255,255,0.4)',
                    border: off ? `1.5px solid ${faction.color}` : '1px dashed #bfa987',
                  }}
                >
                  {off ? (
                    <>
                      <Portrait officer={off} factionColor={faction.color} size={46} />
                      <div style={{ minWidth: 0 }}>
                        <div style={{ fontSize: 10, color: faction.color, fontWeight: 700 }}>
                          {slotIdx === 0 ? '주장' : `부장 ${slotIdx}`}
                        </div>
                        <strong style={{ fontSize: 13 }}>{off.name}</strong>
                        <div style={{ fontSize: 10.5, color: 'var(--ink-secondary)' }}>
                          적성 {off.aptitudes[branch]}
                        </div>
                      </div>
                    </>
                  ) : (
                    <div style={{ fontSize: 11, color: 'var(--ink-muted)', padding: '12px 4px' }}>
                      {slotIdx === 0 ? '주장 미선택' : `부장 ${slotIdx} (선택)`}
                    </div>
                  )}
                </div>
              );
            })}
          </div>

          <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8, fontSize: 12 }}>
            <span>
              <strong>{BRANCH_LABELS[branch]}</strong> (적성 <strong>{preview.bestApt}</strong>) ·
              통솔 <strong>{preview.lead}</strong> · 무력 <strong>{preview.might}</strong> · 지력{' '}
              <strong>{preview.intel}</strong>
            </span>
            <span>
              이동력 <strong>{preview.moveBudget}</strong> · 사거리{' '}
              <strong>{branch === 'bow' ? 2 : 1}칸</strong>
              {preview.tactics.length > 0 && ` · 전법: ${preview.tactics.map((t) => t.name).join('/')}`}
            </span>
          </div>

          {preview.traitIds.length > 0 && (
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
          )}
        </div>

        {/* Branch & Troop sliders */}
        <div style={{ display: 'grid', gridTemplateColumns: '1.2fr 1fr', gap: 10, marginBottom: 10 }}>
          <div>
            <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 5 }}>1. 병과 선택</div>
            <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
              {BRANCHES.map((b) => {
                const stock = b === 'sword' ? city.troops : city.weapons[b];
                return (
                  <button
                    key={b}
                    type="button"
                    className={`btn ${branch === b ? 'btn-active' : ''}`}
                    style={{ padding: '4px 8px', fontSize: 11.5 }}
                    disabled={stock < 500}
                    onClick={() => {
                      setBranch(b);
                      const cap = Math.min(10000, city.troops, stock);
                      if (troops > cap) setTroops(Math.max(500, Math.floor(cap / 500) * 500));
                    }}
                  >
                    {BRANCH_LABELS[b]} ({b === 'sword' ? '∞' : stock.toLocaleString()})
                  </button>
                );
              })}
            </div>
          </div>

          <div>
            <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12, fontWeight: 700 }}>
              <span>2. 병력: {clampedTroops.toLocaleString()}명</span>
              <span>병량: {recommendedFood.toLocaleString()}</span>
            </div>
            <input
              type="range"
              min={500}
              max={Math.max(500, Math.floor(maxTroopsForBranch / 500) * 500)}
              step={500}
              value={clampedTroops}
              onChange={(e) => setTroops(Number(e.target.value))}
              style={{ width: '100%', marginTop: 8 }}
            />
          </div>
        </div>

        {/* Sortable Officer Selection Grid */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
          <div style={{ fontSize: 12, fontWeight: 700 }}>
            3. 장수 선택 (주장+부장 최대 3명 · 최고 능력치·적성·특기 합산)
          </div>
          <div style={{ display: 'flex', gap: 4 }}>
            {(
              [
                ['lead', '통솔순'],
                ['might', '무력순'],
                ['intel', '지력순'],
                ['aptitude', `${BRANCH_LABELS[branch]}적성순`],
              ] as const
            ).map(([k, label]) => (
              <button
                key={k}
                type="button"
                className={`btn ${sortKey === k ? 'btn-active' : ''}`}
                style={{ padding: '3px 7px', fontSize: 11 }}
                onClick={() => setSortKey(k)}
              >
                {label}
              </button>
            ))}
          </div>
        </div>

        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(2, 1fr)',
            gap: 8,
            maxHeight: 240,
            overflowY: 'auto',
            marginBottom: 14,
          }}
        >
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
                  padding: 7,
                  borderWidth: selected ? 2 : 1,
                  borderColor: selected ? faction.color : '#dfd2b8',
                  background: selected ? '#efe5ce' : '#faf5e9',
                }}
                onClick={() => toggleOfficer(officer.id)}
              >
                <Portrait officer={officer} factionColor={faction.color} size={52} />
                <div style={{ flex: 1, minWidth: 0 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <strong style={{ fontSize: 13 }}>
                      {selectedIdx === 0 ? '[주장] ' : selectedIdx > 0 ? '[부장] ' : ''}
                      {officer.name}
                    </strong>
                    <span className="trait-chip">
                      {BRANCH_LABELS[branch]} {officer.aptitudes[branch]}
                    </span>
                  </div>
                  <div style={{ fontSize: 11, color: 'var(--ink-secondary)', marginTop: 2 }}>
                    통<strong>{officer.stats.lead}</strong> · 무<strong>{officer.stats.might}</strong> ·
                    지<strong>{officer.stats.intel}</strong>
                  </div>
                  {trait && (
                    <div
                      style={{ fontSize: 10.5, color: '#6b4714', marginTop: 2 }}
                      title={`${getOfficerDisposition(state, officer.id).summary} 주장일 때 부대가 따릅니다.`}
                    >
                      특기: {trait.name} · 기질: {getOfficerDisposition(state, officer.id).name}
                    </div>
                  )}
                </div>
              </button>
            );
          })}
        </div>

        {/* 4. Mission / Order Target Picker */}
        <div
          className="panel-section"
          style={{
            marginBottom: 12,
            background: '#f7f0df',
            borderColor: '#bfa987',
          }}
          data-testid="march-order-section"
        >
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
            <div style={{ fontSize: 12, fontWeight: 700 }}>
              4. 부대 목표 (직접 명령하지 않은 턴에 따릅니다)
            </div>
            <div style={{ display: 'flex', gap: 4 }}>
              <button
                type="button"
                className={`btn ${orderMode === 'none' ? 'btn-active' : ''}`}
                style={{ padding: '3px 8px', fontSize: 11 }}
                onClick={() => setOrderMode('none')}
              >
                목표 없음
              </button>
              <button
                type="button"
                className={`btn ${orderMode === 'attack_city' ? 'btn-active' : ''}`}
                style={{ padding: '3px 8px', fontSize: 11 }}
                disabled={enemyCities.length === 0}
                data-testid="order-mode-city-btn"
                onClick={() => {
                  setOrderMode('attack_city');
                  if (!targetCityId && enemyCities[0]) setTargetCityId(enemyCities[0].id);
                }}
              >
                거점 공략
              </button>
              <button
                type="button"
                className={`btn ${orderMode === 'destroy_unit' ? 'btn-active' : ''}`}
                style={{ padding: '3px 8px', fontSize: 11 }}
                disabled={enemyUnits.length === 0}
                data-testid="order-mode-unit-btn"
                onClick={() => {
                  setOrderMode('destroy_unit');
                  if (!targetUnitId && enemyUnits[0]) setTargetUnitId(enemyUnits[0].id);
                }}
              >
                부대 섬멸 ({enemyUnits.length})
              </button>
            </div>
          </div>

          {orderMode === 'none' && (
            <div style={{ fontSize: 11, color: 'var(--ink-secondary)' }}>
              성 밖에 나가 명령을 기다립니다. 목표는 출진 뒤 지도에서도 정할 수 있습니다.
            </div>
          )}

          {orderMode === 'attack_city' && (
            <div>
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginBottom: 5 }}>
                {enemyCities.map((c) => {
                  const cf = state.factions[c.factionId]!;
                  const selected = targetCityId === c.id;
                  return (
                    <button
                      key={c.id}
                      type="button"
                      className={`btn ${selected ? 'btn-active' : ''}`}
                      style={{ padding: '4px 8px', fontSize: 11 }}
                      data-testid={`target-city-${c.id}`}
                      onClick={() => setTargetCityId(c.id)}
                    >
                      <span style={{ color: cf.color }}>●</span> {c.name} ({cf.shortName} ·{' '}
                      {hexDistance(city.coord, c.coord)}칸 · 병력 {(c.troops / 1000).toFixed(1)}k)
                    </button>
                  );
                })}
              </div>
              <div style={{ fontSize: 11, color: 'var(--ink-secondary)' }}>
                직접 명령하지 않으면 진행할 때마다 목표로 가고, 길을 막는 적과는 싸웁니다.
              </div>
            </div>
          )}

          {orderMode === 'destroy_unit' && (
            <div>
              {enemyUnits.length === 0 ? (
                <div style={{ fontSize: 11, color: 'var(--ink-muted)' }}>
                  현재 전장에 출진 중인 타국 부대가 없습니다.
                </div>
              ) : (
                <>
                  <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginBottom: 5 }}>
                    {enemyUnits.map((eu) => {
                      const ef = state.factions[eu.factionId]!;
                      const eLeader = state.officers[eu.officerIds[0]!]?.name ?? eu.id;
                      const selected = targetUnitId === eu.id;
                      return (
                        <button
                          key={eu.id}
                          type="button"
                          className={`btn ${selected ? 'btn-active' : ''}`}
                          style={{ padding: '4px 8px', fontSize: 11 }}
                          data-testid={`target-unit-${eu.id}`}
                          onClick={() => setTargetUnitId(eu.id)}
                        >
                          <span style={{ color: ef.color }}>●</span> {eLeader} ({BRANCH_LABELS[eu.branch]}{' '}
                          {eu.troops.toLocaleString()} · {hexDistance(city.coord, eu.coord)}칸)
                        </button>
                      );
                    })}
                  </div>
                  <div style={{ fontSize: 11, color: 'var(--ink-secondary)' }}>
                    선택한 적 부대를 추적해 섬멸하며, 이동 중 가로막는 다른 적 부대와도 자동 교전합니다.
                  </div>
                </>
              )}
            </div>
          )}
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
                order: resolvedOrder,
              });
              onClose();
            }}
          >
            {resolvedOrder ? '목표 출진 확정' : '출진 확정'}
          </button>
        </div>
      </div>
    </div>
  );
}
