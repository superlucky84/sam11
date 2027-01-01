/**
 * Deterministic Mulberry32 PRNG utilities.
 * Pure functions keep RNG state fully serializable inside GameState.
 */

export interface RngFloatResult {
  value: number;
  nextState: number;
}

export interface RngIntResult {
  value: number;
  nextState: number;
}

export interface RngChanceResult {
  hit: boolean;
  roll: number;
  nextState: number;
}

export function createRngState(seed: number): number {
  const normalized = seed >>> 0;
  return normalized === 0 ? 0x6d2b79f5 : normalized;
}

export function nextFloat(state: number): RngFloatResult {
  const nextState = (state + 0x6d2b79f5) >>> 0;
  let t = Math.imul(nextState ^ (nextState >>> 15), 1 | nextState);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  const value = ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  return { value, nextState };
}

export function nextInt(state: number, min: number, max: number): RngIntResult {
  if (max < min) {
    throw new RangeError(`nextInt requires max (${max}) >= min (${min})`);
  }
  const { value, nextState } = nextFloat(state);
  const span = max - min + 1;
  return {
    value: min + Math.floor(value * span),
    nextState,
  };
}

export function rollChance(state: number, probability: number): RngChanceResult {
  const clamped = Math.max(0, Math.min(1, probability));
  const { value, nextState } = nextFloat(state);
  return {
    hit: value < clamped,
    roll: value,
    nextState,
  };
}

export class SeededRng {
  private state: number;

  constructor(seedOrState: number, isRawState = false) {
    this.state = isRawState ? seedOrState >>> 0 : createRngState(seedOrState);
  }

  getState(): number {
    return this.state;
  }

  float(): number {
    const res = nextFloat(this.state);
    this.state = res.nextState;
    return res.value;
  }

  int(min: number, max: number): number {
    const res = nextInt(this.state, min, max);
    this.state = res.nextState;
    return res.value;
  }

  chance(probability: number): boolean {
    const res = rollChance(this.state, probability);
    this.state = res.nextState;
    return res.hit;
  }

  pick<T>(items: readonly T[]): T {
    if (items.length === 0) {
      throw new RangeError('Cannot pick from an empty array');
    }
    const index = this.int(0, items.length - 1);
    return items[index] as T;
  }
}
