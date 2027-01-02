using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>
    /// 도시마다의 지배 구역 (규칙서 RL-803). 지도를 네모 칸으로 나누고, 땅을 따라 잰 거리로 가장 가까운 도시에 준다.
    /// 산과 강은 건너기 어려운 만큼 멀게 친다.
    /// </summary>
    public sealed class Domain
    {
        private const double MountainCost = 3.2, RiverCost = 5;
        /// <summary>길목의 지배가 도시보다 덜 미치는 거리 (m)</summary>
        private const double PostLag = 320;
        private static readonly (int X, int Z, int Cost)[] Steps =
            { (1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14) };

        private readonly WorldMap _map;
        private readonly Survey _survey;
        private readonly int[] _owner;

        public double Cell => Survey.Cell;
        public int Width { get; }
        public int Depth { get; }

        /// <param name="reach">들판에서 도시의 지배가 미치는 거리(m). 이보다 먼 땅은 주인이 없다.</param>
        public Domain(WorldMap map, double reach = 1900)
        {
            _map = map;
            Survey land = _survey = map.Survey;
            Width = land.Width;
            Depth = land.Depth;
            _owner = new int[Width * Depth];
            // 바다는 드는 힘이 0으로 남아 지나지 못한다.
            var effort = new double[_owner.Length];
            for (int i = 0; i < effort.Length; i++)
            {
                _owner[i] = -1;
                if (land.Land[i]) effort[i] = 1 + MountainCost * land.Relief[i] + (land.Bank[i] < 0 || land.Ford[i] ? RiverCost : 0);
            }

            // 드는 힘이 정수라 힘마다 줄을 세워 두면 차례로 꺼내는 것만으로 가까운 곳부터 나온다.
            int limit = (int)(reach / Cell * 10);
            var waiting = new List<(int Cell, int City)>[limit + 1];
            void Wait(int at, int city, int cost)
            {
                if (cost <= limit) (waiting[cost] ??= new List<(int, int)>()).Add((at, city));
            }
            for (int c = 0; c < map.Cities.Count; c++) Wait(Index(map.Cities[c].At), c, 0);
            // 관문과 항구 둘레의 땅은 딸린 도시의 것이다. 도시보다는 지배가 미치는 거리가 짧다.
            foreach (WorldPost post in map.Posts) Wait(Index(post.At), map.Cities.ToList().IndexOf(post.City), (int)(PostLag / Cell * 10));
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

        private int Index(WorldPoint p) => _survey.Index(p);

        public WorldPoint Center(int x, int z) => _survey.Center(x, z);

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
