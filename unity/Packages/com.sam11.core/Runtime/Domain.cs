using System;
using System.Collections.Generic;

namespace Sam11.Core
{
    /// <summary>
    /// 도시마다의 지배 구역 (규칙서 RL-803). 지도를 네모 칸으로 나누고, 땅을 따라 잰 거리로 가장 가까운 도시에 준다.
    /// 산과 강은 건너기 어려운 만큼 멀게 친다.
    /// </summary>
    public sealed class Domain
    {
        private const double MountainCost = 3.2, RiverCost = 5;
        private static readonly (int X, int Z, int Cost)[] Steps =
            { (1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14) };

        private readonly WorldMap _map;
        private readonly int[] _owner;

        public double Cell { get; }
        public int Width { get; }
        public int Depth { get; }

        /// <param name="reach">들판에서 도시의 지배가 미치는 거리(m). 이보다 먼 땅은 주인이 없다.</param>
        public Domain(WorldMap map, double cell = 16, double reach = 900)
        {
            _map = map;
            Cell = cell;
            Width = (int)Math.Ceiling((map.Max.X - map.Min.X) / cell);
            Depth = (int)Math.Ceiling((map.Max.Z - map.Min.Z) / cell);
            _owner = new int[Width * Depth];
            var effort = new double[_owner.Length];
            for (int i = 0; i < _owner.Length; i++)
            {
                _owner[i] = -1;
                effort[i] = Effort(Center(i % Width, i / Width));
            }

            // 드는 힘이 정수라 힘마다 줄을 세워 두면 차례로 꺼내는 것만으로 가까운 곳부터 나온다.
            int limit = (int)(reach / cell * 10);
            var waiting = new List<(int Cell, int City)>[limit + 1];
            void Wait(int at, int city, int cost)
            {
                if (cost <= limit) (waiting[cost] ??= new List<(int, int)>()).Add((at, city));
            }
            for (int c = 0; c < map.Cities.Count; c++) Wait(Index(map.Cities[c].At), c, 0);
            for (int cost = 0; cost <= limit; cost++)
            {
                if (waiting[cost] == null) continue;
                for (int i = 0; i < waiting[cost].Count; i++)
                {
                    (int at, int city) = waiting[cost][i];
                    if (_owner[at] >= 0) continue;
                    _owner[at] = city;
                    foreach ((int dx, int dz, int step) in Steps)
                    {
                        int x = at % Width + dx, z = at / Width + dz;
                        if (x < 0 || z < 0 || x >= Width || z >= Depth) continue;
                        int next = z * Width + x;
                        if (_owner[next] < 0 && effort[next] > 0) Wait(next, city, cost + (int)Math.Ceiling(step * (effort[at] + effort[next]) / 2));
                    }
                }
                waiting[cost] = null;
            }
        }

        /// <summary>한 칸을 지나는 데 드는 힘. 바다면 0이고 지나지 못한다.</summary>
        private double Effort(WorldPoint p)
        {
            if (!_map.IsLand(p)) return 0;
            double effort = 1 + MountainCost * _map.Relief(p);
            foreach (WorldBand river in _map.Rivers)
                if (p.DistanceTo(river.Points) < Math.Max(river.HalfWidth, Cell * .75)) return effort + RiverCost;
            return effort;
        }

        private int Index(WorldPoint p) =>
            Math.Min(Depth - 1, Math.Max(0, (int)((p.Z - _map.Min.Z) / Cell))) * Width + Math.Min(Width - 1, Math.Max(0, (int)((p.X - _map.Min.X) / Cell)));

        public WorldPoint Center(int x, int z) => new WorldPoint(_map.Min.X + (x + .5) * Cell, _map.Min.Z + (z + .5) * Cell);

        /// <summary>그 칸을 지배하는 도시. 없으면 null</summary>
        public WorldCity this[int x, int z] => _owner[z * Width + x] < 0 ? null : _map.Cities[_owner[z * Width + x]];

        /// <summary>그 자리를 지배하는 도시. 바다이거나 너무 먼 땅이면 null</summary>
        public WorldCity At(WorldPoint p)
        {
            if (p.X < _map.Min.X || p.Z < _map.Min.Z || p.X >= _map.Max.X || p.Z >= _map.Max.Z) return null;
            int owner = _owner[Index(p)];
            return owner < 0 ? null : _map.Cities[owner];
        }
    }
}
