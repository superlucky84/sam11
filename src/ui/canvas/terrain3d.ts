import * as THREE from 'three';
import {
  axialToPixel,
  getTile,
  hexNeighbors,
  pixelToAxial,
  type CityState,
  type FacilityType,
  type HexCoord,
  type HexMapData,
  type OfficerState,
  type TerrainType,
  type UnitBranch,
} from '../../core';

export const HEX_RADIUS_3D = 1.65;
export const WATER_LEVEL = -0.34;

export function hexToWorld3D(coord: HexCoord): { x: number; z: number } {
  const p = axialToPixel(coord, HEX_RADIUS_3D);
  return { x: p.x, z: p.y };
}

export function world3DToHex(wx: number, wz: number): HexCoord {
  return pixelToAxial(wx, wz, HEX_RADIUS_3D);
}

// Fast deterministic 2D hash & value noise for natural Chinese mountain ridges and hills
function hash2(ix: number, iz: number): number {
  let n = Math.imul(ix, 374761393) + Math.imul(iz, 668265263);
  n = (n ^ (n >>> 13)) >>> 0;
  n = Math.imul(n, 1274126177) >>> 0;
  return ((n ^ (n >>> 16)) >>> 0) / 4294967295;
}

function smoothstep(t: number): number {
  return t * t * (3 - 2 * t);
}

function valueNoise2D(x: number, z: number): number {
  const ix = Math.floor(x);
  const iz = Math.floor(z);
  const fx = smoothstep(x - ix);
  const fz = smoothstep(z - iz);
  const a = hash2(ix, iz);
  const b = hash2(ix + 1, iz);
  const c = hash2(ix, iz + 1);
  const d = hash2(ix + 1, iz + 1);
  return a + (b - a) * fx + (c - a) * fz + (a - b - c + d) * fx * fz;
}

function fbm2D(x: number, z: number, octaves = 4): number {
  let value = 0;
  let amp = 0.5;
  let freq = 1;
  for (let i = 0; i < octaves; i += 1) {
    value += amp * (valueNoise2D(x * freq, z * freq) * 2 - 1);
    freq *= 2.04;
    amp *= 0.5;
  }
  return value;
}

function ridgedNoise2D(x: number, z: number, octaves = 4): number {
  let value = 0;
  let amp = 0.55;
  let freq = 1;
  for (let i = 0; i < octaves; i += 1) {
    const n = valueNoise2D(x * freq, z * freq) * 2 - 1;
    const ridge = 1 - Math.abs(n);
    value += amp * ridge * ridge;
    freq *= 2.1;
    amp *= 0.48;
  }
  return value;
}

const TERRAIN_BASE_HEIGHT: Record<TerrainType, number> = {
  river: -1.55,
  ford: -0.22,
  plain: 0.36,
  plot: 0.4,
  road: 0.44,
  forest: 0.88,
  city: 0.84,
  gate: 1.55,
  mountain: 3.9,
};

export interface TerrainBounds {
  minX: number;
  maxX: number;
  minZ: number;
  maxZ: number;
  centerX: number;
  centerZ: number;
  width: number;
  depth: number;
}

export interface TerrainField {
  bounds: TerrainBounds;
  cols: number;
  rows: number;
  heights: Float32Array;
  sampleHeight: (wx: number, wz: number) => number;
  evaluatePoint: (wx: number, wz: number) => {
    height: number;
    weights: Record<TerrainType, number>;
    outsideFactor: number;
  };
}

/**
 * Builds a smooth, continuous 3D heightfield interpolated from the hex map's terrain
 * combined with multi-octave ridge noise for realistic Chinese mountains, hills, and riverbeds.
 */
export function buildTerrainField(map: HexMapData): TerrainField {
  let minX = Infinity;
  let maxX = -Infinity;
  let minZ = Infinity;
  let maxZ = -Infinity;

  for (const tile of Object.values(map.tiles)) {
    const { x, z } = hexToWorld3D(tile.coord);
    if (x < minX) minX = x;
    if (x > maxX) maxX = x;
    if (z < minZ) minZ = z;
    if (z > maxZ) maxZ = z;
  }

  const margin = 12;
  const bounds: TerrainBounds = {
    minX: minX - margin,
    maxX: maxX + margin,
    minZ: minZ - margin,
    maxZ: maxZ + margin,
    centerX: (minX + maxX) * 0.5,
    centerZ: (minZ + maxZ) * 0.5,
    width: maxX - minX + margin * 2,
    depth: maxZ - minZ + margin * 2,
  };

  const evaluatePoint = (wx: number, wz: number) => {
    const weights: Record<TerrainType, number> = {
      plain: 0,
      forest: 0,
      mountain: 0,
      river: 0,
      ford: 0,
      road: 0,
      city: 0,
      gate: 0,
      plot: 0,
    };

    const centerHex = world3DToHex(wx, wz);
    const candidates = [centerHex, ...hexNeighbors(centerHex)];
    const influenceRadius = HEX_RADIUS_3D * 2.18;

    let totalWeight = 0;
    let baseH = 0;

    for (const c of candidates) {
      const tile = getTile(map, c);
      if (!tile) continue;
      const p = hexToWorld3D(c);
      const dist = Math.hypot(wx - p.x, wz - p.z);
      if (dist >= influenceRadius) continue;
      const u = 1 - dist / influenceRadius;
      const w = u * u * u;
      totalWeight += w;
      weights[tile.terrain] += w;
      baseH += TERRAIN_BASE_HEIGHT[tile.terrain] * w;
    }

    // Smooth transition into misty border hills/mountains beyond map edges
    let outsideFactor = 0;
    if (totalWeight < 0.001) {
      outsideFactor = 1;
      const borderRidge = ridgedNoise2D(wx * 0.075, wz * 0.075, 4);
      const borderHill = fbm2D(wx * 0.06, wz * 0.06, 3);
      weights.mountain = 0.65;
      weights.plain = 0.35;
      return {
        height: 1.15 + borderRidge * 3.1 + borderHill * 0.6,
        weights,
        outsideFactor,
      };
    }

    const invW = 1 / totalWeight;
    baseH *= invW;
    for (const key of Object.keys(weights) as TerrainType[]) {
      weights[key] *= invW;
    }

    if (totalWeight < 0.45) {
      outsideFactor = (0.45 - totalWeight) / 0.45;
    }

    // Modulate natural relief by terrain mix
    const mountainW = weights.mountain;
    const hillW = weights.forest + weights.plain * 0.55;
    const flatProtect = Math.min(1, weights.city * 1.4 + weights.road * 1.1 + weights.plot * 0.9);

    const ridge = ridgedNoise2D(wx * 0.14 + 3.1, wz * 0.14 - 1.7, 4);
    const rolling = fbm2D(wx * 0.095 - 2.3, wz * 0.095 + 4.2, 3);
    const micro = fbm2D(wx * 0.32, wz * 0.32, 2);

    let height = baseH;
    // Dramatic Chinese ink-wash peaks on mountains
    height += mountainW * (ridge * 4.4 + micro * 0.38);
    // Rolling hills on forests and open plains (suppressed on cities/roads)
    height += hillW * (1 - flatProtect * 0.78) * (rolling * 0.46 + micro * 0.1);
    // Subtle river channel variation
    height += weights.river * (micro * 0.15);
    // Gentle outer edge framing hills
    if (outsideFactor > 0) {
      const borderH = 1.1 + ridge * 2.8;
      height = height * (1 - outsideFactor) + borderH * outsideFactor;
    }

    return { height, weights, outsideFactor };
  };

  // Precompute fast bilinear height grid
  const cols = 216;
  const rows = 156;
  const heights = new Float32Array((cols + 1) * (rows + 1));

  for (let r = 0; r <= rows; r += 1) {
    const vz = bounds.minZ + (r / rows) * bounds.depth;
    for (let c = 0; c <= cols; c += 1) {
      const vx = bounds.minX + (c / cols) * bounds.width;
      heights[r * (cols + 1) + c] = evaluatePoint(vx, vz).height;
    }
  }

  const sampleHeight = (wx: number, wz: number): number => {
    const u = ((wx - bounds.minX) / bounds.width) * cols;
    const v = ((wz - bounds.minZ) / bounds.depth) * rows;
    const c0 = Math.max(0, Math.min(cols - 1, Math.floor(u)));
    const r0 = Math.max(0, Math.min(rows - 1, Math.floor(v)));
    const fc = Math.max(0, Math.min(1, u - c0));
    const fr = Math.max(0, Math.min(1, v - r0));
    const stride = cols + 1;
    const h00 = heights[r0 * stride + c0]!;
    const h10 = heights[r0 * stride + c0 + 1]!;
    const h01 = heights[(r0 + 1) * stride + c0]!;
    const h11 = heights[(r0 + 1) * stride + c0 + 1]!;
    const hx0 = h00 + (h10 - h00) * fc;
    const hx1 = h01 + (h11 - h01) * fc;
    return hx0 + (hx1 - hx0) * fr;
  };

  return { bounds, cols, rows, heights, sampleHeight, evaluatePoint };
}

/**
 * Creates the continuous 3D Chinese ink-wash (Shan-Shui) terrain mesh with slope- & elevation-driven vertex shading.
 */
export function createTerrainMesh(field: TerrainField): THREE.Mesh {
  const { bounds, cols, rows, heights, evaluatePoint } = field;
  const geom = new THREE.PlaneGeometry(bounds.width, bounds.depth, cols, rows);
  geom.rotateX(-Math.PI / 2);
  geom.translate(bounds.centerX, 0, bounds.centerZ);

  const pos = geom.attributes.position as THREE.BufferAttribute;
  const vertexCount = pos.count;
  const stride = cols + 1;

  for (let i = 0; i < vertexCount; i += 1) {
    const r = Math.floor(i / stride);
    const c = i % stride;
    pos.setY(i, heights[r * stride + c]!);
  }
  pos.needsUpdate = true;
  geom.computeVertexNormals();

  const norm = geom.attributes.normal as THREE.BufferAttribute;
  const colors = new Float32Array(vertexCount * 3);
  const tmpColor = new THREE.Color();

  // Traditional East-Asian ink-wash mineral pigments
  const cPlain = new THREE.Color('#ddd3b6');
  const cPlainMeadow = new THREE.Color('#c3c49d');
  const cPlot = new THREE.Color('#d2c097');
  const cRoad = new THREE.Color('#c5a776');
  const cForest = new THREE.Color('#6f8b64');
  const cCity = new THREE.Color('#cbb893');
  const cGate = new THREE.Color('#9a8c76');
  const cRiverbed = new THREE.Color('#426069');
  const cBank = new THREE.Color('#c4b28a');
  const cMountainBase = new THREE.Color('#7a776b');
  const cCliffRock = new THREE.Color('#494641');
  const cPeakMist = new THREE.Color('#ece5d4');

  for (let i = 0; i < vertexCount; i += 1) {
    const wx = pos.getX(i);
    const wy = pos.getY(i);
    const wz = pos.getZ(i);
    const ny = norm.getY(i);
    const slope = Math.max(0, 1 - ny);

    const { weights, outsideFactor } = evaluatePoint(wx, wz);
    const patch = valueNoise2D(wx * 0.12, wz * 0.12);

    // Weighted mineral pigment blend
    tmpColor.setRGB(0, 0, 0);
    const addWeighted = (col: THREE.Color, w: number) => {
      tmpColor.r += col.r * w;
      tmpColor.g += col.g * w;
      tmpColor.b += col.b * w;
    };

    const plainColor = cPlain.clone().lerp(cPlainMeadow, patch * 0.55);
    addWeighted(plainColor, weights.plain);
    addWeighted(cPlot, weights.plot);
    addWeighted(cRoad, weights.road);
    addWeighted(cForest, weights.forest);
    addWeighted(cCity, weights.city);
    addWeighted(cGate, weights.gate);
    addWeighted(cRiverbed, weights.river);
    addWeighted(cBank, weights.ford);
    addWeighted(cMountainBase, weights.mountain);

    // Shoreline sandy tint right near water level
    if (wy < WATER_LEVEL + 0.32 && wy > WATER_LEVEL - 0.35) {
      const bankT = 1 - Math.abs(wy - WATER_LEVEL) / 0.35;
      tmpColor.lerp(cBank, bankT * 0.45);
    }

    // Steep cliff charcoal ink brushwork
    if (slope > 0.16) {
      const rockT = Math.min(1, (slope - 0.16) * 2.4);
      tmpColor.lerp(cCliffRock, rockT * 0.72);
    }

    // High summit snow/mist parchment wash
    if (wy > 3.6) {
      const mistT = Math.min(1, (wy - 3.6) / 3.4);
      tmpColor.lerp(cPeakMist, mistT * 0.68);
    }

    // Subtle hanji paper warmth variation & outer border ink fade
    const grain = (valueNoise2D(wx * 0.65, wz * 0.65) - 0.5) * 0.04;
    tmpColor.offsetHSL(0, 0, grain);
    if (outsideFactor > 0) {
      tmpColor.lerp(cPeakMist, outsideFactor * 0.38);
    }

    colors[i * 3] = tmpColor.r;
    colors[i * 3 + 1] = tmpColor.g;
    colors[i * 3 + 2] = tmpColor.b;
  }

  geom.setAttribute('color', new THREE.BufferAttribute(colors, 3));

  const mat = new THREE.MeshStandardMaterial({
    vertexColors: true,
    roughness: 0.92,
    metalness: 0.02,
  });

  const mesh = new THREE.Mesh(geom, mat);
  mesh.receiveShadow = true;
  mesh.castShadow = true;
  mesh.name = 'terrain_mesh';
  return mesh;
}

/**
 * Creates an animated jade-indigo river surface with flowing ink-wash ripples (GLSL ShaderMaterial).
 */
export function createWaterMesh(bounds: TerrainBounds): {
  mesh: THREE.Mesh;
  uniforms: { uTime: { value: number } };
} {
  const uniforms = {
    uTime: { value: 0 },
    uDeepColor: { value: new THREE.Color('#2c5d78') },
    uShallowColor: { value: new THREE.Color('#5a94a8') },
    uFoamColor: { value: new THREE.Color('#eef3ee') },
  };

  const mat = new THREE.ShaderMaterial({
    uniforms,
    transparent: true,
    depthWrite: false,
    vertexShader: `
      varying vec2 vWorldPos;
      void main() {
        vec4 worldPos = modelMatrix * vec4(position, 1.0);
        vWorldPos = worldPos.xz;
        gl_Position = projectionMatrix * viewMatrix * worldPos;
      }
    `,
    fragmentShader: `
      uniform float uTime;
      uniform vec3 uDeepColor;
      uniform vec3 uShallowColor;
      uniform vec3 uFoamColor;
      varying vec2 vWorldPos;

      void main() {
        float w1 = sin(vWorldPos.x * 1.45 + uTime * 1.35 + sin(vWorldPos.y * 0.7) * 1.2);
        float w2 = cos(vWorldPos.y * 1.8 - uTime * 1.05 + vWorldPos.x * 0.65);
        float wave = (w1 + w2) * 0.5;
        vec3 col = mix(uDeepColor, uShallowColor, clamp(wave * 0.35 + 0.5, 0.0, 1.0));
        float crest = smoothstep(0.66, 0.94, wave);
        col = mix(col, uFoamColor, crest * 0.36);
        gl_FragColor = vec4(col, 0.86);
      }
    `,
  });

  const geom = new THREE.PlaneGeometry(bounds.width, bounds.depth, 1, 1);
  geom.rotateX(-Math.PI / 2);
  geom.translate(bounds.centerX, WATER_LEVEL, bounds.centerZ);

  const mesh = new THREE.Mesh(geom, mat);
  mesh.renderOrder = 1;
  mesh.name = 'water_mesh';
  return { mesh, uniforms };
}

/**
 * Builds instanced 3D ink-wash pine forests across all forest hexes in just 3 draw calls.
 */
export function createForestInstancedGroup(map: HexMapData, field: TerrainField): THREE.Group {
  const group = new THREE.Group();
  const placements: Array<{ x: number; y: number; z: number; scale: number; rot: number }> = [];

  for (const tile of Object.values(map.tiles)) {
    if (tile.terrain !== 'forest') continue;
    const center = hexToWorld3D(tile.coord);
    const seedBase = tile.coord.q * 73 + tile.coord.r * 199;
    const treeCount = 5;
    for (let i = 0; i < treeCount; i += 1) {
      const a = hash2(seedBase + i * 11, i * 17) * Math.PI * 2;
      const rad = 0.25 + hash2(seedBase + i * 29, i * 31) * (HEX_RADIUS_3D * 0.58);
      const tx = center.x + Math.cos(a) * rad;
      const tz = center.z + Math.sin(a) * rad;
      const ty = field.sampleHeight(tx, tz);
      if (ty < WATER_LEVEL + 0.15) continue;
      const scale = 0.72 + hash2(seedBase + i * 41, i * 7) * 0.52;
      placements.push({ x: tx, y: ty, z: tz, scale, rot: a });
    }
  }

  if (placements.length === 0) return group;

  const trunkGeom = new THREE.CylinderGeometry(0.06, 0.09, 0.42, 5);
  const trunkMat = new THREE.MeshStandardMaterial({ color: '#4d3a2a', roughness: 0.95 });
  const lowConeGeom = new THREE.ConeGeometry(0.42, 0.85, 6);
  const lowConeMat = new THREE.MeshStandardMaterial({ color: '#345238', roughness: 0.9 });
  const topConeGeom = new THREE.ConeGeometry(0.32, 0.75, 6);
  const topConeMat = new THREE.MeshStandardMaterial({ color: '#4b6e4e', roughness: 0.88 });

  const trunks = new THREE.InstancedMesh(trunkGeom, trunkMat, placements.length);
  const lows = new THREE.InstancedMesh(lowConeGeom, lowConeMat, placements.length);
  const tops = new THREE.InstancedMesh(topConeGeom, topConeMat, placements.length);
  lows.castShadow = true;
  tops.castShadow = true;

  const dummy = new THREE.Object3D();
  placements.forEach((p, idx) => {
    dummy.position.set(p.x, p.y + 0.18 * p.scale, p.z);
    dummy.rotation.set(0, p.rot, 0);
    dummy.scale.setScalar(p.scale);
    dummy.updateMatrix();
    trunks.setMatrixAt(idx, dummy.matrix);

    dummy.position.set(p.x, p.y + 0.62 * p.scale, p.z);
    dummy.updateMatrix();
    lows.setMatrixAt(idx, dummy.matrix);

    dummy.position.set(p.x, p.y + 1.05 * p.scale, p.z);
    dummy.updateMatrix();
    tops.setMatrixAt(idx, dummy.matrix);
  });

  trunks.instanceMatrix.needsUpdate = true;
  lows.instanceMatrix.needsUpdate = true;
  tops.instanceMatrix.needsUpdate = true;
  group.add(trunks, lows, tops);
  return group;
}

/**
 * Builds subtle ink-wash hex grid lines draped smoothly onto the 3D terrain surface.
 */
export function createDrapedHexGrid(map: HexMapData, field: TerrainField): THREE.LineSegments {
  const positions: number[] = [];
  for (const tile of Object.values(map.tiles)) {
    const center = hexToWorld3D(tile.coord);
    const verts: Array<{ x: number; y: number; z: number }> = [];
    for (let i = 0; i < 6; i += 1) {
      const angle = (Math.PI / 180) * (60 * i - 30);
      const vx = center.x + HEX_RADIUS_3D * Math.cos(angle);
      const vz = center.z + HEX_RADIUS_3D * Math.sin(angle);
      const vy = Math.max(WATER_LEVEL + 0.04, field.sampleHeight(vx, vz) + 0.05);
      verts.push({ x: vx, y: vy, z: vz });
    }
    for (let i = 0; i < 6; i += 1) {
      const a = verts[i]!;
      const b = verts[(i + 1) % 6]!;
      positions.push(a.x, a.y, a.z, b.x, b.y, b.z);
    }
  }

  const geom = new THREE.BufferGeometry();
  geom.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  const mat = new THREE.LineBasicMaterial({
    color: '#2b241c',
    transparent: true,
    opacity: 0.2,
  });
  return new THREE.LineSegments(geom, mat);
}

/**
 * Creates a single draped hex overlay polygon hugging the 3D terrain surface (for highlights, ZOC, reachable tiles).
 */
export function createDrapedHexPolygon(
  coord: HexCoord,
  field: TerrainField,
  color: string,
  opacity: number,
  radiusScale = 0.94,
  yOffset = 0.08,
): THREE.Mesh {
  const center = hexToWorld3D(coord);
  const cy = Math.max(WATER_LEVEL + 0.05, field.sampleHeight(center.x, center.z) + yOffset);
  const r = HEX_RADIUS_3D * radiusScale;

  const verts: number[] = [];
  const corners: Array<[number, number, number]> = [];
  for (let i = 0; i < 6; i += 1) {
    const angle = (Math.PI / 180) * (60 * i - 30);
    const vx = center.x + r * Math.cos(angle);
    const vz = center.z + r * Math.sin(angle);
    const vy = Math.max(WATER_LEVEL + 0.05, field.sampleHeight(vx, vz) + yOffset);
    corners.push([vx, vy, vz]);
  }
  for (let i = 0; i < 6; i += 1) {
    const a = corners[i]!;
    const b = corners[(i + 1) % 6]!;
    verts.push(center.x, cy, center.z, a[0], a[1], a[2], b[0], b[1], b[2]);
  }

  const geom = new THREE.BufferGeometry();
  geom.setAttribute('position', new THREE.Float32BufferAttribute(verts, 3));
  geom.computeVertexNormals();

  const mat = new THREE.MeshBasicMaterial({
    color,
    transparent: true,
    opacity,
    side: THREE.DoubleSide,
    depthWrite: false,
  });
  const mesh = new THREE.Mesh(geom, mat);
  mesh.renderOrder = 2;
  return mesh;
}

/**
 * Builds a procedural 3D evolving East-Asian citadel (Lv1 소성 -> Lv2 중성 -> Lv3 대성 누각).
 */
export function buildCityCitadel3D(
  tier: 1 | 2 | 3,
  factionColor: string,
  accentColor: string,
  isSelected: boolean,
): THREE.Group {
  const group = new THREE.Group();
  const wallColor = tier === 1 ? '#8c7250' : tier === 2 ? '#8f897e' : '#9c9689';
  const roofColor = tier === 3 ? '#2c3d4d' : '#3a3733';

  const wallMat = new THREE.MeshStandardMaterial({ color: wallColor, roughness: 0.88 });
  const roofMat = new THREE.MeshStandardMaterial({ color: roofColor, roughness: 0.72 });
  const trimMat = new THREE.MeshStandardMaterial({
    color: tier === 3 ? '#cfa346' : accentColor,
    roughness: 0.45,
    metalness: 0.25,
  });
  const bannerMat = new THREE.MeshStandardMaterial({
    color: factionColor,
    side: THREE.DoubleSide,
    roughness: 0.7,
  });

  // Stone/earth foundation terrace
  const baseW = tier === 1 ? 1.55 : tier === 2 ? 1.95 : 2.3;
  const base = new THREE.Mesh(new THREE.BoxGeometry(baseW, 0.32, baseW), wallMat);
  base.position.y = 0.16;
  base.castShadow = true;
  base.receiveShadow = true;
  group.add(base);

  // Outer perimeter walls & corner towers
  const wallH = tier === 1 ? 0.38 : tier === 2 ? 0.56 : 0.72;
  const wallThick = 0.16;
  const half = baseW * 0.46;

  const wallNS = new THREE.BoxGeometry(baseW * 0.94, wallH, wallThick);
  const wallEW = new THREE.BoxGeometry(wallThick, wallH, baseW * 0.94);
  for (const dz of [-half, half]) {
    const w = new THREE.Mesh(wallNS, wallMat);
    w.position.set(0, 0.3 + wallH * 0.5, dz);
    w.castShadow = true;
    group.add(w);
  }
  for (const dx of [-half, half]) {
    const w = new THREE.Mesh(wallEW, wallMat);
    w.position.set(dx, 0.3 + wallH * 0.5, 0);
    w.castShadow = true;
    group.add(w);
  }

  // Corner watchtowers for Lv2 & Lv3
  if (tier >= 2) {
    const tSize = tier === 3 ? 0.36 : 0.28;
    const tH = tier === 3 ? 0.95 : 0.74;
    for (const dx of [-half, half]) {
      for (const dz of [-half, half]) {
        const tower = new THREE.Mesh(new THREE.BoxGeometry(tSize, tH, tSize), wallMat);
        tower.position.set(dx, 0.3 + tH * 0.5, dz);
        tower.castShadow = true;
        group.add(tower);

        const cap = new THREE.Mesh(new THREE.ConeGeometry(tSize * 0.95, 0.28, 4), roofMat);
        cap.rotation.y = Math.PI / 4;
        cap.position.set(dx, 0.3 + tH + 0.14, dz);
        group.add(cap);
      }
    }
  }

  // Central keep / imperial pavilion tiers
  const keepStories = tier;
  let curY = 0.32;
  for (let s = 0; s < keepStories; s += 1) {
    const scale = 1 - s * 0.22;
    const kw = (tier === 1 ? 0.72 : tier === 2 ? 0.9 : 1.12) * scale;
    const kh = 0.44;
    const body = new THREE.Mesh(
      new THREE.BoxGeometry(kw, kh, kw),
      s === 0 ? wallMat : new THREE.MeshStandardMaterial({ color: '#e8dec6', roughness: 0.85 }),
    );
    body.position.y = curY + kh * 0.5;
    body.castShadow = true;
    group.add(body);

    const roof = new THREE.Mesh(new THREE.ConeGeometry(kw * 0.98, 0.34, 4), roofMat);
    roof.rotation.y = Math.PI / 4;
    roof.position.y = curY + kh + 0.14;
    roof.castShadow = true;
    group.add(roof);

    if (tier === 3) {
      const ridge = new THREE.Mesh(new THREE.BoxGeometry(kw * 0.55, 0.05, 0.06), trimMat);
      ridge.position.y = curY + kh + 0.31;
      group.add(ridge);
    }

    curY += kh + 0.18;
  }

  // Faction flag pole
  const poleH = curY + 0.75;
  const pole = new THREE.Mesh(
    new THREE.CylinderGeometry(0.025, 0.03, poleH, 5),
    new THREE.MeshStandardMaterial({ color: '#2d241b' }),
  );
  pole.position.set(half * 0.55, poleH * 0.5, -half * 0.55);
  group.add(pole);

  const flag = new THREE.Mesh(new THREE.PlaneGeometry(0.55, 0.34), bannerMat);
  flag.position.set(half * 0.55 + 0.28, poleH - 0.2, -half * 0.55);
  group.add(flag);

  if (isSelected) {
    const ring = new THREE.Mesh(
      new THREE.RingGeometry(baseW * 0.74, baseW * 0.84, 32),
      new THREE.MeshBasicMaterial({ color: '#ffd86b', side: THREE.DoubleSide }),
    );
    ring.rotation.x = -Math.PI / 2;
    ring.position.y = 0.09;
    group.add(ring);
  }

  return group;
}

/**
 * Builds a 3D fortified mountain-pass gatehouse.
 */
export function buildGate3D(): THREE.Group {
  const group = new THREE.Group();
  const stoneMat = new THREE.MeshStandardMaterial({ color: '#8a8275', roughness: 0.9 });
  const roofMat = new THREE.MeshStandardMaterial({ color: '#3b3732', roughness: 0.75 });

  const wall = new THREE.Mesh(new THREE.BoxGeometry(1.75, 0.72, 0.48), stoneMat);
  wall.position.y = 0.36;
  wall.castShadow = true;
  group.add(wall);

  const roof = new THREE.Mesh(new THREE.ConeGeometry(0.95, 0.42, 4), roofMat);
  roof.rotation.y = Math.PI / 4;
  roof.scale.set(1.35, 1, 0.65);
  roof.position.y = 0.92;
  group.add(roof);
  return group;
}

/**
 * Builds miniature 3D plot facilities (market, farm, barracks, smith, stable) scaling with Lv1~3.
 */
export function buildFacility3D(type: FacilityType, level: 1 | 2 | 3): THREE.Group {
  const group = new THREE.Group();
  const scale = 0.78 + level * 0.14;
  group.scale.setScalar(scale);

  if (type === 'market') {
    const body = new THREE.Mesh(
      new THREE.BoxGeometry(0.68, 0.38, 0.56),
      new THREE.MeshStandardMaterial({ color: '#e5d5b4', roughness: 0.85 }),
    );
    body.position.y = 0.19;
    const roof = new THREE.Mesh(
      new THREE.ConeGeometry(0.6, 0.3, 4),
      new THREE.MeshStandardMaterial({ color: '#8e3828', roughness: 0.75 }),
    );
    roof.rotation.y = Math.PI / 4;
    roof.position.y = 0.52;
    group.add(body, roof);
  } else if (type === 'farm') {
    const field = new THREE.Mesh(
      new THREE.BoxGeometry(0.95, 0.08, 0.85),
      new THREE.MeshStandardMaterial({ color: '#c8a951', roughness: 0.95 }),
    );
    field.position.y = 0.04;
    const silo = new THREE.Mesh(
      new THREE.CylinderGeometry(0.18, 0.2, 0.34, 7),
      new THREE.MeshStandardMaterial({ color: '#b79258', roughness: 0.9 }),
    );
    silo.position.set(0.22, 0.21, -0.18);
    group.add(field, silo);
  } else if (type === 'barracks') {
    const tent = new THREE.Mesh(
      new THREE.ConeGeometry(0.46, 0.52, 4),
      new THREE.MeshStandardMaterial({ color: '#c7c1b2', roughness: 0.88 }),
    );
    tent.rotation.y = Math.PI / 4;
    tent.position.y = 0.26;
    group.add(tent);
  } else if (type === 'smith') {
    const forge = new THREE.Mesh(
      new THREE.BoxGeometry(0.62, 0.42, 0.52),
      new THREE.MeshStandardMaterial({ color: '#5c5752', roughness: 0.9 }),
    );
    forge.position.y = 0.21;
    const ember = new THREE.Mesh(
      new THREE.SphereGeometry(0.12, 8, 8),
      new THREE.MeshBasicMaterial({ color: '#ff6d28' }),
    );
    ember.position.set(0.18, 0.48, 0);
    group.add(forge, ember);
  } else {
    // stable
    const barn = new THREE.Mesh(
      new THREE.BoxGeometry(0.75, 0.36, 0.5),
      new THREE.MeshStandardMaterial({ color: '#8a6340', roughness: 0.9 }),
    );
    barn.position.y = 0.18;
    const roof = new THREE.Mesh(
      new THREE.ConeGeometry(0.6, 0.26, 4),
      new THREE.MeshStandardMaterial({ color: '#524030', roughness: 0.85 }),
    );
    roof.rotation.y = Math.PI / 4;
    roof.position.y = 0.48;
    group.add(barn, roof);
  }

  return group;
}

/**
 * Builds a stylized 3D HD-2D soldier formation (cavalry / spear / halberd / bow / sword)
 * whose soldier count scales with unit.troops, plus a fluttering faction battle banner.
 */
export function buildUnitFormation3D(
  branch: UnitBranch,
  troops: number,
  factionColor: string,
  accentColor: string,
  isSelected: boolean,
): THREE.Group {
  const group = new THREE.Group();
  const count = Math.max(3, Math.min(9, Math.ceil(troops / 750)));

  const armorMat = new THREE.MeshStandardMaterial({ color: factionColor, roughness: 0.72 });
  const skinMat = new THREE.MeshStandardMaterial({ color: '#eccca4', roughness: 0.85 });
  const steelMat = new THREE.MeshStandardMaterial({ color: '#46423d', metalness: 0.45, roughness: 0.5 });
  const horseMat = new THREE.MeshStandardMaterial({ color: '#6b4730', roughness: 0.85 });

  // Ground selection / base ring
  const ring = new THREE.Mesh(
    new THREE.RingGeometry(0.68, isSelected ? 0.86 : 0.76, 24),
    new THREE.MeshBasicMaterial({
      color: isSelected ? '#ffe066' : factionColor,
      transparent: true,
      opacity: isSelected ? 0.95 : 0.55,
      side: THREE.DoubleSide,
    }),
  );
  ring.rotation.x = -Math.PI / 2;
  ring.position.y = 0.06;
  group.add(ring);

  const slots: Array<[number, number]> = [
    [0, 0],
    [-0.45, -0.32], [0.45, -0.32],
    [-0.5, 0.25], [0.5, 0.25],
    [0, -0.52], [0, 0.48],
    [-0.32, 0.52], [0.32, 0.52],
  ];

  for (let i = 0; i < count; i += 1) {
    const [sx, sz] = slots[i]!;
    const soldier = new THREE.Group();
    soldier.position.set(sx, 0, sz);

    if (branch === 'cavalry') {
      const horse = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.22, 0.46), horseMat);
      horse.position.y = 0.2;
      horse.castShadow = true;
      const rider = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.1, 0.28, 6), armorMat);
      rider.position.y = 0.44;
      const head = new THREE.Mesh(new THREE.SphereGeometry(0.07, 6, 6), skinMat);
      head.position.y = 0.64;
      const lance = new THREE.Mesh(new THREE.CylinderGeometry(0.015, 0.015, 0.78, 4), steelMat);
      lance.rotation.x = Math.PI * 0.22;
      lance.position.set(0.11, 0.55, 0.12);
      soldier.add(horse, rider, head, lance);
    } else {
      const body = new THREE.Mesh(new THREE.CylinderGeometry(0.08, 0.11, 0.34, 6), armorMat);
      body.position.y = 0.2;
      body.castShadow = true;
      const head = new THREE.Mesh(new THREE.SphereGeometry(0.075, 6, 6), skinMat);
      head.position.y = 0.43;
      const helm = new THREE.Mesh(new THREE.ConeGeometry(0.085, 0.09, 6), steelMat);
      helm.position.y = 0.5;
      soldier.add(body, head, helm);

      if (branch === 'spear' || branch === 'halberd') {
        const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.015, 0.015, 0.85, 4), steelMat);
        pole.position.set(0.11, 0.52, 0);
        soldier.add(pole);
      } else if (branch === 'bow') {
        const bow = new THREE.Mesh(new THREE.TorusGeometry(0.12, 0.018, 4, 8, Math.PI), steelMat);
        bow.rotation.z = -Math.PI / 2;
        bow.position.set(0.12, 0.3, 0.05);
        soldier.add(bow);
      } else {
        const shield = new THREE.Mesh(
          new THREE.CylinderGeometry(0.11, 0.11, 0.03, 8),
          new THREE.MeshStandardMaterial({ color: '#c8b288', roughness: 0.75 }),
        );
        shield.rotation.x = Math.PI / 2;
        shield.position.set(0.11, 0.25, 0.07);
        soldier.add(shield);
      }
    }

    group.add(soldier);
  }

  // Tall commander war banner
  const pole = new THREE.Mesh(
    new THREE.CylinderGeometry(0.025, 0.03, 1.45, 5),
    new THREE.MeshStandardMaterial({ color: '#2b221a' }),
  );
  pole.position.set(-0.52, 0.72, -0.38);
  const banner = new THREE.Mesh(
    new THREE.PlaneGeometry(0.55, 0.36),
    new THREE.MeshStandardMaterial({ color: factionColor, side: THREE.DoubleSide }),
  );
  banner.position.set(-0.24, 1.24, -0.38);
  const trim = new THREE.Mesh(
    new THREE.BoxGeometry(0.57, 0.04, 0.02),
    new THREE.MeshStandardMaterial({ color: accentColor }),
  );
  trim.position.set(-0.24, 1.42, -0.38);
  group.add(pole, banner, trim);

  return group;
}

/**
 * Generates a crisp high-DPI CanvasTexture for a city nameplate sprite floating above a 3D citadel.
 */
export function createCityLabelSprite(
  city: CityState,
  tier: 1 | 2 | 3,
  factionColor: string,
  accentColor: string,
  shortName: string,
): THREE.Sprite {
  const canvas = document.createElement('canvas');
  canvas.width = 320;
  canvas.height = 72;
  const ctx = canvas.getContext('2d')!;

  ctx.fillStyle = 'rgba(24, 20, 16, 0.9)';
  ctx.fillRect(8, 12, 304, 48);
  ctx.strokeStyle = accentColor;
  ctx.lineWidth = 3;
  ctx.strokeRect(8, 12, 304, 48);

  // Faction emblem box
  ctx.fillStyle = factionColor;
  ctx.fillRect(14, 18, 36, 36);
  ctx.fillStyle = '#fff9ec';
  ctx.font = 'bold 22px serif';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(shortName, 32, 37);

  // City name + tier + troops
  ctx.fillStyle = '#f8f0df';
  ctx.font = 'bold 22px sans-serif';
  ctx.textAlign = 'left';
  ctx.fillText(`${city.name} Lv${tier}`, 62, 36);

  ctx.fillStyle = '#e7cf98';
  ctx.font = 'bold 19px sans-serif';
  ctx.textAlign = 'right';
  ctx.fillText(`${(city.troops / 1000).toFixed(1)}k`, 300, 36);

  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  const mat = new THREE.SpriteMaterial({ map: tex, transparent: true, depthTest: false });
  const sprite = new THREE.Sprite(mat);
  sprite.scale.set(3.2, 0.72, 1);
  sprite.renderOrder = 10;
  return sprite;
}

/**
 * Generates an HD-2D billboard sprite displaying the commander's portrait frame beside
 * the unit's name, troop HP bar, and active mission objective badge.
 */
export function createUnitBillboardSprite(options: {
  commander: OfficerState | undefined;
  portraitImg: HTMLImageElement | null;
  leaderName: string;
  troops: number;
  maxTroops: number;
  factionColor: string;
  accentColor: string;
  isSelected: boolean;
  missionShortLabel?: string | null;
  confused?: boolean;
}): THREE.Sprite {
  const {
    commander,
    portraitImg,
    leaderName,
    troops,
    maxTroops,
    factionColor,
    accentColor,
    isSelected,
    missionShortLabel,
    confused,
  } = options;

  const canvas = document.createElement('canvas');
  canvas.width = 320;
  canvas.height = 112;
  const ctx = canvas.getContext('2d')!;

  // Commander portrait box on left
  const pSize = 86;
  const px = 10;
  const py = 12;

  ctx.save();
  ctx.fillStyle = 'rgba(18, 14, 10, 0.45)';
  ctx.fillRect(px + 3, py + 4, pSize, pSize);

  ctx.beginPath();
  ctx.rect(px, py, pSize, pSize);
  ctx.clip();

  if (portraitImg && portraitImg.complete && portraitImg.naturalWidth > 0) {
    ctx.drawImage(portraitImg, px, py, pSize, pSize);
  } else {
    const grad = ctx.createRadialGradient(px + 32, py + 24, 6, px + 43, py + 43, 64);
    grad.addColorStop(0, '#faf3e3');
    grad.addColorStop(1, '#d8c5a2');
    ctx.fillStyle = grad;
    ctx.fillRect(px, py, pSize, pSize);

    const isScholar =
      commander &&
      (commander.stats.intel >= 76 || commander.stats.politics >= 76) &&
      commander.stats.might < 65;

    ctx.fillStyle = factionColor;
    ctx.beginPath();
    ctx.ellipse(px + pSize * 0.5, py + pSize * 0.96, pSize * 0.42, pSize * 0.34, 0, Math.PI, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = '#e7cca3';
    ctx.beginPath();
    ctx.arc(px + pSize * 0.5, py + pSize * 0.47, pSize * 0.19, 0, Math.PI * 2);
    ctx.fill();
    ctx.strokeStyle = '#33291f';
    ctx.lineWidth = 2;
    ctx.stroke();

    ctx.fillStyle = isScholar ? '#2b241d' : '#3d3730';
    ctx.beginPath();
    if (isScholar) {
      ctx.rect(px + pSize * 0.35, py + pSize * 0.17, pSize * 0.3, pSize * 0.15);
    } else {
      ctx.arc(px + pSize * 0.5, py + pSize * 0.36, pSize * 0.2, Math.PI, Math.PI * 2);
    }
    ctx.fill();

    if (commander?.hanja) {
      ctx.fillStyle = 'rgba(248, 241, 226, 0.92)';
      ctx.fillRect(px + pSize - 28, py + 4, 24, 24);
      ctx.fillStyle = '#a62c22';
      ctx.font = 'bold 18px serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(commander.hanja.slice(0, 1), px + pSize - 16, py + 17);
    }
  }
  ctx.restore();

  ctx.strokeStyle = isSelected ? '#ffe066' : factionColor;
  ctx.lineWidth = isSelected ? 5 : 4;
  ctx.strokeRect(px, py, pSize, pSize);

  // Right-hand info plaque
  const bx = px + pSize + 8;
  const bw = 204;
  ctx.fillStyle = 'rgba(24, 20, 16, 0.9)';
  ctx.fillRect(bx, py + 4, bw, 54);
  ctx.strokeStyle = isSelected ? '#ffe066' : accentColor;
  ctx.lineWidth = 2.5;
  ctx.strokeRect(bx, py + 4, bw, 54);

  ctx.fillStyle = '#f9f1e2';
  ctx.font = 'bold 23px sans-serif';
  ctx.textAlign = 'left';
  ctx.textBaseline = 'middle';
  ctx.fillText(`${leaderName.slice(0, 3)} ${(troops / 1000).toFixed(1)}k`, bx + 10, py + 25);

  // HP bar inside plaque
  const ratio = Math.max(0, Math.min(1, troops / Math.max(1, maxTroops)));
  ctx.fillStyle = '#15120f';
  ctx.fillRect(bx + 10, py + 43, bw - 20, 9);
  ctx.fillStyle = ratio > 0.4 ? '#7fd18b' : '#e66753';
  ctx.fillRect(bx + 10, py + 43, (bw - 20) * ratio, 9);

  // Optional mission badge or confused tag below plaque
  if (missionShortLabel) {
    ctx.fillStyle = 'rgba(164, 38, 28, 0.94)';
    ctx.fillRect(bx, py + 64, 152, 28);
    ctx.fillStyle = '#fff9ee';
    ctx.font = 'bold 17px sans-serif';
    ctx.fillText(`▶ ${missionShortLabel}`, bx + 8, py + 79);
  } else if (confused) {
    ctx.fillStyle = 'rgba(196, 46, 26, 0.94)';
    ctx.fillRect(bx, py + 64, 86, 28);
    ctx.fillStyle = '#fff9ee';
    ctx.font = 'bold 17px sans-serif';
    ctx.fillText('혼란!', bx + 12, py + 79);
  }

  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  const mat = new THREE.SpriteMaterial({ map: tex, transparent: true, depthTest: false });
  const sprite = new THREE.Sprite(mat);
  sprite.scale.set(3.4, 1.2, 1);
  sprite.renderOrder = 12;
  return sprite;
}
