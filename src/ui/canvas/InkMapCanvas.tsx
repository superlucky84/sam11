import { useEffect, useMemo, useRef, useState } from 'react';
import {
  axialToOffset,
  axialToPixel,
  BRANCH_LABELS,
  FACILITY_LABELS,
  getCityDevelopmentTier,
  getTile,
  getTraitDefinition,
  getUnitDerivedStats,
  getUnitOrderSummary,
  hexDistance,
  hexEqual,
  hexKey,
  isFlammableTerrain,
  pixelToAxial,
  previewCityAttack,
  previewConfuse,
  previewFireChain,
  previewUnitAttack,
  resolveOrderForHex,
  TACTIC_CATALOG,
  type AutoStepPreview,
  type FacilityType,
  type GameCommand,
  type GameState,
  type HexCoord,
  type OfficerState,
  type ReachableHexInfo,
  type TerrainType,
  type UnitBranch,
  type UnitOrder,
} from '../../core';
import { actionModeLabel } from '../labels';
import type { ActionMode, MapFocus, VisualBatch } from '../store';
import { Portrait } from '../components/Portrait';

const HEX_SIZE = 32;
const Y_TILT = 0.78; // 2.5D oblique foreshortening
const MIN_ZOOM = 0.42;
const MAX_ZOOM = 2.4;
const LOD_TROOPS_ZOOM = 1.1; // Zoom threshold where individual soldier formations appear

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
  plain: '#e7dfcb',
  plot: '#e0d3b6',
  road: '#d4bf96',
  forest: '#97ae87',
  mountain: '#8d867a',
  river: '#55849c',
  ford: '#95b4ba',
  city: '#d4c3a1',
  gate: '#b09f84',
};

const TERRAIN_ELEVATION: Record<TerrainType, number> = {
  river: -4,
  ford: -1.5,
  plain: 0,
  road: 0,
  plot: 0,
  forest: 4,
  gate: 9,
  city: 7,
  mountain: 16,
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

function hexToWorld(coord: HexCoord): { x: number; y: number } {
  const p = axialToPixel(coord, HEX_SIZE);
  return { x: p.x, y: p.y * Y_TILT };
}

function worldToHex(wx: number, wy: number): HexCoord {
  return pixelToAxial(wx, wy / Y_TILT, HEX_SIZE);
}

function getHexVertices(cx: number, cy: number, radius: number): Array<{ x: number; y: number }> {
  const pts: Array<{ x: number; y: number }> = [];
  for (let i = 0; i < 6; i += 1) {
    const angle = (Math.PI / 180) * (60 * i - 30);
    pts.push({
      x: cx + radius * Math.cos(angle),
      y: cy + radius * Math.sin(angle) * Y_TILT,
    });
  }
  return pts;
}

function drawTiltedHexPath(
  ctx: CanvasRenderingContext2D,
  cx: number,
  cy: number,
  radius: number,
): void {
  const pts = getHexVertices(cx, cy, radius);
  ctx.beginPath();
  pts.forEach((p, idx) => {
    if (idx === 0) ctx.moveTo(p.x, p.y);
    else ctx.lineTo(p.x, p.y);
  });
  ctx.closePath();
}

/**
 * Draws extruded 2.5D south-facing cliff/terrace walls beneath an elevated hex.
 */
function drawExtrudedCliff(
  ctx: CanvasRenderingContext2D,
  cx: number,
  cy: number,
  radius: number,
  elev: number,
  leftColor: string,
  rightColor: string,
): void {
  const topPts = getHexVertices(cx, cy - elev, radius);
  const botPts = getHexVertices(cx, cy, radius);
  // Front-facing edges for pointy-top hex: (0->1) SE, (1->2) S, (2->3) SW
  const faces: Array<[number, number, string]> = [
    [0, 1, rightColor],
    [1, 2, leftColor],
    [2, 3, leftColor],
  ];
  for (const [a, b, fill] of faces) {
    const ta = topPts[a]!;
    const tb = topPts[b]!;
    const ba = botPts[a]!;
    const bb = botPts[b]!;
    ctx.beginPath();
    ctx.moveTo(ta.x, ta.y);
    ctx.lineTo(tb.x, tb.y);
    ctx.lineTo(bb.x, bb.y);
    ctx.lineTo(ba.x, ba.y);
    ctx.closePath();
    ctx.fillStyle = fill;
    ctx.fill();
  }
}

function drawInkMountain25D(ctx: CanvasRenderingContext2D, cx: number, cy: number, r: number): void {
  ctx.save();
  // Distant misty ridge behind main peaks
  ctx.fillStyle = 'rgba(116, 114, 104, 0.55)';
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.85, cy + r * 0.08);
  ctx.lineTo(cx - r * 0.45, cy - r * 0.62);
  ctx.lineTo(cx + r * 0.08, cy + r * 0.06);
  ctx.closePath();
  ctx.fill();

  // Main tall sumi-e mountain peak (lit left slope + shaded right slope)
  ctx.fillStyle = '#787164';
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.72, cy + r * 0.18);
  ctx.lineTo(cx - r * 0.16, cy - r * 1.04);
  ctx.lineTo(cx - r * 0.02, cy + r * 0.18);
  ctx.closePath();
  ctx.fill();

  ctx.fillStyle = '#534d44';
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.16, cy - r * 1.04);
  ctx.lineTo(cx + r * 0.36, cy + r * 0.2);
  ctx.lineTo(cx - r * 0.02, cy + r * 0.18);
  ctx.closePath();
  ctx.fill();

  // Secondary rocky peak on right flank
  ctx.fillStyle = '#686258';
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.06, cy + r * 0.24);
  ctx.lineTo(cx + r * 0.32, cy - r * 0.78);
  ctx.lineTo(cx + r * 0.38, cy + r * 0.24);
  ctx.closePath();
  ctx.fill();

  ctx.fillStyle = '#47413a';
  ctx.beginPath();
  ctx.moveTo(cx + r * 0.32, cy - r * 0.78);
  ctx.lineTo(cx + r * 0.78, cy + r * 0.24);
  ctx.lineTo(cx + r * 0.38, cy + r * 0.24);
  ctx.closePath();
  ctx.fill();

  // Snow/mist ink highlights on ridge crest & base mist
  ctx.strokeStyle = 'rgba(248, 242, 228, 0.58)';
  ctx.lineWidth = 1.4;
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.16, cy - r * 1.04);
  ctx.lineTo(cx - r * 0.44, cy - r * 0.42);
  ctx.moveTo(cx + r * 0.32, cy - r * 0.78);
  ctx.lineTo(cx + r * 0.14, cy - r * 0.34);
  ctx.stroke();

  ctx.fillStyle = 'rgba(244, 238, 224, 0.24)';
  ctx.beginPath();
  ctx.ellipse(cx, cy + r * 0.2, r * 0.68, r * 0.14, 0, 0, Math.PI * 2);
  ctx.fill();

  ctx.strokeStyle = 'rgba(28, 24, 20, 0.62)';
  ctx.lineWidth = 1.2;
  ctx.beginPath();
  ctx.moveTo(cx - r * 0.16, cy - r * 1.04);
  ctx.lineTo(cx + r * 0.18, cy - r * 0.15);
  ctx.moveTo(cx + r * 0.32, cy - r * 0.78);
  ctx.lineTo(cx + r * 0.68, cy + r * 0.18);
  ctx.stroke();
  ctx.restore();
}

function drawInkForest25D(ctx: CanvasRenderingContext2D, cx: number, cy: number, r: number): void {
  ctx.save();
  const trees = [
    [-0.32, -0.14, 0.32],
    [0.24, -0.18, 0.3],
    [0.0, 0.12, 0.36],
  ] as const;
  for (const [ox, oy, sz] of trees) {
    const tx = cx + ox * r;
    const ty = cy + oy * r;
    // Soft ground shadow
    ctx.fillStyle = 'rgba(30, 42, 28, 0.2)';
    ctx.beginPath();
    ctx.ellipse(tx + 3, ty + sz * 0.45 * r, sz * 0.55 * r, sz * 0.24 * r, 0, 0, Math.PI * 2);
    ctx.fill();
    // Layered ink pine canopy
    ctx.fillStyle = '#3e5e41';
    ctx.beginPath();
    ctx.moveTo(tx, ty - sz * 1.1 * r);
    ctx.lineTo(tx - sz * 0.7 * r, ty + sz * 0.45 * r);
    ctx.lineTo(tx + sz * 0.7 * r, ty + sz * 0.45 * r);
    ctx.closePath();
    ctx.fill();
    ctx.fillStyle = '#567857';
    ctx.beginPath();
    ctx.moveTo(tx, ty - sz * 1.25 * r);
    ctx.lineTo(tx - sz * 0.52 * r, ty - sz * 0.05 * r);
    ctx.lineTo(tx + sz * 0.52 * r, ty - sz * 0.05 * r);
    ctx.closePath();
    ctx.fill();
  }
  ctx.restore();
}

function drawInkWater(ctx: CanvasRenderingContext2D, cx: number, cy: number, r: number, ford: boolean): void {
  ctx.save();
  // Deep water inner shade for river channel depth
  if (!ford) {
    ctx.fillStyle = 'rgba(31, 68, 89, 0.28)';
    ctx.beginPath();
    ctx.ellipse(cx, cy + 1, r * 0.56, r * 0.34, 0, 0, Math.PI * 2);
    ctx.fill();
  }
  ctx.strokeStyle = ford ? 'rgba(248, 242, 228, 0.76)' : 'rgba(232, 246, 252, 0.52)';
  ctx.lineWidth = ford ? 1.6 : 1.15;
  for (const dy of [-0.2, 0.02, 0.22]) {
    ctx.beginPath();
    ctx.moveTo(cx - r * 0.44, cy + dy * r);
    ctx.quadraticCurveTo(cx - r * 0.14, cy + (dy - 0.08) * r, cx + r * 0.1, cy + dy * r);
    ctx.quadraticCurveTo(cx + r * 0.3, cy + (dy + 0.07) * r, cx + r * 0.46, cy + dy * r);
    ctx.stroke();
  }
  ctx.restore();
}

function drawRoundedRectPath(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  w: number,
  h: number,
  radius: number,
): void {
  ctx.beginPath();
  ctx.moveTo(x + radius, y);
  ctx.lineTo(x + w - radius, y);
  ctx.quadraticCurveTo(x + w, y, x + w, y + radius);
  ctx.lineTo(x + w, y + h - radius);
  ctx.quadraticCurveTo(x + w, y + h, x + w - radius, y + h);
  ctx.lineTo(x + radius, y + h);
  ctx.quadraticCurveTo(x, y + h, x, y + h - radius);
  ctx.lineTo(x, y + radius);
  ctx.quadraticCurveTo(x, y, x + radius, y);
  ctx.closePath();
}

/**
 * Draws a commander portrait frame right next to a deployed unit on the map.
 * Uses the cached AI ink-wash portrait JPEG when available, or draws an ink-wash archetype bust + hanja seal.
 */
function drawUnitCommanderBadge(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  size: number,
  officer: OfficerState | undefined,
  factionColor: string,
  accentColor: string,
  isSelected: boolean,
  portraitImg: HTMLImageElement | null,
): void {
  ctx.save();
  // Soft drop shadow
  ctx.fillStyle = 'rgba(18, 14, 10, 0.38)';
  drawRoundedRectPath(ctx, x + 1.5, y + 2, size, size, 4);
  ctx.fill();

  // Clipped portrait interior
  ctx.save();
  drawRoundedRectPath(ctx, x, y, size, size, 4);
  ctx.clip();

  if (portraitImg && portraitImg.complete && portraitImg.naturalWidth > 0) {
    ctx.drawImage(portraitImg, x, y, size, size);
  } else {
    // Ink-wash parchment backdrop + archetype bust for non-AI officers
    const grad = ctx.createRadialGradient(
      x + size * 0.4,
      y + size * 0.3,
      2,
      x + size * 0.5,
      y + size * 0.5,
      size * 0.85,
    );
    grad.addColorStop(0, '#faf3e3');
    grad.addColorStop(1, '#dac8a6');
    ctx.fillStyle = grad;
    ctx.fillRect(x, y, size, size);

    const isScholar =
      officer && (officer.stats.intel >= 76 || officer.stats.politics >= 76) && officer.stats.might < 65;

    // Cloak / armor shoulders
    ctx.fillStyle = factionColor;
    ctx.beginPath();
    ctx.ellipse(x + size * 0.5, y + size * 0.96, size * 0.42, size * 0.34, 0, Math.PI, Math.PI * 2);
    ctx.fill();

    // Head
    ctx.fillStyle = '#e7cca3';
    ctx.beginPath();
    ctx.arc(x + size * 0.5, y + size * 0.47, size * 0.19, 0, Math.PI * 2);
    ctx.fill();
    ctx.strokeStyle = '#33291f';
    ctx.lineWidth = 0.9;
    ctx.stroke();

    // Scholar cap vs martial helmet
    ctx.fillStyle = isScholar ? '#2b241d' : '#3d3730';
    ctx.beginPath();
    if (isScholar) {
      ctx.rect(x + size * 0.35, y + size * 0.18, size * 0.3, size * 0.15);
    } else {
      ctx.arc(x + size * 0.5, y + size * 0.36, size * 0.2, Math.PI, Math.PI * 2);
    }
    ctx.fill();

    // Tiny cinnabar hanja surname stamp
    if (officer?.hanja) {
      ctx.fillStyle = 'rgba(248, 241, 226, 0.9)';
      ctx.fillRect(x + size - 10, y + 1.5, 8.5, 8.5);
      ctx.fillStyle = '#a62c22';
      ctx.font = `bold ${Math.max(7, Math.round(size * 0.3))}px serif`;
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(officer.hanja.slice(0, 1), x + size - 5.8, y + 6);
    }
  }
  ctx.restore();

  // Crisp faction-colored frame border
  drawRoundedRectPath(ctx, x, y, size, size, 4);
  ctx.strokeStyle = isSelected ? '#ffe066' : factionColor;
  ctx.lineWidth = isSelected ? 2.2 : 1.7;
  ctx.stroke();

  if (isSelected) {
    drawRoundedRectPath(ctx, x - 1, y - 1, size + 2, size + 2, 5);
    ctx.strokeStyle = accentColor;
    ctx.lineWidth = 0.9;
    ctx.stroke();
  }
  ctx.restore();
}

/**
 * Draws evolving 2.5D city citadel architecture scaling with development tier (Lv1 소성 -> Lv2 중성 -> Lv3 대성).
 */
function drawEvolvingCastle25D(
  ctx: CanvasRenderingContext2D,
  cx: number,
  cy: number,
  tier: 1 | 2 | 3,
  factionColor: string,
  shortName: string,
  isSelected: boolean,
): void {
  const elev = tier === 3 ? 13 : tier === 2 ? 9 : 6;
  drawExtrudedCliff(ctx, cx, cy, HEX_SIZE * 0.94, elev, '#6d5e4a', '#514435');

  const topY = cy - elev;
  drawTiltedHexPath(ctx, cx, topY, HEX_SIZE * 0.94);
  ctx.fillStyle = factionColor;
  ctx.fill();
  ctx.strokeStyle = isSelected ? '#ffd86b' : '#241e18';
  ctx.lineWidth = isSelected ? 3.2 : 1.6;
  ctx.stroke();

  if (tier === 1) {
    // Lv1 소성: wooden palisade & single watchtower
    ctx.fillStyle = '#a9895b';
    ctx.fillRect(cx - 12, topY - 6, 24, 10);
    ctx.fillStyle = '#f5ead4';
    ctx.fillRect(cx - 6, topY - 14, 12, 12);
    ctx.fillStyle = '#2d251e';
    ctx.beginPath();
    ctx.moveTo(cx - 10, topY - 13);
    ctx.lineTo(cx, topY - 21);
    ctx.lineTo(cx + 10, topY - 13);
    ctx.closePath();
    ctx.fill();
  } else if (tier === 2) {
    // Lv2 중성: crenellated stone wall + twin corner towers + main gatehouse
    ctx.fillStyle = '#cbb999';
    ctx.fillRect(cx - 17, topY - 6, 34, 11);
    ctx.strokeStyle = '#3d3227';
    ctx.lineWidth = 1.2;
    ctx.strokeRect(cx - 17, topY - 6, 34, 11);
    // Corner towers
    ctx.fillStyle = '#f5ead4';
    ctx.fillRect(cx - 18, topY - 14, 7, 10);
    ctx.fillRect(cx + 11, topY - 14, 7, 10);
    // Center keep
    ctx.fillRect(cx - 9, topY - 18, 18, 14);
    ctx.fillStyle = '#25201b';
    ctx.beginPath();
    ctx.moveTo(cx - 13, topY - 17);
    ctx.lineTo(cx, topY - 26);
    ctx.lineTo(cx + 13, topY - 17);
    ctx.closePath();
    ctx.fill();
  } else {
    // Lv3 대성: grand double stone ramparts + 3-tier golden-trimmed imperial pagoda + twin towers
    ctx.fillStyle = '#d4c19e';
    ctx.fillRect(cx - 20, topY - 5, 40, 12);
    ctx.strokeStyle = '#3a2f24';
    ctx.lineWidth = 1.3;
    ctx.strokeRect(cx - 20, topY - 5, 40, 12);
    // Twin towers
    ctx.fillStyle = '#f6ecd7';
    ctx.fillRect(cx - 21, topY - 16, 8, 12);
    ctx.fillRect(cx + 13, topY - 16, 8, 12);
    ctx.fillStyle = '#231e19';
    ctx.beginPath();
    ctx.moveTo(cx - 23, topY - 15);
    ctx.lineTo(cx - 17, topY - 22);
    ctx.lineTo(cx - 11, topY - 15);
    ctx.moveTo(cx + 11, topY - 15);
    ctx.lineTo(cx + 17, topY - 22);
    ctx.lineTo(cx + 23, topY - 15);
    ctx.fill();
    // 3-tier central imperial pagoda
    ctx.fillStyle = '#f8eed9';
    ctx.fillRect(cx - 11, topY - 22, 22, 18);
    ctx.fillRect(cx - 7, topY - 30, 14, 10);
    for (const [rw, ry] of [
      [15, topY - 15],
      [12, topY - 23],
      [9, topY - 31],
    ] as const) {
      ctx.fillStyle = '#241f1a';
      ctx.beginPath();
      ctx.moveTo(cx - rw, ry);
      ctx.lineTo(cx, ry - 7);
      ctx.lineTo(cx + rw, ry);
      ctx.closePath();
      ctx.fill();
      ctx.strokeStyle = '#d9ae54';
      ctx.lineWidth = 0.9;
      ctx.stroke();
    }
  }

  // Faction crest seal on citadel wall
  ctx.fillStyle = '#faf3e3';
  ctx.fillRect(cx - 6, topY - 5, 12, 10);
  ctx.fillStyle = factionColor;
  ctx.font = 'bold 9.5px serif';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(shortName, cx, topY + 0.5);
}

/**
 * Draws zoomed-in LOD soldier formation scaling with unit.troops (2..12 distinct soldiers + banner).
 */
function drawSoldierFormationLOD(
  ctx: CanvasRenderingContext2D,
  cx: number,
  cy: number,
  branch: UnitBranch,
  troops: number,
  factionColor: string,
  accentColor: string,
  bouncePhase: number,
  facing: 1 | -1,
  isSelected: boolean,
): void {
  const count = Math.max(2, Math.min(11, Math.ceil(troops / 650)));

  ctx.save();
  // Soft ground shadow ring
  ctx.fillStyle = isSelected ? 'rgba(245, 207, 100, 0.32)' : 'rgba(26, 22, 18, 0.22)';
  ctx.beginPath();
  ctx.ellipse(cx, cy + 4, 21, 12, 0, 0, Math.PI * 2);
  ctx.fill();
  if (isSelected) {
    ctx.strokeStyle = '#ffd86b';
    ctx.lineWidth = 2;
    ctx.stroke();
  }

  // Staggered formation offsets (front-to-back)
  const slots: Array<[number, number]> = [
    [-10, -8], [0, -9], [10, -8],
    [-14, -2], [-5, -3], [5, -3], [14, -2],
    [-10, 4], [0, 5], [10, 4], [0, -1],
  ];

  for (let i = 0; i < count; i += 1) {
    const [ox, oy] = slots[i]!;
    const bob = Math.abs(Math.sin(bouncePhase + i * 0.9)) * 2.2;
    const sx = cx + ox * facing;
    const sy = cy + oy - bob;

    if (branch === 'cavalry') {
      // Horse body + legs
      ctx.fillStyle = i === 0 ? '#8c3b2b' : '#5e4938';
      ctx.fillRect(sx - 5 * facing, sy - 2, 10 * facing, 4.5);
      // Rider torso
      ctx.fillStyle = factionColor;
      ctx.fillRect(sx - 2, sy - 7, 4.5, 5.5);
      // Head
      ctx.fillStyle = '#f1d3ab';
      ctx.beginPath();
      ctx.arc(sx + 0.5 * facing, sy - 8.5, 2, 0, Math.PI * 2);
      ctx.fill();
      // Cavalry lance
      ctx.strokeStyle = '#2c251d';
      ctx.lineWidth = 1.1;
      ctx.beginPath();
      ctx.moveTo(sx - 2 * facing, sy - 5);
      ctx.lineTo(sx + 9 * facing, sy - 11);
      ctx.stroke();
    } else {
      // Infantry body
      ctx.fillStyle = factionColor;
      ctx.fillRect(sx - 2.3, sy - 5.5, 4.6, 6);
      // Head / helmet
      ctx.fillStyle = i === 0 ? accentColor : '#3a342e';
      ctx.beginPath();
      ctx.arc(sx, sy - 7.5, 2.2, 0, Math.PI * 2);
      ctx.fill();

      ctx.strokeStyle = '#241e18';
      ctx.lineWidth = 1.1;
      if (branch === 'spear') {
        ctx.beginPath();
        ctx.moveTo(sx + 2 * facing, sy);
        ctx.lineTo(sx + 4 * facing, sy - 14);
        ctx.stroke();
      } else if (branch === 'halberd') {
        ctx.beginPath();
        ctx.moveTo(sx + 2 * facing, sy);
        ctx.lineTo(sx + 3 * facing, sy - 13);
        ctx.stroke();
        ctx.fillStyle = '#d6d2c9';
        ctx.fillRect(sx + 2 * facing, sy - 12.5, 3 * facing, 2.4);
      } else if (branch === 'bow') {
        ctx.beginPath();
        ctx.arc(sx + 3 * facing, sy - 4.5, 4, -Math.PI * 0.45, Math.PI * 0.45, facing < 0);
        ctx.stroke();
      } else {
        // Sword & round shield
        ctx.fillStyle = '#c8b694';
        ctx.beginPath();
        ctx.arc(sx + 2.6 * facing, sy - 3, 2.3, 0, Math.PI * 2);
        ctx.fill();
      }
    }
  }

  // Commander battle banner fluttering above formation
  ctx.strokeStyle = '#2c241b';
  ctx.lineWidth = 1.4;
  ctx.beginPath();
  ctx.moveTo(cx - 12 * facing, cy + 2);
  ctx.lineTo(cx - 12 * facing, cy - 22);
  ctx.stroke();
  ctx.fillStyle = factionColor;
  ctx.beginPath();
  ctx.moveTo(cx - 12 * facing, cy - 22);
  ctx.lineTo(cx - 1 * facing, cy - 18);
  ctx.lineTo(cx - 12 * facing, cy - 13);
  ctx.closePath();
  ctx.fill();
  ctx.strokeStyle = accentColor;
  ctx.lineWidth = 0.8;
  ctx.stroke();

  ctx.restore();
}

interface MoveAnim {
  unitId: string;
  path: Array<{ x: number; y: number }>;
  startMs: number;
  msPerHex: number;
}

interface LungeAnim {
  attackerId: string;
  from: { x: number; y: number };
  to: { x: number; y: number };
  startMs: number;
  durationMs: number;
}

interface Particle {
  x: number;
  y: number;
  vx: number;
  vy: number;
  size: number;
  color: string;
  birthMs: number;
  lifeMs: number;
}

interface FloatingText {
  x: number;
  y: number;
  text: string;
  color: string;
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

const GOAL_BADGES: Record<UnitOrder['kind'], string> = {
  attack_city: '공략',
  destroy_unit: '섬멸',
  move_to: '이동',
  enter_city: '입성',
};

interface InkMapCanvasProps {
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
  onSwitchTo3D?: () => void;
}

export function InkMapCanvas({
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
  onSwitchTo3D,
}: InkMapCanvasProps) {
  const canvasRef = useRef<HTMLCanvasElement | null>(null);
  const paperImageRef = useRef<HTMLImageElement | null>(null);
  const [paperLoaded, setPaperLoaded] = useState(false);
  const portraitCacheRef = useRef<Map<string, HTMLImageElement | 'loading' | 'error'>>(new Map());
  const [portraitTick, setPortraitTick] = useState(0);

  const [camera, setCamera] = useState<{ x: number; y: number; zoom: number }>({
    x: -720,
    y: -360,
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
  const [cutin, setCutin] = useState<CutinState | null>(null);
  const [animTick, setAnimTick] = useState(0);

  // Mutable animation pools (zero React re-render per particle)
  const moveAnimsRef = useRef<MoveAnim[]>([]);
  const lungeAnimsRef = useRef<LungeAnim[]>([]);
  const particlesRef = useRef<Particle[]>([]);
  const floatsRef = useRef<FloatingText[]>([]);
  const shakeUntilRef = useRef<number>(0);

  // Pre-sort all map tiles back-to-front (row ascending, col ascending) once per map for 2.5D painter's algorithm
  const sortedTiles = useMemo(() => {
    return Object.values(state.map.tiles)
      .map((tile) => ({ tile, off: axialToOffset(tile.coord), world: hexToWorld(tile.coord) }))
      .sort((a, b) => (a.off.row !== b.off.row ? a.off.row - b.off.row : a.off.col - b.off.col));
  }, [state.map]);

  // Load hanji texture once
  useEffect(() => {
    const img = new Image();
    img.src = '/assets/textures/hanji-bg.jpg';
    img.onload = () => {
      paperImageRef.current = img;
      setPaperLoaded(true);
    };
  }, []);

  // Preload commander portraits for any unit currently deployed on the map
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

  // Center map on initial mount
  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const rect = canvas.getBoundingClientRect();
    const center = hexToWorld({ q: 11, r: 11 });
    setCamera({
      x: rect.width * 0.5 - center.x * 0.96,
      y: rect.height * 0.5 - center.y * 0.96,
      zoom: 0.96,
    });
  }, []);

  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas || !focus) return;
    const rect = canvas.getBoundingClientRect();
    const target = hexToWorld(focus.coord);
    setCamera((c) => ({
      ...c,
      x: rect.width * 0.5 - target.x * c.zoom,
      y: rect.height * 0.5 - target.y * c.zoom,
    }));
  }, [focus]);

  // Trigger animations when a new VisualBatch arrives from dispatchCommand
  useEffect(() => {
    if (!visualBatch || visualBatch.events.length === 0) return;
    const now = performance.now();

    for (const ev of visualBatch.events) {
      if (ev.kind === 'move' && ev.path.length >= 2) {
        const pts = ev.path.map(hexToWorld);
        moveAnimsRef.current.push({
          unitId: ev.unitId,
          path: pts,
          startMs: now,
          msPerHex: 165,
        });
        // Spawn dust puffs along initial step
        for (let i = 0; i < 6; i += 1) {
          particlesRef.current.push({
            x: pts[0]!.x + (Math.random() - 0.5) * 14,
            y: pts[0]!.y + 4,
            vx: (Math.random() - 0.5) * 0.6,
            vy: -0.35 - Math.random() * 0.4,
            size: 3 + Math.random() * 3,
            color: 'rgba(182, 165, 134, 0.75)',
            birthMs: now,
            lifeMs: 420 + Math.random() * 240,
          });
        }
      } else if (ev.kind === 'attack') {
        const from = hexToWorld(ev.attackerCoord);
        const to = hexToWorld(ev.defenderCoord);
        lungeAnimsRef.current.push({
          attackerId: ev.attackerId,
          from,
          to,
          startMs: now,
          durationMs: 420,
        });
        shakeUntilRef.current = now + (ev.crit || ev.tacticId ? 300 : 160);

        // Impact sparks
        const burstColor = ev.crit ? '#ffd54f' : ev.tacticId ? '#ff7043' : '#f4e4c4';
        for (let i = 0; i < (ev.crit ? 18 : 11); i += 1) {
          const angle = (Math.PI * 2 * i) / (ev.crit ? 18 : 11) + Math.random() * 0.3;
          const speed = 1.2 + Math.random() * 2.1;
          particlesRef.current.push({
            x: to.x,
            y: to.y - 6,
            vx: Math.cos(angle) * speed,
            vy: Math.sin(angle) * speed,
            size: 2.5 + Math.random() * 3,
            color: burstColor,
            birthMs: now + 130,
            lifeMs: 480,
          });
        }

        floatsRef.current.push({
          x: to.x,
          y: to.y - 18,
          text: `-${ev.damage.toLocaleString()}${ev.crit ? ' 회심!' : ''}`,
          color: ev.crit ? '#ffd54f' : '#ff6b4a',
          birthMs: now + 120,
          lifeMs: 1200,
        });

        if (ev.tacticName || ev.crit) {
          const factionColor = state.factions[ev.attackerFactionId]?.color ?? '#a62c22';
          setCutin({
            officerId: ev.leaderOfficerId,
            leaderName: ev.leaderName,
            title: ev.tacticName
              ? `${ev.tacticName}${ev.tacticSucceeded ? '!' : ' (실패)'}`
              : '회심의 일격!',
            factionColor,
            expiresAt: now + 1500,
          });
        }
      } else if (ev.kind === 'siege') {
        const from = hexToWorld(ev.attackerCoord);
        const to = hexToWorld(ev.cityCoord);
        lungeAnimsRef.current.push({
          attackerId: ev.attackerId,
          from,
          to,
          startMs: now,
          durationMs: 420,
        });
        shakeUntilRef.current = now + (ev.captured ? 420 : 220);
        floatsRef.current.push({
          x: to.x,
          y: to.y - 24,
          text: ev.captured ? `${ev.cityName} 함락!` : `성벽 -${ev.defenseDamage}`,
          color: ev.captured ? '#ffd86b' : '#ff9f68',
          birthMs: now + 120,
          lifeMs: 1350,
        });
      } else if (ev.kind === 'fire') {
        shakeUntilRef.current = now + 260;
        for (const c of ev.ignitedCoords) {
          const wp = hexToWorld(c);
          for (let i = 0; i < 4; i += 1) {
            particlesRef.current.push({
              x: wp.x + (Math.random() - 0.5) * 14,
              y: wp.y,
              vx: (Math.random() - 0.5) * 0.8,
              vy: -1.1 - Math.random() * 1.4,
              size: 3.5 + Math.random() * 3,
              color: i % 2 === 0 ? '#ff6d1f' : '#ffd54f',
              birthMs: now,
              lifeMs: 650 + Math.random() * 250,
            });
          }
        }
      }
    }

    // Kick off animation loop
    setAnimTick((t) => t + 1);
  }, [visualBatch, state.factions]);

  // Lightweight rAF loop ONLY while animations or active fires are alive
  useEffect(() => {
    let rafId = 0;
    const step = () => {
      const now = performance.now();
      moveAnimsRef.current = moveAnimsRef.current.filter(
        (m) => now - m.startMs < (m.path.length - 1) * m.msPerHex,
      );
      lungeAnimsRef.current = lungeAnimsRef.current.filter(
        (l) => now - l.startMs < l.durationMs,
      );
      particlesRef.current = particlesRef.current.filter(
        (p) => now - p.birthMs < p.lifeMs,
      );
      floatsRef.current = floatsRef.current.filter((f) => now - f.birthMs < f.lifeMs);

      if (cutin && now > cutin.expiresAt) {
        setCutin(null);
      }

      const active =
        moveAnimsRef.current.length > 0 ||
        lungeAnimsRef.current.length > 0 ||
        particlesRef.current.length > 0 ||
        floatsRef.current.length > 0 ||
        now < shakeUntilRef.current;

      if (active) {
        setAnimTick((t) => (t + 1) % 100000);
        rafId = window.requestAnimationFrame(step);
      }
    };

    const hasPending =
      moveAnimsRef.current.length > 0 ||
      lungeAnimsRef.current.length > 0 ||
      particlesRef.current.length > 0 ||
      floatsRef.current.length > 0 ||
      performance.now() < shakeUntilRef.current;

    if (hasPending) {
      rafId = window.requestAnimationFrame(step);
    }
    return () => {
      if (rafId) window.cancelAnimationFrame(rafId);
    };
  }, [animTick, cutin]);

  // Keyboard shortcuts
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        onCancelMode();
        return;
      }
      const step = 52;
      if (e.key === 'ArrowLeft' || e.key === 'a') setCamera((c) => ({ ...c, x: c.x + step }));
      else if (e.key === 'ArrowRight' || e.key === 'd') setCamera((c) => ({ ...c, x: c.x - step }));
      else if (e.key === 'ArrowUp' || e.key === 'w') setCamera((c) => ({ ...c, y: c.y + step }));
      else if (e.key === 'ArrowDown' || e.key === 's') setCamera((c) => ({ ...c, y: c.y - step }));
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [onCancelMode]);

  const selectedUnit = selectedUnitId ? state.units[selectedUnitId] : undefined;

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

  // Main 2.5D Render Effect
  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const now = performance.now();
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

    // Subtle screen shake during combat impact
    let shakeX = 0;
    let shakeY = 0;
    if (now < shakeUntilRef.current) {
      shakeX = (Math.random() - 0.5) * 7;
      shakeY = (Math.random() - 0.5) * 5;
    }

    ctx.save();
    ctx.translate(camera.x + shakeX, camera.y + shakeY);
    ctx.scale(camera.zoom, camera.zoom);

    // Compute visible world bounds for viewport frustum culling (ready for 4000+ hex full-China scale!)
    const pad = HEX_SIZE * 3;
    const minWX = -camera.x / camera.zoom - pad;
    const maxWX = (rect.width - camera.x) / camera.zoom + pad;
    const minWY = -camera.y / camera.zoom - pad;
    const maxWY = (rect.height - camera.y) / camera.zoom + pad;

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

    // 2. Draw visible tiles in back-to-front painter's order with 2.5D elevation & cliffs!
    for (const { tile, world } of sortedTiles) {
      const { x, y } = world;
      if (x < minWX || x > maxWX || y < minWY || y > maxWY) continue;

      const key = hexKey(tile.coord);
      const elev = TERRAIN_ELEVATION[tile.terrain];

      // Extruded cliff sides for elevated terrains
      if (tile.terrain === 'mountain') {
        drawExtrudedCliff(ctx, x, y, HEX_SIZE - 0.5, elev, '#6d675c', '#544f46');
      } else if (tile.terrain === 'forest') {
        drawExtrudedCliff(ctx, x, y, HEX_SIZE - 0.5, elev, '#778d69', '#617554');
      } else if (tile.terrain === 'gate') {
        drawExtrudedCliff(ctx, x, y, HEX_SIZE - 0.5, elev, '#7d6e58', '#615543');
      }

      const drawY = y - Math.max(0, elev);

      // Recessed riverbank shadow for rivers
      if (tile.terrain === 'river') {
        drawTiltedHexPath(ctx, x, y, HEX_SIZE - 0.5);
        ctx.fillStyle = '#3c6275';
        ctx.fill();
        drawTiltedHexPath(ctx, x, y + 3.5, HEX_SIZE - 2.2);
        ctx.fillStyle = TERRAIN_COLORS.river;
        ctx.fill();
      } else {
        drawTiltedHexPath(ctx, x, drawY, HEX_SIZE - 0.5);
        ctx.fillStyle = TERRAIN_COLORS[tile.terrain];
        ctx.fill();
      }

      ctx.strokeStyle = 'rgba(78, 65, 48, 0.22)';
      ctx.lineWidth = 0.85;
      ctx.stroke();

      if (tile.terrain === 'mountain') {
        drawInkMountain25D(ctx, x, drawY, HEX_SIZE);
      } else if (tile.terrain === 'forest') {
        drawInkForest25D(ctx, x, drawY, HEX_SIZE);
      } else if (tile.terrain === 'river' || tile.terrain === 'ford') {
        drawInkWater(ctx, x, y + (tile.terrain === 'river' ? 3 : 0), HEX_SIZE, tile.terrain === 'ford');
      } else if (tile.terrain === 'plot') {
        const fac = plotByKey.get(key);
        if (fac) {
          ctx.save();
          // Mini 2.5D building block for facility
          ctx.fillStyle = 'rgba(252, 247, 234, 0.92)';
          ctx.strokeStyle = fac.color;
          ctx.lineWidth = fac.level >= 2 ? 2.1 : 1.2;
          ctx.beginPath();
          ctx.ellipse(x, y - 1, HEX_SIZE * 0.44, HEX_SIZE * 0.34, 0, 0, Math.PI * 2);
          ctx.fill();
          ctx.stroke();

          ctx.fillStyle = '#241e18';
          ctx.font = 'bold 11.5px serif';
          ctx.textAlign = 'center';
          ctx.textBaseline = 'middle';
          ctx.fillText(FACILITY_HANJA[fac.type], x, y - 3);

          ctx.fillStyle = fac.level === 3 ? '#a62c22' : '#7a5a18';
          ctx.font = 'bold 8.5px sans-serif';
          ctx.fillText(`Lv${fac.level}`, x, y + 8);
          ctx.restore();
        } else {
          ctx.save();
          ctx.strokeStyle = 'rgba(130, 108, 76, 0.34)';
          ctx.setLineDash([3, 3]);
          drawTiltedHexPath(ctx, x, y, HEX_SIZE * 0.7);
          ctx.stroke();
          ctx.restore();
        }
      } else if (tile.terrain === 'gate') {
        ctx.save();
        ctx.fillStyle = '#6a5946';
        ctx.fillRect(x - 13, drawY - 9, 26, 14);
        ctx.fillStyle = '#2b241d';
        ctx.fillRect(x - 4, drawY - 2, 8, 7);
        ctx.fillStyle = '#f5ebd6';
        ctx.font = 'bold 9.5px serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText('關', x, drawY - 4);
        ctx.restore();
      }

      // Reachable hex overlay & ZOC warning rim
      const reach = reachableHexes.get(key);
      if (reach && reach.cost > 0 && reach.canEndHere) {
        drawTiltedHexPath(ctx, x, drawY, HEX_SIZE - 2.5);
        if (reach.stoppedByZoc) {
          ctx.fillStyle = 'rgba(196, 72, 42, 0.26)';
          ctx.fill();
          ctx.save();
          ctx.strokeStyle = '#b9321c';
          ctx.lineWidth = 1.9;
          ctx.setLineDash([4, 3]);
          ctx.stroke();
          ctx.restore();
          ctx.fillStyle = '#8f1f14';
          ctx.font = 'bold 8px sans-serif';
          ctx.textAlign = 'center';
          ctx.fillText('ZOC', x, drawY + HEX_SIZE * 0.44);
        } else {
          ctx.fillStyle = 'rgba(43, 118, 128, 0.24)';
          ctx.fill();
          ctx.strokeStyle = 'rgba(35, 96, 108, 0.72)';
          ctx.lineWidth = 1.3;
          ctx.stroke();
        }
      }

      // Fire chain QoL preview overlay
      if (firePreviewSet.has(key)) {
        drawTiltedHexPath(ctx, x, drawY, HEX_SIZE - 2);
        ctx.fillStyle = 'rgba(235, 95, 24, 0.42)';
        ctx.fill();
        ctx.strokeStyle = '#c4360c';
        ctx.lineWidth = 2;
        ctx.stroke();
      }
    }

    // 3. Active fires
    for (const fire of Object.values(state.fires)) {
      const { x, y } = hexToWorld(fire.coord);
      ctx.save();
      drawTiltedHexPath(ctx, x, y, HEX_SIZE - 3);
      ctx.fillStyle = fire.intensity >= 2 ? 'rgba(218, 62, 18, 0.42)' : 'rgba(235, 118, 28, 0.34)';
      ctx.fill();
      ctx.fillStyle = '#c8280e';
      ctx.font = 'bold 14px serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText('炎', x, y);
      ctx.restore();
    }

    // 4. Fire traps
    for (const trap of Object.values(state.fireTraps)) {
      const { x, y } = hexToWorld(trap.coord);
      const willDetonate = detonatedTrapSet.has(trap.id);
      ctx.save();
      ctx.fillStyle = willDetonate ? '#d92814' : trap.kind === 'inferno' ? '#9c2c16' : '#b85b18';
      ctx.beginPath();
      ctx.arc(x, y, 9.5, 0, Math.PI * 2);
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

    // 5. Evolving 2.5D Cities (sorted back-to-front)
    const sortedCities = Object.values(state.cities).sort((a, b) => a.coord.r - b.coord.r);
    for (const city of sortedCities) {
      const { x, y } = hexToWorld(city.coord);
      const faction = state.factions[city.factionId]!;
      const devTier = getCityDevelopmentTier(city);
      const isSelected = city.id === selectedCityId;

      ctx.save();
      drawEvolvingCastle25D(
        ctx,
        x,
        y,
        devTier.tier,
        faction.color,
        faction.shortName,
        isSelected,
      );

      // City nameplate pill + tier tag
      const label = `${city.name} Lv${devTier.tier} · ${(city.troops / 1000).toFixed(1)}k`;
      ctx.font = 'bold 10.5px sans-serif';
      const tw = ctx.measureText(label).width + 12;
      ctx.fillStyle = 'rgba(26, 22, 18, 0.9)';
      ctx.fillRect(x - tw / 2, y + 10, tw, 16);
      ctx.strokeStyle = faction.accentColor;
      ctx.lineWidth = 1;
      ctx.strokeRect(x - tw / 2, y + 10, tw, 16);
      ctx.fillStyle = '#f8f0df';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(label, x, y + 18);
      ctx.restore();
    }

    // 5.5 Mission Trajectory Lines & Target Reticles for Ordered Units
    const sortedUnits = Object.values(state.units)
      .filter((u) => u.troops > 0)
      .sort((a, b) => a.coord.r - b.coord.r);

    for (const unit of sortedUnits) {
      const orderSummary = getUnitOrderSummary(state, unit.factionId, unit.order);
      if (!orderSummary?.valid || !orderSummary.targetCoord) continue;
      const isSelected = unit.id === selectedUnitId;
      const faction = state.factions[unit.factionId]!;
      // Show trajectory for selected unit or any player faction unit
      if (!isSelected && !faction.isPlayer) continue;

      const from = hexToWorld(unit.coord);
      const to = hexToWorld(orderSummary.targetCoord);

      ctx.save();
      ctx.strokeStyle = isSelected ? '#d9381e' : 'rgba(184, 52, 34, 0.45)';
      ctx.lineWidth = isSelected ? 2.6 : 1.5;
      ctx.setLineDash([7, 5]);
      ctx.beginPath();
      ctx.moveTo(from.x, from.y);
      ctx.lineTo(to.x, to.y);
      ctx.stroke();
      ctx.setLineDash([]);

      // Target reticle ring at objective
      ctx.strokeStyle = isSelected ? '#ffd86b' : 'rgba(217, 56, 30, 0.6)';
      ctx.lineWidth = isSelected ? 2.2 : 1.4;
      ctx.beginPath();
      ctx.arc(to.x, to.y - 4, isSelected ? 22 : 17, 0, Math.PI * 2);
      ctx.stroke();

      if (isSelected) {
        const badgeText = `목표: ${GOAL_BADGES[unit.order!.kind]}`;
        ctx.font = 'bold 9.5px sans-serif';
        const bw = ctx.measureText(badgeText).width + 10;
        ctx.fillStyle = 'rgba(166, 44, 34, 0.92)';
        ctx.fillRect(to.x - bw / 2, to.y - 38, bw, 14);
        ctx.fillStyle = '#fff9ee';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(badgeText, to.x, to.y - 31);
      }
      ctx.restore();
    }

    // 5.6 명령 없이 진행하면 이번 턴에 멈출 칸
    for (const step of autoSteps) {
      if (!step.moves) continue;
      const isSelected = step.unitId === selectedUnitId;
      const { x, y } = hexToWorld(step.coord);
      ctx.save();
      ctx.globalAlpha = isSelected ? 0.95 : 0.6;
      ctx.fillStyle = step.fights ? '#e0351f' : '#ffd86b';
      ctx.strokeStyle = '#3a2a1a';
      ctx.lineWidth = 1.2;
      ctx.beginPath();
      ctx.moveTo(x, y + 4);
      ctx.lineTo(x - 7, y - 9);
      ctx.lineTo(x + 7, y - 9);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
      ctx.restore();
    }

    // 6. Field Units with Commander Portrait Medallion, Smooth Path Interpolation, Charge Lunge & Zoom LOD!
    const zoomedInLOD = camera.zoom >= LOD_TROOPS_ZOOM;

    for (const unit of sortedUnits) {
      let { x, y } = hexToWorld(unit.coord);
      let bouncePhase = 0;
      let facing: 1 | -1 = 1;

      // Apply active path march interpolation
      const moveAnim = moveAnimsRef.current.find((m) => m.unitId === unit.id);
      if (moveAnim) {
        const elapsed = Math.max(0, now - moveAnim.startMs);
        const totalSegs = moveAnim.path.length - 1;
        const segFloat = Math.min(totalSegs, elapsed / moveAnim.msPerHex);
        const segIdx = Math.min(totalSegs - 1, Math.floor(segFloat));
        const t = segFloat - segIdx;
        const p0 = moveAnim.path[segIdx]!;
        const p1 = moveAnim.path[segIdx + 1]!;
        x = p0.x + (p1.x - p0.x) * t;
        y = p0.y + (p1.y - p0.y) * t - Math.abs(Math.sin(t * Math.PI * 2)) * 4;
        bouncePhase = elapsed * 0.025;
        if (p1.x < p0.x) facing = -1;
      }

      // Apply active combat/charge lunge
      const lungeAnim = lungeAnimsRef.current.find((l) => l.attackerId === unit.id);
      if (lungeAnim) {
        const t = Math.min(1, (now - lungeAnim.startMs) / lungeAnim.durationMs);
        const thrust = t < 0.45 ? t / 0.45 : (1 - t) / 0.55;
        const ease = Math.sin(thrust * Math.PI * 0.5);
        x = lungeAnim.from.x + (lungeAnim.to.x - lungeAnim.from.x) * 0.62 * ease;
        y = lungeAnim.from.y + (lungeAnim.to.y - lungeAnim.from.y) * 0.62 * ease;
        if (lungeAnim.to.x < lungeAnim.from.x) facing = -1;
      }

      const faction = state.factions[unit.factionId]!;
      const derived = getUnitDerivedStats(state, unit);
      const commander = state.officers[unit.officerIds[0]!];
      const orderSummary = getUnitOrderSummary(state, unit.factionId, unit.order);
      const isSelected = unit.id === selectedUnitId;

      ctx.save();
      if (unit.acted) {
        ctx.globalAlpha = 0.78;
      }

      if (zoomedInLOD) {
        drawSoldierFormationLOD(
          ctx,
          x,
          y,
          unit.branch,
          unit.troops,
          faction.color,
          faction.accentColor,
          bouncePhase,
          facing,
          isSelected,
        );
      } else {
        // Strategic zoomed-out view: crisp heraldic disc + branch hanja
        ctx.beginPath();
        ctx.arc(x, y - 3, 14.5, 0, Math.PI * 2);
        ctx.fillStyle = faction.color;
        ctx.fill();
        ctx.strokeStyle = isSelected ? '#ffe066' : '#f7f0e2';
        ctx.lineWidth = isSelected ? 3.2 : 1.7;
        ctx.stroke();

        ctx.fillStyle = '#fff9ee';
        ctx.font = 'bold 13.5px serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(BRANCH_HANJA[unit.branch], x, y - 2.5);
      }

      // Commander Portrait Frame right next to the unit!
      const cachedPortrait = commander?.portraitKey
        ? portraitCacheRef.current.get(commander.portraitKey)
        : null;
      const portraitImg = cachedPortrait instanceof HTMLImageElement ? cachedPortrait : null;
      const badgeSize = zoomedInLOD ? 26 : 22;
      const badgeX = x - (zoomedInLOD ? 38 : 34);
      const badgeY = y - (zoomedInLOD ? 19 : 16);
      drawUnitCommanderBadge(
        ctx,
        badgeX,
        badgeY,
        badgeSize,
        commander,
        faction.color,
        faction.accentColor,
        isSelected,
        portraitImg,
      );

      // Troop HP bar & commander pill
      const barW = 36;
      const ratio = Math.max(0, Math.min(1, unit.troops / unit.maxTroops));
      const barY = zoomedInLOD ? y + 14 : y + 12;
      ctx.fillStyle = 'rgba(24, 20, 17, 0.88)';
      ctx.fillRect(x - barW / 2, barY, barW, 4);
      ctx.fillStyle = ratio > 0.4 ? '#7fd18b' : '#e66753';
      ctx.fillRect(x - barW / 2, barY, barW * ratio, 4);

      const tagY = zoomedInLOD ? y - 29 : y - 28;
      const tag = `${derived.leaderName.slice(0, 2)} ${(unit.troops / 1000).toFixed(1)}k`;
      ctx.font = 'bold 9.5px sans-serif';
      const w = ctx.measureText(tag).width + 8;
      ctx.fillStyle = 'rgba(26, 22, 18, 0.88)';
      ctx.fillRect(x - w / 2, tagY, w, 13);
      ctx.fillStyle = '#f8f0df';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(tag, x, tagY + 6.5);

      // Mission objective mini-tag below HP bar when unit has an active order
      if (orderSummary?.valid) {
        ctx.font = 'bold 8.5px sans-serif';
        const mLabel = orderSummary.shortLabel;
        const mw = ctx.measureText(mLabel).width + 7;
        ctx.fillStyle = 'rgba(156, 36, 26, 0.9)';
        ctx.fillRect(x - mw / 2, barY + 5.5, mw, 11.5);
        ctx.fillStyle = '#fff8ea';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(mLabel, x, barY + 11.2);
      }

      if (unit.confusedTurns > 0) {
        ctx.fillStyle = '#d9381e';
        ctx.font = 'bold 10px sans-serif';
        ctx.fillText('혼란', x + 18, y - 10);
      }
      ctx.restore();
    }

    // 7. Particles (dust, sparks, wildfire embers)
    for (const p of particlesRef.current) {
      const age = now - p.birthMs;
      if (age < 0 || age > p.lifeMs) continue;
      const progress = age / p.lifeMs;
      const px = p.x + p.vx * (age / 16);
      const py = p.y + p.vy * (age / 16);
      ctx.save();
      ctx.globalAlpha = 1 - progress;
      ctx.fillStyle = p.color;
      ctx.beginPath();
      ctx.arc(px, py, p.size * (1 - progress * 0.4), 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    // 8. Floating damage popups
    for (const f of floatsRef.current) {
      const age = now - f.birthMs;
      if (age < 0 || age > f.lifeMs) continue;
      const progress = age / f.lifeMs;
      ctx.save();
      ctx.globalAlpha = Math.min(1, (1 - progress) * 1.4);
      ctx.font = 'bold 14px sans-serif';
      ctx.textAlign = 'center';
      ctx.strokeStyle = 'rgba(20, 16, 12, 0.9)';
      ctx.lineWidth = 3.5;
      ctx.strokeText(f.text, f.x, f.y - progress * 28);
      ctx.fillStyle = f.color;
      ctx.fillText(f.text, f.x, f.y - progress * 28);
      ctx.restore();
    }

    // 9. Attack / forced-move preview arrow
    if (selectedUnit && hoveredCoord && hoverInfo?.attackPreview?.ok) {
      const from = hexToWorld(selectedUnit.coord);
      const to = hexToWorld(hoveredCoord);
      ctx.save();
      ctx.strokeStyle = '#c22f1d';
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.moveTo(from.x, from.y);
      ctx.lineTo(to.x, to.y);
      ctx.stroke();

      if (hoverInfo.attackPreview.forcedMoveTo) {
        const pushPx = hexToWorld(hoverInfo.attackPreview.forcedMoveTo);
        ctx.strokeStyle = '#d98a18';
        ctx.setLineDash([4, 3]);
        ctx.beginPath();
        ctx.moveTo(to.x, to.y);
        ctx.lineTo(pushPx.x, pushPx.y);
        ctx.stroke();
      }
      ctx.restore();
    }

    // 10. Hover hex highlight
    if (hoveredCoord && getTile(state.map, hoveredCoord)) {
      const tile = getTile(state.map, hoveredCoord)!;
      const { x, y } = hexToWorld(hoveredCoord);
      const elev = Math.max(0, TERRAIN_ELEVATION[tile.terrain]);
      drawTiltedHexPath(ctx, x, y - elev, HEX_SIZE - 1);
      ctx.strokeStyle = 'rgba(31, 27, 22, 0.78)';
      ctx.lineWidth = 2;
      ctx.stroke();
    }

    ctx.restore();
  }, [
    state,
    sortedTiles,
    camera,
    paperLoaded,
    portraitTick,
    selectedCityId,
    selectedUnitId,
    reachableHexes,
    autoSteps,
    hoveredCoord,
    hoverInfo,
    selectedUnit,
    animTick,
  ]);

  const screenToHex = (clientX: number, clientY: number): HexCoord | null => {
    const canvas = canvasRef.current;
    if (!canvas) return null;
    const rect = canvas.getBoundingClientRect();
    const worldX = (clientX - rect.left - camera.x) / camera.zoom;
    const worldY = (clientY - rect.top - camera.y) / camera.zoom;
    const coord = worldToHex(worldX, worldY);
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

    if (selectedUnit && isPlayerTurn && actionMode.kind !== 'idle') {
      if (actionMode.kind === 'set_goal') {
        onCommand({
          type: 'set_unit_order',
          unitId: selectedUnit.id,
          order: resolveOrderForHex(state, selectedUnit.factionId, coord),
        });
        return;
      } else if (actionMode.kind === 'move') {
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

  const modeLabel = actionModeLabel(actionMode);

  const cutinOfficer = cutin ? state.officers[cutin.officerId] : undefined;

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
            const factor = e.deltaY < 0 ? 1.14 : 0.88;
            const nextZoom = Math.max(MIN_ZOOM, Math.min(MAX_ZOOM, c.zoom * factor));
            const scale = nextZoom / c.zoom;
            return {
              zoom: nextZoom,
              x: mx - (mx - c.x) * scale,
              y: my - (my - c.y) * scale,
            };
          });
        }}
      />

      {/* General Tactic / Crit Ink-Wash Cut-in Banner */}
      {cutin && cutinOfficer && (
        <div
          className="cutin-banner"
          style={{ borderColor: cutin.factionColor }}
          data-testid="tactic-cutin"
        >
          <Portrait officer={cutinOfficer} factionColor={cutin.factionColor} size={64} />
          <div>
            <div style={{ fontSize: 12, color: '#e6c57a', fontWeight: 700 }}>
              {cutin.leaderName} ({cutinOfficer.hanja})
            </div>
            <div className="serif-title" style={{ fontSize: 22, fontWeight: 700, color: '#fff6e4' }}>
              {cutin.title}
            </div>
          </div>
        </div>
      )}

      {/* Top-left camera controls & LOD zoom indicator */}
      <div className="map-hud-top-left">
        <button
          type="button"
          className="btn"
          data-testid="zoom-in-btn"
          onClick={() => setCamera((c) => ({ ...c, zoom: Math.min(MAX_ZOOM, c.zoom * 1.22) }))}
          title="확대 (1.1x 이상 병사 군집 LOD 표시)"
        >
          ＋ 확대
        </button>
        <button
          type="button"
          className="btn"
          data-testid="zoom-out-btn"
          onClick={() => setCamera((c) => ({ ...c, zoom: Math.max(MIN_ZOOM, c.zoom * 0.82) }))}
          title="축소 (전략 광역 뷰)"
        >
          － 축소
        </button>
        <button
          type="button"
          className="btn"
          onClick={() => {
            const canvas = canvasRef.current;
            if (!canvas) return;
            const rect = canvas.getBoundingClientRect();
            const center = hexToWorld({ q: 11, r: 11 });
            setCamera({
              x: rect.width * 0.5 - center.x * 0.96,
              y: rect.height * 0.5 - center.y * 0.96,
              zoom: 0.96,
            });
          }}
        >
          중원 중앙
        </button>
        {onSwitchTo3D && (
          <button
            type="button"
            className="btn btn-primary"
            data-testid="toggle-map-mode-btn"
            onClick={onSwitchTo3D}
          >
            3D 산수화 전환
          </button>
        )}
        <span
          className="floating-card"
          style={{ padding: '4px 8px', fontSize: 11, fontWeight: 700 }}
          data-testid="zoom-lod-badge"
        >
          {Math.round(camera.zoom * 100)}% · {camera.zoom >= LOD_TROOPS_ZOOM ? '병사 군집 뷰' : '전략 뷰'}
        </span>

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
