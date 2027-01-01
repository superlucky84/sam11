import { describe, expect, it } from 'vitest';
import { createRngState, nextFloat, nextInt, rollChance, SeededRng } from '../../src/core/rng';

describe('core/rng deterministic Mulberry32', () => {
  it('produces identical sequences from the same seed', () => {
    const a = new SeededRng(20260101);
    const b = new SeededRng(20260101);

    const seqA = Array.from({ length: 20 }, () => a.float());
    const seqB = Array.from({ length: 20 }, () => b.float());

    expect(seqA).toEqual(seqB);
    expect(a.getState()).toBe(b.getState());
  });

  it('can serialize raw state and resume seamlessly', () => {
    const original = new SeededRng(42);
    for (let i = 0; i < 7; i += 1) {
      original.float();
    }
    const savedState = original.getState();
    const resumed = new SeededRng(savedState, true);

    expect(resumed.int(1, 100)).toBe(original.int(1, 100));
    expect(resumed.float()).toBe(original.float());
    expect(resumed.chance(0.5)).toBe(original.chance(0.5));
  });

  it('normalizes zero seed and keeps floats in [0, 1) and ints in [min, max]', () => {
    let state = createRngState(0);
    expect(state).not.toBe(0);

    for (let i = 0; i < 200; i += 1) {
      const f = nextFloat(state);
      expect(f.value).toBeGreaterThanOrEqual(0);
      expect(f.value).toBeLessThan(1);
      state = f.nextState;

      const n = nextInt(state, 5, 12);
      expect(n.value).toBeGreaterThanOrEqual(5);
      expect(n.value).toBeLessThanOrEqual(12);
      expect(Number.isInteger(n.value)).toBe(true);
      state = n.nextState;
    }
  });

  it('clamps probability in rollChance and throws on invalid ranges', () => {
    const state = createRngState(77);
    expect(rollChance(state, 0).hit).toBe(false);
    expect(rollChance(state, -0.5).hit).toBe(false);
    expect(rollChance(state, 1).hit).toBe(true);
    expect(rollChance(state, 2).hit).toBe(true);
    expect(() => nextInt(state, 10, 5)).toThrow(RangeError);
    expect(() => new SeededRng(1).pick([])).toThrow(RangeError);
  });
});
