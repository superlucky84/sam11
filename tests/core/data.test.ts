import fs from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';
import { findShortestPath } from '../../src/core/hex';
import {
  buildHexMapData,
  loadZhongyuanScenario,
  OFFICERS,
  TRAITS,
  validateScenarioData,
} from '../../src/data';

describe('data/zhongyuan schema, connectivity, and clean-original audit', () => {
  const scenario = loadZhongyuanScenario();
  const map = buildHexMapData(scenario);

  it('passes full schema validation with zero errors', () => {
    const errors = validateScenarioData(scenario, TRAITS);
    expect(errors).toEqual([]);
  });

  it('meets MVP scale requirements (32x24 map, 6 cities, 4 factions, 40-50 officers, 30 traits)', () => {
    expect(scenario.mapWidth).toBe(32);
    expect(scenario.mapHeight).toBe(24);
    expect(scenario.tiles).toHaveLength(768);
    expect(scenario.cities).toHaveLength(6);
    expect(scenario.gates).toHaveLength(2);
    expect(scenario.factions).toHaveLength(4);
    expect(scenario.officers.length).toBeGreaterThanOrEqual(40);
    expect(scenario.officers.length).toBeLessThanOrEqual(50);
    expect(TRAITS).toHaveLength(30);
    expect(OFFICERS).toHaveLength(48);
  });

  it('covers all 30 original traits across the playable officer roster', () => {
    const usedTraitIds = new Set(scenario.officers.map((o) => o.traitId));
    const unusedTraits = TRAITS.filter((t) => !usedTraitIds.has(t.id)).map((t) => t.id);
    expect(unusedTraits).toEqual([]);
  });

  it('ensures every pair of cities is mutually reachable on land/ford routes', () => {
    for (let i = 0; i < scenario.cities.length; i += 1) {
      for (let j = i + 1; j < scenario.cities.length; j += 1) {
        const from = scenario.cities[i]!;
        const to = scenario.cities[j]!;
        const pathResult = findShortestPath(from.coord, to.coord, {
          map,
          units: [],
          moverFactionId: from.factionId,
          branch: 'spear',
          allowOccupiedGoal: true,
        });
        expect(pathResult, `Expected path between ${from.name} and ${to.name}`).not.toBeNull();
        expect(pathResult!.path.length).toBeGreaterThan(2);
      }
    }
  });

  it('keeps src/core free of DOM, Window, and Canvas dependencies', () => {
    const coreDir = path.resolve(process.cwd(), 'src/core');
    const files = fs.readdirSync(coreDir).filter((f) => f.endsWith('.ts'));
    const forbiddenPatterns = [
      /\bwindow\b/,
      /\bdocument\b/,
      /\bHTMLCanvasElement\b/,
      /\blocalStorage\b/,
      /from ['"]react['"]/,
    ];

    for (const file of files) {
      const content = fs.readFileSync(path.join(coreDir, file), 'utf8');
      for (const pattern of forbiddenPatterns) {
        expect(pattern.test(content), `Forbidden DOM reference ${pattern} in src/core/${file}`).toBe(
          false,
        );
      }
    }
  });

  it('keeps src/data free of third-party trademarks and extracted legacy references', () => {
    const dataDir = path.resolve(process.cwd(), 'src/data');
    const files = fs.readdirSync(dataDir).filter((f) => f.endsWith('.json') || f.endsWith('.ts'));
    const forbiddenStrings = ['삼국지 11', '삼국지11', 'San11PK', 'KOEI', '파워업키트', '.s11'];

    for (const file of files) {
      const content = fs.readFileSync(path.join(dataDir, file), 'utf8');
      for (const term of forbiddenStrings) {
        expect(content.includes(term), `Forbidden term "${term}" found in src/data/${file}`).toBe(
          false,
        );
      }
    }
  });
});
