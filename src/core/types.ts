export type TerrainType =
  | 'plain'
  | 'forest'
  | 'mountain'
  | 'river'
  | 'ford'
  | 'road'
  | 'city'
  | 'gate'
  | 'plot';

export type UnitBranch = 'sword' | 'spear' | 'halberd' | 'bow' | 'cavalry';

export type AptitudeGrade = 'S' | 'A' | 'B' | 'C';

export type FacilityType = 'market' | 'farm' | 'barracks' | 'smith' | 'stable';

export type WindDirection = 0 | 1 | 2 | 3 | 4 | 5;

export type TraitCategory =
  | 'combat'
  | 'tactic'
  | 'strategy'
  | 'mobility'
  | 'domestic'
  | 'support';

export type TraitHookName =
  | 'onTurnStart'
  | 'onDomesticYield'
  | 'onMoveCost'
  | 'onAttackCalc'
  | 'onDefenseCalc'
  | 'onTacticCheck'
  | 'onFireSpread'
  | 'onCapture';

export interface HexCoord {
  q: number;
  r: number;
}

export interface OffsetCoord {
  col: number;
  row: number;
}

export interface TraitDefinition {
  id: string;
  name: string;
  hanja: string;
  category: TraitCategory;
  hooks: TraitHookName[];
  summary: string;
  params: Record<string, number | string | boolean>;
}

export interface OfficerStats {
  lead: number; // 통솔 (1~100)
  might: number; // 무력 (1~100)
  intel: number; // 지력 (1~100)
  politics: number; // 정치 (1~100)
  charm: number; // 매력 (1~100)
}

export type BranchAptitudes = Record<UnitBranch, AptitudeGrade>;

export interface OfficerDefinition {
  id: string;
  name: string;
  hanja: string;
  courtesyName: string;
  factionId: string | null;
  cityId: string;
  stats: OfficerStats;
  aptitudes: BranchAptitudes;
  traitId: string;
  loyalty: number;
  portraitKey?: string;
}

export interface OfficerState extends OfficerDefinition {
  actedThisTurn: boolean;
  unitId: string | null;
  woundedTurns: number;
}

export interface FactionDefinition {
  id: string;
  name: string;
  shortName: string;
  leaderId: string;
  color: string;
  accentColor: string;
  isPlayerDefault?: boolean;
}

export interface FactionState extends FactionDefinition {
  ap: number;
  maxAp: number;
  isPlayer: boolean;
  eliminated: boolean;
}

export interface FacilityState {
  type: FacilityType;
  level: 1 | 2 | 3;
}

export interface DevelopmentPlot {
  coord: HexCoord;
  facility: FacilityState | null;
}

export interface CityDefinition {
  id: string;
  name: string;
  hanja: string;
  coord: HexCoord;
  factionId: string;
  gold: number;
  food: number;
  troops: number;
  morale: number;
  order: number; // 치안 (0~100)
  defense: number;
  maxDefense: number;
  weapons: Record<Exclude<UnitBranch, 'sword'>, number>;
  plotCoords: HexCoord[];
}

export interface CityState extends Omit<CityDefinition, 'plotCoords'> {
  plots: DevelopmentPlot[];
}

export type UnitOrder =
  | { kind: 'attack_city'; targetCityId: string }
  | { kind: 'destroy_unit'; targetUnitId: string }
  | { kind: 'move_to'; coord: HexCoord }
  | { kind: 'enter_city'; targetCityId: string };

export interface UnitState {
  id: string;
  factionId: string;
  homeCityId: string;
  coord: HexCoord;
  branch: UnitBranch;
  officerIds: string[]; // [주장, 부장1?, 부장2?]
  troops: number;
  maxTroops: number;
  morale: number; // 기력 (0~100)
  food: number;
  remainingMove: number; // 이번 턴 잔여 이동력
  acted: boolean;
  confusedTurns: number;
  order?: UnitOrder | null;
  /** 이번 턴에 직접 이동하기 전 위치. 값이 있으면 이동을 마친 상태이며 이동 취소에 쓴다. */
  moveOrigin?: { coord: HexCoord; remainingMove: number } | null;
}

export interface FireTileState {
  coord: HexCoord;
  turnsRemaining: number;
  intensity: 1 | 2;
}

export interface FireTrapState {
  id: string;
  coord: HexCoord;
  factionId: string;
  kind: 'orb' | 'inferno';
}

export interface HexTile {
  coord: HexCoord;
  terrain: TerrainType;
  cityId?: string;
  gateId?: string;
}

export interface GateDefinition {
  id: string;
  name: string;
  hanja: string;
  coord: HexCoord;
  defense: number;
  maxDefense: number;
}

export interface HexMapData {
  width: number;
  height: number;
  tiles: Record<string, HexTile>;
}

export interface ScenarioDefinition {
  id: string;
  name: string;
  year: number;
  month: number;
  decade: 1 | 2 | 3; // 1: 상순, 2: 중순, 3: 하순
  description: string;
  mapWidth: number;
  mapHeight: number;
  tiles: HexTile[];
  gates: GateDefinition[];
  factions: FactionDefinition[];
  cities: CityDefinition[];
  officers: OfficerDefinition[];
}

export interface GameLogEntry {
  id: number;
  turn: number;
  year: number;
  month: number;
  decade: 1 | 2 | 3;
  factionId: string | null;
  category: 'system' | 'domestic' | 'combat' | 'fire' | 'capture';
  message: string;
}

export interface GameState {
  version: number;
  scenarioId: string;
  seed: number;
  rngState: number;
  turn: number;
  year: number;
  month: number;
  decade: 1 | 2 | 3;
  wind: WindDirection;
  activeFactionIndex: number;
  factionOrder: string[];
  map: HexMapData;
  factions: Record<string, FactionState>;
  cities: Record<string, CityState>;
  officers: Record<string, OfficerState>;
  units: Record<string, UnitState>;
  fires: Record<string, FireTileState>;
  fireTraps: Record<string, FireTrapState>;
  winnerFactionId: string | null;
  nextEntityId: number;
  logs: GameLogEntry[];
}

export type CommandVisualEvent =
  | {
      kind: 'move';
      unitId: string;
      factionId: string;
      branch: UnitBranch;
      leaderName: string;
      path: HexCoord[];
      stoppedByZoc: boolean;
    }
  | {
      kind: 'attack';
      attackerId: string;
      attackerFactionId: string;
      attackerBranch: UnitBranch;
      leaderOfficerId: string;
      leaderName: string;
      attackerCoord: HexCoord;
      defenderCoord: HexCoord;
      damage: number;
      counterDamage: number;
      crit: boolean;
      tacticId?: string;
      tacticName?: string;
      tacticSucceeded: boolean;
      forcedMoveTo: HexCoord | null;
    }
  | {
      kind: 'siege';
      attackerId: string;
      attackerFactionId: string;
      leaderOfficerId: string;
      leaderName: string;
      attackerCoord: HexCoord;
      cityCoord: HexCoord;
      cityName: string;
      defenseDamage: number;
      troopsDamage: number;
      captured: boolean;
    }
  | {
      kind: 'fire';
      origin: HexCoord;
      ignitedCoords: HexCoord[];
      detonatedTraps: HexCoord[];
      factionId: string | null;
    };
