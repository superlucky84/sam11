using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>시설을 짓는 땅의 종류 (규칙서 RL-503)</summary>
    public enum LandKind { Field, Waterside, Foothill }

    /// <summary>시설 하나를 지을 수 있는 육각 땅</summary>
    public sealed class Plot
    {
        public int Index;
        /// <summary>성의 가운데를 0,0으로 센 칸</summary>
        public HexCoord Coord;
        public WorldPoint At;
        public LandKind Land;
        /// <summary>맞닿은 땅의 번호</summary>
        public IReadOnlyList<int> Neighbors;
        /// <summary>강가의 땅이면 가장 가까운 물의 가장자리</summary>
        public WorldPoint? Bank;
    }

    /// <summary>
    /// 도시 하나의 성 밖 땅 (규칙서 RL-503, DC-44). 성의 방향에 맞춰 육각 칸을 깔고, 강과 바다, 이웃 도시를 피해 고른다.
    /// 강과 산이 도시마다 달라서 땅의 모양과 종류도 달라진다.
    /// </summary>
    public sealed class CityLand
    {
        /// <summary>육각 칸의 가운데에서 꼭짓점까지 (m)</summary>
        public const double Size = 24;
        /// <summary>육각 칸의 가운데에서 변까지 (m)</summary>
        public const double Inner = Size * .8660254;
        private const double Farthest = 174, Shoreline = 60;

        public WorldCity City { get; }
        /// <summary>성과 함께 돌아간 각도. 0이면 정문이 남쪽이고, 위에서 볼 때 시계 방향이 양수다 (도).</summary>
        public double Turn { get; }
        public IReadOnlyList<Plot> Plots { get; }

        public CityLand(WorldMap map, WorldCity city)
        {
            City = city;
            Turn = map.Facing(city);
            var found = new List<(Plot Plot, double Score)>();
            double wall = WallHalf(city.Style);
            uint seed = city.Id.Aggregate(2166136261u, (h, c) => unchecked((h ^ c) * 16777619u));
            Rng rng = Rng.FromSeed(seed);
            double lean = rng.NextDouble() * Math.PI;
            foreach (HexCoord cell in Hex.Spiral(new HexCoord(0, 0), 5))
            {
                (double x, double south) = Hex.ToPlane(cell, Size);
                double far = Math.Sqrt(x * x + south * south);
                double outside = Math.Sqrt(Square(Math.Max(0, Math.Abs(x) - wall)) + Square(Math.Max(0, Math.Abs(south) - wall)));
                if (far > Farthest || outside < Inner - 1.5) continue;
                WorldPoint at = Turned(x, -south);
                if (map.Cities.Any(c => c != city && c.At.DistanceTo(at) < far + Size) || map.Posts.Any(p => p.At.DistanceTo(at) < Size + 34)) continue;
                double water = map.ToWater(at, out WorldPoint bank);
                if (water < Inner + 4) continue;
                // 강 건너에는 짓지 않는다.
                if (Enumerable.Range(1, 9).Any(i => map.ToWater(Turned(x * i / 10, -south * i / 10), out _) < 0)) continue;
                // 산속은 가팔라서 짓지 못한다.
                double slope = map.Relief(at);
                if (slope > .12) continue;
                // 바깥으로 한 칸 나간 곳이 산속이면 산기슭이다.
                WorldPoint beyond = Turned(x * (1 + 70 / far), -south * (1 + 70 / far));
                LandKind land = water < Shoreline ? LandKind.Waterside : map.Relief(beyond) > .18 ? LandKind.Foothill : LandKind.Field;
                // 가까운 땅부터 고르되 도시마다 정해진 두 방향으로 치우치게 해, 한 줄로 늘어서지 않고 뭉친 곳이 생기게 한다.
                double score = far - 48 * Math.Cos(2 * (Math.Atan2(south, x) - lean)) - (land == LandKind.Field ? 0 : 20) + 90 * slope;
                found.Add((new Plot { Coord = cell, At = at, Land = land, Bank = land == LandKind.Waterside ? bank : (WorldPoint?)null }, score));
            }
            List<Plot> order = found.OrderBy(f => f.Score).ThenBy(f => f.Plot.Coord.R).ThenBy(f => f.Plot.Coord.Q).Select(f => f.Plot).ToList(), plots;
            // 이웃이 없는 땅은 이어 지을 수 없어 재미가 없으므로 다음으로 좋은 땅으로 바꾼다.
            while (true)
            {
                plots = order.Take(Room(city.Style)).ToList();
                Plot lonely = plots.FirstOrDefault(p => plots.All(o => Hex.Distance(o.Coord, p.Coord) != 1));
                if (lonely == null) break;
                order.Remove(lonely);
            }
            plots = plots.OrderBy(p => p.Coord.R).ThenBy(p => p.Coord.Q).ToList();
            for (int i = 0; i < plots.Count; i++)
            {
                plots[i].Index = i;
                plots[i].Neighbors = Enumerable.Range(0, plots.Count).Where(j => Hex.Distance(plots[i].Coord, plots[j].Coord) == 1).ToList();
            }
            Plots = plots;
        }

        /// <summary>그 자리의 땅. 없으면 null</summary>
        public Plot At(WorldPoint p)
        {
            double turn = -Turn * Math.PI / 180, dx = p.X - City.At.X, dz = p.Z - City.At.Z;
            HexCoord cell = Hex.FromPlane(dx * Math.Cos(turn) + dz * Math.Sin(turn), dx * Math.Sin(turn) - dz * Math.Cos(turn), Size);
            return Plots.FirstOrDefault(plot => plot.Coord == cell);
        }

        /// <summary>성에서 본 자리(동쪽, 북쪽)를 성의 방향만큼 돌려 지도에 놓는다.</summary>
        private WorldPoint Turned(double east, double north)
        {
            double turn = Turn * Math.PI / 180;
            return new WorldPoint(City.At.X + east * Math.Cos(turn) + north * Math.Sin(turn), City.At.Z - east * Math.Sin(turn) + north * Math.Cos(turn));
        }

        private static double Square(double v) => v * v;

        /// <summary>성벽과 해자를 포함한 성의 반 너비 (m)</summary>
        private static double WallHalf(string style) => style == "plain" || style == "capital" ? 75 : style == "river" ? 66 : 71;

        /// <summary>땅의 수. 성이 클수록 많다.</summary>
        private static int Room(string style) => style == "capital" ? 18 : style == "plain" || style == "river" ? 16 : style == "mountain" ? 11 : 13;
    }
}
