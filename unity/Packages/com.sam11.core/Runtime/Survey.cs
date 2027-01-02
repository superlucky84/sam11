using System;
using System.Linq;
using System.Threading.Tasks;

namespace Sam11.Core
{
    /// <summary>
    /// 전국 지도를 네모 칸으로 나눠 칸마다 산과 강을 재어 둔 것. 길(Passage)과 지배 구역(Domain)이 함께 쓴다.
    /// 줄기마다 그 둘레의 칸만 들러 재므로, 칸마다 모든 줄기까지의 거리를 재는 것보다 훨씬 빠르다.
    /// </summary>
    public sealed class Survey
    {
        /// <summary>칸의 한 변 (m)</summary>
        public const double Cell = 16;

        private readonly WorldMap _map;

        public int Width { get; }
        public int Depth { get; }
        /// <summary>뭍이면 참. 호수도 뭍으로 친다.</summary>
        public bool[] Land { get; }
        /// <summary>산의 험한 정도 (WorldMap.Relief)</summary>
        public float[] Relief { get; }
        /// <summary>넘지 못하는 산속이면 참</summary>
        public bool[] Walled { get; }
        /// <summary>배를 타야 하는 강의 강둑까지의 거리. 물이면 음수다. 멀면 큰 값</summary>
        public float[] Bank { get; }
        /// <summary>걸어서 건너는 작은 강이면 참</summary>
        public bool[] Ford { get; }

        public Survey(WorldMap map)
        {
            _map = map;
            Width = (int)Math.Ceiling((map.Max.X - map.Min.X) / Cell);
            Depth = (int)Math.Ceiling((map.Max.Z - map.Min.Z) / Cell);
            int count = Width * Depth;
            Land = new bool[count];
            Relief = new float[count];
            Walled = new bool[count];
            Bank = new float[count];
            Ford = new bool[count];
            for (int i = 0; i < count; i++) Bank[i] = float.MaxValue;
            Parallel.For(0, Depth, z =>
            {
                double[] crossings = map.Crossings(Center(0, z).Z);
                for (int x = 0; x < Width; x++) Land[z * Width + x] = WorldMap.IsLand(crossings, Center(x, z).X);
            });
            // 줄마다 나누어 재므로 함께 셈해도 같은 칸을 두 곳에서 고치지 않는다.
            Parallel.For(0, Depth, z =>
            {
                foreach (WorldBand ridge in map.Ridges)
                    Around(ridge, z, ridge.HalfWidth * 1.3, (k, far, half) =>
                    {
                        Relief[k] = Math.Max(Relief[k], (float)(1 - far / (ridge.HalfWidth * 1.3)));
                        if (ridge.Closed && far < ridge.HalfWidth * Passage.Core) Walled[k] = true;
                    });
                foreach (WorldBand river in map.Rivers)
                    Around(river, z, river.HalfWidth + 40, (k, far, half) =>
                    {
                        if (river.Closed) Bank[k] = Math.Min(Bank[k], (float)(far - half));
                        else if (far < Math.Max(half, Cell * .75)) Ford[k] = true;
                    });
            });
        }

        public WorldPoint Center(int x, int z) => new WorldPoint(_map.Min.X + (x + .5) * Cell, _map.Min.Z + (z + .5) * Cell);

        public int Index(WorldPoint p) =>
            Math.Min(Depth - 1, Math.Max(0, (int)((p.Z - _map.Min.Z) / Cell))) * Width + Math.Min(Width - 1, Math.Max(0, (int)((p.X - _map.Min.X) / Cell)));

        /// <summary>그 줄에서 줄기의 토막마다 가까운 칸을 들른다. 한 칸에 여러 번 들를 수 있다.</summary>
        /// <param name="visit">(칸, 그 토막까지의 거리, 그곳의 반 너비)</param>
        private void Around(WorldBand band, int z, double reach, Action<int, double, double> visit)
        {
            double row = Center(0, z).Z;
            if (!band.MayReachRow(row, reach)) return;
            for (int i = 1; i < band.Points.Count; i++)
            {
                WorldPoint a = band.Points[i - 1], b = band.Points[i];
                if (row < Math.Min(a.Z, b.Z) - reach || row > Math.Max(a.Z, b.Z) + reach) continue;
                int from = Math.Max(0, (int)((Math.Min(a.X, b.X) - reach - _map.Min.X) / Cell)), to = Math.Min(Width - 1, (int)((Math.Max(a.X, b.X) + reach - _map.Min.X) / Cell));
                double dx = b.X - a.X, dz = b.Z - a.Z, length = Math.Max(1e-9, dx * dx + dz * dz), h0 = band.Halves[i - 1], h1 = band.Halves[i];
                for (int x = from; x <= to; x++)
                {
                    double px = _map.Min.X + (x + .5) * Cell - a.X, pz = row - a.Z, t = Math.Min(1, Math.Max(0, (px * dx + pz * dz) / length));
                    double ex = px - t * dx, ez = pz - t * dz, square = ex * ex + ez * ez;
                    if (square < reach * reach) visit(z * Width + x, Math.Sqrt(square), h0 + (h1 - h0) * t);
                }
            }
        }
    }
}
