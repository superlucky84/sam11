using System;
using System.Collections.Generic;

namespace Sam11.Core
{
    /// <summary>이동 계산에 필요한 부대의 정보</summary>
    public interface IMapUnit
    {
        string Id { get; }
        string FactionId { get; }
        HexCoord Coord { get; }
        int Troops { get; }
    }

    /// <summary>병과와 특기에 따른 이동 비용의 차이</summary>
    public sealed class MoveProfile
    {
        public Branch Branch;
        public bool IgnoreForestPenalty;
        public bool IgnoreFordPenalty;
        public bool AllowMountain;
        public int FlatCostDelta;

        public MoveProfile(Branch branch) => Branch = branch;
    }

    public sealed class MoveQuery
    {
        public HexMap Map;
        public IReadOnlyList<IMapUnit> Units = Array.Empty<IMapUnit>();
        public string FactionId;
        public string UnitId;
        public MoveProfile Profile;
        public bool IgnoreZoc;
        /// <summary>들어갈 수 없는 거점과 시설</summary>
        public ISet<HexCoord> BlockedCities;
        /// <summary>지나갈 수는 있으나 멈출 수 없는 아군 관문, 항구, 쇠사슬</summary>
        public ISet<HexCoord> OpenGates;
        /// <summary>둘레에 지배 영역을 가진 적 거점과 화살탑</summary>
        public ISet<HexCoord> HostileCities;
    }

    public sealed class ReachableHex
    {
        public HexCoord Coord;
        public int Cost;
        public HexCoord? Parent;
        public bool StoppedByZoc;
        /// <summary>배에서 모래톱에 내려 더 가지 못하는지 (규칙서 RL-412)</summary>
        public bool Landed;
        public bool CanEndHere;
    }

    public sealed class HexPath
    {
        public List<HexCoord> Steps = new List<HexCoord>();
        public int Cost;
        public bool StoppedByZoc;
    }

    /// <summary>이동 비용, 지배 영역(ZOC), 배 타고 내리기, 길 찾기 (규칙서 RL-113, RL-411)</summary>
    public static class Movement
    {
        public const int Impassable = int.MaxValue;
        private const int RoadCost = 3;
        private const int ZocDetourPenalty = 4;
        /// <summary>배로 한 턴에 가는 칸 수</summary>
        private const int BoatMoves = 4;
        /// <summary>산길로 한 턴에 가는 칸 수 (규칙서 RL-425)</summary>
        private const int TrailMoves = 3;

        public static int BaseMove(Branch branch)
        {
            switch (branch)
            {
                case Branch.Bow: return 14;
                case Branch.Cavalry: return 24;
                case Branch.Ram: return 12;
                case Branch.Belfry: return 10;
                default: return 16;
            }
        }

        /// <summary>
        /// 이웃한 두 칸 사이를 건널 수 있는지. 물에는 항구에서만 들어가고, 물에서는 항구나 모래톱으로만 나온다 (규칙서 RL-411).
        /// </summary>
        public static bool CanStep(Terrain from, Terrain to) =>
            from == Terrain.River ? to == Terrain.River || to == Terrain.Port || to == Terrain.Shore
            : to != Terrain.River || from == Terrain.Port;

        /// <summary>그 지형에 들어가는 비용. 강은 배로 가며, 들어갈 수 있는지는 CanStep으로 따로 본다.</summary>
        public static int TerrainCost(Terrain terrain, MoveProfile profile)
        {
            int cost;
            // 바퀴가 구를 수 있는 땅으로만 간다 (규칙서 RL-422).
            if (profile.Branch.IsEngine() && (terrain == Terrain.River || terrain == Terrain.Forest || terrain == Terrain.Ford || terrain == Terrain.Mountain || terrain == Terrain.Trail))
                return Impassable;
            switch (terrain)
            {
                case Terrain.Road:
                case Terrain.City:
                    cost = RoadCost;
                    break;
                case Terrain.Plain:
                case Terrain.Plot:
                case Terrain.Gate:
                case Terrain.Shore:
                case Terrain.Port:
                    cost = 4;
                    break;
                case Terrain.River:
                    return BaseMove(profile.Branch) / BoatMoves;
                case Terrain.Trail:
                    return BaseMove(profile.Branch) / TrailMoves;
                case Terrain.Forest:
                    cost = profile.IgnoreForestPenalty ? 4 : profile.Branch == Branch.Cavalry ? 9 : 6;
                    break;
                case Terrain.Ford:
                    cost = profile.IgnoreFordPenalty ? 4 : 7;
                    break;
                case Terrain.Mountain:
                    if (!profile.AllowMountain) return Impassable;
                    cost = 8;
                    break;
                default:
                    return Impassable;
            }
            return profile.FlatCostDelta == 0 ? cost : Math.Max(2, cost + profile.FlatCostDelta);
        }

        private sealed class Occupancy
        {
            public readonly HashSet<HexCoord> Enemies = new HashSet<HexCoord>();
            public readonly HashSet<HexCoord> Friends = new HashSet<HexCoord>();
            public readonly HashSet<HexCoord> EnemyZoc = new HashSet<HexCoord>();

            public Occupancy(MoveQuery query)
            {
                foreach (IMapUnit unit in query.Units)
                {
                    if (unit.Troops <= 0 || unit.Id == query.UnitId) continue;
                    if (unit.FactionId == query.FactionId)
                    {
                        Friends.Add(unit.Coord);
                        continue;
                    }
                    Enemies.Add(unit.Coord);
                    foreach (HexCoord d in Hex.Directions) EnemyZoc.Add(unit.Coord + d);
                }
                if (query.HostileCities == null) return;
                foreach (HexCoord cell in query.HostileCities)
                foreach (HexCoord d in Hex.Directions) EnemyZoc.Add(cell + d);
            }
        }

        public static bool IsEnemyZoc(HexCoord coord, string factionId, IReadOnlyList<IMapUnit> units)
        {
            foreach (IMapUnit unit in units)
                if (unit.Troops > 0 && unit.FactionId != factionId && Hex.Distance(coord, unit.Coord) == 1)
                    return true;
            return false;
        }

        /// <summary>
        /// 이동력 안에서 갈 수 있는 칸. 적 부대와 막힌 거점에는 들어가지 못하고, 아군 칸과 아군 관문은 지나갈 수만 있다.
        /// 적의 지배 영역에 들어서거나 모래톱에 내리면 멈추고, 지배 영역에서 지배 영역으로 바로 옮겨 갈 수 없다.
        /// </summary>
        public static Dictionary<HexCoord, ReachableHex> Reachable(HexCoord start, int budget, MoveQuery query)
        {
            var results = new Dictionary<HexCoord, ReachableHex>();
            if (!query.Map.Contains(start)) return results;

            var occupancy = new Occupancy(query);
            results[start] = new ReachableHex { Coord = start, CanEndHere = true };
            var frontier = new List<ReachableHex> { results[start] };

            while (frontier.Count > 0)
            {
                ReachableHex current = TakeLowest(frontier, n => n.Cost);
                if (current.Cost > results[current.Coord].Cost) continue;
                if (current.Landed || current.StoppedByZoc && !query.IgnoreZoc) continue;
                Terrain here = query.Map[current.Coord];
                bool inZoc = occupancy.EnemyZoc.Contains(current.Coord);

                foreach (HexCoord d in Hex.Directions)
                {
                    HexCoord next = current.Coord + d;
                    if (!query.Map.TryGet(next, out Terrain terrain) || !CanStep(here, terrain)) continue;
                    if (occupancy.Enemies.Contains(next) || IsBlocked(query, next)) continue;
                    int step = TerrainCost(terrain, query.Profile);
                    if (step == Impassable) continue;
                    bool nextInZoc = occupancy.EnemyZoc.Contains(next);
                    if (!query.IgnoreZoc && inZoc && nextInZoc) continue;
                    int cost = current.Cost + step;
                    if (cost > budget) continue;
                    if (results.TryGetValue(next, out ReachableHex known) && known.Cost <= cost) continue;

                    var node = new ReachableHex
                    {
                        Coord = next,
                        Cost = cost,
                        Parent = current.Coord,
                        StoppedByZoc = !query.IgnoreZoc && nextInZoc,
                        Landed = here == Terrain.River && terrain == Terrain.Shore,
                        CanEndHere = !occupancy.Friends.Contains(next) && query.OpenGates?.Contains(next) != true,
                    };
                    results[next] = node;
                    frontier.Add(node);
                }
            }
            return results;
        }

        /// <summary>이번 턴에 갈 수 있으면 그 길, 아니면 null</summary>
        public static HexPath ReachablePath(HexCoord start, HexCoord goal, int budget, MoveQuery query)
        {
            Dictionary<HexCoord, ReachableHex> reachable = Reachable(start, budget, query);
            if (!reachable.TryGetValue(goal, out ReachableHex target) || !target.CanEndHere) return null;

            var path = new HexPath { Cost = target.Cost, StoppedByZoc = target.StoppedByZoc };
            for (HexCoord? c = goal; c.HasValue; c = reachable[c.Value].Parent) path.Steps.Add(c.Value);
            path.Steps.Reverse();
            return path;
        }

        private sealed class OpenNode
        {
            public HexCoord Coord;
            public int G;
            public int F;
        }

        /// <summary>여러 턴에 걸친 가장 가까운 길. 적의 지배 영역은 되도록 피한다.</summary>
        public static HexPath ShortestPath(
            HexCoord start, HexCoord goal, MoveQuery query, bool allowOccupiedGoal = false)
        {
            if (!query.Map.Contains(start) || !query.Map.Contains(goal)) return null;
            if (start == goal) return new HexPath { Steps = { start } };

            var occupancy = new Occupancy(query);
            if (!allowOccupiedGoal && (occupancy.Enemies.Contains(goal) || occupancy.Friends.Contains(goal)
                                       || IsBlocked(query, goal) || query.OpenGates?.Contains(goal) == true))
                return null;

            var best = new Dictionary<HexCoord, int> { [start] = 0 };
            var parent = new Dictionary<HexCoord, HexCoord>();
            var closed = new HashSet<HexCoord>();
            var open = new List<OpenNode> { new OpenNode { Coord = start, F = Hex.Distance(start, goal) * RoadCost } };

            while (open.Count > 0)
            {
                OpenNode current = TakeLowest(open, n => n.F);
                if (!closed.Add(current.Coord)) continue;
                if (current.Coord == goal)
                {
                    var path = new HexPath
                    {
                        Cost = current.G,
                        StoppedByZoc = !query.IgnoreZoc && occupancy.EnemyZoc.Contains(goal),
                    };
                    HexCoord c = goal;
                    path.Steps.Add(c);
                    while (parent.TryGetValue(c, out c)) path.Steps.Add(c);
                    path.Steps.Reverse();
                    return path;
                }

                Terrain here = query.Map[current.Coord];
                bool inZoc = occupancy.EnemyZoc.Contains(current.Coord);
                foreach (HexCoord d in Hex.Directions)
                {
                    HexCoord next = current.Coord + d;
                    if (closed.Contains(next) || !query.Map.TryGet(next, out Terrain terrain) || !CanStep(here, terrain)) continue;
                    bool isGoal = next == goal;
                    if (!isGoal && (occupancy.Enemies.Contains(next) || IsBlocked(query, next))) continue;
                    int step = TerrainCost(terrain, query.Profile);
                    if (step == Impassable) continue;
                    bool nextInZoc = occupancy.EnemyZoc.Contains(next);
                    if (!query.IgnoreZoc && inZoc && nextInZoc && !isGoal) continue;

                    int g = current.G + step + (!query.IgnoreZoc && nextInZoc && !isGoal ? ZocDetourPenalty : 0);
                    if (best.TryGetValue(next, out int known) && known <= g) continue;
                    best[next] = g;
                    parent[next] = current.Coord;
                    open.Add(new OpenNode { Coord = next, G = g, F = g + Hex.Distance(next, goal) * RoadCost });
                }
            }
            return null;
        }

        /// <summary>
        /// 모든 칸에서 목표까지 남은 이동 비용. 부대 배치는 보지 않는다.
        /// 강과 산을 돌아가는 길을 알 수 있어 여러 턴에 걸친 자동 행군의 기준으로 쓴다.
        /// </summary>
        /// <param name="outward">반대로 goal에서 모든 칸으로 나가는 비용을 잰다. 배를 타는 곳과 내리는 곳이 달라 방향이 있다.</param>
        public static Dictionary<HexCoord, int> TravelCostField(
            HexMap map, HexCoord goal, MoveProfile profile, ISet<HexCoord> blocked = null, bool outward = false) =>
            TravelCostField(map, new[] { goal }, profile, blocked, outward);

        /// <summary>여러 칸을 차지한 성처럼 어느 한 칸에만 닿으면 되는 목표</summary>
        /// <param name="tolls">지나려면 먼저 부숴야 해서 더 드는 비용</param>
        public static Dictionary<HexCoord, int> TravelCostField(
            HexMap map, IReadOnlyCollection<HexCoord> goals, MoveProfile profile, ISet<HexCoord> blocked = null, bool outward = false,
            IReadOnlyDictionary<HexCoord, int> tolls = null)
        {
            var field = new Dictionary<HexCoord, int>();

            // 비용이 작은 정수라 비용별 묶음으로 처리한다.
            var buckets = new List<List<HexCoord>> { new List<HexCoord>() };
            foreach (HexCoord goal in goals)
            {
                if (!map.Contains(goal)) continue;
                buckets[0].Add(goal);
                field[goal] = 0;
            }
            for (int cost = 0; cost < buckets.Count; cost++)
            {
                for (int i = 0; i < buckets[cost].Count; i++)
                {
                    HexCoord coord = buckets[cost][i];
                    if (field[coord] != cost) continue;
                    // 이 병과가 설 수 없는 칸이 목표면 옆 칸까지만 계산한다.
                    int terrainCost = TerrainCost(map[coord], profile);
                    int total = cost + (terrainCost == Impassable ? 0 : terrainCost);
                    if (tolls != null && tolls.TryGetValue(coord, out int toll)) total += toll;
                    foreach (HexCoord d in Hex.Directions)
                    {
                        HexCoord next = coord + d;
                        if (!map.TryGet(next, out Terrain terrain) || (blocked != null && blocked.Contains(next))) continue;
                        if (TerrainCost(terrain, profile) == Impassable || !(outward ? CanStep(map[coord], terrain) : CanStep(terrain, map[coord]))) continue;
                        if (field.TryGetValue(next, out int known) && known <= total) continue;
                        field[next] = total;
                        while (buckets.Count <= total) buckets.Add(new List<HexCoord>());
                        buckets[total].Add(next);
                    }
                }
            }
            return field;
        }

        private static bool IsBlocked(MoveQuery query, HexCoord coord) =>
            query.BlockedCities != null && query.BlockedCities.Contains(coord);

        /// <summary>값이 같으면 먼저 넣은 것을 꺼낸다. 그래야 늘 같은 길이 나온다.</summary>
        private static T TakeLowest<T>(List<T> items, Func<T, int> key)
        {
            int best = 0;
            for (int i = 1; i < items.Count; i++)
                if (key(items[i]) < key(items[best])) best = i;
            T item = items[best];
            items.RemoveAt(best);
            return item;
        }
    }
}
