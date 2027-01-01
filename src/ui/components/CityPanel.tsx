import { useState } from 'react';
import {
  AP_COST,
  calculateCityMonthlyYield,
  FACILITY_BUILD_GOLD,
  FACILITY_LABELS,
  getMergeablePlotPairs,
  getTraitDefinition,
  MERGE_GOLD_COST,
  PATROL_GOLD_COST,
  RECRUIT_GOLD_COST,
  TRAIN_GOLD_COST,
  type CityState,
  type FacilityType,
  type GameCommand,
  type GameState,
} from '../../core';
import { Portrait } from './Portrait';

const FACILITY_TYPES: FacilityType[] = ['market', 'farm', 'barracks', 'smith', 'stable'];

interface CityPanelProps {
  state: GameState;
  city: CityState;
  isOwnerTurn: boolean;
  onCommand: (cmd: GameCommand) => void;
  onOpenMarch: () => void;
  onOpenTransport: () => void;
}

export function CityPanel({
  state,
  city,
  isOwnerTurn,
  onCommand,
  onOpenMarch,
  onOpenTransport,
}: CityPanelProps) {
  const [buildType, setBuildType] = useState<FacilityType>('market');
  const faction = state.factions[city.factionId]!;
  const monthly = calculateCityMonthlyYield(state, city);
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

  return (
    <>
      <div className="panel-section">
        <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: 8 }}>
          <div>
            <h2 className="serif-title" style={{ margin: 0, fontSize: 20 }}>
              {city.name} <span style={{ fontSize: 14, color: 'var(--ink-muted)' }}>{city.hanja}</span>
            </h2>
            <div style={{ fontSize: 12, color: faction.color, fontWeight: 700 }}>{faction.name}</div>
          </div>
          <div style={{ textAlign: 'right', fontSize: 11, color: 'var(--ink-secondary)' }}>
            <div>대기 장수 {idleOfficersCount}/{stationedOfficers.length}명</div>
            <div>개발 구획 {builtPlots.length}/{city.plots.length}</div>
          </div>
        </div>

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
            gap: 8,
            flexWrap: 'wrap',
            marginTop: 8,
            fontSize: 11,
            color: 'var(--ink-secondary)',
          }}
        >
          <span>창 {city.weapons.spear.toLocaleString()}</span>
          <span>극 {city.weapons.halberd.toLocaleString()}</span>
          <span>노 {city.weapons.bow.toLocaleString()}</span>
          <span>마 {city.weapons.cavalry.toLocaleString()}</span>
        </div>
      </div>

      {isOwnerTurn && (
        <div className="panel-section">
          <h3>
            <span>군사 · 내정 명령</span>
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
              부대 출진 (AP {AP_COST.march})
            </button>
            <button
              type="button"
              className="btn"
              disabled={!canAct || faction.ap < AP_COST.recruit || city.gold < RECRUIT_GOLD_COST}
              onClick={() => onCommand({ type: 'recruit', cityId: city.id })}
            >
              모병 ({RECRUIT_GOLD_COST}금)
            </button>
            <button
              type="button"
              className="btn"
              disabled={
                !canAct ||
                faction.ap < AP_COST.train ||
                city.gold < TRAIN_GOLD_COST ||
                city.morale >= 100
              }
              onClick={() => onCommand({ type: 'train', cityId: city.id })}
            >
              훈련 ({TRAIN_GOLD_COST}금)
            </button>
            <button
              type="button"
              className="btn"
              disabled={
                !canAct ||
                faction.ap < AP_COST.patrol ||
                city.gold < PATROL_GOLD_COST ||
                city.order >= 100
              }
              onClick={() => onCommand({ type: 'patrol', cityId: city.id })}
            >
              치안 ({PATROL_GOLD_COST}금)
            </button>
            <button
              type="button"
              className="btn"
              style={{ gridColumn: '1 / -1' }}
              disabled={!canAct || faction.ap < AP_COST.transport || friendlyCitiesCount < 2}
              onClick={onOpenTransport}
            >
              아군 도시로 물자 수송 (AP {AP_COST.transport})
            </button>
          </div>
        </div>
      )}

      {isOwnerTurn && (
        <div className="panel-section">
          <h3>
            <span>개발 구획 건설 &amp; 인접 흡수 합병</span>
            <span style={{ fontWeight: 400, fontSize: 11 }}>빈 구획 {emptyPlots.length}칸</span>
          </h3>

          <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap', marginBottom: 8 }}>
            {FACILITY_TYPES.map((ft) => (
              <button
                key={ft}
                type="button"
                className={`btn ${buildType === ft ? 'btn-active' : ''}`}
                style={{ padding: '4px 7px', fontSize: 11 }}
                onClick={() => setBuildType(ft)}
              >
                {FACILITY_LABELS[ft]} ({FACILITY_BUILD_GOLD[ft]})
              </button>
            ))}
          </div>

          <button
            type="button"
            className="btn"
            style={{ width: '100%', marginBottom: 8 }}
            disabled={
              !canAct ||
              emptyPlots.length === 0 ||
              faction.ap < AP_COST.buildFacility ||
              city.gold < FACILITY_BUILD_GOLD[buildType]
            }
            data-testid="build-facility-btn"
            onClick={() => {
              // Smartly pick an empty plot adjacent to an existing same-type facility to enable absorption merge!
              const adjacentMatch = emptyPlots.find((ep) =>
                builtPlots.some(
                  (bp) =>
                    bp.facility?.type === buildType &&
                    bp.facility.level < 3 &&
                    Math.max(
                      Math.abs(ep.coord.q - bp.coord.q),
                      Math.abs(ep.coord.r - bp.coord.r),
                      Math.abs(-ep.coord.q - ep.coord.r - (-bp.coord.q - bp.coord.r)),
                    ) === 1,
                ),
              );
              const chosen = adjacentMatch ?? emptyPlots[0];
              if (chosen) {
                onCommand({
                  type: 'build_facility',
                  cityId: city.id,
                  plotCoord: chosen.coord,
                  facilityType: buildType,
                });
              }
            }}
          >
            {FACILITY_LABELS[buildType]} Lv1 건설 (인접 우선 · AP {AP_COST.buildFacility})
          </button>

          {mergePairs.length > 0 && (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 5, marginBottom: 8 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: 'var(--cinnabar)' }}>
                인접 시설 흡수 합병 가능 ({mergePairs.length}쌍)
              </div>
              {mergePairs.slice(0, 3).map((pair, idx) => (
                <div key={idx} className="plot-item" style={{ borderColor: '#c9887a' }}>
                  <span>
                    <strong>{FACILITY_LABELS[pair.facilityType]}</strong> → Lv{pair.resultLevel} 합병
                  </span>
                  <button
                    type="button"
                    className="btn btn-primary"
                    style={{ padding: '3px 8px', fontSize: 11 }}
                    disabled={
                      !canAct ||
                      faction.ap < AP_COST.mergeFacilities ||
                      city.gold < MERGE_GOLD_COST
                    }
                    data-testid={`merge-facility-btn-${idx}`}
                    onClick={() =>
                      onCommand({
                        type: 'merge_facilities',
                        cityId: city.id,
                        targetCoord: pair.target,
                        sourceCoord: pair.source,
                      })
                    }
                  >
                    흡수 합병 ({MERGE_GOLD_COST}금)
                  </button>
                </div>
              ))}
            </div>
          )}

          {builtPlots.length > 0 && (
            <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
              {builtPlots.map((p) => (
                <span key={`${p.coord.q},${p.coord.r}`} className="trait-chip">
                  {FACILITY_LABELS[p.facility!.type]} Lv{p.facility!.level}
                </span>
              ))}
            </div>
          )}
        </div>
      )}

      <div className="panel-section">
        <h3>
          <span>주둔 장수 ({stationedOfficers.length}명)</span>
          <span style={{ fontWeight: 400, fontSize: 11 }}>통/무/지/정</span>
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
                <Portrait officer={officer} factionColor={faction.color} size={42} />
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
                    {officer.stats.politics}
                    {officer.woundedTurns > 0
                      ? ` · 부상(${officer.woundedTurns}턴)`
                      : officer.actedThisTurn
                        ? ' · 행동완료'
                        : ''}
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
