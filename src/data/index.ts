import traitsRaw from './traits.json';
import officersRaw from './officers.json';
import dispositionsRaw from './dispositions.json';
import scenarioRaw from './scenario-zhongyuan.json';
import { hexKey, hexDistance } from '../core/hex';
import type {
  AptitudeGrade,
  CityDefinition,
  DispositionDefinition,
  DispositionId,
  FactionDefinition,
  GateDefinition,
  HexMapData,
  HexTile,
  OfficerDefinition,
  ScenarioDefinition,
  TerrainType,
  TraitCategory,
  TraitDefinition,
  TraitHookName,
  UnitBranch,
} from '../core/types';

interface RawScenarioFile {
  id: string;
  name: string;
  year: number;
  month: number;
  decade: 1 | 2 | 3;
  description: string;
  mapWidth: number;
  mapHeight: number;
  tiles: HexTile[];
  gates: GateDefinition[];
  factions: FactionDefinition[];
  cities: CityDefinition[];
  officerIds: string[];
}

export const TRAITS: readonly TraitDefinition[] = traitsRaw as unknown as TraitDefinition[];
export const OFFICERS: readonly OfficerDefinition[] = officersRaw as unknown as OfficerDefinition[];

export const DISPOSITIONS: readonly DispositionDefinition[] =
  dispositionsRaw as unknown as DispositionDefinition[];

export const DISPOSITION_MAP: ReadonlyMap<DispositionId, DispositionDefinition> = new Map(
  DISPOSITIONS.map((disposition) => [disposition.id, disposition]),
);

export const TRAIT_MAP: ReadonlyMap<string, TraitDefinition> = new Map(
  TRAITS.map((trait) => [trait.id, trait]),
);

export const OFFICER_MAP: ReadonlyMap<string, OfficerDefinition> = new Map(
  OFFICERS.map((officer) => [officer.id, officer]),
);

export function loadZhongyuanScenario(): ScenarioDefinition {
  const raw = scenarioRaw as RawScenarioFile;
  const officers: OfficerDefinition[] = raw.officerIds.map((id) => {
    const found = OFFICER_MAP.get(id);
    if (!found) {
      throw new Error(`Scenario references unknown officerId: ${id}`);
    }
    return found;
  });

  return {
    id: raw.id,
    name: raw.name,
    year: raw.year,
    month: raw.month,
    decade: raw.decade,
    description: raw.description,
    mapWidth: raw.mapWidth,
    mapHeight: raw.mapHeight,
    tiles: raw.tiles,
    gates: raw.gates,
    factions: raw.factions,
    cities: raw.cities,
    officers,
  };
}

export function buildHexMapData(scenario: ScenarioDefinition): HexMapData {
  const tiles: Record<string, HexTile> = {};
  for (const tile of scenario.tiles) {
    tiles[hexKey(tile.coord)] = tile;
  }
  return {
    width: scenario.mapWidth,
    height: scenario.mapHeight,
    tiles,
  };
}

const VALID_TERRAINS = new Set<TerrainType>([
  'plain',
  'forest',
  'mountain',
  'river',
  'ford',
  'road',
  'city',
  'gate',
  'plot',
]);

const VALID_BRANCHES: readonly UnitBranch[] = ['sword', 'spear', 'halberd', 'bow', 'cavalry'];
const VALID_APTITUDES = new Set<AptitudeGrade>(['S', 'A', 'B', 'C']);
const VALID_TRAIT_CATEGORIES = new Set<TraitCategory>([
  'combat',
  'tactic',
  'strategy',
  'mobility',
  'domestic',
  'support',
]);
const VALID_TRAIT_HOOKS = new Set<TraitHookName>([
  'onTurnStart',
  'onDomesticYield',
  'onMoveCost',
  'onAttackCalc',
  'onDefenseCalc',
  'onTacticCheck',
  'onFireSpread',
  'onCapture',
]);

export function validateScenarioData(
  scenario: ScenarioDefinition,
  traits: readonly TraitDefinition[],
): string[] {
  const errors: string[] = [];

  // 1. Validate traits
  const traitIds = new Set<string>();
  for (const trait of traits) {
    if (traitIds.has(trait.id)) {
      errors.push(`Duplicate trait id: ${trait.id}`);
    }
    traitIds.add(trait.id);

    if (!VALID_TRAIT_CATEGORIES.has(trait.category)) {
      errors.push(`Invalid trait category on ${trait.id}: ${trait.category}`);
    }
    if (trait.hooks.length === 0) {
      errors.push(`Trait ${trait.id} has no event hooks`);
    }
    for (const hook of trait.hooks) {
      if (!VALID_TRAIT_HOOKS.has(hook)) {
        errors.push(`Invalid trait hook on ${trait.id}: ${hook}`);
      }
    }
  }

  // 2. Validate map tiles
  const expectedTiles = scenario.mapWidth * scenario.mapHeight;
  if (scenario.tiles.length !== expectedTiles) {
    errors.push(`Expected ${expectedTiles} tiles, got ${scenario.tiles.length}`);
  }
  const tileMap = new Map<string, HexTile>();
  for (const tile of scenario.tiles) {
    const key = hexKey(tile.coord);
    if (tileMap.has(key)) {
      errors.push(`Duplicate tile coordinate: ${key}`);
    }
    if (!VALID_TERRAINS.has(tile.terrain)) {
      errors.push(`Invalid terrain at ${key}: ${tile.terrain}`);
    }
    tileMap.set(key, tile);
  }

  // 3. Validate factions
  const factionIds = new Set<string>();
  for (const faction of scenario.factions) {
    if (factionIds.has(faction.id)) {
      errors.push(`Duplicate faction id: ${faction.id}`);
    }
    factionIds.add(faction.id);
  }

  // 4. Validate cities and plots
  const cityMap = new Map<string, CityDefinition>();
  const claimedPlots = new Set<string>();
  for (const city of scenario.cities) {
    if (cityMap.has(city.id)) {
      errors.push(`Duplicate city id: ${city.id}`);
    }
    cityMap.set(city.id, city);

    if (!factionIds.has(city.factionId)) {
      errors.push(`City ${city.id} references unknown faction ${city.factionId}`);
    }
    const cityTile = tileMap.get(hexKey(city.coord));
    if (!cityTile || cityTile.terrain !== 'city' || cityTile.cityId !== city.id) {
      errors.push(`City ${city.id} tile mismatch at ${hexKey(city.coord)}`);
    }
    if (city.plotCoords.length < 10 || city.plotCoords.length > 14) {
      errors.push(`City ${city.id} plot count ${city.plotCoords.length} outside [10, 14]`);
    }

    for (const plotCoord of city.plotCoords) {
      const pKey = hexKey(plotCoord);
      if (claimedPlots.has(pKey)) {
        errors.push(`Plot ${pKey} claimed by multiple cities`);
      }
      claimedPlots.add(pKey);
      const plotTile = tileMap.get(pKey);
      if (!plotTile || plotTile.terrain !== 'plot' || plotTile.cityId !== city.id) {
        errors.push(`Plot mismatch for ${city.id} at ${pKey}`);
      }
      const dist = hexDistance(city.coord, plotCoord);
      if (dist < 1 || dist > 2) {
        errors.push(`Plot ${pKey} for ${city.id} is at distance ${dist} (expected 1..2)`);
      }
    }
  }

  // 5. Validate gates
  for (const gate of scenario.gates) {
    const gKey = hexKey(gate.coord);
    const gateTile = tileMap.get(gKey);
    if (!gateTile || gateTile.terrain !== 'gate' || gateTile.gateId !== gate.id) {
      errors.push(`Gate ${gate.id} tile mismatch at ${gKey}`);
    }
  }

  // 6. Validate officers
  const officerMap = new Map<string, OfficerDefinition>();
  for (const officer of scenario.officers) {
    if (officerMap.has(officer.id)) {
      errors.push(`Duplicate officer id: ${officer.id}`);
    }
    officerMap.set(officer.id, officer);

    if (!traitIds.has(officer.traitId)) {
      errors.push(`Officer ${officer.id} references unknown trait ${officer.traitId}`);
    }
    if (!DISPOSITION_MAP.has(officer.disposition)) {
      errors.push(`Officer ${officer.id} has unknown disposition ${officer.disposition}`);
    }
    if (officer.factionId !== null && !factionIds.has(officer.factionId)) {
      errors.push(`Officer ${officer.id} references unknown faction ${officer.factionId}`);
    }
    const city = cityMap.get(officer.cityId);
    if (!city) {
      errors.push(`Officer ${officer.id} references unknown city ${officer.cityId}`);
    } else if (officer.factionId !== null && city.factionId !== officer.factionId) {
      errors.push(
        `Officer ${officer.id} faction (${officer.factionId}) does not match city ${city.id} faction (${city.factionId})`,
      );
    }

    const statValues = Object.values(officer.stats);
    for (const v of statValues) {
      if (!Number.isInteger(v) || v < 1 || v > 100) {
        errors.push(`Officer ${officer.id} has out-of-range stat: ${v}`);
      }
    }

    for (const branch of VALID_BRANCHES) {
      if (!VALID_APTITUDES.has(officer.aptitudes[branch])) {
        errors.push(`Officer ${officer.id} has invalid aptitude for ${branch}`);
      }
    }
  }

  // 7. Validate faction leaders
  for (const faction of scenario.factions) {
    const leader = officerMap.get(faction.leaderId);
    if (!leader || leader.factionId !== faction.id) {
      errors.push(`Faction ${faction.id} has invalid leaderId ${faction.leaderId}`);
    }
  }

  return errors;
}
