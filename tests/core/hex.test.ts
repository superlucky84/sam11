import { describe, expect, it } from 'vitest';
import {
  axialToOffset,
  axialToPixel,
  computeReachableHexes,
  findReachablePath,
  findShortestPath,
  getTerrainMoveCost,
  hexDirectionIndex,
  hexDistance,
  hexKey,
  hexNeighbors,
  hexRing,
  hexSpiral,
  isEnemyZocHex,
  offsetToAxial,
  parseHexKey,
  pixelToAxial,
} from '../../src/core/hex';
import type { HexMapData, HexTile, TerrainType, UnitState } from '../../src/core/types';

function createTestMap(
  width: number,
  height: number,
  overrides: Record<string, TerrainType> = {},
): HexMapData {
  const tiles: Record<string, HexTile> = {};
  for (let row = 0; row < height; row += 1) {
    for (let col = 0; col < width; col += 1) {
      const coord = offsetToAxial(col, row);
      const key = hexKey(coord);
      tiles[key] = {
        coord,
        terrain: overrides[`${col},${row}`] ?? 'plain',
      };
    }
  }
  return { width, height, tiles };
}

function makeUnit(
  id: string,
  factionId: string,
  col: number,
  row: number,
  branch: UnitState['branch'] = 'spear',
): UnitState {
  return {
    id,
    factionId,
    homeCityId: 'xuchang',
    coord: offsetToAxial(col, row),
    branch,
    officerIds: ['cao_cao'],
    troops: 5000,
    maxTroops: 5000,
    morale: 80,
    food: 1000,
    remainingMove: 16,
    acted: false,
    confusedTurns: 0,
  };
}

describe('core/hex geometry and coordinates', () => {
  it('roundtrips odd-r offset <-> axial coordinates across 32x24 grid', () => {
    for (let row = 0; row < 24; row += 1) {
      for (let col = 0; col < 32; col += 1) {
        const axial = offsetToAxial(col, row);
        const back = axialToOffset(axial);
        expect(back).toEqual({ col, row });
        expect(parseHexKey(hexKey(axial))).toEqual(axial);
      }
    }
  });

  it('computes accurate distances, neighbors, rings, spirals, and pixel roundtrips', () => {
    const origin = { q: 3, r: 4 };
    const neighbors = hexNeighbors(origin);
    expect(neighbors).toHaveLength(6);

    for (let i = 0; i < neighbors.length; i += 1) {
      const n = neighbors[i]!;
      expect(hexDistance(origin, n)).toBe(1);
      expect(hexDirectionIndex(origin, n)).toBe(i);
    }
    expect(hexDirectionIndex(origin, { q: 5, r: 4 })).toBeNull();

    expect(hexRing(origin, 0)).toHaveLength(1);
    expect(hexRing(origin, 1)).toHaveLength(6);
    expect(hexRing(origin, 2)).toHaveLength(12);
    expect(hexSpiral(origin, 2)).toHaveLength(1 + 6 + 12);

    const pixel = axialToPixel(origin, 32);
    expect(pixelToAxial(pixel.x + 2, pixel.y - 3, 32)).toEqual(origin);
  });
});

describe('core/hex terrain costs, ZOC, and pathfinding', () => {
  it('applies branch and trait modifiers to terrain move costs', () => {
    expect(getTerrainMoveCost('plain', { branch: 'spear' })).toBe(4);
    expect(getTerrainMoveCost('road', { branch: 'spear' })).toBe(3);
    expect(getTerrainMoveCost('forest', { branch: 'spear' })).toBe(6);
    expect(getTerrainMoveCost('forest', { branch: 'cavalry' })).toBe(9);
    expect(
      getTerrainMoveCost('forest', { branch: 'cavalry', ignoreForestPenalty: true }),
    ).toBe(4);
    expect(getTerrainMoveCost('ford', { branch: 'spear', ignoreFordPenalty: true })).toBe(4);
    expect(getTerrainMoveCost('mountain', { branch: 'spear' })).toBe(Infinity);
    expect(getTerrainMoveCost('mountain', { branch: 'spear', allowMountain: true })).toBe(8);
    expect(getTerrainMoveCost('river', { branch: 'cavalry', allowMountain: true })).toBe(
      Infinity,
    );
  });

  it('stops movement upon entering enemy ZOC and blocks lateral ZOC slipping', () => {
    // 1. Test ZOC-to-ZOC lateral slip when starting inside enemy ZOC
    const openMap = createTestMap(9, 7);
    const moverInZoc = makeUnit('u1', 'wei', 3, 3, 'cavalry'); // axial (2,3), adjacent to enemy (3,3)
    const enemy = makeUnit('e1', 'lu', 4, 3, 'spear'); // axial (3,3)
    const lateralZoc = offsetToAxial(4, 2); // axial (3,2), adjacent to BOTH mover and enemy

    expect(isEnemyZocHex(moverInZoc.coord, 'wei', [moverInZoc, enemy])).toBe(true);
    expect(isEnemyZocHex(lateralZoc, 'wei', [moverInZoc, enemy])).toBe(true);

    // Direct 1-step (cost 4) slip from (3,3) ZOC -> (4,2) ZOC is blocked
    const slipAttempt = computeReachableHexes(moverInZoc.coord, {
      map: openMap,
      units: [moverInZoc, enemy],
      moverFactionId: 'wei',
      moverUnitId: moverInZoc.id,
      branch: 'cavalry',
      moveBudget: 4,
    });
    expect(slipAttempt.has(hexKey(lateralZoc))).toBe(false);
    // Stepping OUT of ZOC to non-ZOC (2,3) IS allowed at cost 4
    expect(slipAttempt.has(hexKey(offsetToAxial(2, 3)))).toBe(true);

    // With ignoreZoc, direct slip (3,3) -> (4,2) succeeds at cost 4
    const ignoreZocSlip = computeReachableHexes(moverInZoc.coord, {
      map: openMap,
      units: [moverInZoc, enemy],
      moverFactionId: 'wei',
      moverUnitId: moverInZoc.id,
      branch: 'cavalry',
      moveBudget: 4,
      ignoreZoc: true,
    });
    expect(ignoreZocSlip.get(hexKey(lateralZoc))?.cost).toBe(4);
    expect(ignoreZocSlip.get(hexKey(lateralZoc))?.stoppedByZoc).toBe(false);

    // 2. Test entering ZOC stops further expansion through a narrow corridor
    const corridorMap = createTestMap(9, 7, {
      '2,2': 'mountain',
      '3,2': 'mountain',
      '4,2': 'mountain',
      '2,4': 'mountain',
      '3,4': 'mountain',
      '4,4': 'mountain',
    });
    const moverOutside = makeUnit('u2', 'wei', 2, 3, 'cavalry');
    const corridorEnemy = makeUnit('e2', 'lu', 4, 2, 'spear'); // north of corridor (3,3) is in its ZOC
    const zocGate = offsetToAxial(3, 3);
    const pastGate = offsetToAxial(4, 3);

    const corridorReachable = computeReachableHexes(moverOutside.coord, {
      map: corridorMap,
      units: [moverOutside, corridorEnemy],
      moverFactionId: 'wei',
      moverUnitId: moverOutside.id,
      branch: 'cavalry',
      moveBudget: 16,
    });

    // Can enter zocGate (3,3) at cost 4 and stops there; cannot continue to pastGate (4,3)
    expect(corridorReachable.get(hexKey(zocGate))?.stoppedByZoc).toBe(true);
    expect(corridorReachable.has(hexKey(pastGate))).toBe(false);

    // With ignoreZoc, can pass right through (3,3) to (4,3)
    const corridorBypass = computeReachableHexes(moverOutside.coord, {
      map: corridorMap,
      units: [moverOutside, corridorEnemy],
      moverFactionId: 'wei',
      moverUnitId: moverOutside.id,
      branch: 'cavalry',
      moveBudget: 16,
      ignoreZoc: true,
    });
    expect(corridorBypass.get(hexKey(pastGate))?.cost).toBe(8);
  });

  it('allows passing through friendly units without ending on them', () => {
    const map = createTestMap(7, 5);
    const mover = makeUnit('u1', 'wei', 1, 2, 'spear');
    const ally = makeUnit('u2', 'wei', 2, 2, 'spear');
    const goal = offsetToAxial(3, 2);

    const reachable = computeReachableHexes(mover.coord, {
      map,
      units: [mover, ally],
      moverFactionId: 'wei',
      moverUnitId: mover.id,
      branch: 'spear',
      moveBudget: 12,
    });

    expect(reachable.get(hexKey(ally.coord))?.canEndHere).toBe(false);
    expect(reachable.get(hexKey(goal))?.canEndHere).toBe(true);

    const pathToAlly = findReachablePath(mover.coord, ally.coord, {
      map,
      units: [mover, ally],
      moverFactionId: 'wei',
      moverUnitId: mover.id,
      branch: 'spear',
      moveBudget: 12,
    });
    expect(pathToAlly).toBeNull();

    const pathPastAlly = findReachablePath(mover.coord, goal, {
      map,
      units: [mover, ally],
      moverFactionId: 'wei',
      moverUnitId: mover.id,
      branch: 'spear',
      moveBudget: 12,
    });
    expect(pathPastAlly).not.toBeNull();
    expect(pathPastAlly?.path).toHaveLength(3);
  });

  it('routes A* shortest path around impassable rivers via a ford', () => {
    const overrides: Record<string, TerrainType> = {
      '3,0': 'river',
      '3,1': 'river',
      '3,2': 'river',
      '3,3': 'river',
      '3,4': 'ford',
    };
    const map = createTestMap(7, 5, overrides);
    const start = offsetToAxial(1, 1);
    const goal = offsetToAxial(5, 1);

    const path = findShortestPath(start, goal, {
      map,
      units: [],
      moverFactionId: 'wei',
      branch: 'spear',
    });

    expect(path).not.toBeNull();
    expect(path!.path[0]).toEqual(start);
    expect(path!.path[path!.path.length - 1]).toEqual(goal);
    const crossedFord = path!.path.some((c) => hexKey(c) === hexKey(offsetToAxial(3, 4)));
    expect(crossedFord).toBe(true);
    const steppedRiver = path!.path.some((c) => map.tiles[hexKey(c)]?.terrain === 'river');
    expect(steppedRiver).toBe(false);
  });
});
