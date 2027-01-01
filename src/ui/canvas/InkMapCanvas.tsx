import { useEffect, useMemo, useRef, useState } from 'react';
import {
  axialToPixel,
  BRANCH_LABELS,
  FACILITY_LABELS,
  getTile,
  getTraitDefinition,
  getUnitDerivedStats,
  hexDistance,
  hexEqual,
  hexKey,
  isFlammableTerrain,
  pixelToAxial,
  previewCityAttack,
  previewConfuse,
  previewFireChain,
  previewUnitAttack,
  TACTIC_CATALOG,
  type FacilityType,
  type GameCommand,
  type GameState,
  type HexCoord,
  type ReachableHexInfo,
  type TerrainType,
  type UnitBranch,
} from '../../core';
import type { ActionMode } from '../store';

const HEX_SIZE = 30;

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

const TERRAIN_COLORS: Record<TerrainType, string> = {
  plain: '#e8e0cc',
  plot: '#e1d4b7',
  road: '#d5c199',
  forest: '#9eb28f',
  mountain: '#8a847a',
  river: '#5a889e',
  ford: '#9ab7bc',
  city: '#d7c6a5',
  gate: '#b7a68d',
};

const BRANCH_HANJA: Record<UnitBranch, string> = {
  sword: '劍',
  spear: '槍',
  halberd: '戟',
  bow: '弓',
  cavalry: '騎',
};

const FACILITY_HANJA: Record<FacilityType, string> = {
  market: '市',
  farm: '農',
  barracks: '兵',
  smith: '鍛',
  stable: '廐',
};

function drawHexPath(ctx: CanvasRenderingContext2D, cx: number, cy: number, radius: number): void {
  ctx.beginPath();
  for (let i = 0; i < 6; i += 1) {
    const angle = (Math.PI / 180) * (60 * i - 30);
    const x = cx + radius * Math.cos(angle);
    const y = cy + radius * Math.sin(angle);
    if (i === 0) ctx.moveTo(x, y);
    else ctx.lineTo(x, y);
  }
  ctx.closePath();
}

function drawInkMountain(ctx: CanvasRenderingContext2D, cx: number, cy: number, r: number): void {
  ctx.save();
  ctx.fillStyle = '#656058';
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.65, cy + r * 0.35);
  ctx.lineTo(cx - r * 0.15, cy - r * 0.45);
  ctx.lineTo(cx + r * 0.25, cy + r * 0.35);
  ctx.closePath();
  ctx.fill();

  ctx.fillStyle = '#4f4a43';
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.1, cy + r * 0.4);
  ctx.lineTo(cx + r * 0.3, cy - r * 0.32);
  ctx.lineTo(cx + r * 0.7, cy + r * 0.4);
  ctx.closePath();
  ctx.fill();

  ctx.strokeStyle = 'rgba(30, 26, 22, 0.55)';
  ctx.lineWidth = 1.2;
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.15, cy - r * 0.45);
  ctx.lineTo(cx - r * 0.55, cy + r * 0.3);
  ctx.moveTo(cx + r * 0.3, cy - r * 0.32);
  ctx.lineTo(cx + r * 0.62, cy + r * 0.36);
  ctx.stroke();
  ctx.restore();
}

function drawInkForest(ctx: CanvasRenderingContext2D, cx: number, cy: number, r: number): void {
  ctx.save();
  const trees = [
    [-0.3, -0.1, 0.28],
    [0.24, -0.15, 0.26],
    [0.0, 0.2, 0.3],
  ] as const;
  for (const [ox, oy, sz] of trees) {
    const tx = cx + ox * r;
    const ty = cy + oy * r;
    ctx.fillStyle = 'rgba(42, 74, 46, 0.52)';
    ctx.beginPath();
    ctx.moveTo(tx, ty - sz * r);
    ctx.lineTo(tx - sz * 0.75 * r, ty + sz * 0.6 * r);
    ctx.lineTo(tx + sz * 0.75 * r, ty + sz * 0.6 * r);
    ctx.closePath();
    ctx.fill();
  }
  ctx.restore();
}

function drawInkWater(ctx: CanvasRenderingContext2D, cx: number, cy: number, r: number, ford: boolean): void {
  ctx.save();
  ctx.strokeStyle = ford ? 'rgba(248, 242, 228, 0.65)' : 'rgba(232, 244, 248, 0.38)';
  ctx.lineWidth = ford ? 1.5 : 1.1;
  for (const dy of [-0.22, 0.18]) {
    ctx.beginPath();
    ctx.moveTo(cx - r * 0.42, cy + dy * r);
    ctx.quadraticCurveTo(cx - r * 0.12, cy + (dy - 0.1) * r, cx + r * 0.12, cy + dy * r);
    ctx.quadraticCurveTo(cx + r * 0.3, cy + (dy + 0.08) * r, cx + r * 0.44, cy + dy * r);
    ctx.stroke();
  }
  ctx.restore();
}

interface InkMapCanvasProps {
  state: GameState;
  selectedCityId: string | null;
  selectedUnitId: string | null;
  actionMode: ActionMode;
  reachableHexes: Map<string, ReachableHexInfo>;
  isPlayerTurn: boolean;
  onSelectCity: (cityId: string | null) => void;
  onSelectUnit: (unitId: string | null) => void;
  onCancelMode: () => void;
  onCommand: (cmd: GameCommand) => void;
}

export function InkMapCanvas({
  state,
  selectedCityId,
  selectedUnitId,
  actionMode,
  reachableHexes,
  isPlayerTurn,
  onSelectCity,
  onSelectUnit,
  onCancelMode,
  onCommand,
}: InkMapCanvasProps) {
  const canvasRef = useRef<HTMLCanvasElement | null>(null);
  const paperImageRef = useRef<HTMLImageElement | null>(null);
  const [paperLoaded, setPaperLoaded] = useState(false);

  // Camera state centered near central Zhongyuan (Chenliu / Xuchang)
  const [camera, setCamera] = useState<{ x: number; y: number; zoom: number }>({
    x: -720,
    y: -520,
    zoom: 0.96,
  });
  const [isPanning, setIsPanning] = useState(false);
  const dragRef = useRef<{
    active: boolean;
    moved: boolean;
    startX: number;
    startY: number;
    camX: number;
    camY: number;
  }>({ active: false, moved: false, startX: 0, startY: 0, camX: 0, camY: 0 });

  const [hoveredCoord, setHoveredCoord] = useState<HexCoord | null>(null);

  // Load hanji texture once
  useEffect(() => {
    const img = new Image();
    img.src = '/assets/textures/hanji-bg.jpg';
    img.onload = () => {
      paperImageRef.current = img;
      setPaperLoaded(true);
    };
  }, []);

  // Center map cleanly on initial mount
  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const rect = canvas.getBoundingClientRect();
    const centerHex = axialToPixel({ q: 11, r: 11 }, HEX_SIZE);
    setCamera({
      x: rect.width * 0.5 - centerHex.x * 0.92,
      y: rect.height * 0.5 - centerHex.y * 0.92,
      zoom: 0.92,
    });
  }, []);

  // Keyboard shortcuts (Escape cancels mode, WASD/Arrows pan)
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        onCancelMode();
        return;
      }
      const step = 48;
      if (e.key === 'ArrowLeft' || e.key === 'a') {
        setCamera((c) => ({ ...c, x: c.x + step }));
      } else if (e.key === 'ArrowRight' || e.key === 'd') {
        setCamera((c) => ({ ...c, x: c.x - step }));
      } else if (e.key === 'ArrowUp' || e.key === 'w') {
        setCamera((c) => ({ ...c, y: c.y + step }));
      } else if (e.key === 'ArrowDown' || e.key === 's') {
        setCamera((c) => ({ ...c, y: c.y - step }));
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [onCancelMode]);

  const selectedUnit = selectedUnitId ? state.units[selectedUnitId] : undefined;

  // Live QoL hover previews wired directly to src/core/
  const hoverInfo = useMemo(() => {
    if (!hoveredCoord) return null;
    const tile = getTile(state.map, hoveredCoord);
    if (!tile) return null;
    const key = hexKey(hoveredCoord);
    const hoveredUnit = Object.values(state.units).find(
      (u) => u.troops > 0 && hexKey(u.coord) === key,
    );
    const hoveredCity = tile.cityId ? state.cities[tile.cityId] : undefined;

    let attackPreview = null;
    let cityAttackPreview = null;
    let firePreview = null;
    let confusePreview = null;

    if (selectedUnit && isPlayerTurn) {
      if (actionMode.kind === 'attack' && hoveredUnit && hoveredUnit.factionId !== selectedUnit.factionId) {
        attackPreview = previewUnitAttack(state, selectedUnit.id, hoveredUnit.id);
      } else if (
        actionMode.kind === 'tactic' &&
        hoveredUnit &&
        hoveredUnit.factionId !== selectedUnit.factionId
      ) {
        attackPreview = previewUnitAttack(state, selectedUnit.id, hoveredUnit.id, actionMode.tacticId);
        if (attackPreview.ok && attackPreview.firePreview) {
          firePreview = attackPreview.firePreview;
        }
      } else if (
        actionMode.kind === 'attack_city' &&
        hoveredCity &&
        hoveredCity.factionId !== selectedUnit.factionId
      ) {
        cityAttackPreview = previewCityAttack(state, selectedUnit.id, hoveredCity.id);
      } else if (
        actionMode.kind === 'cast_fire' &&
        hexDistance(selectedUnit.coord, hoveredCoord) <= 2 &&
        isFlammableTerrain(tile.terrain)
      ) {
        firePreview = previewFireChain(state, hoveredCoord, selectedUnit);
      } else if (
        actionMode.kind === 'cast_confuse' &&
        hoveredUnit &&
        hoveredUnit.factionId !== selectedUnit.factionId
      ) {
        confusePreview = previewConfuse(state, selectedUnit.id, hoveredUnit.id);
      }
    }

    return {
      tile,
      hoveredUnit,
      hoveredCity,
      attackPreview,
      cityAttackPreview,
      firePreview,
      confusePreview,
    };
  }, [hoveredCoord, state, selectedUnit, isPlayerTurn, actionMode]);

  // Render canvas
  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const rect = canvas.getBoundingClientRect();
    const targetW = Math.max(1, Math.floor(rect.width * dpr));
    const targetH = Math.max(1, Math.floor(rect.height * dpr));
    if (canvas.width !== targetW || canvas.height !== targetH) {
      canvas.width = targetW;
      canvas.height = targetH;
    }

    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    // 1. Hanji parchment background
    ctx.fillStyle = '#ece3cf';
    ctx.fillRect(0, 0, rect.width, rect.height);
    if (paperImageRef.current) {
      const pattern = ctx.createPattern(paperImageRef.current, 'repeat');
      if (pattern) {
        ctx.save();
        ctx.globalAlpha = 0.45;
        ctx.fillStyle = pattern;
        ctx.fillRect(0, 0, rect.width, rect.height);
        ctx.restore();
      }
    }

    ctx.save();
    ctx.translate(camera.x, camera.y);
    ctx.scale(camera.zoom, camera.zoom);

    // Build quick plot lookup for facility rendering
    const plotByKey = new Map<string, { type: FacilityType; level: 1 | 2 | 3; color: string }>();
    for (const city of Object.values(state.cities)) {
      const factionColor = state.factions[city.factionId]?.color ?? '#444';
      for (const p of city.plots) {
        if (p.facility) {
          plotByKey.set(hexKey(p.coord), {
            type: p.facility.type,
            level: p.facility.level,
            color: factionColor,
          });
        }
      }
    }

    const firePreviewSet = new Set(
      hoverInfo?.firePreview?.ignitedCoords.map((c) => hexKey(c)) ?? [],
    );
    const detonatedTrapSet = new Set(hoverInfo?.firePreview?.detonatedTrapIds ?? []);

    // 2. Draw all 768 hex tiles
    for (const tile of Object.values(state.map.tiles)) {
      const { x, y } = axialToPixel(tile.coord, HEX_SIZE);
      const key = hexKey(tile.coord);

      drawHexPath(ctx, x, y, HEX_SIZE - 0.5);
      ctx.fillStyle = TERRAIN_COLORS[tile.terrain];
      ctx.fill();
      ctx.strokeStyle = 'rgba(78, 65, 48, 0.24)';
      ctx.lineWidth = 0.85;
      ctx.stroke();

      if (tile.terrain === 'mountain') {
        drawInkMountain(ctx, x, y, HEX_SIZE);
      } else if (tile.terrain === 'forest') {
        drawInkForest(ctx, x, y, HEX_SIZE);
      } else if (tile.terrain === 'river' || tile.terrain === 'ford') {
        drawInkWater(ctx, x, y, HEX_SIZE, tile.terrain === 'ford');
      } else if (tile.terrain === 'plot') {
        // Subtle plot border + built facility emblem
        const fac = plotByKey.get(key);
        if (fac) {
          ctx.save();
          ctx.fillStyle = 'rgba(252, 247, 234, 0.86)';
          ctx.strokeStyle = fac.color;
          ctx.lineWidth = fac.level >= 2 ? 2 : 1.2;
          ctx.beginPath();
          ctx.arc(x, y, HEX_SIZE * 0.48, 0, Math.PI * 2);
          ctx.fill();
          ctx.stroke();

          ctx.fillStyle = '#241e18';
          ctx.font = 'bold 12px serif';
          ctx.textAlign = 'center';
          ctx.textBaseline = 'middle';
          ctx.fillText(FACILITY_HANJA[fac.type], x, y - 2);

          ctx.fillStyle = fac.level === 3 ? '#a62c22' : '#7a5a18';
          ctx.font = 'bold 9px sans-serif';
          ctx.fillText(`Lv${fac.level}`, x, y + 11);
          ctx.restore();
        } else {
          ctx.save();
          ctx.strokeStyle = 'rgba(130, 108, 76, 0.35)';
          ctx.setLineDash([3, 3]);
          drawHexPath(ctx, x, y, HEX_SIZE * 0.72);
          ctx.stroke();
          ctx.restore();
        }
      } else if (tile.terrain === 'gate') {
        ctx.save();
        ctx.fillStyle = '#5c4d3c';
        ctx.fillRect(x - 10, y - 8, 20, 14);
        ctx.fillStyle = '#f5ebd6';
        ctx.font = 'bold 9px sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText('關', x, y - 1);
        ctx.restore();
      }

      // Reachable hex overlay & ZOC warning rim
      const reach = reachableHexes.get(key);
      if (reach && reach.cost > 0 && reach.canEndHere) {
        drawHexPath(ctx, x, y, HEX_SIZE - 2.5);
        if (reach.stoppedByZoc) {
          ctx.fillStyle = 'rgba(196, 72, 42, 0.24)';
          ctx.fill();
          ctx.save();
          ctx.strokeStyle = '#b9321c';
          ctx.lineWidth = 1.8;
          ctx.setLineDash([4, 3]);
          ctx.stroke();
          ctx.restore();
          ctx.fillStyle = '#8f1f14';
          ctx.font = 'bold 8px sans-serif';
          ctx.textAlign = 'center';
          ctx.fillText('ZOC', x, y + HEX_SIZE * 0.52);
        } else {
          ctx.fillStyle = 'rgba(43, 118, 128, 0.24)';
          ctx.fill();
          ctx.strokeStyle = 'rgba(35, 96, 108, 0.7)';
          ctx.lineWidth = 1.3;
          ctx.stroke();
        }
      }

      // Fire targeting / chain detonation QoL preview overlay
      if (firePreviewSet.has(key)) {
        drawHexPath(ctx, x, y, HEX_SIZE - 2);
        ctx.fillStyle = 'rgba(235, 95, 24, 0.42)';
        ctx.fill();
        ctx.strokeStyle = '#c4360c';
        ctx.lineWidth = 2;
        ctx.stroke();
      }
    }

    // 3. Draw active fires
    for (const fire of Object.values(state.fires)) {
      const { x, y } = axialToPixel(fire.coord, HEX_SIZE);
      ctx.save();
      drawHexPath(ctx, x, y, HEX_SIZE - 3);
      ctx.fillStyle = fire.intensity >= 2 ? 'rgba(218, 62, 18, 0.42)' : 'rgba(235, 118, 28, 0.34)';
      ctx.fill();
      ctx.fillStyle = '#c8280e';
      ctx.font = 'bold 14px serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText('炎', x, y);
      ctx.restore();
    }

    // 4. Draw placed fire traps
    for (const trap of Object.values(state.fireTraps)) {
      const { x, y } = axialToPixel(trap.coord, HEX_SIZE);
      const willDetonate = detonatedTrapSet.has(trap.id);
      ctx.save();
      ctx.fillStyle = willDetonate ? '#d92814' : trap.kind === 'inferno' ? '#9c2c16' : '#b85b18';
      ctx.beginPath();
      ctx.arc(x, y, 10, 0, Math.PI * 2);
      ctx.fill();
      ctx.strokeStyle = willDetonate ? '#ffe27a' : '#f7dec0';
      ctx.lineWidth = willDetonate ? 2.5 : 1.4;
      ctx.stroke();
      ctx.fillStyle = '#fff8ec';
      ctx.font = 'bold 10px serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(trap.kind === 'inferno' ? '業' : '火', x, y + 0.5);
      ctx.restore();
    }

    // 5. Draw Cities
    for (const city of Object.values(state.cities)) {
      const { x, y } = axialToPixel(city.coord, HEX_SIZE);
      const faction = state.factions[city.factionId]!;
      const isSelected = city.id === selectedCityId;

      ctx.save();
      drawHexPath(ctx, x, y, HEX_SIZE * 0.94);
      ctx.fillStyle = faction.color;
      ctx.fill();
      ctx.strokeStyle = isSelected ? '#ffd86b' : '#231d17';
      ctx.lineWidth = isSelected ? 3.2 : 1.8;
      ctx.stroke();

      // Inner citadel roof
      ctx.fillStyle = '#f8f1e2';
      ctx.fillRect(x - 11, y - 9, 22, 14);
      ctx.fillStyle = '#241e18';
      ctx.beginPath();
      ctx.moveTo(x - 15, y - 7);
      ctx.lineTo(x, y - 16);
      ctx.lineTo(x + 15, y - 7);
      ctx.closePath();
      ctx.fill();

      ctx.fillStyle = faction.color;
      ctx.font = 'bold 11px serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(faction.shortName, x, y - 2);

      // City nameplate & troop pill below hex
      const label = `${city.name} ${(city.troops / 1000).toFixed(1)}k`;
      ctx.font = 'bold 11px sans-serif';
      const tw = ctx.measureText(label).width + 12;
      ctx.fillStyle = 'rgba(28, 24, 20, 0.88)';
      ctx.fillRect(x - tw / 2, y + 12, tw, 17);
      ctx.strokeStyle = faction.accentColor;
      ctx.lineWidth = 1;
      ctx.strokeRect(x - tw / 2, y + 12, tw, 17);
      ctx.fillStyle = '#f7efe0';
      ctx.fillText(label, x, y + 20.5);
      ctx.restore();
    }

    // 6. Draw Field Units
    for (const unit of Object.values(state.units)) {
      if (unit.troops <= 0) continue;
      const { x, y } = axialToPixel(unit.coord, HEX_SIZE);
      const faction = state.factions[unit.factionId]!;
      const derived = getUnitDerivedStats(state, unit);
      const isSelected = unit.id === selectedUnitId;

      ctx.save();
      if (unit.acted) {
        ctx.globalAlpha = 0.72;
      }

      // Shield / banner disc
      ctx.beginPath();
      ctx.arc(x, y - 2, 15, 0, Math.PI * 2);
      ctx.fillStyle = faction.color;
      ctx.fill();
      ctx.strokeStyle = isSelected ? '#ffe066' : '#f7f0e2';
      ctx.lineWidth = isSelected ? 3.2 : 1.8;
      ctx.stroke();

      // Branch hanja emblem
      ctx.fillStyle = '#fff9ee';
      ctx.font = 'bold 14px serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(BRANCH_HANJA[unit.branch], x, y - 2);

      // Troop bar & commander name pill
      const barW = 34;
      const ratio = Math.max(0, Math.min(1, unit.troops / unit.maxTroops));
      ctx.fillStyle = 'rgba(24, 20, 17, 0.88)';
      ctx.fillRect(x - barW / 2, y + 13, barW, 4);
      ctx.fillStyle = ratio > 0.4 ? '#7fd18b' : '#e66753';
      ctx.fillRect(x - barW / 2, y + 13, barW * ratio, 4);

      const tag = `${derived.leaderName.slice(0, 2)} ${(unit.troops / 1000).toFixed(1)}k`;
      ctx.font = 'bold 10px sans-serif';
      const w = ctx.measureText(tag).width + 8;
      ctx.fillStyle = 'rgba(28, 24, 20, 0.85)';
      ctx.fillRect(x - w / 2, y - 29, w, 13);
      ctx.fillStyle = '#f8f0df';
      ctx.fillText(tag, x, y - 22.5);

      if (unit.confusedTurns > 0) {
        ctx.fillStyle = '#d9381e';
        ctx.font = 'bold 10px sans-serif';
        ctx.fillText('혼란', x + 16, y - 12);
      }
      ctx.restore();
    }

    // 7. Draw attack / forced-move preview arrow if hovering a valid target
    if (selectedUnit && hoveredCoord && hoverInfo?.attackPreview?.ok) {
      const from = axialToPixel(selectedUnit.coord, HEX_SIZE);
      const to = axialToPixel(hoveredCoord, HEX_SIZE);
      ctx.save();
      ctx.strokeStyle = '#c22f1d';
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.moveTo(from.x, from.y);
      ctx.lineTo(to.x, to.y);
      ctx.stroke();

      if (hoverInfo.attackPreview.forcedMoveTo) {
        const pushPx = axialToPixel(hoverInfo.attackPreview.forcedMoveTo, HEX_SIZE);
        ctx.strokeStyle = '#d98a18';
        ctx.setLineDash([4, 3]);
        ctx.beginPath();
        ctx.moveTo(to.x, to.y);
        ctx.lineTo(pushPx.x, pushPx.y);
        ctx.stroke();
      }
      ctx.restore();
    }

    // 8. Hover hex outline
    if (hoveredCoord && getTile(state.map, hoveredCoord)) {
      const { x, y } = axialToPixel(hoveredCoord, HEX_SIZE);
      drawHexPath(ctx, x, y, HEX_SIZE - 1);
      ctx.strokeStyle = 'rgba(31, 27, 22, 0.72)';
      ctx.lineWidth = 2;
      ctx.stroke();
    }

    ctx.restore();
  }, [state, camera, paperLoaded, selectedCityId, selectedUnitId, reachableHexes, hoveredCoord, hoverInfo, selectedUnit]);

  const screenToHex = (clientX: number, clientY: number): HexCoord | null => {
    const canvas = canvasRef.current;
    if (!canvas) return null;
    const rect = canvas.getBoundingClientRect();
    const worldX = (clientX - rect.left - camera.x) / camera.zoom;
    const worldY = (clientY - rect.top - camera.y) / camera.zoom;
    const coord = pixelToAxial(worldX, worldY, HEX_SIZE);
    return getTile(state.map, coord) ? coord : null;
  };

  const handleHexClick = (coord: HexCoord) => {
    const key = hexKey(coord);
    const tile = getTile(state.map, coord);
    if (!tile) return;

    const clickedUnit = Object.values(state.units).find(
      (u) => u.troops > 0 && hexKey(u.coord) === key,
    );
    const clickedCity = tile.cityId ? state.cities[tile.cityId] : undefined;

    // Handle active targeting modes first
    if (selectedUnit && isPlayerTurn && actionMode.kind !== 'idle') {
      if (actionMode.kind === 'move') {
        const reach = reachableHexes.get(key);
        if (reach && reach.canEndHere && !hexEqual(selectedUnit.coord, coord)) {
          onCommand({ type: 'move_unit', unitId: selectedUnit.id, destination: coord });
          return;
        }
      } else if (actionMode.kind === 'attack' && clickedUnit) {
        onCommand({ type: 'attack_unit', attackerId: selectedUnit.id, defenderId: clickedUnit.id });
        return;
      } else if (actionMode.kind === 'tactic' && clickedUnit) {
        onCommand({
          type: 'use_tactic',
          attackerId: selectedUnit.id,
          defenderId: clickedUnit.id,
          tacticId: actionMode.tacticId,
        });
        return;
      } else if (actionMode.kind === 'attack_city' && clickedCity) {
        onCommand({ type: 'attack_city', attackerId: selectedUnit.id, cityId: clickedCity.id });
        return;
      } else if (actionMode.kind === 'cast_fire') {
        onCommand({ type: 'cast_fire', casterId: selectedUnit.id, targetCoord: coord });
        return;
      } else if (actionMode.kind === 'cast_confuse' && clickedUnit) {
        onCommand({ type: 'cast_confuse', casterId: selectedUnit.id, targetId: clickedUnit.id });
        return;
      } else if (actionMode.kind === 'place_trap') {
        onCommand({
          type: 'place_fire_trap',
          unitId: selectedUnit.id,
          targetCoord: coord,
          kind: actionMode.trapKind,
        });
        return;
      }
    }

    // Idle mode: direct click on reachable empty hex moves selected friendly unit
    if (
      selectedUnit &&
      isPlayerTurn &&
      actionMode.kind === 'idle' &&
      !clickedUnit &&
      reachableHexes.get(key)?.canEndHere &&
      !hexEqual(selectedUnit.coord, coord)
    ) {
      onCommand({ type: 'move_unit', unitId: selectedUnit.id, destination: coord });
      return;
    }

    if (clickedUnit) {
      onSelectUnit(clickedUnit.id);
      return;
    }
    if (clickedCity && tile.terrain === 'city') {
      onSelectCity(clickedCity.id);
      return;
    }
  };

  const modeLabel =
    actionMode.kind === 'move'
      ? '이동할 헥스를 클릭하세요 (붉은 점선: ZOC 정지)'
      : actionMode.kind === 'attack'
        ? '공격할 적 부대를 클릭하세요'
        : actionMode.kind === 'tactic'
          ? `[${TACTIC_CATALOG[actionMode.tacticId].name}] 대상 적 부대를 클릭하세요`
          : actionMode.kind === 'attack_city'
            ? '공성할 적 도시를 클릭하세요'
            : actionMode.kind === 'cast_fire'
              ? '화계를 걸 헥스를 클릭하세요 (화염·화구 연쇄 실시간 미리보기)'
              : actionMode.kind === 'cast_confuse'
                ? '혼란 계략을 걸 적 부대를 클릭하세요'
                : actionMode.kind === 'place_trap'
                  ? `${actionMode.trapKind === 'inferno' ? '업화구' : '화구'}를 설치할 인접 헥스를 클릭하세요`
                  : null;

  return (
    <div className="map-stage">
      <canvas
        ref={canvasRef}
        className={`map-canvas ${isPanning ? 'panning' : ''} ${actionMode.kind !== 'idle' ? 'targeting' : ''}`}
        data-testid="map-canvas"
        onMouseDown={(e) => {
          dragRef.current = {
            active: true,
            moved: false,
            startX: e.clientX,
            startY: e.clientY,
            camX: camera.x,
            camY: camera.y,
          };
          setIsPanning(true);
        }}
        onMouseMove={(e) => {
          if (dragRef.current.active) {
            const dx = e.clientX - dragRef.current.startX;
            const dy = e.clientY - dragRef.current.startY;
            if (Math.abs(dx) > 4 || Math.abs(dy) > 4) {
              dragRef.current.moved = true;
            }
            if (dragRef.current.moved) {
              setCamera((c) => ({
                ...c,
                x: dragRef.current.camX + dx,
                y: dragRef.current.camY + dy,
              }));
              return;
            }
          }
          setHoveredCoord(screenToHex(e.clientX, e.clientY));
        }}
        onMouseUp={(e) => {
          const wasClick = dragRef.current.active && !dragRef.current.moved;
          dragRef.current.active = false;
          setIsPanning(false);
          if (wasClick) {
            const coord = screenToHex(e.clientX, e.clientY);
            if (coord) handleHexClick(coord);
          }
        }}
        onMouseLeave={() => {
          dragRef.current.active = false;
          setIsPanning(false);
          setHoveredCoord(null);
        }}
        onWheel={(e) => {
          e.preventDefault();
          const canvas = canvasRef.current;
          if (!canvas) return;
          const rect = canvas.getBoundingClientRect();
          const mx = e.clientX - rect.left;
          const my = e.clientY - rect.top;
          setCamera((c) => {
            const factor = e.deltaY < 0 ? 1.12 : 0.89;
            const nextZoom = Math.max(0.55, Math.min(1.85, c.zoom * factor));
            const scale = nextZoom / c.zoom;
            return {
              zoom: nextZoom,
              x: mx - (mx - c.x) * scale,
              y: my - (my - c.y) * scale,
            };
          });
        }}
      />

      {/* Top-left camera controls & targeting banner */}
      <div className="map-hud-top-left">
        <button
          type="button"
          className="btn"
          onClick={() => setCamera((c) => ({ ...c, zoom: Math.min(1.85, c.zoom * 1.15) }))}
          title="확대"
        >
          ＋
        </button>
        <button
          type="button"
          className="btn"
          onClick={() => setCamera((c) => ({ ...c, zoom: Math.max(0.55, c.zoom * 0.87) }))}
          title="축소"
        >
          －
        </button>
        <button
          type="button"
          className="btn"
          onClick={() => {
            const canvas = canvasRef.current;
            if (!canvas) return;
            const rect = canvas.getBoundingClientRect();
            const centerHex = axialToPixel({ q: 11, r: 11 }, HEX_SIZE);
            setCamera({
              x: rect.width * 0.5 - centerHex.x * 0.92,
              y: rect.height * 0.5 - centerHex.y * 0.92,
              zoom: 0.92,
            });
          }}
        >
          중원 중앙
        </button>

        {modeLabel && (
          <div className="mode-banner">
            <span>{modeLabel}</span>
            <button type="button" className="btn btn-dark" style={{ padding: '2px 8px' }} onClick={onCancelMode}>
              취소 (Esc)
            </button>
          </div>
        )}
      </div>

      {/* Bottom-left live QoL tactical preview & terrain pill */}
      <div className="map-hud-bottom-left">
        {hoverInfo?.attackPreview?.ok && (
          <div className="floating-card preview-card" data-testid="attack-preview-card">
            <div style={{ fontWeight: 700, marginBottom: 4, color: 'var(--cinnabar)' }}>
              {hoverInfo.attackPreview.tacticId
                ? `전법 미리보기 · ${TACTIC_CATALOG[hoverInfo.attackPreview.tacticId].name}`
                : '공격 미리보기'}
            </div>
            <div>
              예상 피해: <strong>{hoverInfo.attackPreview.expectedDamage.toLocaleString()}</strong> (회심{' '}
              {hoverInfo.attackPreview.critDamage.toLocaleString()}) · 반격{' '}
              <strong>{hoverInfo.attackPreview.counterDamage.toLocaleString()}</strong>
            </div>
            <div>
              성공률 {Math.round(hoverInfo.attackPreview.successChance * 100)}% · 회심률{' '}
              {Math.round(hoverInfo.attackPreview.critChance * 100)}%
              {hoverInfo.attackPreview.forcedMoveTo ? ' · 강제 이동 발생' : ''}
            </div>
            {hoverInfo.attackPreview.triggeredTraits.length > 0 && (
              <div style={{ marginTop: 3, color: '#6b4714' }}>
                발동 특기:{' '}
                {hoverInfo.attackPreview.triggeredTraits
                  .map((id) => getTraitDefinition(id)?.name ?? id)
                  .join(', ')}
              </div>
            )}
          </div>
        )}

        {hoverInfo?.cityAttackPreview?.ok && (
          <div className="floating-card preview-card">
            <div style={{ fontWeight: 700, color: 'var(--cinnabar)' }}>
              공성 미리보기 {hoverInfo.cityAttackPreview.willCapture ? '· ★ 함락 예상!' : ''}
            </div>
            <div>
              성벽 -{hoverInfo.cityAttackPreview.defenseDamage} · 수비병 -
              {hoverInfo.cityAttackPreview.troopsDamage} · 반격{' '}
              {hoverInfo.cityAttackPreview.counterDamage}
            </div>
          </div>
        )}

        {hoverInfo?.firePreview && hoverInfo.firePreview.ignitedCoords.length > 0 && (
          <div className="floating-card preview-card fire-preview" data-testid="fire-preview-card">
            <div style={{ fontWeight: 700, color: '#c4360c' }}>
              화계 연쇄 미리보기 · 점화 {hoverInfo.firePreview.ignitedCoords.length}칸
              {hoverInfo.firePreview.detonatedTrapIds.length > 0
                ? ` · 화구 ${hoverInfo.firePreview.detonatedTrapIds.length}개 연쇄 폭발!`
                : ''}
            </div>
            {hoverInfo.firePreview.unitDamages.length > 0 && (
              <div>
                피해 부대 {hoverInfo.firePreview.unitDamages.length}개 (총{' '}
                {hoverInfo.firePreview.unitDamages
                  .reduce((s, d) => s + d.damage, 0)
                  .toLocaleString()}{' '}
                피해)
              </div>
            )}
          </div>
        )}

        {hoverInfo?.confusePreview?.ok && (
          <div className="floating-card preview-card">
            <div style={{ fontWeight: 700 }}>
              혼란 계략 미리보기 ·{' '}
              {hoverInfo.confusePreview.immune
                ? '대상 면역 (청명)'
                : `성공률 ${Math.round(hoverInfo.confusePreview.successChance * 100)}%`}
            </div>
            {hoverInfo.confusePreview.propagateTargetId && (
              <div style={{ color: '#6b4714' }}>연쇄 특기: 인접 적 부대 추가 혼란 전파</div>
            )}
          </div>
        )}

        {hoverInfo && (
          <div className="floating-card">
            <strong>{TERRAIN_LABELS[hoverInfo.tile.terrain]}</strong>{' '}
            <span style={{ color: 'var(--ink-muted)' }}>
              ({hoverInfo.tile.coord.q}, {hoverInfo.tile.coord.r})
            </span>
            {hoverInfo.hoveredCity && (
              <span style={{ marginLeft: 8, fontWeight: 700 }}>
                {hoverInfo.hoveredCity.name} (
                {state.factions[hoverInfo.hoveredCity.factionId]?.name})
              </span>
            )}
            {hoverInfo.hoveredUnit && (
              <span style={{ marginLeft: 8 }}>
                · {BRANCH_LABELS[hoverInfo.hoveredUnit.branch]}{' '}
                {hoverInfo.hoveredUnit.troops.toLocaleString()}명
              </span>
            )}
            {hoverInfo.tile.terrain === 'plot' && hoverInfo.hoveredCity && (() => {
              const p = hoverInfo.hoveredCity.plots.find((pl) =>
                hexEqual(pl.coord, hoverInfo.tile.coord),
              );
              return p?.facility ? (
                <span style={{ marginLeft: 8 }}>
                  · {FACILITY_LABELS[p.facility.type]} Lv{p.facility.level}
                </span>
              ) : null;
            })()}
          </div>
        )}
      </div>
    </div>
  );
}
