import { useEffect, useMemo, useRef, useState } from 'react';
import * as THREE from 'three';
import {
  BRANCH_LABELS,
  FACILITY_LABELS,
  getCityDevelopmentTier,
  getTile,
  getUnitDerivedStats,
  getUnitOrderSummary,
  hexDistance,
  hexEqual,
  hexKey,
  isFlammableTerrain,
  previewCityAttack,
  previewConfuse,
  previewFireChain,
  previewUnitAttack,
  resolveOrderForHex,
  TACTIC_CATALOG,
  type AutoStepPreview,
  type GameCommand,
  type GameState,
  type HexCoord,
  type ReachableHexInfo,
  type TerrainType,
} from '../../core';
import { actionModeLabel } from '../labels';
import type { ActionMode, MapFocus, VisualBatch } from '../store';
import { Portrait } from '../components/Portrait';
import {
  buildCityCitadel3D,
  buildFacility3D,
  buildGate3D,
  buildTerrainField,
  buildUnitFormation3D,
  createCityLabelSprite,
  createDrapedHexGrid,
  createDrapedHexPolygon,
  createForestInstancedGroup,
  createTerrainMesh,
  createUnitBillboardSprite,
  createWaterMesh,
  hexToWorld3D,
  WATER_LEVEL,
  world3DToHex,
} from './terrain3d';

const TERRAIN_LABELS: Record<TerrainType, string> = {
  plain: '평지',
  forest: '숲 (화계 취약 · 기병 불리)',
  mountain: '산악 (통행 불가 · 답산 필요)',
  river: '강 (통행 불가)',
  ford: '여울 (도하 가능 · 방어 불리)',
  road: '관도 (고속 기동)',
  city: '도시',
  gate: '관문 (방어 요충)',
  plot: '개발 구획',
};

const MIN_CAM_DIST = 13;
const MAX_CAM_DIST = 74;

interface MoveAnim3D {
  unitId: string;
  path: Array<{ x: number; z: number }>;
  startMs: number;
  msPerHex: number;
}

interface LungeAnim3D {
  attackerId: string;
  from: { x: number; z: number };
  to: { x: number; z: number };
  startMs: number;
  durationMs: number;
}

interface Particle3D {
  mesh: THREE.Mesh;
  vx: number;
  vy: number;
  vz: number;
  birthMs: number;
  lifeMs: number;
}

interface FloatPopup3D {
  sprite: THREE.Sprite;
  startY: number;
  birthMs: number;
  lifeMs: number;
}

interface CutinState {
  officerId: string;
  leaderName: string;
  title: string;
  factionColor: string;
  expiresAt: number;
}

function disposeObject3D(root: THREE.Object3D): void {
  root.traverse((obj) => {
    if (obj instanceof THREE.Mesh || obj instanceof THREE.Line || obj instanceof THREE.LineSegments) {
      obj.geometry.dispose();
      const mats = Array.isArray(obj.material) ? obj.material : [obj.material];
      for (const m of mats) {
        if ('map' in m && m.map instanceof THREE.Texture) {
          m.map.dispose();
        }
        m.dispose();
      }
    } else if (obj instanceof THREE.Sprite) {
      if (obj.material.map) obj.material.map.dispose();
      obj.material.dispose();
    }
  });
}

function clearGroup(group: THREE.Group): void {
  while (group.children.length > 0) {
    const child = group.children[0]!;
    group.remove(child);
    disposeObject3D(child);
  }
}

function createFloatingTextSprite(text: string, color: string): THREE.Sprite {
  const canvas = document.createElement('canvas');
  canvas.width = 256;
  canvas.height = 72;
  const ctx = canvas.getContext('2d')!;
  ctx.font = 'bold 34px sans-serif';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.strokeStyle = 'rgba(20, 16, 12, 0.92)';
  ctx.lineWidth = 7;
  ctx.strokeText(text, 128, 36);
  ctx.fillStyle = color;
  ctx.fillText(text, 128, 36);

  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  const mat = new THREE.SpriteMaterial({ map: tex, transparent: true, depthTest: false });
  const sprite = new THREE.Sprite(mat);
  sprite.scale.set(2.8, 0.78, 1);
  sprite.renderOrder = 20;
  return sprite;
}

export interface InkMap3DCanvasProps {
  state: GameState;
  selectedCityId: string | null;
  selectedUnitId: string | null;
  actionMode: ActionMode;
  reachableHexes: Map<string, ReachableHexInfo>;
  /** 명령 없이 진행할 때 자동 부대가 멈출 칸 */
  autoSteps: AutoStepPreview[];
  isPlayerTurn: boolean;
  visualBatch: VisualBatch | null;
  focus: MapFocus | null;
  onSelectCity: (cityId: string | null) => void;
  onSelectUnit: (unitId: string | null) => void;
  onCancelMode: () => void;
  onCommand: (cmd: GameCommand) => void;
  onSwitchTo2D?: () => void;
  onFallbackTo2D?: () => void;
}

export function InkMap3DCanvas({
  state,
  selectedCityId,
  selectedUnitId,
  actionMode,
  reachableHexes,
  autoSteps,
  isPlayerTurn,
  visualBatch,
  focus,
  onSelectCity,
  onSelectUnit,
  onCancelMode,
  onCommand,
  onSwitchTo2D,
  onFallbackTo2D,
}: InkMap3DCanvasProps) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const terrainField = useMemo(() => buildTerrainField(state.map), [state.map]);

  // Portrait HTMLImageElement cache for unit billboard sprites
  const portraitCacheRef = useRef<Map<string, HTMLImageElement | 'loading' | 'error'>>(new Map());
  const [portraitTick, setPortraitTick] = useState(0);

  const [hoveredCoord, setHoveredCoord] = useState<HexCoord | null>(null);
  const [cutin, setCutin] = useState<CutinState | null>(null);
  const [showGrid, setShowGrid] = useState(true);
  const [hudZoomPct, setHudZoomPct] = useState(100);

  // Camera state in mutable ref for silky 60fps Orbit/Pan/Zoom
  const camRef = useRef({
    targetX: terrainField.bounds.centerX,
    targetZ: terrainField.bounds.centerZ + 2,
    distance: 36,
    yaw: 0,
  });

  useEffect(() => {
    if (!focus) return;
    const p = hexToWorld3D(focus.coord);
    camRef.current.targetX = p.x;
    camRef.current.targetZ = p.z;
  }, [focus]);

  // Three.js scene references
  const sceneRef = useRef<THREE.Scene | null>(null);
  const cameraRef = useRef<THREE.PerspectiveCamera | null>(null);
  const rendererRef = useRef<THREE.WebGLRenderer | null>(null);
  const terrainMeshRef = useRef<THREE.Mesh | null>(null);
  const hexGridRef = useRef<THREE.LineSegments | null>(null);
  const citiesGroupRef = useRef<THREE.Group | null>(null);
  const overlaysGroupRef = useRef<THREE.Group | null>(null);
  const missionsGroupRef = useRef<THREE.Group | null>(null);
  const unitsGroupRef = useRef<THREE.Group | null>(null);
  const fxGroupRef = useRef<THREE.Group | null>(null);
  const unitObjectMapRef = useRef<Map<string, THREE.Group>>(new Map());

  // Animation pools
  const moveAnimsRef = useRef<MoveAnim3D[]>([]);
  const lungeAnimsRef = useRef<LungeAnim3D[]>([]);
  const particlesRef = useRef<Particle3D[]>([]);
  const floatsRef = useRef<FloatPopup3D[]>([]);
  const shakeUntilRef = useRef<number>(0);

  // Pointer drag tracking
  const dragRef = useRef<{
    active: boolean;
    button: number;
    moved: boolean;
    startX: number;
    startY: number;
    lastX: number;
    lastY: number;
  }>({ active: false, button: 0, moved: false, startX: 0, startY: 0, lastX: 0, lastY: 0 });

  const selectedUnit = selectedUnitId ? state.units[selectedUnitId] : undefined;

  // Preload commander portrait JPEGs for deployed units
  useEffect(() => {
    const cache = portraitCacheRef.current;
    for (const unit of Object.values(state.units)) {
      if (unit.troops <= 0) continue;
      const leader = state.officers[unit.officerIds[0]!];
      const key = leader?.portraitKey;
      if (!key || cache.has(key)) continue;
      cache.set(key, 'loading');
      const img = new Image();
      img.onload = () => {
        cache.set(key, img);
        setPortraitTick((t) => t + 1);
      };
      img.onerror = () => {
        cache.set(key, 'error');
      };
      img.src = `/assets/portraits/${key}.jpg`;
    }
  }, [state.units, state.officers]);

  // Compute hover preview info (exact same pure core calculations as 2D map)
  const hoverInfo = useMemo(() => {
    if (!hoveredCoord) return null;
    const tile = getTile(state.map, hoveredCoord);
    if (!tile) return null;
    const key = hexKey(hoveredCoord);
    const city = Object.values(state.cities).find((c) => hexEqual(c.coord, hoveredCoord));
    const unit = Object.values(state.units).find(
      (u) => u.troops > 0 && hexEqual(u.coord, hoveredCoord),
    );

    let attackPreview: ReturnType<typeof previewUnitAttack> | null = null;
    let cityPreview: ReturnType<typeof previewCityAttack> | null = null;
    let firePreview: ReturnType<typeof previewFireChain> | null = null;
    let confusePreview: ReturnType<typeof previewConfuse> | null = null;

    if (selectedUnit && isPlayerTurn && !selectedUnit.acted) {
      if (actionMode.kind === 'attack' && unit && unit.factionId !== selectedUnit.factionId) {
        attackPreview = previewUnitAttack(state, selectedUnit.id, unit.id);
      } else if (
        actionMode.kind === 'tactic' &&
        unit &&
        unit.factionId !== selectedUnit.factionId
      ) {
        attackPreview = previewUnitAttack(state, selectedUnit.id, unit.id, actionMode.tacticId);
      } else if (
        actionMode.kind === 'attack_city' &&
        city &&
        city.factionId !== selectedUnit.factionId
      ) {
        cityPreview = previewCityAttack(state, selectedUnit.id, city.id);
      } else if (
        actionMode.kind === 'cast_fire' &&
        hexDistance(selectedUnit.coord, hoveredCoord) <= 2 &&
        isFlammableTerrain(tile.terrain)
      ) {
        firePreview = previewFireChain(state, hoveredCoord);
      } else if (
        actionMode.kind === 'cast_confuse' &&
        unit &&
        unit.factionId !== selectedUnit.factionId
      ) {
        confusePreview = previewConfuse(state, selectedUnit.id, unit.id);
      }
    }

    return { tile, key, city, unit, attackPreview, cityPreview, firePreview, confusePreview };
  }, [hoveredCoord, state, selectedUnit, isPlayerTurn, actionMode]);

  // Initialize Three.js Scene, Renderer, Static 3D Terrain, Water, Forests & Animation Loop
  useEffect(() => {
    const container = containerRef.current;
    if (!container) return;

    let renderer: THREE.WebGLRenderer;
    try {
      renderer = new THREE.WebGLRenderer({
        antialias: true,
        powerPreference: 'high-performance',
      });
    } catch {
      onFallbackTo2D?.();
      return;
    }

    const rect = container.getBoundingClientRect();
    const initW = Math.max(1, rect.width);
    const initH = Math.max(1, rect.height);

    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.setSize(initW, initH);
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 1.05;
    renderer.domElement.style.display = 'block';
    renderer.domElement.style.width = '100%';
    renderer.domElement.style.height = '100%';
    renderer.domElement.setAttribute('data-testid', 'map-canvas');
    container.innerHTML = '';
    container.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    scene.background = new THREE.Color('#e6decb');
    scene.fog = new THREE.FogExp2('#e6decb', 0.0052);

    const camera = new THREE.PerspectiveCamera(42, initW / initH, 0.5, 260);

    // Traditional warm ink-wash lighting rig
    const hemi = new THREE.HemisphereLight('#fff8e6', '#7b715e', 0.94);
    scene.add(hemi);

    const sun = new THREE.DirectionalLight('#fff2d4', 1.38);
    sun.position.set(
      terrainField.bounds.centerX + 38,
      58,
      terrainField.bounds.centerZ + 28,
    );
    sun.target.position.set(terrainField.bounds.centerX, 0, terrainField.bounds.centerZ);
    sun.castShadow = true;
    sun.shadow.mapSize.set(2048, 2048);
    sun.shadow.camera.near = 10;
    sun.shadow.camera.far = 160;
    const d = Math.max(terrainField.bounds.width, terrainField.bounds.depth) * 0.55;
    sun.shadow.camera.left = -d;
    sun.shadow.camera.right = d;
    sun.shadow.camera.top = d;
    sun.shadow.camera.bottom = -d;
    sun.shadow.bias = -0.0005;
    scene.add(sun, sun.target);

    const rim = new THREE.DirectionalLight('#b9d0de', 0.36);
    rim.position.set(terrainField.bounds.centerX - 45, 32, terrainField.bounds.centerZ - 35);
    scene.add(rim);

    // Build static 3D terrain, animated river water, instanced pine forests, gates, and draped hex grid
    const terrainMesh = createTerrainMesh(terrainField);
    scene.add(terrainMesh);

    const water = createWaterMesh(terrainField.bounds);
    scene.add(water.mesh);

    const forestGroup = createForestInstancedGroup(state.map, terrainField);
    scene.add(forestGroup);

    const gatesGroup = new THREE.Group();
    for (const tile of Object.values(state.map.tiles)) {
      if (tile.terrain !== 'gate') continue;
      const p = hexToWorld3D(tile.coord);
      const y = terrainField.sampleHeight(p.x, p.z);
      const gate = buildGate3D();
      gate.position.set(p.x, y, p.z);
      gatesGroup.add(gate);
    }
    scene.add(gatesGroup);

    const hexGrid = createDrapedHexGrid(state.map, terrainField);
    scene.add(hexGrid);

    const citiesGroup = new THREE.Group();
    const overlaysGroup = new THREE.Group();
    const missionsGroup = new THREE.Group();
    const unitsGroup = new THREE.Group();
    const fxGroup = new THREE.Group();
    scene.add(citiesGroup, overlaysGroup, missionsGroup, unitsGroup, fxGroup);

    sceneRef.current = scene;
    cameraRef.current = camera;
    rendererRef.current = renderer;
    terrainMeshRef.current = terrainMesh;
    hexGridRef.current = hexGrid;
    citiesGroupRef.current = citiesGroup;
    overlaysGroupRef.current = overlaysGroup;
    missionsGroupRef.current = missionsGroup;
    unitsGroupRef.current = unitsGroup;
    fxGroupRef.current = fxGroup;

    // Center camera initially on Xuchang/Zhongyuan heartland
    const xuchangCoord = state.cities.xuchang?.coord;
    if (xuchangCoord) {
      const xp = hexToWorld3D(xuchangCoord);
      camRef.current.targetX = xp.x + 6;
      camRef.current.targetZ = xp.z + 2;
      camRef.current.distance = 34;
    }

    const handleResize = () => {
      const el = containerRef.current;
      if (!el) return;
      const r = el.getBoundingClientRect();
      const w = Math.max(1, r.width);
      const h = Math.max(1, r.height);
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
      renderer.setSize(w, h);
    };
    window.addEventListener('resize', handleResize);

    // Keyboard Q/E rotation
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) return;
      if (e.key === 'q' || e.key === 'Q') camRef.current.yaw -= 0.14;
      if (e.key === 'e' || e.key === 'E') camRef.current.yaw += 0.14;
    };
    window.addEventListener('keydown', handleKeyDown);

    // Main 60fps 3D Animation & Render Loop
    let rafId = 0;
    const startClock = performance.now();
    const animate = (now: number) => {
      rafId = window.requestAnimationFrame(animate);
      water.uniforms.uTime.value = (now - startClock) * 0.001;

      // Update camera position from camRef (adaptive pitch by zoom distance + optional combat shake)
      const cam = camRef.current;
      const zoomNorm = (cam.distance - MIN_CAM_DIST) / (MAX_CAM_DIST - MIN_CAM_DIST);
      const pitch = THREE.MathUtils.lerp(0.5, 1.04, Math.max(0, Math.min(1, zoomNorm)));
      const horizDist = Math.cos(pitch) * cam.distance;
      const height = Math.sin(pitch) * cam.distance;

      let shakeX = 0;
      let shakeZ = 0;
      if (now < shakeUntilRef.current) {
        const intensity = ((shakeUntilRef.current - now) / 280) * 0.55;
        shakeX = (Math.random() - 0.5) * intensity;
        shakeZ = (Math.random() - 0.5) * intensity;
      }

      camera.position.set(
        cam.targetX + Math.sin(cam.yaw) * horizDist + shakeX,
        height,
        cam.targetZ + Math.cos(cam.yaw) * horizDist + shakeZ,
      );
      camera.lookAt(cam.targetX + shakeX * 0.4, 0.5, cam.targetZ + shakeZ * 0.4);

      // Update marching unit animations
      moveAnimsRef.current = moveAnimsRef.current.filter((m) => {
        const obj = unitObjectMapRef.current.get(m.unitId);
        const totalDuration = Math.max(1, (m.path.length - 1) * m.msPerHex);
        const elapsed = now - m.startMs;
        if (elapsed >= totalDuration) {
          if (obj) {
            const last = m.path[m.path.length - 1]!;
            const y = Math.max(WATER_LEVEL + 0.05, terrainField.sampleHeight(last.x, last.z));
            obj.position.set(last.x, y, last.z);
          }
          return false;
        }
        if (obj) {
          const segFloat = Math.max(0, elapsed / m.msPerHex);
          const segIdx = Math.min(m.path.length - 2, Math.floor(segFloat));
          const t = segFloat - segIdx;
          const p0 = m.path[segIdx]!;
          const p1 = m.path[segIdx + 1]!;
          const x = p0.x + (p1.x - p0.x) * t;
          const z = p0.z + (p1.z - p0.z) * t;
          const groundY = Math.max(WATER_LEVEL + 0.05, terrainField.sampleHeight(x, z));
          const bounce = Math.abs(Math.sin(t * Math.PI * 2)) * 0.24;
          obj.position.set(x, groundY + bounce, z);
        }
        return true;
      });

      // Update combat/charge lunge animations
      lungeAnimsRef.current = lungeAnimsRef.current.filter((l) => {
        const obj = unitObjectMapRef.current.get(l.attackerId);
        const t = (now - l.startMs) / l.durationMs;
        if (t >= 1) {
          if (obj) {
            const y = Math.max(WATER_LEVEL + 0.05, terrainField.sampleHeight(l.from.x, l.from.z));
            obj.position.set(l.from.x, y, l.from.z);
          }
          return false;
        }
        if (obj && t >= 0) {
          const thrust = t < 0.45 ? t / 0.45 : (1 - t) / 0.55;
          const ease = Math.sin(thrust * Math.PI * 0.5);
          const x = l.from.x + (l.to.x - l.from.x) * 0.62 * ease;
          const z = l.from.z + (l.to.z - l.from.z) * 0.62 * ease;
          const y = Math.max(WATER_LEVEL + 0.05, terrainField.sampleHeight(x, z));
          obj.position.set(x, y + 0.14 * ease, z);
        }
        return true;
      });

      // Update 3D particles
      particlesRef.current = particlesRef.current.filter((p) => {
        const age = now - p.birthMs;
        if (age >= p.lifeMs) {
          fxGroup.remove(p.mesh);
          disposeObject3D(p.mesh);
          return false;
        }
        const dt = age / 1000;
        p.mesh.position.x += p.vx * 0.016;
        p.mesh.position.y += p.vy * 0.016;
        p.mesh.position.z += p.vz * 0.016;
        const mat = p.mesh.material as THREE.MeshBasicMaterial;
        mat.opacity = Math.max(0, 1 - dt / (p.lifeMs / 1000));
        return true;
      });

      // Update floating 3D damage popups
      floatsRef.current = floatsRef.current.filter((f) => {
        const age = now - f.birthMs;
        if (age >= f.lifeMs) {
          fxGroup.remove(f.sprite);
          disposeObject3D(f.sprite);
          return false;
        }
        const prog = age / f.lifeMs;
        f.sprite.position.y = f.startY + prog * 2.2;
        f.sprite.material.opacity = Math.min(1, (1 - prog) * 1.45);
        return true;
      });

      renderer.render(scene, camera);
    };
    rafId = window.requestAnimationFrame(animate);

    return () => {
      window.cancelAnimationFrame(rafId);
      window.removeEventListener('resize', handleResize);
      window.removeEventListener('keydown', handleKeyDown);
      disposeObject3D(scene);
      renderer.dispose();
      sceneRef.current = null;
      cameraRef.current = null;
      rendererRef.current = null;
      terrainMeshRef.current = null;
      hexGridRef.current = null;
      citiesGroupRef.current = null;
      overlaysGroupRef.current = null;
      missionsGroupRef.current = null;
      unitsGroupRef.current = null;
      fxGroupRef.current = null;
      unitObjectMapRef.current.clear();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [terrainField]);

  // Toggle hex grid visibility cleanly
  useEffect(() => {
    if (hexGridRef.current) {
      hexGridRef.current.visible = showGrid;
    }
  }, [showGrid]);

  // Sync 3D Cities & Development Plot Facilities
  useEffect(() => {
    const group = citiesGroupRef.current;
    if (!group) return;
    clearGroup(group);

    for (const city of Object.values(state.cities)) {
      const faction = state.factions[city.factionId]!;
      const tier = getCityDevelopmentTier(city).tier;
      const p = hexToWorld3D(city.coord);
      const y = terrainField.sampleHeight(p.x, p.z);
      const isSelected = city.id === selectedCityId;

      const citadel = buildCityCitadel3D(tier, faction.color, faction.accentColor, isSelected);
      citadel.position.set(p.x, y, p.z);
      group.add(citadel);

      const labelSprite = createCityLabelSprite(
        city,
        tier,
        faction.color,
        faction.accentColor,
        faction.shortName,
      );
      labelSprite.position.set(p.x, y + (tier === 3 ? 3.2 : tier === 2 ? 2.6 : 2.15), p.z);
      group.add(labelSprite);

      // Built development plot facilities in 3D!
      for (const plot of city.plots) {
        if (!plot.facility) continue;
        const fp = hexToWorld3D(plot.coord);
        const fy = terrainField.sampleHeight(fp.x, fp.z);
        const facMesh = buildFacility3D(plot.facility.type, plot.facility.level);
        facMesh.position.set(fp.x, fy, fp.z);
        group.add(facMesh);
      }
    }
  }, [state.cities, state.factions, selectedCityId, terrainField]);

  // Sync 3D Field Units (Soldier Formations + Commander Portrait Billboards)
  useEffect(() => {
    const group = unitsGroupRef.current;
    if (!group) return;
    clearGroup(group);
    unitObjectMapRef.current.clear();

    for (const unit of Object.values(state.units)) {
      if (unit.troops <= 0) continue;
      const faction = state.factions[unit.factionId]!;
      const derived = getUnitDerivedStats(state, unit);
      const commander = state.officers[unit.officerIds[0]!];
      const orderSummary = getUnitOrderSummary(state, unit.factionId, unit.order);
      const isSelected = unit.id === selectedUnitId;

      const cached = commander?.portraitKey
        ? portraitCacheRef.current.get(commander.portraitKey)
        : null;
      const portraitImg = cached instanceof HTMLImageElement ? cached : null;

      const p = hexToWorld3D(unit.coord);
      const y = Math.max(WATER_LEVEL + 0.05, terrainField.sampleHeight(p.x, p.z));

      const unitRoot = new THREE.Group();
      unitRoot.position.set(p.x, y, p.z);

      const formation = buildUnitFormation3D(
        unit.branch,
        unit.troops,
        faction.color,
        faction.accentColor,
        isSelected,
      );
      unitRoot.add(formation);

      const billboard = createUnitBillboardSprite({
        commander,
        portraitImg,
        leaderName: derived.leaderName,
        troops: unit.troops,
        maxTroops: unit.maxTroops,
        factionColor: faction.color,
        accentColor: faction.accentColor,
        isSelected,
        missionShortLabel: orderSummary?.valid ? orderSummary.shortLabel : null,
        confused: unit.confusedTurns > 0,
      });
      billboard.position.set(0, 2.25, 0);
      unitRoot.add(billboard);

      group.add(unitRoot);
      unitObjectMapRef.current.set(unit.id, unitRoot);
    }
  }, [state.units, state.officers, state.factions, state.cities, selectedUnitId, portraitTick, terrainField]);

  // Sync 3D Mission Trajectory Arcs & Target Reticles
  useEffect(() => {
    const group = missionsGroupRef.current;
    if (!group) return;
    clearGroup(group);

    for (const unit of Object.values(state.units)) {
      if (unit.troops <= 0) continue;
      const summary = getUnitOrderSummary(state, unit.factionId, unit.order);
      if (!summary?.valid || !summary.targetCoord) continue;
      const isSelected = unit.id === selectedUnitId;
      const faction = state.factions[unit.factionId]!;
      if (!isSelected && !faction.isPlayer) continue;

      const from2D = hexToWorld3D(unit.coord);
      const to2D = hexToWorld3D(summary.targetCoord);
      const fromY = Math.max(WATER_LEVEL + 0.1, terrainField.sampleHeight(from2D.x, from2D.z)) + 0.6;
      const toY = Math.max(WATER_LEVEL + 0.1, terrainField.sampleHeight(to2D.x, to2D.z)) + 0.8;
      const midX = (from2D.x + to2D.x) * 0.5;
      const midZ = (from2D.z + to2D.z) * 0.5;
      const arcPeak = Math.max(fromY, toY) + 3.6;

      const curve = new THREE.QuadraticBezierCurve3(
        new THREE.Vector3(from2D.x, fromY, from2D.z),
        new THREE.Vector3(midX, arcPeak, midZ),
        new THREE.Vector3(to2D.x, toY, to2D.z),
      );
      const pts = curve.getPoints(32);
      const geom = new THREE.BufferGeometry().setFromPoints(pts);
      const mat = new THREE.LineDashedMaterial({
        color: isSelected ? '#e0351f' : '#c9563c',
        dashSize: 0.9,
        gapSize: 0.55,
        transparent: true,
        opacity: isSelected ? 0.95 : 0.55,
      });
      const line = new THREE.Line(geom, mat);
      line.computeLineDistances();
      group.add(line);

      // Pulsing target ring at destination
      const ring = new THREE.Mesh(
        new THREE.RingGeometry(1.15, 1.48, 28),
        new THREE.MeshBasicMaterial({
          color: isSelected ? '#ffd86b' : '#e0351f',
          side: THREE.DoubleSide,
          transparent: true,
          opacity: isSelected ? 0.92 : 0.6,
        }),
      );
      ring.rotation.x = -Math.PI / 2;
      ring.position.set(to2D.x, toY - 0.55, to2D.z);
      group.add(ring);
    }

    // 명령 없이 진행하면 이번 턴에 멈출 칸
    for (const step of autoSteps) {
      if (!step.moves) continue;
      const isSelected = step.unitId === selectedUnitId;
      const pos = hexToWorld3D(step.coord);
      group.add(
        createDrapedHexPolygon(
          step.coord,
          terrainField,
          step.fights ? '#e0351f' : '#ffd86b',
          isSelected ? 0.62 : 0.36,
          0.78,
          0.13,
        ),
      );
      const marker = new THREE.Mesh(
        new THREE.ConeGeometry(0.42, 0.95, 4),
        new THREE.MeshBasicMaterial({
          color: step.fights ? '#e0351f' : '#ffd86b',
          transparent: true,
          opacity: isSelected ? 0.98 : 0.7,
        }),
      );
      marker.rotation.x = Math.PI;
      marker.position.set(
        pos.x,
        Math.max(WATER_LEVEL + 0.1, terrainField.sampleHeight(pos.x, pos.z)) + 1.5,
        pos.z,
      );
      group.add(marker);
    }
  }, [state.units, state.cities, state.factions, selectedUnitId, terrainField, autoSteps]);

  // Sync Terrain Overlays (Reachable hexes, ZOC, Active Fires, Fire Traps, Hover Highlight, Fire Preview)
  useEffect(() => {
    const group = overlaysGroupRef.current;
    if (!group) return;
    clearGroup(group);

    // Reachable & ZOC hexes
    for (const info of reachableHexes.values()) {
      if (selectedUnit && hexEqual(info.coord, selectedUnit.coord)) continue;
      const fill = createDrapedHexPolygon(
        info.coord,
        terrainField,
        info.stoppedByZoc ? '#d94832' : '#2d7a78',
        info.stoppedByZoc ? 0.34 : 0.28,
        0.92,
        0.09,
      );
      group.add(fill);
    }

    // Active Fires
    for (const fire of Object.values(state.fires)) {
      const p = hexToWorld3D(fire.coord);
      const y = Math.max(WATER_LEVEL + 0.05, terrainField.sampleHeight(p.x, p.z));
      const glow = createDrapedHexPolygon(fire.coord, terrainField, '#eb541e', 0.45, 0.92, 0.1);
      group.add(glow);

      const flame = new THREE.Mesh(
        new THREE.ConeGeometry(0.45, 1.25, 6),
        new THREE.MeshBasicMaterial({ color: '#ff7b24', transparent: true, opacity: 0.88 }),
      );
      flame.position.set(p.x, y + 0.62, p.z);
      group.add(flame);
    }

    // Fire traps
    for (const trap of Object.values(state.fireTraps)) {
      const p = hexToWorld3D(trap.coord);
      const y = Math.max(WATER_LEVEL + 0.05, terrainField.sampleHeight(p.x, p.z));
      const orb = new THREE.Mesh(
        new THREE.SphereGeometry(0.26, 10, 10),
        new THREE.MeshStandardMaterial({
          color: trap.kind === 'inferno' ? '#c92a18' : '#e07a1a',
          emissive: '#6e1e08',
        }),
      );
      orb.position.set(p.x, y + 0.3, p.z);
      group.add(orb);
    }

    // Fire chain preview
    if (hoverInfo?.firePreview) {
      for (const c of hoverInfo.firePreview.ignitedCoords) {
        group.add(createDrapedHexPolygon(c, terrainField, '#ff8e24', 0.48, 0.92, 0.12));
      }
    }

    // Hover hex highlight
    if (hoveredCoord && getTile(state.map, hoveredCoord)) {
      group.add(createDrapedHexPolygon(hoveredCoord, terrainField, '#fff4cf', 0.32, 0.96, 0.13));
    }
  }, [reachableHexes, selectedUnit, state.fires, state.fireTraps, state.map, hoveredCoord, hoverInfo, terrainField]);

  // Trigger 3D Animations, Particles, Damage Popups & General Cut-in on VisualBatch
  useEffect(() => {
    if (!visualBatch || visualBatch.events.length === 0) return;
    const fxGroup = fxGroupRef.current;
    if (!fxGroup) return;

    const now = performance.now();
    const spawnBurst = (
      x: number,
      z: number,
      count: number,
      color: string,
      speed = 1.6,
      lifeMs = 520,
    ) => {
      const baseY = Math.max(WATER_LEVEL + 0.1, terrainField.sampleHeight(x, z)) + 0.45;
      for (let i = 0; i < count; i += 1) {
        const ang = Math.random() * Math.PI * 2;
        const spd = (0.35 + Math.random() * 0.85) * speed;
        const mesh = new THREE.Mesh(
          new THREE.SphereGeometry(0.11 + Math.random() * 0.08, 6, 6),
          new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.92 }),
        );
        mesh.position.set(x, baseY, z);
        fxGroup.add(mesh);
        particlesRef.current.push({
          mesh,
          vx: Math.cos(ang) * spd,
          vy: 1.4 + Math.random() * 1.8,
          vz: Math.sin(ang) * spd,
          birthMs: now,
          lifeMs,
        });
      }
    };

    const spawnPopup = (x: number, z: number, text: string, color: string) => {
      const y = Math.max(WATER_LEVEL + 0.1, terrainField.sampleHeight(x, z)) + 2.4;
      const sprite = createFloatingTextSprite(text, color);
      sprite.position.set(x, y, z);
      fxGroup.add(sprite);
      floatsRef.current.push({ sprite, startY: y, birthMs: now, lifeMs: 1150 });
    };

    for (const ev of visualBatch.events) {
      if (ev.kind === 'move' && ev.path.length >= 2) {
        const pts = ev.path.map(hexToWorld3D);
        moveAnimsRef.current.push({
          unitId: ev.unitId,
          path: pts,
          startMs: now,
          msPerHex: 160,
        });
        for (const p of pts) {
          spawnBurst(p.x, p.z, 3, '#cbb68e', 0.8, 420);
        }
      } else if (ev.kind === 'attack') {
        const from = hexToWorld3D(ev.attackerCoord);
        const to = hexToWorld3D(ev.defenderCoord);
        lungeAnimsRef.current.push({
          attackerId: ev.attackerId,
          from,
          to,
          startMs: now,
          durationMs: 360,
        });
        shakeUntilRef.current = now + (ev.crit || ev.tacticName ? 280 : 180);
        spawnBurst(to.x, to.z, ev.crit ? 14 : 8, ev.crit ? '#ffd24c' : '#e64d2e', 2.1, 600);
        spawnPopup(
          to.x,
          to.z,
          `${ev.crit ? '회심! ' : ''}-${ev.damage.toLocaleString()}`,
          ev.crit ? '#ffe169' : '#ff6b52',
        );
        if (ev.tacticName || ev.crit) {
          const faction = state.factions[ev.attackerFactionId];
          setCutin({
            officerId: ev.leaderOfficerId,
            leaderName: ev.leaderName,
            title: ev.tacticName
              ? `${ev.tacticName}${ev.crit ? ' · 회심 일격!' : ' 발동!'}`
              : '회심의 일격!',
            factionColor: faction?.color ?? '#7d1f18',
            expiresAt: now + 1500,
          });
        }
      } else if (ev.kind === 'siege') {
        const from = hexToWorld3D(ev.attackerCoord);
        const to = hexToWorld3D(ev.cityCoord);
        lungeAnimsRef.current.push({
          attackerId: ev.attackerId,
          from,
          to,
          startMs: now,
          durationMs: 380,
        });
        shakeUntilRef.current = now + 260;
        spawnBurst(to.x, to.z, 12, '#d48a38', 2.0, 620);
        spawnPopup(
          to.x,
          to.z,
          ev.captured ? `${ev.cityName} 함락!` : `내구 -${ev.defenseDamage}`,
          ev.captured ? '#ffe066' : '#ff9f43',
        );
        if (ev.captured) {
          const faction = state.factions[ev.attackerFactionId];
          setCutin({
            officerId: ev.leaderOfficerId,
            leaderName: ev.leaderName,
            title: `${ev.cityName} 점령!`,
            factionColor: faction?.color ?? '#7d1f18',
            expiresAt: now + 1600,
          });
        }
      } else if (ev.kind === 'fire') {
        shakeUntilRef.current = now + 260;
        for (const c of ev.ignitedCoords) {
          const p = hexToWorld3D(c);
          spawnBurst(p.x, p.z, 7, '#ff6d1f', 1.8, 650);
        }
      }
    }
  }, [visualBatch, state.factions, terrainField]);

  // Auto-dismiss general cut-in banner
  useEffect(() => {
    if (!cutin) return;
    const remain = Math.max(100, cutin.expiresAt - performance.now());
    const timer = window.setTimeout(() => setCutin(null), remain);
    return () => window.clearTimeout(timer);
  }, [cutin]);

  // Raycast helper: screen (clientX, clientY) -> 3D terrain intersection -> HexCoord
  const pickHexAtClient = (clientX: number, clientY: number): HexCoord | null => {
    const renderer = rendererRef.current;
    const camera = cameraRef.current;
    const terrain = terrainMeshRef.current;
    if (!renderer || !camera || !terrain) return null;

    const rect = renderer.domElement.getBoundingClientRect();
    const ndcX = ((clientX - rect.left) / rect.width) * 2 - 1;
    const ndcY = -((clientY - rect.top) / rect.height) * 2 + 1;

    const raycaster = new THREE.Raycaster();
    raycaster.setFromCamera(new THREE.Vector2(ndcX, ndcY), camera);
    const hits = raycaster.intersectObject(terrain, false);
    if (hits.length > 0) {
      const pt = hits[0]!.point;
      const coord = world3DToHex(pt.x, pt.z);
      return getTile(state.map, coord) ? coord : null;
    }

    // Fallback flat plane y = 0.4
    const plane = new THREE.Plane(new THREE.Vector3(0, 1, 0), -0.4);
    const hitPt = new THREE.Vector3();
    if (raycaster.ray.intersectPlane(plane, hitPt)) {
      const coord = world3DToHex(hitPt.x, hitPt.z);
      return getTile(state.map, coord) ? coord : null;
    }
    return null;
  };

  const handleHexClick = (coord: HexCoord) => {
    const key = hexKey(coord);
    const tile = getTile(state.map, coord);
    if (!tile) return;

    const clickedUnit = Object.values(state.units).find(
      (u) => u.troops > 0 && hexEqual(u.coord, coord),
    );
    const clickedCity = Object.values(state.cities).find((c) => hexEqual(c.coord, coord));

    if (selectedUnit && isPlayerTurn && selectedUnit.factionId === state.factionOrder[state.activeFactionIndex]) {
      if (actionMode.kind === 'set_goal') {
        onCommand({
          type: 'set_unit_order',
          unitId: selectedUnit.id,
          order: resolveOrderForHex(state, selectedUnit.factionId, coord),
        });
        return;
      }
      if (actionMode.kind === 'attack' && clickedUnit && clickedUnit.factionId !== selectedUnit.factionId) {
        onCommand({ type: 'attack_unit', attackerId: selectedUnit.id, defenderId: clickedUnit.id });
        return;
      }
      if (actionMode.kind === 'tactic' && clickedUnit && clickedUnit.factionId !== selectedUnit.factionId) {
        onCommand({
          type: 'use_tactic',
          attackerId: selectedUnit.id,
          defenderId: clickedUnit.id,
          tacticId: actionMode.tacticId,
        });
        return;
      }
      if (actionMode.kind === 'attack_city' && clickedCity && clickedCity.factionId !== selectedUnit.factionId) {
        onCommand({ type: 'attack_city', attackerId: selectedUnit.id, cityId: clickedCity.id });
        return;
      }
      if (actionMode.kind === 'cast_fire') {
        onCommand({ type: 'cast_fire', casterId: selectedUnit.id, targetCoord: coord });
        return;
      }
      if (actionMode.kind === 'cast_confuse' && clickedUnit && clickedUnit.factionId !== selectedUnit.factionId) {
        onCommand({ type: 'cast_confuse', casterId: selectedUnit.id, targetId: clickedUnit.id });
        return;
      }
      if (actionMode.kind === 'place_trap') {
        onCommand({
          type: 'place_fire_trap',
          unitId: selectedUnit.id,
          targetCoord: coord,
          kind: actionMode.trapKind,
        });
        return;
      }
      if (
        (actionMode.kind === 'move' || actionMode.kind === 'idle') &&
        reachableHexes.has(key) &&
        !hexEqual(coord, selectedUnit.coord) &&
        !clickedUnit
      ) {
        onCommand({ type: 'move_unit', unitId: selectedUnit.id, destination: coord });
        return;
      }
    }

    if (clickedUnit) {
      onSelectUnit(clickedUnit.id);
      return;
    }
    if (clickedCity) {
      onSelectCity(clickedCity.id);
      return;
    }
    onCancelMode();
  };

  const clampCameraTarget = () => {
    const b = terrainField.bounds;
    camRef.current.targetX = Math.max(b.minX + 6, Math.min(b.maxX - 6, camRef.current.targetX));
    camRef.current.targetZ = Math.max(b.minZ + 6, Math.min(b.maxZ - 6, camRef.current.targetZ));
  };

  const applyZoom = (factor: number) => {
    camRef.current.distance = Math.max(
      MIN_CAM_DIST,
      Math.min(MAX_CAM_DIST, camRef.current.distance * factor),
    );
    setHudZoomPct(Math.round((36 / camRef.current.distance) * 100));
  };

  const cutinOfficer = cutin ? state.officers[cutin.officerId] : undefined;

  return (
    <div
      className="map-stage"
      data-testid="map-3d-stage"
      onContextMenu={(e) => e.preventDefault()}
    >
      <div
        ref={containerRef}
        className="map-canvas"
        onMouseDown={(e) => {
          dragRef.current = {
            active: true,
            button: e.button,
            moved: false,
            startX: e.clientX,
            startY: e.clientY,
            lastX: e.clientX,
            lastY: e.clientY,
          };
        }}
        onMouseMove={(e) => {
          if (dragRef.current.active) {
            const dx = e.clientX - dragRef.current.lastX;
            const dy = e.clientY - dragRef.current.lastY;
            dragRef.current.lastX = e.clientX;
            dragRef.current.lastY = e.clientY;
            if (Math.hypot(e.clientX - dragRef.current.startX, e.clientY - dragRef.current.startY) > 5) {
              dragRef.current.moved = true;
            }
            if (dragRef.current.button === 2 || e.shiftKey) {
              // Right-drag or Shift+drag rotates 3D camera yaw
              camRef.current.yaw -= dx * 0.007;
            } else {
              // Left-drag pans along camera-relative XZ axes
              const panScale = camRef.current.distance * 0.0017;
              const cosY = Math.cos(camRef.current.yaw);
              const sinY = Math.sin(camRef.current.yaw);
              camRef.current.targetX -= (dx * cosY + dy * sinY) * panScale;
              camRef.current.targetZ -= (-dx * sinY + dy * cosY) * panScale;
              clampCameraTarget();
            }
            return;
          }
          const picked = pickHexAtClient(e.clientX, e.clientY);
          setHoveredCoord((prev) => {
            if (!picked && !prev) return prev;
            if (picked && prev && hexEqual(picked, prev)) return prev;
            return picked;
          });
        }}
        onMouseUp={(e) => {
          const wasDrag = dragRef.current.moved;
          const btn = dragRef.current.button;
          dragRef.current.active = false;
          if (!wasDrag && btn === 0) {
            const coord = pickHexAtClient(e.clientX, e.clientY);
            if (coord) handleHexClick(coord);
          }
        }}
        onMouseLeave={() => {
          dragRef.current.active = false;
          setHoveredCoord(null);
        }}
        onWheel={(e) => {
          e.preventDefault();
          applyZoom(e.deltaY > 0 ? 1.1 : 0.9);
        }}
      />

      {/* General Tactic / Crit Cut-in Banner */}
      {cutin && cutinOfficer && (
        <div
          className="cutin-banner"
          style={{ borderColor: cutin.factionColor }}
          data-testid="cutin-banner"
        >
          <Portrait officer={cutinOfficer} factionColor={cutin.factionColor} size={64} />
          <div>
            <div style={{ fontSize: 12, color: '#f3d9a4', fontWeight: 700 }}>{cutin.leaderName}</div>
            <div className="serif-title" style={{ fontSize: 22, color: '#fff9ee', margin: 0 }}>
              {cutin.title}
            </div>
          </div>
        </div>
      )}

      {/* Top-Left 3D Camera & View Mode Toolbar */}
      <div className="map-hud-top-left" style={{ flexWrap: 'wrap' }}>
        <button
          type="button"
          className="btn"
          data-testid="zoom-in-btn"
          onClick={() => applyZoom(0.82)}
        >
          ＋ 확대
        </button>
        <button
          type="button"
          className="btn"
          data-testid="zoom-out-btn"
          onClick={() => applyZoom(1.2)}
        >
          － 축소
        </button>
        <button
          type="button"
          className="btn"
          data-testid="rotate-left-btn"
          title="카메라 좌회전 (Q 또는 우클릭 드래그)"
          onClick={() => {
            camRef.current.yaw -= 0.32;
          }}
        >
          ↺ 회전
        </button>
        <button
          type="button"
          className="btn"
          data-testid="rotate-right-btn"
          title="카메라 우회전 (E 또는 우클릭 드래그)"
          onClick={() => {
            camRef.current.yaw += 0.32;
          }}
        >
          ↻ 회전
        </button>
        <button
          type="button"
          className="btn"
          onClick={() => {
            const xp = state.cities.xuchang
              ? hexToWorld3D(state.cities.xuchang.coord)
              : { x: terrainField.bounds.centerX, z: terrainField.bounds.centerZ };
            camRef.current.targetX = xp.x + 5;
            camRef.current.targetZ = xp.z + 2;
            camRef.current.distance = 34;
            camRef.current.yaw = 0;
            setHudZoomPct(100);
          }}
        >
          중원 중앙
        </button>
        <button
          type="button"
          className={`btn ${showGrid ? 'btn-active' : ''}`}
          onClick={() => setShowGrid((v) => !v)}
        >
          격자 {showGrid ? 'ON' : 'OFF'}
        </button>
        {onSwitchTo2D && (
          <button
            type="button"
            className="btn"
            data-testid="toggle-map-mode-btn"
            onClick={onSwitchTo2D}
          >
            2D 평면 전환
          </button>
        )}
        <span
          className="floating-card"
          style={{ padding: '4px 8px', fontSize: 11, fontWeight: 700 }}
          data-testid="zoom-lod-badge"
        >
          3D 수묵 산수 · {hudZoomPct}%
        </span>
        {actionMode.kind !== 'idle' && (
          <div className="mode-banner">
            <span>{actionModeLabel(actionMode)}</span>
            <button
              type="button"
              className="btn btn-dark"
              style={{ padding: '2px 8px' }}
              onClick={onCancelMode}
            >
              취소
            </button>
          </div>
        )}
      </div>

      {/* Bottom-Left Tactical Hover Tooltip */}
      {hoverInfo && (
        <div className="map-hud-bottom-left">
          <div className="floating-card" style={{ padding: '6px 10px', fontSize: 12 }}>
            <div>
              <strong>{TERRAIN_LABELS[hoverInfo.tile.terrain]}</strong> ({hoverInfo.tile.coord.q},{' '}
              {hoverInfo.tile.coord.r})
              {hoverInfo.city && (
                <>
                  {' '}
                  · {hoverInfo.city.name} Lv{getCityDevelopmentTier(hoverInfo.city).tier} (내구{' '}
                  {hoverInfo.city.defense}/{hoverInfo.city.maxDefense}, 병력{' '}
                  {hoverInfo.city.troops.toLocaleString()})
                </>
              )}
              {hoverInfo.unit && (
                <>
                  {' '}
                  · {BRANCH_LABELS[hoverInfo.unit.branch]} {hoverInfo.unit.troops.toLocaleString()}명
                </>
              )}
            </div>
            {hoverInfo.tile.terrain === 'plot' &&
              (() => {
                const ownerCity = Object.values(state.cities).find((c) =>
                  c.plots.some((p) => hexEqual(p.coord, hoverInfo.tile.coord)),
                );
                const plot = ownerCity?.plots.find((p) => hexEqual(p.coord, hoverInfo.tile.coord));
                if (!ownerCity || !plot) return null;
                return (
                  <div style={{ color: 'var(--ink-secondary)' }}>
                    {ownerCity.name} 개발 구획:{' '}
                    {plot.facility
                      ? `${FACILITY_LABELS[plot.facility.type]} Lv${plot.facility.level}`
                      : '비어 있음 (도시 패널에서 건설 가능)'}
                  </div>
                );
              })()}
            {hoverInfo.attackPreview?.ok && (
              <div style={{ color: 'var(--cinnabar)', fontWeight: 700, marginTop: 3 }}>
                {actionMode.kind === 'tactic' ? `[${TACTIC_CATALOG[actionMode.tacticId].name}] ` : ''}
                예상 피해 {hoverInfo.attackPreview.expectedDamage.toLocaleString()} · 반격{' '}
                {hoverInfo.attackPreview.counterDamage.toLocaleString()} · 성공률{' '}
                {Math.round(hoverInfo.attackPreview.successChance * 100)}% · 회심률{' '}
                {Math.round(hoverInfo.attackPreview.critChance * 100)}%
              </div>
            )}
            {hoverInfo.cityPreview?.ok && (
              <div style={{ color: 'var(--cinnabar)', fontWeight: 700, marginTop: 3 }}>
                공성 예상: 내구 -{hoverInfo.cityPreview.defenseDamage}, 수비병 -
                {hoverInfo.cityPreview.troopsDamage}
                {hoverInfo.cityPreview.willCapture ? ' (점령 가능!)' : ''}
              </div>
            )}
            {hoverInfo.firePreview && (
              <div style={{ color: '#c45212', fontWeight: 700, marginTop: 3 }}>
                화계 예상 연쇄: {hoverInfo.firePreview.ignitedCoords.length}칸 점화 · 화구{' '}
                {hoverInfo.firePreview.detonatedTrapIds.length}개 기폭
              </div>
            )}
            {hoverInfo.confusePreview?.ok && (
              <div style={{ color: '#6b3e8c', fontWeight: 700, marginTop: 3 }}>
                혼란 계략 성공률: {Math.round(hoverInfo.confusePreview.successChance * 100)}%
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
