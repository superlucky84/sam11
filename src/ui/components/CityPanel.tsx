import {
  AP_COST,
  calculateCityMonthlyYield,
  FACILITY_LABELS,
  getCityDevelopmentTier,
  getMergeablePlotPairs,
  getTraitDefinition,
  type CityState,
  type GameState,
} from '../../core';
import type { DomesticModalKind } from './DomesticModal';
import { Portrait } from './Portrait';

interface CityPanelProps {
  state: GameState;
  city: CityState;
  isOwnerTurn: boolean;
  onOpenDomestic: (kind: DomesticModalKind) => void;
  onOpenPersonnel: () => void;
  onOpenMarch: () => void;
  onOpenTransport: () => void;
}

export function CityPanel({
  state,
  city,
  isOwnerTurn,
  onOpenDomestic,
  onOpenPersonnel,
  onOpenMarch,
  onOpenTransport,
}: CityPanelProps) {
  const faction = state.factions[city.factionId]!;
  const monthly = calculateCityMonthlyYield(state, city);
  const devTier = getCityDevelopmentTier(city);
  const mergePairs = getMergeablePlotPairs(city);
  const emptyPlots = city.plots.filter((p) => p.facility === null);
  const builtPlots = city.plots.filter((p) => p.facility !== null);

  const stationedOfficers = Object.values(state.officers)
    .filter((o) => o.cityId === city.id && o.unitId === null)
    .sort((a, b) => b.stats.lead + b.stats.might - (a.stats.lead + a.stats.might));

  const idleOfficersCount = stationedOfficers.filter(
    (o) => !o.actedThisTurn && o.woundedTurns === 0,
  ).length;
  const friendlyCitiesCount = Object.values(state.cities).filter(
    (c) => c.factionId === city.factionId,
  ).length;

  const canAct = isOwnerTurn && idleOfficersCount > 0;
  const castleImgSrc =
    devTier.castleAssetKey === 'castle_lv3'
      ? '/assets/cities/castle_lv3.svg'
      : `/assets/cities/${devTier.castleAssetKey}.jpg`;

  return (
    <>
      {/* Evolving 3-Tier Castle Visual Header */}
      <div className="panel-section" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{ position: 'relative', height: 128, background: '#e5dac3' }}>
          <img
            src={castleImgSrc}
            alt={`${city.name} ${devTier.label}`}
            style={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }}
            data-testid="city-castle-art"
          />
          <div
            style={{
              position: 'absolute',
              inset: 0,
              background:
                'linear-gradient(180deg, rgba(24,20,16,0.12) 0%, rgba(24,20,16,0.78) 100%)',
              display: 'flex',
              flexDirection: 'column',
              justifyContent: 'space-between',
              padding: '8px 12px',
              color: '#faf2e1',
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <span
                style={{
                  padding: '2px 8px',
                  borderRadius: 4,
                  fontSize: 11,
                  fontWeight: 700,
                  background: faction.color,
                  border: '1px solid rgba(255,255,255,0.5)',
                }}
              >
                {faction.name}
              </span>
              <span
                style={{
                  padding: '2px 8px',
                  borderRadius: 4,
                  fontSize: 11,
                  fontWeight: 700,
                  background: 'rgba(28,23,18,0.82)',
                  border: '1px solid #d5b473',
                  color: '#f5d996',
                }}
                data-testid="city-tier-badge"
              >
                Lv{devTier.tier} {devTier.label}
              </span>
            </div>

            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-end' }}>
              <div>
                <h2 className="serif-title" style={{ margin: 0, fontSize: 22, color: '#fff8ea' }}>
                  {city.name}{' '}
                  <span style={{ fontSize: 14, opacity: 0.8 }}>{city.hanja}</span>
                </h2>
              </div>
              <div style={{ textAlign: 'right', fontSize: 11, opacity: 0.92 }}>
                <div>
                  발전도 {devTier.totalFacilityLevels}
                  {devTier.nextTierAt ? ` / 다음 승급 ${devTier.nextTierAt}` : ' (최고 등급)'}
                </div>
                <div>
                  대기 장수 {idleOfficersCount}/{stationedOfficers.length}명
                </div>
              </div>
            </div>
          </div>
        </div>

        <div style={{ padding: '10px 12px' }}>
          <div className="stat-grid">
            <div className="stat-box">
              <span>금 (+{monthly.gold}/월)</span>
              <strong>{city.gold.toLocaleString()}</strong>
            </div>
            <div className="stat-box">
              <span>병량 (+{monthly.food}/월)</span>
              <strong>{city.food.toLocaleString()}</strong>
            </div>
            <div className="stat-box">
              <span>수비 병력</span>
              <strong>{city.troops.toLocaleString()}</strong>
            </div>
            <div className="stat-box">
              <span>성벽 내구</span>
              <strong>
                {city.defense}/{city.maxDefense}
              </strong>
            </div>
            <div className="stat-box">
              <span>기력</span>
              <strong>{city.morale}</strong>
            </div>
            <div className="stat-box">
              <span>치안</span>
              <strong>{city.order}</strong>
            </div>
          </div>

          <div
            style={{
              display: 'flex',
              gap: 10,
              flexWrap: 'wrap',
              marginTop: 7,
              fontSize: 11.5,
              color: 'var(--ink-secondary)',
            }}
          >
            <span>창 {city.weapons.spear.toLocaleString()}</span>
            <span>극 {city.weapons.halberd.toLocaleString()}</span>
            <span>노 {city.weapons.bow.toLocaleString()}</span>
            <span>군마 {city.weapons.cavalry.toLocaleString()}</span>
          </div>
        </div>
      </div>

      {/* Authentic Command Menu (All open Officer-Selection & Comparison Modals) */}
      {isOwnerTurn && (
        <div className="panel-section">
          <h3>
            <span>군사 · 정통 내정 · 인사 (장수 직접 선택)</span>
            <span style={{ fontWeight: 400, fontSize: 11 }}>AP {faction.ap}</span>
          </h3>
          <div className="btn-grid">
            <button
              type="button"
              className="btn btn-primary"
              disabled={!canAct || faction.ap < AP_COST.march || city.troops < 500}
              onClick={onOpenMarch}
              data-testid="open-march-btn"
            >
              ⚔ 부대 출진
            </button>
            <button
              type="button"
              className="btn"
              disabled={!canAct || emptyPlots.length === 0 || faction.ap < AP_COST.buildFacility}
              onClick={() => onOpenDomestic('build_facility')}
              data-testid="open-build-modal-btn"
            >
              🏗 구획 건설 ({emptyPlots.length}칸)
            </button>
            <button
              type="button"
              className={`btn ${mergePairs.length > 0 ? 'btn-primary' : ''}`}
              disabled={!canAct || mergePairs.length === 0 || faction.ap < AP_COST.mergeFacilities}
              onClick={() => onOpenDomestic('merge_facilities')}
              data-testid="open-merge-modal-btn"
            >
              ★ 인접 합병 ({mergePairs.length}쌍)
            </button>
            <button
              type="button"
              className="btn"
              disabled={!canAct || faction.ap < AP_COST.patrol || city.order >= 100}
              onClick={() => onOpenDomestic('patrol')}
              data-testid="open-patrol-modal-btn"
            >
              🛡 치안 순찰
            </button>
            <button
              type="button"
              className="btn"
              disabled={!canAct || faction.ap < AP_COST.recruit}
              onClick={() => onOpenDomestic('recruit')}
              data-testid="open-recruit-modal-btn"
            >
              🪖 모병
            </button>
            <button
              type="button"
              className="btn"
              disabled={!canAct || faction.ap < AP_COST.train || city.morale >= 100}
              onClick={() => onOpenDomestic('train')}
              data-testid="open-train-modal-btn"
            >
              🎯 훈련
            </button>
            <button
              type="button"
              className="btn"
              disabled={!isOwnerTurn}
              onClick={onOpenPersonnel}
              data-testid="open-personnel-modal-btn"
            >
              📜 인사 (탐색·포상·전출)
            </button>
            <button
              type="button"
              className="btn"
              disabled={!canAct || faction.ap < AP_COST.transport || friendlyCitiesCount < 2}
              onClick={onOpenTransport}
            >
              🐎 물자 수송
            </button>
          </div>
        </div>
      )}

      {/* Built Facilities Breakdown */}
      <div className="panel-section">
        <h3>
          <span>개발 구획 현황</span>
          <span style={{ fontWeight: 400, fontSize: 11 }}>
            건설 {builtPlots.length}/{city.plots.length}
          </span>
        </h3>
        {builtPlots.length === 0 ? (
          <div style={{ fontSize: 12, color: 'var(--ink-muted)' }}>
            아직 건설된 시설이 없습니다. [구획 건설]로 시장·농장·병영을 세우고 인접 합병으로 성을 발전시켜 보세요.
          </div>
        ) : (
          <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
            {builtPlots.map((p) => (
              <span key={`${p.coord.q},${p.coord.r}`} className="trait-chip">
                {FACILITY_LABELS[p.facility!.type]} Lv{p.facility!.level}
              </span>
            ))}
          </div>
        )}
      </div>

      {/* Stationed Officers with Large Portraits */}
      <div className="panel-section">
        <h3>
          <span>주둔 장수 ({stationedOfficers.length}명)</span>
          <span style={{ fontWeight: 400, fontSize: 11 }}>통/무/지/정/매 · 충성</span>
        </h3>
        <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
          {stationedOfficers.map((officer) => {
            const trait = getTraitDefinition(officer.traitId);
            return (
              <div
                key={officer.id}
                className="officer-row"
                style={{ opacity: officer.actedThisTurn || officer.woundedTurns > 0 ? 0.58 : 1 }}
              >
                <Portrait officer={officer} factionColor={faction.color} size={48} />
                <div style={{ flex: 1, minWidth: 0 }}>
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 4 }}>
                    <strong>
                      {officer.name}{' '}
                      <span style={{ fontWeight: 400, color: 'var(--ink-muted)', fontSize: 11 }}>
                        {officer.hanja}
                      </span>
                    </strong>
                    {trait && (
                      <span className="trait-chip" title={trait.summary}>
                        {trait.name}
                      </span>
                    )}
                  </div>
                  <div style={{ fontSize: 11, color: 'var(--ink-secondary)', marginTop: 2 }}>
                    통{officer.stats.lead} · 무{officer.stats.might} · 지{officer.stats.intel} · 정
                    {officer.stats.politics} · 매{officer.stats.charm}
                  </div>
                  <div style={{ fontSize: 10.5, color: 'var(--ink-muted)', marginTop: 1 }}>
                    충성 {officer.loyalty}
                    {officer.woundedTurns > 0
                      ? ` · 부상(${officer.woundedTurns}턴)`
                      : officer.actedThisTurn
                        ? ' · 이번 턴 행동 완료'
                        : ' · 명령 대기'}
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </>
  );
}
