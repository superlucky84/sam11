import { useMemo, useState } from 'react';
import {
  AP_COST,
  getTraitDefinition,
  previewDomesticAction,
  REWARD_GOLD_COST,
  type CityState,
  type GameCommand,
  type GameState,
} from '../../core';
import { Portrait } from './Portrait';

type PersonnelTab = 'transfer' | 'reward' | 'search';

interface PersonnelModalProps {
  state: GameState;
  city: CityState;
  onClose: () => void;
  onConfirm: (cmd: GameCommand) => void;
}

export function PersonnelModal({ state, city, onClose, onConfirm }: PersonnelModalProps) {
  const faction = state.factions[city.factionId]!;
  const [tab, setTab] = useState<PersonnelTab>('search');

  const friendlyCities = useMemo(
    () => Object.values(state.cities).filter((c) => c.factionId === city.factionId && c.id !== city.id),
    [state.cities, city.factionId, city.id],
  );
  const [targetCityId, setTargetCityId] = useState<string>(friendlyCities[0]?.id ?? '');

  const stationedOfficers = useMemo(
    () => Object.values(state.officers).filter((o) => o.cityId === city.id && o.unitId === null),
    [state.officers, city.id],
  );
  const idleOfficers = useMemo(
    () =>
      stationedOfficers
        .filter((o) => !o.actedThisTurn && o.woundedTurns === 0)
        .sort((a, b) => b.stats.intel + b.stats.charm - (a.stats.intel + a.stats.charm)),
    [stationedOfficers],
  );

  const [selectedIds, setSelectedIds] = useState<string[]>(() =>
    idleOfficers[0] ? [idleOfficers[0].id] : [],
  );

  const toggleOfficer = (id: string) => {
    setSelectedIds((prev) => {
      if (prev.includes(id)) return prev.filter((x) => x !== id);
      if (prev.length >= 3) return prev;
      return [...prev, id];
    });
  };

  const searchPreview = useMemo(
    () =>
      previewDomesticAction(state, {
        kind: 'search',
        cityId: city.id,
        officerIds: selectedIds,
      }),
    [state, city.id, selectedIds],
  );

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div
        className="modal-card"
        style={{ maxWidth: 660 }}
        onClick={(e) => e.stopPropagation()}
        data-testid="personnel-modal"
      >
        <h2 className="serif-title" style={{ marginBottom: 10 }}>
          {city.name} · 인사 명령
        </h2>

        <div style={{ display: 'flex', gap: 6, marginBottom: 12 }}>
          <button
            type="button"
            className={`btn ${tab === 'search' ? 'btn-active' : ''}`}
            onClick={() => setTab('search')}
          >
            도시 탐색 (AP {AP_COST.search})
          </button>
          <button
            type="button"
            className={`btn ${tab === 'reward' ? 'btn-active' : ''}`}
            onClick={() => setTab('reward')}
          >
            충성 포상 ({REWARD_GOLD_COST}금 · AP {AP_COST.reward})
          </button>
          <button
            type="button"
            className={`btn ${tab === 'transfer' ? 'btn-active' : ''}`}
            disabled={friendlyCities.length === 0}
            onClick={() => setTab('transfer')}
          >
            장수 전출 (AP {AP_COST.transfer})
          </button>
        </div>

        {tab === 'search' && (
          <>
            <div className="panel-section" style={{ marginBottom: 10, background: '#f5ebd4' }}>
              <strong style={{ color: 'var(--cinnabar)' }}>
                {searchPreview.ok ? searchPreview.headline : searchPreview.error}
              </strong>
              <div style={{ fontSize: 12, color: 'var(--ink-secondary)', marginTop: 3 }}>
                지력·매력이 높은 장수를 1~3명 파견할수록 금·병량 발견 확률과 보상이 높아집니다.
              </div>
            </div>

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, 1fr)', gap: 8, maxHeight: 260, overflowY: 'auto', marginBottom: 14 }}>
              {idleOfficers.map((officer) => {
                const selected = selectedIds.includes(officer.id);
                const trait = getTraitDefinition(officer.traitId);
                return (
                  <button
                    key={officer.id}
                    type="button"
                    className="officer-row"
                    style={{
                      cursor: 'pointer',
                      textAlign: 'left',
                      borderWidth: selected ? 2 : 1,
                      borderColor: selected ? faction.color : '#d9ccb2',
                      background: selected ? '#f0e4c8' : '#fcf8ee',
                    }}
                    onClick={() => toggleOfficer(officer.id)}
                  >
                    <Portrait officer={officer} factionColor={faction.color} size={48} />
                    <div style={{ flex: 1 }}>
                      <strong>{officer.name}</strong> {trait && <span className="trait-chip">{trait.name}</span>}
                      <div style={{ fontSize: 11, color: 'var(--ink-secondary)', marginTop: 2 }}>
                        지<strong>{officer.stats.intel}</strong> · 매<strong>{officer.stats.charm}</strong> · 정{officer.stats.politics}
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
                disabled={selectedIds.length === 0 || faction.ap < AP_COST.search}
                data-testid="confirm-search-btn"
                onClick={() => {
                  onConfirm({ type: 'search_city', cityId: city.id, officerIds: selectedIds });
                  onClose();
                }}
              >
                탐색 실행
              </button>
            </div>
          </>
        )}

        {tab === 'reward' && (
          <>
            <div style={{ fontSize: 12, color: 'var(--ink-secondary)', marginBottom: 8 }}>
              금 {REWARD_GOLD_COST}과 AP {AP_COST.reward}를 소모해 선택한 장수의 충성도를 +12(최대 100) 높입니다.
            </div>
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, 1fr)', gap: 8, maxHeight: 300, overflowY: 'auto', marginBottom: 14 }}>
              {[...stationedOfficers]
                .sort((a, b) => a.loyalty - b.loyalty)
                .map((officer) => {
                  const canReward =
                    officer.loyalty < 100 && faction.ap >= AP_COST.reward && city.gold >= REWARD_GOLD_COST;
                  return (
                    <div key={officer.id} className="officer-row" style={{ padding: 8 }}>
                      <Portrait officer={officer} factionColor={faction.color} size={48} />
                      <div style={{ flex: 1 }}>
                        <strong>{officer.name}</strong>
                        <div style={{ fontSize: 11, color: 'var(--ink-secondary)' }}>
                          충성 {officer.loyalty} → {Math.min(100, officer.loyalty + 12)}
                        </div>
                      </div>
                      <button
                        type="button"
                        className="btn btn-primary"
                        disabled={!canReward}
                        style={{ padding: '4px 8px', fontSize: 11 }}
                        onClick={() =>
                          onConfirm({
                            type: 'reward_officer',
                            cityId: city.id,
                            targetOfficerId: officer.id,
                          })
                        }
                      >
                        포상
                      </button>
                    </div>
                  );
                })}
            </div>
            <div style={{ display: 'flex', justifyContent: 'flex-end' }}>
              <button type="button" className="btn" onClick={onClose}>
                닫기
              </button>
            </div>
          </>
        )}

        {tab === 'transfer' && (
          <>
            <div style={{ marginBottom: 10 }}>
              <label style={{ fontSize: 12, fontWeight: 700 }}>
                전출 목적지 도시
                <select
                  value={targetCityId}
                  onChange={(e) => setTargetCityId(e.target.value)}
                  style={{ width: '100%', marginTop: 4, padding: '6px 8px' }}
                >
                  {friendlyCities.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name} ({c.hanja})
                    </option>
                  ))}
                </select>
              </label>
            </div>

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, 1fr)', gap: 8, maxHeight: 240, overflowY: 'auto', marginBottom: 14 }}>
              {idleOfficers.map((officer) => {
                const selected = selectedIds.includes(officer.id);
                return (
                  <button
                    key={officer.id}
                    type="button"
                    className="officer-row"
                    style={{
                      cursor: 'pointer',
                      textAlign: 'left',
                      borderWidth: selected ? 2 : 1,
                      borderColor: selected ? faction.color : '#d9ccb2',
                      background: selected ? '#f0e4c8' : '#fcf8ee',
                    }}
                    onClick={() => toggleOfficer(officer.id)}
                  >
                    <Portrait officer={officer} factionColor={faction.color} size={48} />
                    <div>
                      <strong>{officer.name}</strong>
                      <div style={{ fontSize: 11, color: 'var(--ink-secondary)' }}>
                        통{officer.stats.lead} 무{officer.stats.might} 지{officer.stats.intel} 정{officer.stats.politics}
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
                disabled={selectedIds.length === 0 || !targetCityId || faction.ap < AP_COST.transfer}
                onClick={() => {
                  onConfirm({
                    type: 'transfer_officer',
                    fromCityId: city.id,
                    toCityId: targetCityId,
                    officerIds: selectedIds,
                  });
                  onClose();
                }}
              >
                전출 확정
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
