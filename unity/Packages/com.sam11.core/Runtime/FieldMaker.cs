using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>
    /// 전국 지도에서 거점 둘레의 땅을 떼어 전장을 만든다 (규칙서 RL-448, DC-55). 같은 곳에 같은 쪽으로 쳐들어오면 늘 같은 전장이다.
    /// </summary>
    public static class FieldMaker
    {
        /// <summary>전장 한 칸의 크기 (가운데에서 모서리까지 m). 전국 지도와 같은 자로 잰다.</summary>
        public const double CellSize = 9;
        private const int Width = 24, Height = 18;
        /// <summary>전장의 바깥으로 함께 읽는 칸 수. 화면이 가장자리의 땅을 이어 그리는 데 쓴다.</summary>
        private const int Margin = 12;
        /// <summary>전장의 거점 가운데에서 강둑까지의 거리. 배가 성벽에 닿고 항구가 물에 붙는 만큼이다.</summary>
        private const double WallToBank = 23, PortToBank = 10;
        /// <summary>작은 강에서 여울이 되풀이되는 거리와 여울의 반 너비</summary>
        private const double FordEvery = 120, FordHalf = 13;
        /// <summary>강둑을 따라 잰, 모래톱이 시작하고 끝나는 거리. 한쪽은 넓고 한쪽은 좁다.</summary>
        private const double ShoreFrom = 46, WideShore = 104, NarrowShore = 76;

        /// <param name="toward">거점에서 본, 적이 오는 쪽 (동쪽, 남쪽). 그쪽을 넓게 잡는다.</param>
        /// <param name="factions">싸우는 두 세력. 먼저 움직이는 쪽이 앞이다.</param>
        internal static Scenario Make(WorldMap map, Passage ways, WorldPlace goal, (double East, double South) toward, IReadOnlyList<Faction> factions, GameDate date) =>
            new Draft(map, ways, goal, toward).Finish(factions, date);

        /// <summary>그리는 중인 전장</summary>
        private sealed class Draft
        {
            private readonly WorldMap _map;
            private readonly WorldPlace _goal;
            private readonly WorldPost _post;
            /// <summary>적이 오는 쪽 (동쪽, 남쪽). 길이 1</summary>
            private readonly (double East, double South) _toward;
            /// <summary>거점에서 본 물 쪽. 배가 닿는 곳이 아니면 null</summary>
            private readonly (double East, double South)? _water;
            /// <summary>관문이 보는 쪽. 관문이 아니면 null</summary>
            private (double East, double South)? _facing;
            private readonly WorldPoint _home;
            private readonly HexCoord _center;
            private readonly List<HexCoord> _footprint;
            private readonly HexMap _around = new HexMap(Width + 2 * Margin, Height + 2 * Margin);
            /// <summary>작은 강의 칸과, 그 강의 줄기를 따라 잰 자리</summary>
            private readonly Dictionary<HexCoord, (WorldBand River, double Along)> _brook = new Dictionary<HexCoord, (WorldBand, double)>();

            public Draft(WorldMap map, Passage ways, WorldPlace goal, (double East, double South) toward)
            {
                _map = map;
                _goal = goal;
                _post = goal as WorldPost;
                _toward = Unit(toward);
                _home = goal.At;
                WorldBand river = null;
                WorldPoint middle = default;
                double half = 0;
                if (_post?.Kind == PostKind.Port || goal is WorldCity city && Passage.IsHarbor(map, city)) river = map.Nearest(goal.At, out middle, out half);
                if (river != null)
                {
                    // 전국 지도의 거점은 크게 그리느라 물가에서 물러나 있다. 전장에서는 물이 거점에 닿게 당긴다.
                    double far = goal.At.DistanceTo(middle), step = far - half - (_post != null ? PortToBank : WallToBank);
                    _water = Unit((middle.X - goal.At.X, goal.At.Z - middle.Z));
                    _home = new WorldPoint(goal.At.X + _water.Value.East * step, goal.At.Z - _water.Value.South * step);
                }
                _center = Hex.FromOffset(Width / 2 - (int)Math.Round(4 * _toward.East), Height / 2 - (int)Math.Round(2.5 * _toward.South));
                _footprint = _post == null ? Hex.Spiral(_center, 1) : _post.Kind == PostKind.Port ? Harbor() : Wall();
                Read();
                Pave(ways);
                Wade();
                if (_facing.HasValue) Flank();
                if (_water.HasValue) Beach();
                foreach (HexCoord c in _footprint) _around.Set(c, _post == null ? Terrain.City : _post.Kind == PostKind.Port ? Terrain.Port : Terrain.Gate);
            }

            private static (double East, double South) Unit((double East, double South) v)
            {
                double length = Math.Sqrt(v.East * v.East + v.South * v.South);
                return length < 1e-9 ? (0, 1) : (v.East / length, v.South / length);
            }

            private static double Dot((double East, double South) a, (double East, double South) b) => a.East * b.East + a.South * b.South;

            /// <summary>거점의 가운데에서 그 칸까지 (동쪽, 남쪽 m)</summary>
            private (double East, double South) Off(HexCoord c) => Hex.ToPlane(c - _center, CellSize);

            private WorldPoint Spot(HexCoord c)
            {
                (double east, double south) = Off(c);
                return new WorldPoint(_home.X + east, _home.Z - south);
            }

            private HexCoord CellAt(WorldPoint p) => _center + Hex.FromPlane(p.X - _home.X, _home.Z - p.Z, CellSize);

            private static (double East, double South) Heading(double degrees) => (Math.Sin(degrees * Math.PI / 180), -Math.Cos(degrees * Math.PI / 180));

            // ── 거점이 차지하는 칸 ─────────────────────────────

            /// <summary>
            /// 그쪽을 막고 서는 세 칸. 칸의 결을 따라 곧은 줄이거나, 한 칸 걸러 어긋난 줄이다. 가운데 칸이 맨 앞이다.
            /// </summary>
            /// <param name="front">막는 쪽. 가장 가까운 30도로 맞춰 돌려준다.</param>
            private List<HexCoord> Line((double East, double South) front, out (double East, double South) snapped)
            {
                HexCoord Step(int d) => Hex.Directions[(d + 12) % 6];
                var lines = new List<((double, double) Front, HexCoord A, HexCoord B)>();
                for (int d = 0; d < 6; d++)
                {
                    (double x, double y) = Hex.ToPlane(Step(d), 1);
                    lines.Add((Unit((x, y)), Step(d - 2), Step(d + 2)));
                    lines.Add((Unit((-y, x)), Step(d), Step(d + 3)));
                }
                ((double, double) best, HexCoord a, HexCoord b) = lines.OrderByDescending(l => Dot(l.Front, front)).First();
                snapped = best;
                return new List<HexCoord> { _center, _center + a, _center + b };
            }

            private List<HexCoord> Wall()
            {
                List<HexCoord> cells = Line(Heading(_post.Front), out (double East, double South) front);
                _facing = front;
                return cells;
            }

            /// <summary>강둑을 따라 세 칸과 그 뒤의 두 칸</summary>
            private List<HexCoord> Harbor()
            {
                List<HexCoord> cells = Line(_water.Value, out (double East, double South) front);
                cells.AddRange(Hex.Directions.Select(d => _center + d).Where(c => !cells.Contains(c)).OrderBy(c => Math.Round(Dot(Off(c), front), 3)).ThenBy(c => c.Q).Take(2).ToList());
                return cells;
            }

            // ── 땅 읽기 ─────────────────────────────

            private void Read()
            {
                bool inland = _post?.Kind == PostKind.Pass;
                for (int row = -Margin; row < Height + Margin; row++)
                {
                    double[] crossings = _map.Crossings(Spot(Hex.FromOffset(0, row)).Z);
                    for (int col = -Margin; col < Width + Margin; col++)
                    {
                        HexCoord c = Hex.FromOffset(col, row);
                        WorldPoint p = Spot(c);
                        Terrain terrain = WorldMap.IsLand(crossings, p.X) ? Look(c, p) : Terrain.River;
                        // 성 둘레에는 부대가 설 마당이 있다.
                        int near = _footprint.Min(f => Hex.Distance(f, c));
                        if (!inland && near <= 2 && terrain != Terrain.River) terrain = Terrain.Plain;
                        if (near == 0 || near == 1 && _water.HasValue && Dot(Off(c), _water.Value) > CellSize) terrain = near == 0 ? Terrain.Plain : Terrain.River;
                        _around.Set(c, terrain);
                    }
                }
            }

            /// <summary>관문의 양옆을 산으로 막는다. 길을 낸 뒤에 해야 길이 성벽을 돌아가지 않는다.</summary>
            private void Flank()
            {
                (double East, double South) along = (-_facing.Value.South, _facing.Value.East);
                foreach (HexCoord c in Hex.Spiral(_center, 4).Where(c => !_footprint.Contains(c)))
                    if (Math.Abs(Dot(Off(c), _facing.Value)) < CellSize * 1.3 && Math.Abs(Dot(Off(c), along)) > CellSize * 1.8) _around.Set(c, Terrain.Mountain);
            }

            private Terrain Look(HexCoord c, WorldPoint p)
            {
                if (_map.Lakes.Any(l => l.At.DistanceTo(p) < l.Radius)) return Terrain.River;
                foreach (WorldBand river in _map.Rivers.Where(r => r.MayReach(p, r.HalfWidth + 1)).OrderByDescending(r => r.Closed))
                {
                    if (river.Gap(p, out WorldPoint at, out _) > 0) continue;
                    if (river.Closed) return Terrain.River;
                    _brook[c] = (river, Along(river, at));
                }
                // 관문의 골짜기는 관문 앞뒤로 갈수록 넓어진다.
                foreach (WorldPost pass in _map.Posts.Where(x => x.Kind == PostKind.Pass && x.At.DistanceTo(p) < 500))
                    if (p.DistanceTo(pass.Way) < Passage.WayHalf - 3 + Math.Min(30, Math.Max(0, pass.At.DistanceTo(p) - 42) * .4)) return Wooded(p, .74);
                double rise = 0;
                foreach (WorldBand ridge in _map.Ridges.Where(r => r.MayReach(p, r.HalfWidth * 1.3)))
                {
                    double far = p.DistanceTo(ridge.Points) / ridge.HalfWidth;
                    if (ridge.Closed && far < Passage.Core) return Terrain.Mountain;
                    rise = Math.Max(rise, 1 - far / 1.3);
                }
                double rough = rise + .30 * (Noise(p, 70, 3) - .5);
                return rough > .52 ? Terrain.Mountain : Wooded(p, rough > .26 ? .42 : p.Z < -700 ? .62 : .70);
            }

            /// <param name="most">이보다 우거진 곳은 숲이다.</param>
            private static Terrain Wooded(WorldPoint p, double most) => .65 * Noise(p, 62, 1) + .35 * Noise(p, 27, 2) > most ? Terrain.Forest : Terrain.Plain;

            /// <summary>자리마다 늘 같은 0~1의 부드러운 잡음</summary>
            private static double Noise(WorldPoint p, double size, uint salt)
            {
                double x = p.X / size, z = p.Z / size;
                int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
                double Smooth(double t) => t * t * (3 - 2 * t);
                double Mix(double a, double b, double t) => a + (b - a) * t;
                double At(int a, int b)
                {
                    uint h = unchecked((uint)a * 374761393u + (uint)b * 668265263u + salt * 2246822519u);
                    h = unchecked((h ^ (h >> 13)) * 1274126177u);
                    return ((h ^ (h >> 16)) & 0xffffff) / (double)0xffffff;
                }
                double u = Smooth(x - i), v = Smooth(z - j);
                return Mix(Mix(At(i, j), At(i + 1, j), u), Mix(At(i, j + 1), At(i + 1, j + 1), u), v);
            }

            /// <summary>강의 첫 점에서 그 자리까지 줄기를 따라 잰 거리</summary>
            private static double Along(WorldBand river, WorldPoint at)
            {
                double total = 0, best = 0, least = double.MaxValue;
                for (int i = 1; i < river.Points.Count; i++)
                {
                    WorldPoint a = river.Points[i - 1], b = river.Points[i], near = at.NearestOn(a, b);
                    if (at.DistanceTo(near) < least) (least, best) = (at.DistanceTo(near), total + a.DistanceTo(near));
                    total += a.DistanceTo(b);
                }
                return best;
            }

            // ── 길, 여울, 모래톱 ─────────────────────────────

            /// <summary>지도의 길을 칸에 낸다. 산을 깎고, 작은 강과 만나는 곳은 여울이 된다.</summary>
            private void Pave(Passage ways)
            {
                foreach (Road road in ways.Roads) Lay(road.Route.Line);
                // 물가로 당긴 거점은 길의 끝에서 떨어져 있으므로 잇는다.
                if (_home.DistanceTo(_goal.At) > 1) Lay(new[] { _goal.At, _home });
            }

            private void Lay(IReadOnlyList<WorldPoint> line)
            {
                const double Step = 3;
                var cells = new List<HexCoord>();
                double reach = (Width + 2 * Margin) * CellSize * 1.8;
                for (int i = 1; i < line.Count; i++)
                {
                    WorldPoint a = line[i - 1], b = line[i];
                    if (_home.DistanceTo(a) > reach && _home.DistanceTo(b) > reach) continue;
                    int steps = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / Step));
                    for (int k = 0; k <= steps; k++)
                    {
                        HexCoord c = CellAt(WorldPoint.Mix(a, b, (double)k / steps));
                        if (cells.Count > 0 && cells[cells.Count - 1] == c) continue;
                        // 모서리만 스친 칸은 뺀다.
                        if (cells.Count > 1 && Hex.Distance(cells[cells.Count - 2], c) == 1) cells.RemoveAt(cells.Count - 1);
                        cells.Add(c);
                    }
                }
                foreach (HexCoord c in cells.Where(_around.Contains))
                    if (_brook.TryGetValue(c, out (WorldBand River, double Along) brook))
                        foreach (HexCoord near in _brook.Where(b => b.Value.River == brook.River && Math.Abs(b.Value.Along - brook.Along) < FordHalf).Select(b => b.Key).ToList()) _around.Set(near, Terrain.Ford);
                    else if (_around[c] != Terrain.River) _around.Set(c, Terrain.Road);
            }

            /// <summary>작은 강은 군데군데의 여울에서만 건넌다.</summary>
            private void Wade()
            {
                foreach (KeyValuePair<HexCoord, (WorldBand River, double Along)> brook in _brook)
                {
                    if (_around[brook.Key] == Terrain.Ford || _footprint.Contains(brook.Key)) continue;
                    double off = brook.Value.Along % FordEvery;
                    _around.Set(brook.Key, Math.Min(off, FordEvery - off) < FordHalf ? Terrain.Ford : Terrain.River);
                }
            }

            /// <summary>배가 닿는 거점에는 양옆에 모래톱이 있다 (규칙서 RL-411).</summary>
            private void Beach()
            {
                (double East, double South) along = (-_water.Value.South, _water.Value.East);
                bool flip = Noise(_goal.At, 11, 7) > .5;
                foreach (HexCoord c in _around.Coords.Where(c => !_footprint.Contains(c) && !_brook.ContainsKey(c)).ToList())
                {
                    if (_around[c] == Terrain.River || _around[c] == Terrain.Mountain) continue;
                    double side = Dot(Off(c), along) * (flip ? -1 : 1);
                    if (Math.Abs(side) < ShoreFrom || side > WideShore || side < -NarrowShore || Math.Abs(Dot(Off(c), _water.Value)) > WideShore) continue;
                    if (Hex.Directions.Any(d => _around.TryGet(c + d, out Terrain t) && t == Terrain.River && !_brook.ContainsKey(c + d))) _around.Set(c, Terrain.Shore);
                }
            }

            // ── 마무리 ─────────────────────────────

            public Scenario Finish(IReadOnlyList<Faction> factions, GameDate date)
            {
                var field = new HexMap(Width, Height);
                for (int row = 0; row < Height; row++)
                for (int col = 0; col < Width; col++) field.Set(Hex.FromOffset(col, row), _around[Hex.FromOffset(col, row)]);
                HexCoord focus = _center + Hex.FromPlane(_toward.East * CellSize * 6, _toward.South * CellSize * 4, CellSize);
                var city = _post != null ? null : new City { Plots = new HexCoord[0], Weapons = new Dictionary<Branch, int>() };
                var gate = _post == null ? null : new Gate { IsPort = _post.Kind == PostKind.Port, Facing = _facing };
                Stronghold place = (Stronghold)city ?? gate;
                (place.Id, place.Name, place.Hanja, place.Coord, place.Footprint, place.FactionId) = (_goal.Id, _goal.Name, _goal.Hanja, _center, _footprint, _goal.FactionId);
                return new Scenario
                {
                    Id = _goal.Id, Name = _goal.Name + " 공방", Description = "", Year = date.Year, Month = date.Month, Decade = date.Decade,
                    Map = field, Around = _around, Home = _home, Focus = focus, Factions = factions,
                    Cities = city == null ? new City[0] : new[] { city }, Gates = gate == null ? new Gate[0] : new[] { gate },
                    Officers = new Officer[0], Units = new UnitSetup[0], Narrows = new Narrow[0], Trails = new Trail[0], Folds = new IReadOnlyList<HexCoord>[0],
                };
            }
        }
    }
}
