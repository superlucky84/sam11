using System;
using System.Collections.Generic;

namespace Sam11.Core
{
    /// <summary>시드로 결과가 정해지는 난수(Mulberry32). 상태가 정수 하나라 저장 파일에 그대로 넣는다.</summary>
    public sealed class Rng
    {
        private const uint Step = 0x6d2b79f5;

        public uint State { get; private set; }

        private Rng(uint state) => State = state;

        public static Rng FromSeed(uint seed) => new Rng(seed == 0 ? Step : seed);

        /// <summary>저장해 둔 상태에서 이어 간다.</summary>
        public static Rng FromState(uint state) => new Rng(state);

        /// <summary>0 이상 1 미만</summary>
        public double NextDouble()
        {
            unchecked
            {
                State += Step;
                uint t = (State ^ (State >> 15)) * (1 | State);
                t = (t + (t ^ (t >> 7)) * (61 | t)) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        /// <summary>min과 max를 모두 포함한다.</summary>
        public int NextInt(int min, int max)
        {
            if (max < min) throw new ArgumentOutOfRangeException(nameof(max), $"max({max})가 min({min})보다 작다");
            return min + (int)Math.Floor(NextDouble() * ((double)max - min + 1));
        }

        public bool Chance(double probability) =>
            NextDouble() < Math.Max(0, Math.Min(1, probability));

        public T Pick<T>(IReadOnlyList<T> items)
        {
            if (items.Count == 0) throw new ArgumentOutOfRangeException(nameof(items), "빈 목록에서 고를 수 없다");
            return items[NextInt(0, items.Count - 1)];
        }
    }
}
