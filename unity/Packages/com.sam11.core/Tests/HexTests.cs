using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class HexTests
    {
        [Test]
        public void 직사각형_좌표와_평면_좌표를_되돌릴_수_있다()
        {
            for (int row = -5; row < 24; row++)
            for (int col = -5; col < 32; col++)
            {
                HexCoord coord = Hex.FromOffset(col, row);
                Assert.AreEqual((col, row), Hex.ToOffset(coord));
                (double x, double y) = Hex.ToPlane(coord, 32);
                Assert.AreEqual(coord, Hex.FromPlane(x + 20, y - 12, 32));
            }
        }

        [Test]
        public void 거리와_방향과_고리를_계산한다()
        {
            var origin = new HexCoord(3, 4);
            for (int i = 0; i < 6; i++)
            {
                HexCoord next = Hex.Neighbor(origin, i);
                Assert.AreEqual(1, Hex.Distance(origin, next));
                Assert.AreEqual(i, Hex.DirectionIndex(origin, next));
            }
            Assert.AreEqual(-1, Hex.DirectionIndex(origin, new HexCoord(5, 4)));
            Assert.AreEqual(1, Hex.Ring(origin, 0).Count);
            Assert.AreEqual(12, Hex.Ring(origin, 2).Distinct().Count());
            Assert.IsTrue(Hex.Ring(origin, 2).All(c => Hex.Distance(origin, c) == 2));
            Assert.AreEqual(19, Hex.Spiral(origin, 2).Distinct().Count());
        }
    }
}
