import type {
  HexCoord,
  HexMapData,
  HexTile,
  OffsetCoord,
  TerrainType,
  UnitBranch,
  UnitState,
  WindDirection,
} from './types';

/**
 * Pointy-top axial directions in counter-clockwise order starting East:
 * 0: E, 1: NE, 2: NW, 3: W, 4: SW, 5: SE
 */
export const HEX_DIRECTIONS: readonly [
  HexCoord,
  HexCoord,
  HexCoord,
  HexCoord,
  HexCoord,
  HexCoord,
] = [
  { q: 1, r: 0 },
  { q: 1, r: -1 },
  { q: 0, r: -1 },
  { q: -1, r: 0 },
  { q: -1, r: 1 },
  { q: 0, r: 1 },
] as const;

export const WIND_LABELS: Record<WindDirection, string> = {
  0: '동풍',
  1: '북동풍',
  2: '북서풍',
  3: '서풍',
  4: '남서풍',
  5: '남동풍',
};

export function hexKey(coord: HexCoord): string {
  return `${coord.q},${coord.r}`;
}

export function parseHexKey(key: string): HexCoord {
  const parts = key.split(',');
  if (parts.length !== 2) {
    throw new Error(`Invalid hex key: ${key}`);
  }
  const q = Number(parts[0]);
  const r = Number(parts[1]);
  if (!Number.isInteger(q) || !Number.isInteger(r)) {
    throw new Error(`Invalid hex key coordinates: ${key}`);
  }
  return { q, r };
}

export function hexEqual(a: HexCoord, b: HexCoord): boolean {
  return a.q === b.q && a.r === b.r;
}

export function hexAdd(a: HexCoord, b: HexCoord): HexCoord {
  return { q: a.q + b.q, r: a.r + b.r };
}

export function hexSubtract(a: HexCoord, b: HexCoord): HexCoord {
  return { q: a.q - b.q, r: a.r - b.r };
}

export function hexScale(a: HexCoord, factor: number): HexCoord {
  return { q: a.q * factor, r: a.r * factor };
}

/**
 * Odd-r horizontal offset <-> Pointy-top Axial conversions.
 * Matches a clean rectangular 32x24 map layout on screen.
 */
export function offsetToAxial(col: number, row: number): HexCoord {
  const q = col - Math.floor((row - (row & 1)) / 2);
  return { q, r: row };
}

export function axialToOffset(coord: HexCoord): OffsetCoord {
  const col = coord.q + Math.floor((coord.r - (coord.r & 1)) / 2);
  return { col, row: coord.r };
}

export function hexDistance(a: HexCoord, b: HexCoord): number {
  const dq = a.q - b.q;
  const dr = a.r - b.r;
  const ds = -a.q - a.r - (-b.q - b.r);
  return Math.max(Math.abs(dq), Math.abs(dr), Math.abs(ds));
}

export function hexNeighbor(coord: HexCoord, direction: WindDirection): HexCoord {
  const d = HEX_DIRECTIONS[direction];
  return { q: coord.q + d.q, r: coord.r + d.r };
}

export function hexNeighbors(coord: HexCoord): HexCoord[] {
  return HEX_DIRECTIONS.map((d) => ({ q: coord.q + d.q, r: coord.r + d.r }));
}

export function hexDirectionIndex(from: HexCoord, to: HexCoord): WindDirection | null {
  const dq = to.q - from.q;
  const dr = to.r - from.r;
  for (let i = 0; i < HEX_DIRECTIONS.length; i += 1) {
    const dir = HEX_DIRECTIONS[i]!;
    if (dir.q === dq && dir.r === dr) {
      return i as WindDirection;
    }
  }
  return null;
}

export function hexRing(center: HexCoord, radius: number): HexCoord[] {
  if (radius < 0) return [];
  if (radius === 0) return [{ ...center }];

  const results: HexCoord[] = [];
  let current = hexAdd(center, hexScale(HEX_DIRECTIONS[4]!, radius));
  for (let dir = 0; dir < 6; dir += 1) {
    const step = HEX_DIRECTIONS[dir]!;
    for (let i = 0; i < radius; i += 1) {
      results.push(current);
      current = hexAdd(current, step);
    }
  }
  return results;
}

export function hexSpiral(center: HexCoord, maxRadius: number): HexCoord[] {
  const results: HexCoord[] = [];
  for (let r = 0; r <= maxRadius; r += 1) {
    results.push(...hexRing(center, r));
  }
  return results;
}

export function getTile(map: HexMapData, coord: HexCoord): HexTile | undefined {
  return map.tiles[hexKey(coord)];
}

export function isInMap(map: HexMapData, coord: HexCoord): boolean {
  return hexKey(coord) in map.tiles;
}

/**
 * Pure pointy-top hex <-> 2D pixel math (zero DOM dependency).
 */
export const SQRT3 = Math.sqrt(3);

export function axialToPixel(coord: HexCoord, hexSize: number): { x: number; y: number } {
  const x = hexSize * (SQRT3 * coord.q + (SQRT3 / 2) * coord.r);
  const y = hexSize * (1.5 * coord.r);
  return { x, y };
}

export function axialRound(fq: number, fr: number): HexCoord {
  const fs = -fq - fr;
  let rq = Math.round(fq);
  let rr = Math.round(fr);
  const rs = Math.round(fs);

  const qDiff = Math.abs(rq - fq);
  const rDiff = Math.abs(rr - fr);
  const sDiff = Math.abs(rs - fs);

  if (qDiff > rDiff && qDiff > sDiff) {
    rq = -rr - rs;
  } else if (rDiff > sDiff) {
    rr = -rq - rs;
  }
  return { q: rq, r: rr };
}

export function pixelToAxial(x: number, y: number, hexSize: number): HexCoord {
  const fq = ((SQRT3 / 3) * x - (1 / 3) * y) / hexSize;
  const fr = ((2 / 3) * y) / hexSize;
  return axialRound(fq, fr);
}

/**
 * Movement points per branch and terrain costs.
 */
export const BRANCH_BASE_MOVE: Record<UnitBranch, number> = {
  sword: 16,
  spear: 16,
  halberd: 16,
  bow: 14,
  cavalry: 24,
};

const BASE_TERRAIN_COST: Record<TerrainType, number> = {
  road: 3,
  plain: 4,
  plot: 4,
  city: 3,
  gate: 4,
  forest: 6,
  ford: 7,
  mountain: Infinity,
  river: Infinity,
};

export interface MoveCostOptions {
  branch: UnitBranch;
  ignoreForestPenalty?: boolean;
  ignoreFordPenalty?: boolean;
  allowMountain?: boolean;
  flatCostDelta?: number;
}

export function getTerrainMoveCost(terrain: TerrainType, options: MoveCostOptions): number {
  let cost = BASE_TERRAIN_COST[terrain];

  if (terrain === 'mountain' && options.allowMountain) {
    cost = 8;
  }

  if (!Number.isFinite(cost)) {
    return Infinity;
  }

  if (terrain === 'forest') {
    if (options.ignoreForestPenalty) {
      cost = 4;
    } else if (options.branch === 'cavalry') {
      cost = 9;
    }
  }

  if (terrain === 'ford' && options.ignoreFordPenalty) {
    cost = 4;
  }

  if (options.flatCostDelta) {
    cost = Math.max(2, cost + options.flatCostDelta);
  }

  return cost;
}

export interface MoveContext {
  map: HexMapData;
  units: readonly UnitState[];
  moverFactionId: string;
  moverUnitId?: string;
  branch: UnitBranch;
  moveBudget: number;
  ignoreZoc?: boolean;
  ignoreForestPenalty?: boolean;
  ignoreFordPenalty?: boolean;
  allowMountain?: boolean;
  flatCostDelta?: number;
  blockedEnemyCityCoords?: ReadonlySet<string>;
}

export interface ReachableHexInfo {
  coord: HexCoord;
  cost: number;
  parentKey: string | null;
  stoppedByZoc: boolean;
  canEndHere: boolean;
}

export function buildOccupancyMaps(
  units: readonly UnitState[],
  moverFactionId: string,
  moverUnitId?: string,
): {
  enemyUnitKeys: Set<string>;
  friendlyUnitKeys: Set<string>;
  enemyZocKeys: Set<string>;
} {
  const enemyUnitKeys = new Set<string>();
  const friendlyUnitKeys = new Set<string>();
  const enemyZocKeys = new Set<string>();

  for (const unit of units) {
    if (unit.troops <= 0) continue;
    if (moverUnitId && unit.id === moverUnitId) continue;

    const key = hexKey(unit.coord);
    if (unit.factionId === moverFactionId) {
      friendlyUnitKeys.add(key);
    } else {
      enemyUnitKeys.add(key);
      for (const n of hexNeighbors(unit.coord)) {
        enemyZocKeys.add(hexKey(n));
      }
    }
  }

  return { enemyUnitKeys, friendlyUnitKeys, enemyZocKeys };
}

export function isEnemyZocHex(
  coord: HexCoord,
  moverFactionId: string,
  units: readonly UnitState[],
): boolean {
  for (const unit of units) {
    if (unit.troops <= 0 || unit.factionId === moverFactionId) continue;
    if (hexDistance(coord, unit.coord) === 1) {
      return true;
    }
  }
  return false;
}

/**
 * Dijkstra reachability respecting terrain costs, unit blocking, and ZOC:
 * - Enemy unit hexes and enemy city hexes cannot be entered.
 * - Friendly unit hexes can be traversed, but movement cannot end on them.
 * - Entering an enemy ZOC hex stops further expansion from that hex unless ignoreZoc is set.
 * - Moving directly from one enemy ZOC hex to another enemy ZOC hex is disallowed unless ignoreZoc is set.
 */
export function computeReachableHexes(
  start: HexCoord,
  ctx: MoveContext,
): Map<string, ReachableHexInfo> {
  const results = new Map<string, ReachableHexInfo>();
  const startKey = hexKey(start);
  if (!isInMap(ctx.map, start)) {
    return results;
  }

  const { enemyUnitKeys, friendlyUnitKeys, enemyZocKeys } = buildOccupancyMaps(
    ctx.units,
    ctx.moverFactionId,
    ctx.moverUnitId,
  );

  const startInZoc = enemyZocKeys.has(startKey);
  results.set(startKey, {
    coord: { ...start },
    cost: 0,
    parentKey: null,
    stoppedByZoc: false,
    canEndHere: true,
  });

  // Simple priority queue (small budget <= ~30 hexes, O(V log V) via sorted insert or min scan)
  const frontier: Array<{ key: string; coord: HexCoord; cost: number; stoppedByZoc: boolean }> = [
    { key: startKey, coord: { ...start }, cost: 0, stoppedByZoc: false },
  ];

  const costOptions: MoveCostOptions = {
    branch: ctx.branch,
    ignoreForestPenalty: ctx.ignoreForestPenalty,
    ignoreFordPenalty: ctx.ignoreFordPenalty,
    allowMountain: ctx.allowMountain,
    flatCostDelta: ctx.flatCostDelta,
  };

  while (frontier.length > 0) {
    let bestIdx = 0;
    for (let i = 1; i < frontier.length; i += 1) {
      if (frontier[i]!.cost < frontier[bestIdx]!.cost) {
        bestIdx = i;
      }
    }
    const current = frontier.splice(bestIdx, 1)[0]!;
    const recorded = results.get(current.key);
    if (!recorded || current.cost > recorded.cost) continue;

    // If this non-start hex triggered a ZOC stop, we cannot continue expanding from it
    if (current.stoppedByZoc && !ctx.ignoreZoc) {
      continue;
    }

    const currentInZoc = current.key === startKey ? startInZoc : enemyZocKeys.has(current.key);

    for (const nextCoord of hexNeighbors(current.coord)) {
      const nextKey = hexKey(nextCoord);
      const tile = ctx.map.tiles[nextKey];
      if (!tile) continue;

      if (enemyUnitKeys.has(nextKey)) continue;
      if (ctx.blockedEnemyCityCoords?.has(nextKey)) continue;

      const stepCost = getTerrainMoveCost(tile.terrain, costOptions);
      if (!Number.isFinite(stepCost)) continue;

      const nextInZoc = enemyZocKeys.has(nextKey);
      // Disallow ZOC -> ZOC lateral slipping unless ignoreZoc
      if (!ctx.ignoreZoc && currentInZoc && nextInZoc) {
        continue;
      }

      const newCost = current.cost + stepCost;
      if (newCost > ctx.moveBudget) continue;

      const prevBest = results.get(nextKey);
      if (prevBest && prevBest.cost <= newCost) continue;

      const stoppedByZoc = !ctx.ignoreZoc && nextInZoc;
      const canEndHere = !friendlyUnitKeys.has(nextKey);

      results.set(nextKey, {
        coord: nextCoord,
        cost: newCost,
        parentKey: current.key,
        stoppedByZoc,
        canEndHere,
      });

      frontier.push({
        key: nextKey,
        coord: nextCoord,
        cost: newCost,
        stoppedByZoc,
      });
    }
  }

  return results;
}

/**
 * 목표까지 남은 이동 비용을 모든 칸에 대해 계산한다 (부대 배치는 무시, 지형과 통과 불가 거점만 반영).
 * 직선 거리와 달리 강과 산을 돌아가는 길을 알 수 있어, 여러 턴에 걸친 자동 행군의 기준으로 쓴다.
 */
export function computeTravelCostField(
  map: HexMapData,
  goal: HexCoord,
  options: MoveCostOptions & { blockedCoords?: ReadonlySet<string> },
): Map<string, number> {
  const goalKey = hexKey(goal);
  const field = new Map<string, number>();
  if (!map.tiles[goalKey]) return field;

  // 비용이 작은 정수이므로 비용별 묶음(bucket)으로 처리한다.
  const buckets: HexCoord[][] = [[{ ...goal }]];
  field.set(goalKey, 0);
  for (let cost = 0; cost < buckets.length; cost += 1) {
    for (const coord of buckets[cost] ?? []) {
      const key = hexKey(coord);
      if (field.get(key) !== cost) continue;
      // 이웃 칸에서 이 칸으로 들어오는 비용. 이 병과가 설 수 없는 칸이 목표면 옆 칸까지만 계산한다.
      const terrainCost = getTerrainMoveCost(map.tiles[key]!.terrain, options);
      const enterCost = Number.isFinite(terrainCost) ? terrainCost : 0;
      for (const next of hexNeighbors(coord)) {
        const nextKey = hexKey(next);
        const tile = map.tiles[nextKey];
        if (!tile || options.blockedCoords?.has(nextKey)) continue;
        if (!Number.isFinite(getTerrainMoveCost(tile.terrain, options))) continue;
        const total = cost + enterCost;
        const known = field.get(nextKey);
        if (known !== undefined && known <= total) continue;
        field.set(nextKey, total);
        (buckets[total] ??= []).push(next);
      }
    }
  }
  return field;
}

export interface PathResult {
  path: HexCoord[];
  cost: number;
  stoppedByZoc: boolean;
}

/**
 * Reconstruct exact valid path within a unit's movement budget using computeReachableHexes.
 */
export function findReachablePath(
  start: HexCoord,
  goal: HexCoord,
  ctx: MoveContext,
): PathResult | null {
  const reachable = computeReachableHexes(start, ctx);
  const goalKey = hexKey(goal);
  const target = reachable.get(goalKey);
  if (!target || !target.canEndHere) {
    return null;
  }

  const path: HexCoord[] = [];
  let cursorKey: string | null = goalKey;
  while (cursorKey !== null) {
    const node = reachable.get(cursorKey);
    if (!node) break;
    path.push(node.coord);
    cursorKey = node.parentKey;
  }
  path.reverse();

  return {
    path,
    cost: target.cost,
    stoppedByZoc: target.stoppedByZoc,
  };
}

/**
 * General A* shortest path across the whole map (used by AI and multi-turn march planning).
 * Respects terrain passability, enemy blocking, and ZOC constraints.
 */
export function findShortestPath(
  start: HexCoord,
  goal: HexCoord,
  ctx: Omit<MoveContext, 'moveBudget'> & { maxCost?: number; allowOccupiedGoal?: boolean },
): PathResult | null {
  const startKey = hexKey(start);
  const goalKey = hexKey(goal);
  if (!isInMap(ctx.map, start) || !isInMap(ctx.map, goal)) {
    return null;
  }
  if (startKey === goalKey) {
    return { path: [{ ...start }], cost: 0, stoppedByZoc: false };
  }

  const { enemyUnitKeys, friendlyUnitKeys, enemyZocKeys } = buildOccupancyMaps(
    ctx.units,
    ctx.moverFactionId,
    ctx.moverUnitId,
  );

  if (!ctx.allowOccupiedGoal) {
    if (enemyUnitKeys.has(goalKey) || friendlyUnitKeys.has(goalKey)) {
      return null;
    }
    if (ctx.blockedEnemyCityCoords?.has(goalKey)) {
      return null;
    }
  }

  const maxCost = ctx.maxCost ?? Infinity;
  const minStepHeuristic = 3; // road cost

  const gScore = new Map<string, number>([[startKey, 0]]);
  const parent = new Map<string, string | null>([[startKey, null]]);
  const closed = new Set<string>();
  const open: Array<{ key: string; coord: HexCoord; f: number; g: number }> = [
    {
      key: startKey,
      coord: { ...start },
      g: 0,
      f: hexDistance(start, goal) * minStepHeuristic,
    },
  ];

  const costOptions: MoveCostOptions = {
    branch: ctx.branch,
    ignoreForestPenalty: ctx.ignoreForestPenalty,
    ignoreFordPenalty: ctx.ignoreFordPenalty,
    allowMountain: ctx.allowMountain,
    flatCostDelta: ctx.flatCostDelta,
  };

  while (open.length > 0) {
    let bestIdx = 0;
    for (let i = 1; i < open.length; i += 1) {
      if (open[i]!.f < open[bestIdx]!.f) {
        bestIdx = i;
      }
    }
    const current = open.splice(bestIdx, 1)[0]!;
    if (closed.has(current.key)) continue;
    closed.add(current.key);

    if (current.key === goalKey) {
      const path: HexCoord[] = [];
      let cursor: string | null = goalKey;
      while (cursor !== null) {
        path.push(parseHexKey(cursor));
        cursor = parent.get(cursor) ?? null;
      }
      path.reverse();
      return {
        path,
        cost: current.g,
        stoppedByZoc: !ctx.ignoreZoc && enemyZocKeys.has(goalKey),
      };
    }

    const currentInZoc = enemyZocKeys.has(current.key);

    for (const nextCoord of hexNeighbors(current.coord)) {
      const nextKey = hexKey(nextCoord);
      if (closed.has(nextKey)) continue;

      const tile = ctx.map.tiles[nextKey];
      if (!tile) continue;

      const isGoal = nextKey === goalKey;
      if (!isGoal) {
        if (enemyUnitKeys.has(nextKey)) continue;
        if (ctx.blockedEnemyCityCoords?.has(nextKey)) continue;
      }

      const stepCost = getTerrainMoveCost(tile.terrain, costOptions);
      if (!Number.isFinite(stepCost)) continue;

      const nextInZoc = enemyZocKeys.has(nextKey);
      if (!ctx.ignoreZoc && currentInZoc && nextInZoc && !isGoal) {
        continue;
      }

      // Small ZOC penalty in multi-turn A* so units prefer non-ZOC corridors unless necessary
      const zocPenalty = !ctx.ignoreZoc && nextInZoc && !isGoal ? 4 : 0;
      const tentativeG = current.g + stepCost + zocPenalty;
      if (tentativeG > maxCost) continue;

      const prevG = gScore.get(nextKey);
      if (prevG !== undefined && prevG <= tentativeG) continue;

      gScore.set(nextKey, tentativeG);
      parent.set(nextKey, current.key);
      open.push({
        key: nextKey,
        coord: nextCoord,
        g: tentativeG,
        f: tentativeG + hexDistance(nextCoord, goal) * minStepHeuristic,
      });
    }
  }

  return null;
}
