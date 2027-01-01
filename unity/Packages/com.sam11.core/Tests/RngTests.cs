using System;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class RngTests
    {
        [Test]
        public void 웹판과_같은_난수가_나온다()
        {
            foreach (JsonValue expected in TestFiles.ReadGolden("web-v0.5-movement.json")["rng"].Items)
            {
                Rng rng = Rng.FromSeed((uint)expected["seed"].AsDouble);
                foreach (JsonValue value in expected["floats"].Items) Assert.AreEqual(value.AsDouble, rng.NextDouble());
                foreach (JsonValue value in expected["ints"].Items) Assert.AreEqual(value.AsInt, rng.NextInt(-3, 97));
                Assert.AreEqual((uint)expected["state"].AsDouble, rng.State);
            }
        }

        [Test]
        public void 저장한_상태에서_이어진다()
        {
            Rng original = Rng.FromSeed(42);
            for (int i = 0; i < 7; i++) original.NextDouble();
            Rng resumed = Rng.FromState(original.State);
            Assert.AreEqual(original.NextInt(1, 100), resumed.NextInt(1, 100));
            Assert.AreEqual(original.NextDouble(), resumed.NextDouble());
        }

        [Test]
        public void 확률은_0과_1로_자르고_잘못된_범위는_거절한다()
        {
            Rng rng = Rng.FromSeed(77);
            Assert.IsFalse(rng.Chance(-0.5));
            Assert.IsFalse(rng.Chance(0));
            Assert.IsTrue(rng.Chance(1));
            Assert.IsTrue(rng.Chance(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(10, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => rng.Pick(new int[0]));
            Assert.IsTrue(Enumerable.Range(0, 200).All(_ => rng.NextInt(5, 12) is >= 5 and <= 12));
        }
    }
}
