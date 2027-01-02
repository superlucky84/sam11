using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Sam11.Core
{
    /// <summary>두 곳을 잇는 길</summary>
    public sealed class Route
    {
        /// <summary>드는 힘. 들판을 곧게 간 거리(m)로 적는다.</summary>
        public double Length;
        public IReadOnlyList<WorldPoint> Line;
        /// <summary>지나는 관문과 항구. 차례대로다.</summary>
        public IReadOnlyList<WorldPost> Posts;
        /// <summary>길목과, 배를 타거나 내린 강둑의 성을 지나는 차례대로</summary>
        internal IReadOnlyList<WorldPlace> Gates;

        /// <summary>길의 그만큼(0~1)을 간 곳</summary>
        public WorldPoint At(double share)
        {
            double left = Math.Max(0, Math.Min(1, share)) * Drawn;
            for (int i = 1; i < Line.Count; i++)
            {
                double step = Line[i - 1].DistanceTo(Line[i]);
                if (left <= step && step > 0) return WorldPoint.Mix(Line[i - 1], Line[i], left / step);
                left -= step;
            }
            return Line[Line.Count - 1];
        }

        /// <summary>지도에 그은 선의 길이 (m)</summary>
        private double Drawn => Line.Zip(Line.Skip(1), (a, b) => a.DistanceTo(b)).Sum();

        /// <summary>닿기까지 그만큼(m) 남은 곳. 길이 그보다 짧으면 떠난 곳이다.</summary>
        internal WorldPoint Before(double meters) => At(Drawn is double all && all > 0 ? 1 - meters / all : 1);

        /// <summary>제자리에 머무는 길</summary>
        internal static Route Still(WorldPoint at) => new Route { Line = new[] { at, at }, Posts = new WorldPost[0], Gates = new WorldPlace[0] };

        /// <summary>온 길을 되짚어 가는 길</summary>
        internal Route Back() => new Route { Length = Length, Line = Line.Reverse().ToList(), Posts = Posts.Reverse().ToList(), Gates = Gates.Reverse().ToList() };
    }

    /// <summary>이웃한 두 도시를 잇는 길</summary>
    public sealed class Road
    {
        public WorldCity From, To;
        public Route Route;

        public WorldCity Other(WorldCity city) => city == From ? To : From;
    }

    /// <summary>
    /// 전국 지도에서 부대가 다닐 수 있는 곳 (규칙서 RL-806~808, DC-46). 지도를 네모 칸으로 나누고 가장 힘이 덜 드는 길을 찾는다.
    /// 높은 산줄기는 관문이 있는 골짜기로만, 큰 강은 항구로만 지난다.
    /// </summary>
    public sealed class Passage
    {
        /// <summary>높은 산줄기에서 넘지 못하는 곳의 너비 (산줄기의 반 너비에 견준 비율)</summary>
        public const double Core = .85;
        /// <summary>골짜기의 반 너비</summary>
        public const double WayHalf = 26;
        /// <summary>큰 강의 강둑에서 이 안에 선 성은 항구 노릇을 한다.</summary>
        public const double Harborage = 100;
        private const double Cell = Survey.Cell, HillCost = 2.2, FordCost = 5, Yard = 46, GateReach = 40;
        /// <summary>배에 타거나 내리는 데 드는 힘</summary>
        private const int Boarding = 120;
        /// <summary>한 걸음에 드는 힘의 한계</summary>
        private const int MostStep = 400;
        private static readonly (int X, int Z, int Cost)[] Steps =
            { (1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14) };

        private enum Footing : byte { Shut, Land, Water }

        private readonly WorldMap _map;
        private readonly Survey _survey;
        /// <summary>어느 도시에서든 이보다 멀면 부대가 다니지 못하는 거친 땅이다 (규칙서 RL-806).</summary>
        private const double Wilds = 1300;

        private readonly int _width, _depth;
        private readonly Footing[] _footing;
        private readonly float[] _effort;
        /// <summary>배를 타고 내릴 수 있는 칸이면 그 항구(또는 항구 노릇을 하는 성)의 번호 + 1. 아니면 0</summary>
        private readonly byte[] _harbor;
        /// <summary>관문이 막고 선 칸이면 그 길목의 번호 + 1</summary>
        private readonly byte[] _gate;

        /// <summary>이웃한 도시 사이의 길</summary>
        public IReadOnlyList<Road> Roads { get; }

        public Passage(WorldMap map)
        {
            _map = map;
            Survey land = _survey = map.Survey;
            _width = land.Width;
            _depth = land.Depth;
            _footing = new Footing[_width * _depth];
            _effort = new float[_footing.Length];
            _harbor = new byte[_footing.Length];
            _gate = new byte[_footing.Length];
            List<(WorldPoint At, double Reach, int Id)> harbors = map.Posts.Select((p, i) => (p, i)).Where(x => x.p.Kind == PostKind.Port).Select(x => (x.p.At, Yard, x.i + 1))
                .Concat(map.Cities.Select((c, i) => (c, i)).Where(x => IsHarbor(map, x.c)).Select(x => (x.c.At, WorldMap.BankRoom(x.c) + 34, map.Posts.Count + x.i + 1))).ToList();
            List<(WorldPost Post, int Id)> passes = map.Posts.Select((p, i) => (p, i + 1)).Where(x => x.p.Kind == PostKind.Pass).ToList();
            Parallel.For(0, _depth, z =>
            {
                for (int k = z * _width; k < (z + 1) * _width; k++)
                {
                    if (!land.Land[k]) continue;
                    WorldPoint p = Center(k);
                    _footing[k] = Look(land, k, p, passes, out _effort[k]);
                    if (_footing[k] != Footing.Land) continue;
                    foreach ((WorldPoint at, double reach, int id) in harbors)
                        if (at.DistanceTo(p) < reach) _harbor[k] = (byte)id;
                    foreach ((WorldPost post, int id) in passes)
                        if (post.At.DistanceTo(p) < GateReach) _gate[k] = (byte)id;
                }
            });
            Roads = Pave();
        }

        /// <summary>큰 강의 강둑에 서서 항구 노릇을 하는 성인지 (규칙서 RL-807)</summary>
        public static bool IsHarbor(WorldMap map, WorldCity city) => map.Nearest(city.At, out WorldPoint middle, out double half) is WorldBand river && river.Closed && city.At.DistanceTo(middle) - half < Harborage;

        private Footing Look(Survey land, int k, WorldPoint p, List<(WorldPost Post, int Id)> passes, out float effort)
        {
            if (land.Bank[k] < 0)
            {
                // 얕은 물가를 피해 강의 가운데로 다닌다.
                effort = 1 + Math.Max(0, 1 + land.Bank[k] / 30);
                return Footing.Water;
            }
            effort = 0;
            if (_map.Lakes.Any(l => l.At.DistanceTo(p) < l.Radius)) return Footing.Shut;
            bool way = passes.Any(x => x.Post.At.DistanceTo(p) < 600 && p.DistanceTo(x.Post.Way) < WayHalf);
            if (!way && land.Walled[k]) return Footing.Shut;
            // 지도 끝의 사막과 고원에는 길이 없다. 막힌 길목을 그리로 돌아가지 못한다.
            if (_map.Cities.All(c => c.At.DistanceTo(p) > Wilds)) return Footing.Shut;
            effort = (float)(1 + (land.Ford[k] ? FordCost : 0) + (way ? .4 : HillCost * land.Relief[k]));
            return Footing.Land;
        }

        private WorldPoint Center(int k) => _survey.Center(k % _width, k / _width);

        private int Index(WorldPoint p) => _survey.Index(p);

        /// <summary>배로 지나는 물인지</summary>
        public bool ByBoat(WorldPoint p) => _footing[Index(p)] == Footing.Water;

        /// <summary>그 자리를 부대가 지날 수 있는지. 큰 강은 배로 지날 수 있으므로 참이다.</summary>
        public bool IsOpen(WorldPoint p) => _footing[Index(p)] != Footing.Shut;

        /// <summary>두 도시를 잇는 길. 길이 없으면 null</summary>
        /// <param name="shut">막힌 길목. 그곳은 지나지 못한다. 없으면 null</param>
        public Route Between(WorldCity from, WorldCity to, WorldPost shut = null)
        {
            var closed = new bool[_map.Posts.Count + _map.Cities.Count + 1];
            if (shut != null) closed[_map.Posts.ToList().IndexOf(shut) + 1] = true;
            return Trace(from.At, to.At, 0, Spread(from.At, new[] { to.At }, int.MaxValue, closed));
        }

        /// <summary>
        /// 그 나라의 부대가 갈 수 있는 길 (규칙서 RL-435). 남의 관문과 항구는 지나지 못하고, 항구 노릇을 하는 남의 성에서는 배를 타거나 내리지 못한다.
        /// </summary>
        /// <param name="goalId">칠 거점. 남의 것이어도 그곳까지는 간다.</param>
        /// <returns>길이 없으면 null</returns>
        public Route March(string factionId, WorldPoint from, WorldPoint to, string goalId = null) => Trace(from, to, 0, Spread(from, new[] { to }, int.MaxValue, Closed(factionId, goalId)));

        /// <summary>그 나라의 부대가 여러 곳 가운데 가장 빨리 닿는 곳과 길. 갈 수 있는 곳이 없으면 null</summary>
        public (WorldCity City, Route Route)? MarchNearest(string factionId, WorldPoint from, IReadOnlyList<WorldCity> to)
        {
            if (to.Count == 0) return null;
            Reach reach = Spread(from, to.Select(c => c.At).ToList(), int.MaxValue, Closed(factionId, null));
            int best = Enumerable.Range(0, to.Count).OrderBy(i => reach.Cost[i]).First();
            return Trace(from, to[best].At, best, reach) is Route route ? (to[best], route) : ((WorldCity, Route)?)null;
        }

        /// <summary>도시마다 누구의 길목이든 지나갈 수 있다고 치고 퍼뜨린 결과. 땅은 바뀌지 않으므로 한 번만 찾는다 (DC-58).</summary>
        private readonly Dictionary<WorldCity, Reach> _hauls = new Dictionary<WorldCity, Reach>();

        private Reach HaulsFrom(WorldCity city)
        {
            lock (_hauls)
            {
                if (!_hauls.TryGetValue(city, out Reach reach))
                    _hauls[city] = reach = Spread(city.At, new WorldPoint[0], int.MaxValue, new bool[_map.Posts.Count + _map.Cities.Count + 1]);
                return reach;
            }
        }

        /// <summary>둘레에서 가장 쉽게 닿는 칸. 길의 선은 부드럽게 굽혀 그려서, 길 위의 부대가 막힌 칸에 걸쳐 있을 수 있다.</summary>
        private int? Footed(WorldPoint p, int[] costs)
        {
            const int Around = 5;
            int k = Index(p);
            if (costs[k] < int.MaxValue) return k;
            int x0 = k % _width, z0 = k / _width;
            (double Far, int At)? best = null;
            for (int z = Math.Max(0, z0 - Around); z <= Math.Min(_depth - 1, z0 + Around); z++)
            for (int x = Math.Max(0, x0 - Around); x <= Math.Min(_width - 1, x0 + Around); x++)
            {
                int at = z * _width + x;
                double far = Center(at).DistanceTo(p);
                if (costs[at] < int.MaxValue && (best == null || far < best.Value.Far)) best = (far, at);
            }
            return best?.At;
        }

        /// <summary>도시에서 그곳까지 가장 짧은 길의 힘과, 지나는 길목 (규칙서 RL-460). 누구의 것인지는 따지지 않는다. 길이 없으면 null</summary>
        internal (double Length, IReadOnlyList<WorldPlace> Gates)? Haul(WorldCity from, WorldPoint to)
        {
            Reach reach = HaulsFrom(from);
            if (!(Footed(to, reach.Costs) is int end)) return null;
            var gates = new List<WorldPlace>();
            void Pass(int id)
            {
                if (id == 0) return;
                WorldPlace place = id <= _map.Posts.Count ? (WorldPlace)_map.Posts[id - 1] : _map.Cities[id - _map.Posts.Count - 1];
                if (!gates.Contains(place)) gates.Add(place);
            }
            for (int k = end, start = Index(from.At); k != start;)
            {
                int before = k - Steps[reach.Came[k] - 1].Z * _width - Steps[reach.Came[k] - 1].X;
                Pass(_gate[k]);
                if (_footing[k] != _footing[before]) Pass(_harbor[_footing[k] == Footing.Land ? k : before]);
                k = before;
            }
            gates.Reverse();
            return (reach.Costs[end] * Cell / 10, gates);
        }

        /// <summary>지도에 그릴 보급로. 길이 없으면 null</summary>
        internal Route HaulRoute(WorldCity from, WorldPoint to)
        {
            Reach reach = HaulsFrom(from);
            if (!(Footed(to, reach.Costs) is int end)) return null;
            return Trace(from.At, end == Index(to) ? to : Center(end), 0, new Reach { Came = reach.Came, Costs = reach.Costs, Cost = new[] { reach.Costs[end] } });
        }

        /// <summary>누구의 길목이든 지나갈 수 있다고 칠 때 가장 가까운 도시. 길이 없으면 null</summary>
        internal WorldCity HaulNearest(WorldPoint from, IReadOnlyList<WorldCity> cities)
        {
            if (cities.Count == 0) return null;
            int[] cost = Spread(from, cities.Select(c => c.At).ToList(), int.MaxValue, new bool[_map.Posts.Count + _map.Cities.Count + 1]).Cost;
            int best = Enumerable.Range(0, cities.Count).OrderBy(i => cost[i]).First();
            return cost[best] == int.MaxValue ? null : cities[best];
        }

        /// <summary>누구의 길목이든 지나갈 수 있다고 칠 때의 길. 무엇이 길을 막는지 알아볼 때 쓴다.</summary>
        internal Route Unbarred(WorldPoint from, WorldPoint to) => Trace(from, to, 0, Spread(from, new[] { to }, int.MaxValue, new bool[_map.Posts.Count + _map.Cities.Count + 1]));

        /// <summary>
        /// 그 나라의 부대가 여러 거점까지 가는 데 드는 힘. 갈 수 없으면 double.MaxValue. March와 같은 값이지만, 한 번만 퍼뜨리므로 모든 거점을 함께 물을 때 빠르다 (DC-55).
        /// </summary>
        /// <param name="within">이보다 힘이 더 드는 곳은 찾지 않고 갈 수 없는 것으로 친다. 좁힐수록 빠르다.</param>
        public double[] Lengths(string factionId, WorldPoint from, IReadOnlyList<WorldPlace> to, double within = double.MaxValue)
        {
            bool[] closed = Closed(factionId, null);
            int farthest = within < double.MaxValue ? (int)(within * 10 / Cell) : int.MaxValue;
            int[] cost = Spread(from, new WorldPoint[0], farthest, closed).Costs;
            var numbers = _map.Posts.Cast<WorldPlace>().Concat(_map.Cities).Select((p, i) => (p, i + 1)).ToDictionary(x => x.p, x => x.Item2);
            return to.Select(goal =>
            {
                // 남의 길목은 다른 곳으로 지나가지 못할 뿐 그곳까지는 가므로, 그 둘레에서만 마저 들어간다.
                int id = numbers[goal], most = closed[id] ? Enter(goal.At, cost, closed, id) : cost[Index(goal.At)];
                return most == int.MaxValue || most > farthest ? double.MaxValue : most * Cell / 10;
            }).ToArray();
        }

        private int Enter(WorldPoint goal, int[] cost, bool[] closed, int id)
        {
            const int Around = 12;
            int end = Index(goal), x0 = end % _width, z0 = end / _width;
            var best = new Dictionary<int, int>();
            var waiting = new SortedSet<(int Cost, int At)>();
            for (int z = Math.Max(0, z0 - Around); z <= Math.Min(_depth - 1, z0 + Around); z++)
            for (int x = Math.Max(0, x0 - Around); x <= Math.Min(_width - 1, x0 + Around); x++)
            {
                int k = z * _width + x;
                best[k] = cost[k];
                if (cost[k] < int.MaxValue) waiting.Add((cost[k], k));
            }
            closed[id] = false;
            while (waiting.Count > 0)
            {
                (int Cost, int At) now = waiting.Min;
                waiting.Remove(now);
                if (now.At == end) break;
                for (int s = 0; s < Steps.Length; s++)
                {
                    int x = now.At % _width + Steps[s].X, z = now.At / _width + Steps[s].Z, next = z * _width + x;
                    if (x < 0 || z < 0 || x >= _width || z >= _depth || !best.TryGetValue(next, out int known)) continue;
                    int more = Effort(now.At, next, s, closed);
                    if (more < 0 || now.Cost + more >= known) continue;
                    if (known < int.MaxValue) waiting.Remove((known, next));
                    best[next] = now.Cost + more;
                    waiting.Add((now.Cost + more, next));
                }
            }
            closed[id] = true;
            return best[end];
        }

        /// <summary>한 걸음에 드는 힘. 갈 수 없으면 음수</summary>
        private int Effort(int at, int next, int step, bool[] closed)
        {
            if (_footing[next] == Footing.Shut) return -1;
            int more = (int)Math.Ceiling(Steps[step].Cost * (_effort[at] + _effort[next]) / 2);
            if (_footing[next] != _footing[at])
            {
                int harbor = _harbor[_footing[next] == Footing.Land ? next : at];
                if (harbor == 0 || closed[harbor]) return -1;
                more += Boarding;
            }
            return closed[_gate[next]] ? -1 : Math.Min(more, MostStep);
        }

        /// <summary>그 나라의 부대가 지나지 못하는 길목</summary>
        private bool[] Closed(string factionId, string goalId) => new[] { false }.Concat(_map.Posts.Select(p => p.FactionId != factionId && p.Id != goalId))
            .Concat(_map.Cities.Select(c => c.FactionId != factionId && c.Id != goalId)).ToArray();

        /// <summary>한 도시에서 퍼져 나간 길</summary>
        private sealed class Reach
        {
            /// <summary>칸마다 그곳에 들어선 방향(Steps의 번호 + 1). 닿지 않았으면 0</summary>
            public byte[] Came;
            /// <summary>가려는 곳마다 드는 힘. 닿지 않으면 int.MaxValue</summary>
            public int[] Cost;
            /// <summary>칸마다 드는 힘. 가려는 곳에 다 닿은 뒤로는 셈하지 않는다.</summary>
            public int[] Costs;
        }

        /// <summary>한 곳에서 여러 곳으로 가는 길. 한 번만 퍼뜨려서 모두 찾는다.</summary>
        /// <param name="to">비어 있으면 갈 수 있는 모든 칸으로 퍼진다.</param>
        /// <param name="most">드는 힘이 이보다 크면 찾지 않는다.</param>
        /// <param name="closed">지나지 못하는 길목. 칸에 적힌 번호를 그대로 쓴다.</param>
        private Reach Spread(WorldPoint from, IReadOnlyList<WorldPoint> to, int most, bool[] closed)
        {
            int start = Index(from);
            var cost = new int[_footing.Length];
            var came = new byte[_footing.Length];
            for (int i = 0; i < cost.Length; i++) cost[i] = int.MaxValue;
            var goals = new HashSet<int>(to.Select(Index));
            // 드는 힘이 정수라 힘마다 줄을 세워 두면 차례로 꺼내는 것만으로 가까운 곳부터 나온다. 한 걸음의 힘은 정해진 크기를 넘지 않아 줄을 돌려 쓴다.
            var waiting = new List<int>[MostStep + 1];
            for (int i = 0; i < waiting.Length; i++) waiting[i] = new List<int>();
            cost[start] = 0;
            waiting[0].Add(start);
            int left = 1;
            for (int total = 0; left > 0 && total <= most && (goals.Count > 0 || to.Count == 0); total++)
            {
                List<int> now = waiting[total % waiting.Length];
                for (int i = 0; i < now.Count; i++)
                {
                    int at = now[i];
                    left--;
                    if (cost[at] != total) continue;
                    goals.Remove(at);
                    int x0 = at % _width, z0 = at / _width;
                    for (int s = 0; s < Steps.Length; s++)
                    {
                        int x = x0 + Steps[s].X, z = z0 + Steps[s].Z;
                        if (x < 0 || z < 0 || x >= _width || z >= _depth) continue;
                        int next = z * _width + x;
                        if (cost[next] <= total) continue;
                        int more = Effort(at, next, s, closed);
                        if (more < 0 || total + more >= cost[next]) continue;
                        cost[next] = total + more;
                        came[next] = (byte)(s + 1);
                        waiting[(total + more) % waiting.Length].Add(next);
                        left++;
                    }
                }
                now.Clear();
            }
            return new Reach { Came = came, Costs = cost, Cost = to.Select(p => goals.Contains(Index(p)) ? int.MaxValue : cost[Index(p)]).ToArray() };
        }

        /// <param name="index">to가 가려는 곳 가운데 몇 번째인지</param>
        private Route Trace(WorldPoint from, WorldPoint to, int index, Reach reach)
        {
            int cost = reach.Cost[index];
            if (cost == int.MaxValue) return null;
            var cells = new List<int>();
            for (int k = Index(to); ; k -= Steps[reach.Came[k] - 1].Z * _width + Steps[reach.Came[k] - 1].X)
            {
                cells.Add(k);
                if (k == Index(from)) break;
            }
            cells.Reverse();
            var posts = new List<WorldPost>();
            var gates = new List<WorldPlace>();
            // 길이 꼭 지나는 자리로 나눠, 그 사이만 곧게 편다: 양끝의 도시, 관문의 가운데, 배를 타고 내리는 곳.
            var pins = new List<(int Cell, WorldPoint At)> { (0, from) };
            void Pin(int id, int cell, WorldPoint at)
            {
                WorldPost post = id <= _map.Posts.Count ? _map.Posts[id - 1] : null;
                if (post != null && !posts.Contains(post)) posts.Add(post);
                WorldPlace stop = (WorldPlace)post ?? _map.Cities[id - _map.Posts.Count - 1];
                if (!gates.Contains(stop)) gates.Add(stop);
                if (cell > pins[pins.Count - 1].Cell && cell < cells.Count - 1) pins.Add((cell, at));
            }
            for (int i = 1; i < cells.Count; i++)
            {
                int gate = _gate[cells[i]];
                if (gate > 0 && !posts.Contains(_map.Posts[gate - 1]))
                {
                    WorldPoint at = _map.Posts[gate - 1].At;
                    Pin(gate, Enumerable.Range(i, cells.Count - i).TakeWhile(k => _gate[cells[k]] == gate).OrderBy(k => Center(cells[k]).DistanceTo(at)).First(), at);
                }
                if (_footing[cells[i]] == _footing[cells[i - 1]]) continue;
                int shore = _footing[cells[i]] == Footing.Land ? i : i - 1;
                int harbor = _harbor[cells[shore]];
                Pin(harbor, shore, harbor <= _map.Posts.Count ? _map.Posts[harbor - 1].At : Center(cells[shore]));
            }
            pins.Add((cells.Count - 1, to));
            var line = new List<WorldPoint> { from };
            for (int i = 1; i < pins.Count; i++) line.AddRange(Straighten(cells, pins[i - 1], pins[i]).Skip(1));
            return new Route { Length = cost * Cell / 10, Line = Soften(line), Posts = posts, Gates = gates };
        }

        /// <summary>칸을 따라 꺾인 길에서, 곧게 가도 힘이 더 들지 않는 곳을 곧게 편다.</summary>
        private List<WorldPoint> Straighten(List<int> cells, (int Cell, WorldPoint At) from, (int Cell, WorldPoint At) to)
        {
            int count = to.Cell - from.Cell + 1;
            WorldPoint Spot(int i) => i == 0 ? from.At : i == count - 1 ? to.At : Center(cells[from.Cell + i]);
            var cost = new double[count];
            var back = new int[count];
            for (int i = 1; i < count; i++)
            {
                cost[i] = double.MaxValue;
                for (int j = Math.Max(0, i - 70); j < i; j++)
                {
                    double total = cost[j] + Straight(Spot(j), Spot(i), i - j == 1);
                    if (total >= cost[i]) continue;
                    cost[i] = total;
                    back[i] = j;
                }
            }
            var line = new List<WorldPoint>();
            for (int i = count - 1; ; i = back[i])
            {
                line.Add(Spot(i));
                if (i == 0) break;
            }
            line.Reverse();
            return line;
        }

        /// <summary>곧게 가는 데 드는 힘. 막힌 곳이나 땅과 물의 경계를 지나면 갈 수 없다.</summary>
        private double Straight(WorldPoint a, WorldPoint b, bool adjoining)
        {
            double length = a.DistanceTo(b), total = 0;
            int steps = Math.Max(1, (int)Math.Ceiling(length / (Cell / 2)));
            Footing footing = _footing[Index(WorldPoint.Mix(a, b, .5))];
            for (int i = 0; i <= steps; i++)
            {
                int k = Index(WorldPoint.Mix(a, b, (double)i / steps));
                if (!adjoining && _footing[k] != footing) return 1e12;
                total += _effort[k];
            }
            return length * total / (steps + 1);
        }

        /// <summary>곧은 토막으로 이어진 길을 촘촘히 나누고 꺾인 곳을 부드럽게 한다. 양끝은 제자리에 둔다.</summary>
        private static List<WorldPoint> Soften(List<WorldPoint> bends)
        {
            var line = new List<WorldPoint> { bends[0] };
            for (int i = 1; i < bends.Count; i++)
            {
                int parts = Math.Max(1, (int)Math.Round(bends[i - 1].DistanceTo(bends[i]) / Cell));
                for (int k = 1; k <= parts; k++) line.Add(WorldPoint.Mix(bends[i - 1], bends[i], (double)k / parts));
            }
            for (int pass = 0; pass < 8; pass++)
            {
                var next = new List<WorldPoint>(line);
                for (int i = 1; i < line.Count - 1; i++) next[i] = WorldPoint.Mix(line[i], WorldPoint.Mix(line[i - 1], line[i + 1], .5), .5);
                line = next;
            }
            return line;
        }

        /// <summary>다른 도시를 거치는 길이 곧은 길의 몇 배를 넘어야 두 도시를 바로 잇는지</summary>
        private const double Detour = 1.36;
        /// <summary>아무 길도 지나지 않는 길목이 있을 때, 그곳에 길을 내려고 낮춰 보는 배수</summary>
        private const double SmallDetour = 1.08;
        /// <summary>이보다 멀면 이웃으로 치지 않는다 (m).</summary>
        private const double Farthest = 3600;

        /// <summary>
        /// 이웃한 도시를 잇는다. 다른 도시를 거쳐 가도 거의 돌아가지 않으면 그 도시를 거쳐 가므로 잇지 않는다.
        /// 그래도 길목마다 그곳을 지나는 길은 적어도 하나 둔다.
        /// </summary>
        private List<Road> Pave()
        {
            int count = _map.Cities.Count;
            var reaches = new Reach[count];
            Parallel.For(0, count, i => reaches[i] = Spread(_map.Cities[i].At, _map.Cities.Skip(i + 1).Select(c => c.At).ToList(), (int)(Farthest * 10 / Cell), new bool[_map.Posts.Count + count + 1]));
            double Far(int a, int b) => a == b ? 0 : a > b ? Far(b, a) : reaches[a].Cost[b - a - 1] is int cost && cost < int.MaxValue ? cost * Cell / 10 : double.MaxValue;
            double Ratio(int a, int b) => Far(a, b) is double far && far == double.MaxValue ? 0
                : Enumerable.Range(0, count).Where(c => c != a && c != b).Min(c => Far(a, c) + Far(c, b)) / far;
            List<(int A, int B, double Ratio)> pairs = (from a in Enumerable.Range(0, count) from b in Enumerable.Range(a + 1, count - a - 1)
                let ratio = Ratio(a, b) where ratio >= SmallDetour orderby ratio descending select (a, b, ratio)).ToList();
            var roads = new Road[pairs.Count];
            Parallel.For(0, roads.Length, i =>
            {
                WorldCity from = _map.Cities[pairs[i].A], to = _map.Cities[pairs[i].B];
                roads[i] = new Road { From = from, To = to, Route = Trace(from.At, to.At, pairs[i].B - pairs[i].A - 1, reaches[pairs[i].A]) };
            });
            var served = new HashSet<WorldPost>();
            var kept = new List<Road>();
            for (int i = 0; i < roads.Length; i++)
            {
                if (pairs[i].Ratio < Detour && roads[i].Route.Posts.All(served.Contains)) continue;
                kept.Add(roads[i]);
                served.UnionWith(roads[i].Route.Posts);
            }
            return kept;
        }
    }
}
