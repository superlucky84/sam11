import { useMemo, useState } from 'react';
import {
  FACILITY_BUILD_GOLD,
  FACILITY_LABELS,
  getMergeablePlotPairs,
  getTraitDefinition,
  hexDistance,
  previewDomesticAction,
  type CityState,
  type FacilityType,
  type GameCommand,
  type GameState,
  type HexCoord,
} from '../../core';
import { Portrait } from './Portrait';

export type DomesticModalKind =
  | 'patrol'
  | 'recruit'
  | 'train'
  | 'build_facility'
  | 'merge_facilities';

type SortKey = 'politics' | 'charm' | 'lead' | 'might' | 'intel';

const FACILITY_TYPES: FacilityType[] = ['market', 'farm', 'barracks', 'smith', 'stable'];

const TITLES: Record<DomesticModalKind, string> = {
  patrol: '치안 순찰 — 담당 장수 선택',
  recruit: '모병 — 담당 장수 선택',
  train: '병사 훈련 — 담당 장수 선택',
  build_facility: '개발 구획 건설 — 시설·구획·장수 선택',
  merge_facilities: '인접 시설 흡수 합병 — 합병 대상·장수 선택',
};

const DEFAULT_SORT: Record<DomesticModalKind, SortKey> = {
  patrol: 'politics',
  recruit: 'charm',
  train: 'lead',
  build_facility: 'politics',
  merge_facilities: 'politics',
};

const SORT_LABELS: Record<SortKey, string> = {
  politics: '정치순',
  charm: '매력순',
  lead: '통솔순',
  might: '무력순',
  intel: '지력순',
};

interface DomesticModalProps {
  state: GameState;
  city: CityState;
  kind: DomesticModalKind;
  onClose: () => void;
  onConfirm: (cmd: GameCommand) => void;
}

export function DomesticModal({ state, city, kind, onClose, onConfirm }: DomesticModalProps) {
  const faction = state.factions[city.factionId]!;
  const [sortKey, setSortKey] = useState<SortKey>(DEFAULT_SORT[kind]);
  const [facilityType, setFacilityType] = useState<FacilityType>('market');

  const emptyPlots = useMemo(() => city.plots.filter((p) => p.facility === null), [city.plots]);
  const builtPlots = useMemo(() => city.plots.filter((p) => p.facility !== null), [city.plots]);
  const mergePairs = useMemo(() => getMergeablePlotPairs(city), [city]);

  const [selectedPlotIdx, setSelectedPlotIdx] = useState<number>(0);
  const [selectedMergeIdx, setSelectedMergeIdx] = useState<number>(0);

  const idleOfficers = useMemo(() => {
    const list = Object.values(state.officers).filter(
      (o) => o.cityId === city.id && o.unitId === null && o.woundedTurns === 0 && !o.actedThisTurn,
    );
    return list.sort((a, b) => b.stats[sortKey] - a.stats[sortKey]);
  }, [state.officers, city.id, sortKey]);

  const [selectedOfficerIds, setSelectedOfficerIds] = useState<string[]>(() =>
    idleOfficers[0] ? [idleOfficers[0].id] : [],
  );

  // Sort empty plots so plots adjacent to an existing matching facility come first!
  const rankedEmptyPlots = useMemo(() => {
    return emptyPlots
      .map((plot) => {
        const adjSame = builtPlots.some(
          (bp) =>
            bp.facility?.type === facilityType &&
            bp.facility.level < 3 &&
            hexDistance(plot.coord, bp.coord) === 1,
        );
        return { plot, adjSame };
      })
      .sort((a, b) => Number(b.adjSame) - Number(a.adjSame));
  }, [emptyPlots, builtPlots, facilityType]);

  const activePlot: HexCoord | undefined =
    rankedEmptyPlots[selectedPlotIdx]?.plot.coord ?? rankedEmptyPlots[0]?.plot.coord;
  const activeMergePair = mergePairs[selectedMergeIdx] ?? mergePairs[0];

  const toggleOfficer = (id: string) => {
    setSelectedOfficerIds((prev) => {
      if (prev.includes(id)) return prev.filter((x) => x !== id);
      if (prev.length >= 3) return prev;
      return [...prev, id];
    });
  };

  const buildPreviewReq = (officerIds: string[]) => {
    if (kind === 'build_facility') {
      return { kind: 'build_facility' as const, cityId: city.id, facilityType, officerIds };
    }
    if (kind === 'merge_facilities') {
      return {
        kind: 'merge_facilities' as const,
        cityId: city.id,
        facilityType: activeMergePair?.facilityType ?? 'market',
        resultLevel: activeMergePair?.resultLevel ?? (2 as const),
        officerIds,
      };
    }
    return { kind, cityId: city.id, officerIds };
  };

  const combinedPreview = useMemo(
    () => previewDomesticAction(state, buildPreviewReq(selectedOfficerIds)),
    [state, city.id, kind, facilityType, activeMergePair, selectedOfficerIds],
  );

  const canExecute =
    combinedPreview.ok &&
    faction.ap >= combinedPreview.apCost &&
    city.gold >= combinedPreview.goldCost &&
    (kind !== 'build_facility' || Boolean(activePlot)) &&
    (kind !== 'merge_facilities' || Boolean(activeMergePair));

  const handleSubmit = () => {
    if (!canExecute) return;
    if (kind === 'build_facility' && activePlot) {
      onConfirm({
        type: 'build_facility',
        cityId: city.id,
        plotCoord: activePlot,
        facilityType,
        officerIds: selectedOfficerIds,
      });
    } else if (kind === 'merge_facilities' && activeMergePair) {
      onConfirm({
        type: 'merge_facilities',
        cityId: city.id,
        targetCoord: activeMergePair.target,
        sourceCoord: activeMergePair.source,
        officerIds: selectedOfficerIds,
      });
    } else if (kind === 'recruit' || kind === 'train' || kind === 'patrol') {
      onConfirm({
        type: kind,
        cityId: city.id,
        officerIds: selectedOfficerIds,
      });
    }
    onClose();
  };

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div
        className="modal-card"
        style={{ maxWidth: 680 }}
        onClick={(e) => e.stopPropagation()}
        data-testid="domestic-modal"
      >
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10 }}>
          <h2 className="serif-title" style={{ margin: 0 }}>
            {city.name} · {TITLES[kind]}
          </h2>
          <span style={{ fontSize: 12, color: 'var(--ink-secondary)' }}>
            보유 금 {city.gold.toLocaleString()} · AP {faction.ap}
          </span>
        </div>

        {/* Facility & Plot selection for build_facility */}
        {kind === 'build_facility' && (
          <div className="panel-section" style={{ marginBottom: 10 }}>
            <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 6 }}>1. 시설 종류 선택</div>
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginBottom: 8 }}>
              {FACILITY_TYPES.map((ft) => (
                <button
                  key={ft}
                  type="button"
                  className={`btn ${facilityType === ft ? 'btn-active' : ''}`}
                  onClick={() => {
                    setFacilityType(ft);
                    setSelectedPlotIdx(0);
                  }}
                >
                  {FACILITY_LABELS[ft]} (기본 {FACILITY_BUILD_GOLD[ft]}금)
                </button>
              ))}
            </div>

            <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 5 }}>
              2. 건설 구획 선택 (빈 구획 {rankedEmptyPlots.length}칸)
            </div>
            <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap', maxHeight: 72, overflowY: 'auto' }}>
              {rankedEmptyPlots.map(({ plot, adjSame }, idx) => (
                <button
                  key={`${plot.coord.q},${plot.coord.r}`}
                  type="button"
                  className={`btn ${selectedPlotIdx === idx ? 'btn-active' : ''}`}
                  style={{ padding: '4px 8px', fontSize: 11 }}
                  onClick={() => setSelectedPlotIdx(idx)}
                >
                  ({plot.coord.q},{plot.coord.r}) {adjSame ? '★인접합병' : ''}
                </button>
              ))}
            </div>
          </div>
        )}

        {/* Merge pair selection for merge_facilities */}
        {kind === 'merge_facilities' && (
          <div className="panel-section" style={{ marginBottom: 10 }}>
            <div style={{ fontSize: 12, fontWeight: 700, marginBottom: 6 }}>
              합병 대상 선택 ({mergePairs.length}쌍 가능)
            </div>
            {mergePairs.length === 0 ? (
              <div style={{ fontSize: 12, color: 'var(--cinnabar)' }}>
                인접한 동일 시설이 없습니다. 먼저 같은 시설을 인접 구획에 건설하세요.
              </div>
            ) : (
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                {mergePairs.map((pair, idx) => (
                  <button
                    key={idx}
                    type="button"
                    className={`btn ${selectedMergeIdx === idx ? 'btn-active' : ''}`}
                    onClick={() => setSelectedMergeIdx(idx)}
                  >
                    {FACILITY_LABELS[pair.facilityType]} ({pair.target.q},{pair.target.r}) ← (
                    {pair.source.q},{pair.source.r}) · Lv{pair.resultLevel}
                  </button>
                ))}
              </div>
            )}
          </div>
        )}

        {/* Live Combined Comparison Banner */}
        <div
          className="panel-section"
          style={{
            marginBottom: 10,
            background: '#f5ebd4',
            borderColor: '#9c7d48',
            borderWidth: 1.5,
          }}
          data-testid="domestic-preview-box"
        >
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <strong style={{ fontSize: 14, color: 'var(--cinnabar)' }}>
              {combinedPreview.ok ? combinedPreview.headline : combinedPreview.error}
            </strong>
            <span style={{ fontSize: 12, fontWeight: 700 }}>
              소모: AP {combinedPreview.apCost} · 금 {combinedPreview.goldCost}
            </span>
          </div>
          {combinedPreview.details.map((line, i) => (
            <div key={i} style={{ fontSize: 12, color: 'var(--ink-secondary)', marginTop: 3 }}>
              {line}
            </div>
          ))}
          {combinedPreview.triggeredTraits.length > 0 && (
            <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap', marginTop: 5 }}>
              {combinedPreview.triggeredTraits.map((tid) => {
                const t = getTraitDefinition(tid);
                return t ? (
                  <span key={tid} className="trait-chip">
                    특기 발동: {t.name} ({t.summary})
                  </span>
                ) : null;
              })}
            </div>
          )}
        </div>

        {/* Officer Sorting & 1~3 Selection Grid with Per-Officer Solo Comparison */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
          <div style={{ fontSize: 12, fontWeight: 700 }}>
            담당 장수 선택 (1~3명 협력 · 선택 {selectedOfficerIds.length}/3)
          </div>
          <div style={{ display: 'flex', gap: 4 }}>
            {(Object.keys(SORT_LABELS) as SortKey[]).map((key) => (
              <button
                key={key}
                type="button"
                className={`btn ${sortKey === key ? 'btn-active' : ''}`}
                style={{ padding: '3px 7px', fontSize: 11 }}
                onClick={() => setSortKey(key)}
              >
                {SORT_LABELS[key]}
              </button>
            ))}
          </div>
        </div>

        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(2, 1fr)',
            gap: 8,
            maxHeight: 280,
            overflowY: 'auto',
            marginBottom: 14,
          }}
        >
          {idleOfficers.map((officer) => {
            const idx = selectedOfficerIds.indexOf(officer.id);
            const selected = idx >= 0;
            const trait = getTraitDefinition(officer.traitId);
            const solo = previewDomesticAction(state, buildPreviewReq([officer.id]));
            return (
              <button
                key={officer.id}
                type="button"
                className="officer-row"
                data-testid={`domestic-officer-${officer.id}`}
                style={{
                  cursor: 'pointer',
                  textAlign: 'left',
                  padding: 8,
                  borderWidth: selected ? 2 : 1,
                  borderColor: selected ? faction.color : '#d9ccb2',
                  background: selected ? '#f0e4c8' : '#fcf8ee',
                }}
                onClick={() => toggleOfficer(officer.id)}
              >
                <Portrait officer={officer} factionColor={faction.color} size={52} />
                <div style={{ flex: 1, minWidth: 0 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <strong style={{ fontSize: 13 }}>
                      {selected ? `[${idx === 0 ? '주' : `부${idx}`}] ` : ''}
                      {officer.name}
                    </strong>
                    {trait && <span className="trait-chip">{trait.name}</span>}
                  </div>
                  <div style={{ fontSize: 11, color: 'var(--ink-secondary)', marginTop: 2 }}>
                    통{officer.stats.lead} · 무{officer.stats.might} · 지{officer.stats.intel} ·{' '}
                    <strong>정{officer.stats.politics}</strong> ·{' '}
                    <strong>매{officer.stats.charm}</strong>
                  </div>
                  {solo.ok && (
                    <div style={{ fontSize: 11, color: 'var(--jade)', fontWeight: 700, marginTop: 3 }}>
                      단독 예상: {solo.headline}
                    </div>
                  )}
                </div>
              </button>
            );
          })}
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
          <button type="button" className="btn" onClick={onClose}>
            취소
          </button>
          <button
            type="button"
            className="btn btn-primary"
            disabled={!canExecute}
            data-testid="confirm-domestic-btn"
            onClick={handleSubmit}
          >
            명령 실행
          </button>
        </div>
      </div>
    </div>
  );
}
