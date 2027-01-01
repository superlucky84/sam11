import {
  getTile,
  hexDistance,
  hexKey,
  hexNeighbor,
  hexNeighbors,
  hexSpiral,
  isInMap,
} from './hex';
import { rollChance } from './rng';
import { evaluateFireModifiers, getUnitTraitIds } from './traits';
import type {
  FireTrapState,
  GameLogEntry,
  GameState,
  HexCoord,
  TerrainType,
  UnitState,
} from './types';

export const FIRE_TRAP_MORALE_COST = 10;
export const FIRE_CAST_MORALE_COST = 15;
export const FIRE_BASE_DURATION = 2;

const FLAMMABLE_TERRAINS = new Set<TerrainType>([
  'plain',
  'plot',
  'forest',
  'road',
  'ford',
  'gate',
]);

export function isFlammableTerrain(terrain: TerrainType): boolean {
  return FLAMMABLE_TERRAINS.has(terrain);
}

export interface FireChainUnitDamage {
  unitId: string;
  damage: number;
  moraleLoss: number;
  fatal: boolean;
}

export interface FireChainCityDamage {
  cityId: string;
  defenseDamage: number;
  troopsDamage: number;
}

export interface FireChainPreview {
  origin: HexCoord;
  ignitedCoords: HexCoord[];
  detonatedTrapIds: string[];
  unitDamages: FireChainUnitDamage[];
  cityDamages: FireChainCityDamage[];
  triggeredTraits: string[];
}

/**
 * Computes exact BFS wildfire + fire-trap chain detonation preview.
 * Shared by both UI preview overlay and actual fire execution (DESIGN.md Invariant #2).
 */
export function previewFireChain(
  state: GameState,
  origin: HexCoord,
  casterUnit?: UnitState,
): FireChainPreview {
  const originTile = getTile(state.map, origin);
  if (!originTile || !isFlammableTerrain(originTile.terrain)) {
    return {
      origin,
      ignitedCoords: [],
      detonatedTrapIds: [],
      unitDamages: [],
      cityDamages: [],
      triggeredTraits: [],
    };
  }

  const attackerTraits = casterUnit ? getUnitTraitIds(state, casterUnit) : [];
  const attackerFireMods = evaluateFireModifiers(attackerTraits, []);

  const ignitedKeys = new Set<string>();
  const ignitedCoords: HexCoord[] = [];
  const detonatedTrapIds: string[] = [];
  const detonatedTrapSet = new Set<string>();
  const trapByHex = new Map<string, FireTrapState>();
  const hitIntensityByKey = new Map<string, number>();

  for (const trap of Object.values(state.fireTraps)) {
    trapByHex.set(hexKey(trap.coord), trap);
  }

  const queue: HexCoord[] = [];

  const ignite = (coord: HexCoord, intensity: number): void => {
    const tile = getTile(state.map, coord);
    if (!tile || !isFlammableTerrain(tile.terrain)) return;
    const key = hexKey(coord);
    const prevIntensity = hitIntensityByKey.get(key) ?? 0;
    if (intensity > prevIntensity) {
      hitIntensityByKey.set(key, intensity);
    }
    if (!ignitedKeys.has(key)) {
      ignitedKeys.add(key);
      ignitedCoords.push({ ...coord });
      queue.push({ ...coord });
    }
  };

  // 1. Ignite origin
  ignite(origin, 1);

  // 2. Apply wind spread (1 tile downwind, +1 with wind_reader)
  const windSteps = 1 + attackerFireMods.windSpreadBonus;
  let windCursor = origin;
  for (let step = 0; step < windSteps; step += 1) {
    windCursor = hexNeighbor(windCursor, state.wind);
    const windTile = getTile(state.map, windCursor);
    if (!windTile || !isFlammableTerrain(windTile.terrain)) break;
    ignite(windCursor, 1);
  }

  // 3. BFS chain detonation through fire traps
  while (queue.length > 0) {
    const current = queue.shift()!;
    const key = hexKey(current);
    const trap = trapByHex.get(key);
    if (!trap || detonatedTrapSet.has(trap.id)) continue;

    detonatedTrapSet.add(trap.id);
    detonatedTrapIds.push(trap.id);

    const baseRadius = trap.kind === 'inferno' ? 2 : 1;
    const radius = baseRadius + attackerFireMods.chainRadiusBonus;
    const blastIntensity = trap.kind === 'inferno' ? 2.1 : 1.55;

    for (const blastCoord of hexSpiral(trap.coord, radius)) {
      if (!isInMap(state.map, blastCoord)) continue;
      ignite(blastCoord, blastIntensity);
    }
  }

  // 4. Optional chain_scheme propagation: ignite 1 extra adjacent enemy unit hex
  if (casterUnit && attackerFireMods.propagateCount > 0) {
    let remaining = attackerFireMods.propagateCount;
    for (const unit of Object.values(state.units)) {
      if (remaining <= 0) break;
      if (unit.troops <= 0 || unit.factionId === casterUnit.factionId) continue;
      const uKey = hexKey(unit.coord);
      if (ignitedKeys.has(uKey)) continue;
      const isAdjacentToIgnited = ignitedCoords.some((c) => hexDistance(c, unit.coord) === 1);
      if (isAdjacentToIgnited) {
        ignite(unit.coord, 1);
        remaining -= 1;
      }
    }
  }

  // 5. Compute unit and city damages on all ignited hexes
  const unitDamages: FireChainUnitDamage[] = [];
  const cityDamages: FireChainCityDamage[] = [];
  const allTriggered = new Set<string>(attackerFireMods.triggeredTraits);

  for (const unit of Object.values(state.units)) {
    if (unit.troops <= 0) continue;
    const key = hexKey(unit.coord);
    const intensity = hitIntensityByKey.get(key);
    if (!intensity) continue;

    const tile = getTile(state.map, unit.coord);
    const terrainMult = tile?.terrain === 'forest' ? 1.25 : 1.0;
    const defenderTraits = getUnitTraitIds(state, unit);
    const pairFireMods = evaluateFireModifiers(attackerTraits, defenderTraits);
    for (const t of pairFireMods.triggeredTraits) {
      allTriggered.add(t);
    }

    const baseDamage = 480 * intensity * terrainMult;
    const damage = Math.max(
      80,
      Math.round(
        baseDamage *
          pairFireMods.fireDamageMultiplier *
          pairFireMods.fireDamageTakenMultiplier,
      ),
    );
    const moraleLoss = Math.round(10 * intensity * pairFireMods.fireDamageTakenMultiplier);

    unitDamages.push({
      unitId: unit.id,
      damage,
      moraleLoss,
      fatal: unit.troops - damage <= 0,
    });
  }

  // Cities adjacent to detonated traps take splash scorch damage
  for (const city of Object.values(state.cities)) {
    const nearTrap = detonatedTrapIds.some((trapId) => {
      const trap = state.fireTraps[trapId];
      return trap ? hexDistance(trap.coord, city.coord) <= 1 : false;
    });
    if (nearTrap) {
      cityDamages.push({
        cityId: city.id,
        defenseDamage: Math.round(180 * attackerFireMods.fireDamageMultiplier),
        troopsDamage: Math.round(350 * attackerFireMods.fireDamageMultiplier),
      });
    }
  }

  return {
    origin,
    ignitedCoords,
    detonatedTrapIds,
    unitDamages,
    cityDamages,
    triggeredTraits: Array.from(allTriggered),
  };
}

export function placeFireTrap(
  state: GameState,
  unitId: string,
  targetCoord: HexCoord,
  kind: 'orb' | 'inferno',
): { ok: boolean; error?: string; trap?: FireTrapState } {
  const unit = state.units[unitId];
  if (!unit || unit.troops <= 0) {
    return { ok: false, error: '유효하지 않은 부대입니다.' };
  }
  if (unit.acted || unit.confusedTurns > 0) {
    return { ok: false, error: '이미 행동했거나 혼란 상태인 부대입니다.' };
  }
  if (hexDistance(unit.coord, targetCoord) !== 1) {
    return { ok: false, error: '화구는 인접한 1칸에만 설치할 수 있습니다.' };
  }
  const cost = kind === 'inferno' ? FIRE_TRAP_MORALE_COST + 5 : FIRE_TRAP_MORALE_COST;
  if (unit.morale < cost) {
    return { ok: false, error: `기력이 부족합니다 (필요: ${cost}).` };
  }

  const tile = getTile(state.map, targetCoord);
  if (!tile || !isFlammableTerrain(tile.terrain) || tile.terrain === 'gate') {
    return { ok: false, error: '화구를 설치할 수 없는 지형입니다.' };
  }

  const targetKey = hexKey(targetCoord);
  const occupied = Object.values(state.units).some(
    (u) => u.troops > 0 && hexKey(u.coord) === targetKey,
  );
  if (occupied) {
    return { ok: false, error: '부대가 위치한 칸에는 화구를 설치할 수 없습니다.' };
  }
  const existingTrap = Object.values(state.fireTraps).some(
    (t) => hexKey(t.coord) === targetKey,
  );
  if (existingTrap) {
    return { ok: false, error: '이미 화구가 설치된 칸입니다.' };
  }

  const trapId = `trap_${state.nextEntityId}`;
  state.nextEntityId += 1;
  const trap: FireTrapState = {
    id: trapId,
    coord: { ...targetCoord },
    factionId: unit.factionId,
    kind,
  };
  state.fireTraps[trapId] = trap;
  unit.morale = Math.max(0, unit.morale - cost);
  unit.acted = true;
  return { ok: true, trap };
}

export function executeFireIgnite(
  state: GameState,
  origin: HexCoord,
  casterUnit: UnitState | undefined,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  onUnitDestroyed: (unit: UnitState, destroyer?: UnitState) => void,
): FireChainPreview {
  const preview = previewFireChain(state, origin, casterUnit);
  if (preview.ignitedCoords.length === 0) {
    return preview;
  }

  // Remove detonated traps
  for (const trapId of preview.detonatedTrapIds) {
    delete state.fireTraps[trapId];
  }

  // Create or refresh fire tiles
  for (const coord of preview.ignitedCoords) {
    const key = hexKey(coord);
    const tile = getTile(state.map, coord);
    const isForest = tile?.terrain === 'forest';
    state.fires[key] = {
      coord: { ...coord },
      turnsRemaining: isForest ? FIRE_BASE_DURATION + 1 : FIRE_BASE_DURATION,
      intensity: preview.detonatedTrapIds.length > 0 ? 2 : 1,
    };
  }

  // Apply unit damages
  for (const dmg of preview.unitDamages) {
    const unit = state.units[dmg.unitId];
    if (!unit || unit.troops <= 0) continue;
    unit.troops = Math.max(0, unit.troops - dmg.damage);
    unit.morale = Math.max(0, unit.morale - dmg.moraleLoss);
    if (unit.troops <= 0) {
      onUnitDestroyed(unit, casterUnit);
    }
  }

  // Apply city splash damages
  for (const cityDmg of preview.cityDamages) {
    const city = state.cities[cityDmg.cityId];
    if (!city) continue;
    city.defense = Math.max(0, city.defense - cityDmg.defenseDamage);
    city.troops = Math.max(0, city.troops - cityDmg.troopsDamage);
  }

  const chainLabel =
    preview.detonatedTrapIds.length > 0
      ? `화구 ${preview.detonatedTrapIds.length}개 연쇄 폭발! `
      : '';
  pushLog(
    'fire',
    casterUnit?.factionId ?? null,
    `${chainLabel}총 ${preview.ignitedCoords.length}칸이 화염에 휩싸였습니다.`,
  );

  return preview;
}

/**
 * Called at the end of a full round (all factions finished) to burn standing units,
 * probabilistically spread downwind into adjacent forests/plains, and extinguish expired fires.
 */
export function advanceFiresOnRoundEnd(
  state: GameState,
  pushLog: (category: GameLogEntry['category'], factionId: string | null, message: string) => void,
  onUnitDestroyed: (unit: UnitState, destroyer?: UnitState) => void,
): void {
  const fireEntries = Object.entries(state.fires);
  if (fireEntries.length === 0) return;

  const newSpreads: HexCoord[] = [];

  for (const [key, fire] of fireEntries) {
    // Burn units standing inside active fire
    for (const unit of Object.values(state.units)) {
      if (unit.troops <= 0) continue;
      if (hexKey(unit.coord) === key) {
        const defenderTraits = getUnitTraitIds(state, unit);
        const fireMods = evaluateFireModifiers([], defenderTraits);
        const burnDamage = Math.round(240 * fire.intensity * fireMods.fireDamageTakenMultiplier);
        unit.troops = Math.max(0, unit.troops - burnDamage);
        unit.morale = Math.max(0, unit.morale - 5);
        if (unit.troops <= 0) {
          onUnitDestroyed(unit, undefined);
        }
      }
    }

    // Wind spread roll into downwind tile
    const downwind = hexNeighbor(fire.coord, state.wind);
    const downwindKey = hexKey(downwind);
    const downwindTile = getTile(state.map, downwind);
    if (
      downwindTile &&
      isFlammableTerrain(downwindTile.terrain) &&
      !state.fires[downwindKey]
    ) {
      const spreadChance = downwindTile.terrain === 'forest' ? 0.45 : 0.18;
      const roll = rollChance(state.rngState, spreadChance);
      state.rngState = roll.nextState;
      if (roll.hit) {
        newSpreads.push(downwind);
      }
    }

    fire.turnsRemaining -= 1;
    if (fire.turnsRemaining <= 0) {
      delete state.fires[key];
    }
  }

  for (const coord of newSpreads) {
    // If fire spreads onto an armed fire trap, trigger full chain!
    const key = hexKey(coord);
    const trap = Object.values(state.fireTraps).find((t) => hexKey(t.coord) === key);
    if (trap) {
      executeFireIgnite(state, coord, undefined, pushLog, onUnitDestroyed);
    } else if (!state.fires[key]) {
      state.fires[key] = {
        coord: { ...coord },
        turnsRemaining: 1,
        intensity: 1,
      };
    }
  }

  // Also check if any newly created fire is adjacent to an armed trap? No, only direct ignition triggers traps.
  void hexNeighbors;
}
