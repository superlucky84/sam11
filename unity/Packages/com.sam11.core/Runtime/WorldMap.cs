using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Sam11.Core
{
    /// <summary>전국 지도 위의 자리. 동쪽이 +X, 북쪽이 +Z이고 단위는 미터다.</summary>
    public readonly struct WorldPoint
    {
        public readonly double X;
        public readonly double Z;

        public WorldPoint(double x, double z)
        {
            X = x;
            Z = z;
        }

        public double DistanceTo(WorldPoint other) => Math.Sqrt((X - other.X) * (X - other.X) + (Z - other.Z) * (Z - other.Z));

        /// <summary>a에서 b로 가는 길의 t만큼 간 곳</summary>
        public static WorldPoint Mix(WorldPoint a, WorldPoint b, double t) => new WorldPoint(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);

        /// <summary>선분 a-b에서 이 점에 가장 가까운 곳</summary>
        public WorldPoint NearestOn(WorldPoint a, WorldPoint b)
        {
            double dx = b.X - a.X, dz = b.Z - a.Z, length = dx * dx + dz * dz;
            double t = length == 0 ? 0 : Math.Min(1, Math.Max(0, ((X - a.X) * dx + (Z - a.Z) * dz) / length));
            return new WorldPoint(a.X + t * dx, a.Z + t * dz);
        }

        /// <summary>선분 a-b까지의 거리</summary>
        public double DistanceTo(WorldPoint a, WorldPoint b) => DistanceTo(NearestOn(a, b));

        public double DistanceTo(IReadOnlyList<WorldPoint> line)
        {
            double nearest = double.MaxValue;
            for (int i = 1; i < line.Count; i++) nearest = Math.Min(nearest, DistanceTo(line[i - 1], line[i]));
            return nearest;
        }
    }

    public sealed class WorldFaction
    {
        public string Id;
        public string Name;
        /// <summary>깃발에 쓰는 한자 한 글자</summary>
        public string Hanja;
        public string Lord;
        /// <summary>군주가 장수 자료에 있으면 그 번호, 없으면 null</summary>
        public string LordId;
        public string Color;
    }

    /// <summary>빼앗고 지킬 수 있는 곳: 도시와 길목</summary>
    public abstract class WorldPlace
    {
        public string Id;
        public string Name;
        public string Hanja;
        /// <summary>지금의 주인. Campaign만 바꾼다 (DC-54).</summary>
        public string FactionId { get; internal set; }
        public WorldPoint At;
    }

    public sealed class WorldCity : WorldPlace
    {
        /// <summary>이 해에 쓰던 이름이 널리 알려진 이름과 다르면 그 이름과 한자. 같으면 null</summary>
        public string Then;
        /// <summary>성의 모습. 앞부분은 지역 양식이고 뒷부분은 번호나 도시 이름이다 (예: plain_1, river_moling).</summary>
        public string Castle;

        /// <summary>성의 지역 양식 (capital, plain, river, mountain, frontier, south)</summary>
        public string Style => Castle.Split('_')[0];
    }

    /// <summary>길목의 종류 (규칙서 RL-401)</summary>
    public enum PostKind { Pass, Port }

    /// <summary>산줄기를 가르는 고개의 관문이나, 큰 강의 강둑에 있는 항구 (규칙서 RL-806, RL-807). 처음의 주인을 따로 적지 않으면 딸린 도시의 주인 것이다 (RL-401).</summary>
    public sealed class WorldPost : WorldPlace
    {
        public PostKind Kind;
        /// <summary>딸린 도시</summary>
        public WorldCity City;
        /// <summary>관문이면 산줄기를 가르는 골짜기. 항구면 null</summary>
        public IReadOnlyList<WorldPoint> Way;
        /// <summary>관문은 골짜기가 뻗은 방향, 항구는 물 쪽. 북쪽이 0이고 위에서 볼 때 시계 방향이 양수다 (도).</summary>
        public double Turn;

        /// <summary>앞이 보는 방향 (북쪽이 0, 시계 방향). 관문은 딸린 도시의 바깥쪽을, 항구는 물 쪽을 본다.</summary>
        public double Front
        {
            get
            {
                if (Kind == PostKind.Port) return Turn;
                double turn = Turn * Math.PI / 180;
                return Math.Sin(turn) * (At.X - City.At.X) + Math.Cos(turn) * (At.Z - City.At.Z) > 0 ? Turn : Turn + 180;
            }
        }
    }

    /// <summary>강이나 산줄기처럼 선을 따라 이어지는 땅</summary>
    public sealed class WorldBand
    {
        public string Name;
        /// <summary>가장 넓은 곳의 반 너비</summary>
        public double HalfWidth;
        /// <summary>산줄기의 높이. 강이면 0</summary>
        public double Height;
        /// <summary>고개가 아니면 넘지 못하는 산줄기이거나, 배를 타야 건너는 강이면 참</summary>
        public bool Closed;
        public IReadOnlyList<WorldPoint> Points { get; }
        /// <summary>점마다의 반 너비. 강은 곳에 따라 넓이가 다르다.</summary>
        public IReadOnlyList<double> Halves { get; }

        private readonly WorldPoint _min, _max;

        /// <summary>그 자리에서 가장자리까지의 거리. 안쪽이면 음수다.</summary>
        /// <param name="at">가운데 줄기에서 가장 가까운 곳</param>
        /// <param name="half">그곳의 반 너비</param>
        public double Gap(WorldPoint p, out WorldPoint at, out double half)
        {
            double least = double.MaxValue;
            at = Points[0];
            half = Halves[0];
            for (int i = 1; i < Points.Count; i++)
            {
                WorldPoint a = Points[i - 1], b = Points[i], q = p.NearestOn(a, b);
                double length = a.DistanceTo(b), wide = Halves[i - 1] + (Halves[i] - Halves[i - 1]) * (length == 0 ? 0 : a.DistanceTo(q) / length), gap = p.DistanceTo(q) - wide;
                if (gap >= least) continue;
                least = gap;
                at = q;
                half = wide;
            }
            return least;
        }

        public double Gap(WorldPoint p) => Gap(p, out _, out _);

        public WorldBand(IReadOnlyList<WorldPoint> points, IReadOnlyList<double> halves)
        {
            Points = points;
            Halves = halves;
            HalfWidth = halves.Max();
            _min = new WorldPoint(points.Min(p => p.X), points.Min(p => p.Z));
            _max = new WorldPoint(points.Max(p => p.X), points.Max(p => p.Z));
        }

        /// <summary>그 자리에서 reach 안에 이 줄기가 있을 수 있는지. 멀리 있는 줄기를 빨리 거르는 데 쓴다.</summary>
        public bool MayReach(WorldPoint p, double reach) =>
            p.X > _min.X - reach && p.X < _max.X + reach && p.Z > _min.Z - reach && p.Z < _max.Z + reach;

        /// <summary>동서로 그은 그 줄에서 reach 안에 이 줄기가 있을 수 있는지</summary>
        public bool MayReachRow(double z, double reach) => z > _min.Z - reach && z < _max.Z + reach;
    }

    public sealed class WorldLake
    {
        public string Name;
        public double Radius;
        public WorldPoint At;
    }

    /// <summary>전국 지도의 자료 (규칙서 8장, DC-42). 경도와 위도로 적힌 것을 미터로 바꾸어 담는다.</summary>
    public sealed class WorldMap
    {
        public string Name { get; private set; }
        public int Year { get; private set; }
        public WorldPoint Min { get; private set; }
        public WorldPoint Max { get; private set; }
        public IReadOnlyList<WorldFaction> Factions { get; private set; }
        public IReadOnlyList<WorldCity> Cities { get; private set; }
        /// <summary>관문과 항구</summary>
        public IReadOnlyList<WorldPost> Posts { get; private set; }
        /// <summary>뭍의 테두리. 대륙과 섬마다 하나이고 첫 점과 끝 점이 이어진다.</summary>
        public IReadOnlyList<IReadOnlyList<WorldPoint>> Coasts { get; private set; }
        public IReadOnlyList<WorldBand> Rivers { get; private set; }
        public IReadOnlyList<WorldBand> Ridges { get; private set; }
        public IReadOnlyList<WorldLake> Lakes { get; private set; }

        /// <summary>그 도시나 길목</summary>
        public WorldPlace Place(string id) => Cities.Concat<WorldPlace>(Posts).First(p => p.Id == id);

        private double _lon, _lat, _reach, _spread, _stretch, _scale;

        public static WorldMap Read(string text)
        {
            JsonValue json = JsonValue.Parse(text), plan = json["projection"], edge = json["bounds"];
            var map = new WorldMap
            {
                Name = json["name"].AsString,
                Year = json["year"].AsInt,
                _lon = plan["lon"].AsDouble,
                _lat = plan["lat"].AsDouble,
                _reach = plan["reachKm"].AsDouble,
                _spread = plan["spread"].AsDouble,
                _stretch = plan["stretch"].AsDouble,
                _scale = plan["metersPerKm"].AsDouble,
            };
            map.Min = new WorldPoint(map.Project(edge["west"].AsDouble, map._lat).X, map.Project(map._lon, edge["south"].AsDouble).Z);
            map.Max = new WorldPoint(map.Project(edge["east"].AsDouble, map._lat).X, map.Project(map._lon, edge["north"].AsDouble).Z);

            WorldPoint At(JsonValue p)
            {
                List<double> v = p.Items.Select(x => x.AsDouble).ToList();
                return map.Project(v[0], v[1]);
            }
            WorldBand Band(JsonValue b)
            {
                List<WorldPoint> marks = b["points"].Items.Select(At).ToList();
                List<double> wide = b.Find("halfWidths")?.Items.Select(w => w.AsDouble).ToList() ?? marks.Select(_ => b["halfWidth"].AsDouble).ToList();
                if (wide.Count != marks.Count) throw new FormatException($"{b["name"].AsString}: 점은 {marks.Count}개인데 너비는 {wide.Count}개다");
                var spots = new List<double>();
                IReadOnlyList<WorldPoint> line = Curve(marks, false, spots);
                double Wide(double t) => wide[(int)t] + (wide[Math.Min((int)t + 1, wide.Count - 1)] - wide[(int)t]) * (t - (int)t);
                return new WorldBand(line, spots.Select(Wide).ToList()) { Name = b["name"].AsString, Height = b.Find("height")?.AsDouble ?? 0, Closed = b.Find("closed")?.AsBool ?? false };
            }
            map.Factions = json["factions"].Items.Select(f => new WorldFaction
            {
                Id = f["id"].AsString, Name = f["name"].AsString, Hanja = f["hanja"].AsString, Lord = f["lord"].AsString,
                LordId = f["lordId"].IsNull ? null : f["lordId"].AsString, Color = f["color"].AsString,
            }).ToList();
            map.Cities = json["cities"].Items.Select(c => new WorldCity
            {
                Id = c["id"].AsString, Name = c["name"].AsString, Hanja = c["hanja"].AsString, Then = c.Find("then")?.AsString,
                FactionId = c["factionId"].AsString, Castle = c["castle"].AsString, At = At(c["at"]),
            }).ToList();
            map.Coasts = json["coasts"].Items.Select(c => Curve(c.Items.Select(At).ToList(), true)).ToList();
            map.Rivers = json["rivers"].Items.Select(Band).ToList();
            map.Ridges = json["ridges"].Items.Select(Band).ToList();
            map.Lakes = json["lakes"].Items.Select(l => new WorldLake
            {
                Name = l["name"].AsString, Radius = l["radius"].AsDouble, At = At(l["at"]),
            }).ToList();
            foreach (WorldCity city in map.Cities) map.Settle(city);
            WorldPost Post(JsonValue p, PostKind kind)
            {
                WorldCity city = map.Cities.FirstOrDefault(c => c.Id == p["cityId"].AsString) ?? throw new FormatException($"{p["id"].AsString}: 모르는 도시 {p["cityId"].AsString}");
                return new WorldPost
                {
                    Id = p["id"].AsString, Name = p["name"].AsString, Hanja = p["hanja"].AsString, Kind = kind, City = city, FactionId = p.Find("factionId")?.AsString ?? city.FactionId,
                };
            }
            WorldPost Pass(JsonValue p)
            {
                WorldPost pass = Post(p, PostKind.Pass);
                List<WorldPoint> way = p["way"].Items.Select(At).ToList();
                if (way.Count != 3) throw new FormatException($"{pass.Id}: 골짜기는 점 셋이고 가운데가 관문이다");
                pass.At = way[1];
                pass.Turn = Heading(way[0], way[2]);
                pass.Way = Curve(way, false);
                return pass;
            }
            WorldPost Port(JsonValue p)
            {
                WorldPost port = Post(p, PostKind.Port);
                WorldPoint at = At(p["at"]);
                map.Nearest(at, out WorldPoint middle, out double half);
                port.At = Away(middle, at, half + PortRoom);
                port.Turn = Heading(port.At, middle);
                return port;
            }
            map.Posts = json["passes"].Items.Select(Pass).Concat(json["ports"].Items.Select(Port)).ToList();
            map.Check();
            return map;
        }

        /// <summary>강둑에서 성의 가운데까지의 거리. 물가의 성은 나루가 물에 닿게 바짝 붙는다.</summary>
        public static double BankRoom(WorldCity city) => city.Style == "river" ? 67 : 86;

        private Survey _survey;

        /// <summary>칸마다 산과 강을 재어 둔 것. 처음 쓸 때 한 번만 잰다.</summary>
        public Survey Survey => LazyInitializer.EnsureInitialized(ref _survey, ref _measured, ref _measuring, () => new Survey(this));

        private bool _measured;
        private object _measuring;

        /// <summary>강둑에서 항구의 가운데까지의 거리</summary>
        public const double PortRoom = 30;

        /// <summary>a에서 b를 보는 방향. 북쪽이 0이고 위에서 볼 때 시계 방향이 양수다 (도).</summary>
        private static double Heading(WorldPoint a, WorldPoint b) => Math.Atan2(b.X - a.X, b.Z - a.Z) * 180 / Math.PI;

        /// <summary>강에 걸치는 도시를 강둑 밖으로 물리고, 물가의 성은 가까운 강둑으로 당긴다 (DC-43).</summary>
        private void Settle(WorldCity city)
        {
            double room = BankRoom(city);
            WorldBand near = Nearest(city.At, out WorldPoint bank, out double half);
            double gap = near == null ? double.MaxValue : city.At.DistanceTo(bank) - half;
            if (city.Style == "river" && gap > room && gap < room + 100) city.At = Away(bank, city.At, half + room);
            // 두 강이 만나는 곳에서는 한쪽에서 물러서다 다른 쪽에 걸칠 수 있어 되풀이한다.
            for (int i = 0; i < 12; i++)
            {
                near = Nearest(city.At, out bank, out half);
                if (near == null || city.At.DistanceTo(bank) - half >= room - .5) return;
                city.At = Away(bank, city.At, half + room);
            }
        }

        /// <summary>from에서 to 쪽으로 distance만큼 간 곳</summary>
        private static WorldPoint Away(WorldPoint from, WorldPoint to, double distance)
        {
            double k = distance / Math.Max(from.DistanceTo(to), 1e-6);
            return new WorldPoint(from.X + (to.X - from.X) * k, from.Z + (to.Z - from.Z) * k);
        }

        /// <summary>강둑이 가장 가까운 강과, 그 강의 가운데 줄기에서 가장 가까운 곳과 그곳의 반 너비. 멀리에도 강이 없으면 null</summary>
        public WorldBand Nearest(WorldPoint p, out WorldPoint at, out double half)
        {
            WorldBand found = null;
            double least = double.MaxValue;
            at = p;
            half = 0;
            foreach (WorldBand river in Rivers)
            {
                if (!river.MayReach(p, 400)) continue;
                double gap = river.Gap(p, out WorldPoint q, out double wide);
                if (gap >= least) continue;
                least = gap;
                found = river;
                at = q;
                half = wide;
            }
            return found;
        }

        /// <summary>그 자리에서 가장 가까운 강, 호수, 바다의 가장자리까지의 거리와 그 자리. 물속이면 음수</summary>
        public double ToWater(WorldPoint p, out WorldPoint edge)
        {
            WorldBand river = Nearest(p, out WorldPoint middle, out double half);
            double least = river == null ? double.MaxValue : p.DistanceTo(middle) - half;
            edge = river == null ? p : Away(middle, p, half);
            foreach (WorldLake lake in Lakes)
            {
                double gap = p.DistanceTo(lake.At) - lake.Radius;
                if (gap >= least) continue;
                least = gap;
                edge = Away(lake.At, p, lake.Radius);
            }
            foreach (IReadOnlyList<WorldPoint> coast in Coasts)
                for (int i = 0, j = coast.Count - 1; i < coast.Count; j = i++)
                {
                    WorldPoint q = p.NearestOn(coast[j], coast[i]);
                    if (p.DistanceTo(q) >= least) continue;
                    least = p.DistanceTo(q);
                    edge = q;
                }
            return IsLand(p) ? least : -Math.Abs(least);
        }

        /// <summary>그 도시의 성 옆에 강이 흐르는지와, 강의 가운데 줄기에서 가장 가까운 곳</summary>
        public bool ByRiver(WorldCity city, out WorldPoint middle)
        {
            WorldBand river = Nearest(city.At, out middle, out double half);
            return river != null && city.At.DistanceTo(middle) - half < 170;
        }

        /// <summary>
        /// 성의 정문이 남쪽에서 벗어나는 각도(도). 위에서 볼 때 시계 방향이 양수다.
        /// 물가의 성은 정문이 강을 보고, 다른 성은 가장 가까운 면을 강둑에 맞춘다.
        /// </summary>
        public double Facing(WorldCity city)
        {
            if (!ByRiver(city, out WorldPoint middle)) return 0;
            double turn = Math.Atan2(city.At.X - middle.X, city.At.Z - middle.Z) * 180 / Math.PI;
            return city.Style == "river" ? turn : turn - Math.Floor(turn / 90 + .5) * 90;
        }

        private void Check()
        {
            var errors = new List<string>();
            void Unique(string kind, IEnumerable<string> ids) =>
                errors.AddRange(ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => $"{kind} {g.Key}이(가) 두 번 나온다"));
            Unique("세력", Factions.Select(f => f.Id));
            Unique("도시", Cities.Select(c => c.Id));
            Unique("색", Factions.Select(f => f.Color));
            errors.AddRange(Cities.Where(c => Factions.All(f => f.Id != c.FactionId)).Select(c => $"도시 {c.Id}: 모르는 세력 {c.FactionId}"));
            errors.AddRange(Factions.Where(f => Cities.All(c => c.FactionId != f.Id)).Select(f => $"세력 {f.Id}: 도시가 없다"));
            errors.AddRange(Cities.Where(c => !IsLand(c.At)).Select(c => $"도시 {c.Id}: 바다에 있다"));
            errors.AddRange(from city in Cities from river in Rivers where river.Gap(city.At) < 0 select $"도시 {city.Id}: {river.Name}에 잠긴다");
            Unique("길목", Posts.Select(p => p.Id));
            errors.AddRange(Posts.Where(p => Factions.All(f => f.Id != p.FactionId)).Select(p => $"{p.Id}: 모르는 세력 {p.FactionId}"));
            errors.AddRange(Posts.Where(p => !IsLand(p.At)).Select(p => $"{p.Id}: 바다에 있다"));
            errors.AddRange(from post in Posts from river in Rivers where river.Gap(post.At) < 0 select $"{post.Id}: {river.Name}에 잠긴다");
            errors.AddRange(Posts.Where(p => p.Kind == PostKind.Port && (!(Nearest(p.At, out _, out _) is WorldBand river) || !river.Closed)).Select(p => $"항구 {p.Id}: 큰 강에 있지 않다"));
            errors.AddRange(Posts.Where(p => p.Kind == PostKind.Pass && !Ridges.Any(r => r.Closed && p.At.DistanceTo(r.Points) < r.HalfWidth * Passage.Core)).Select(p => $"관문 {p.Id}: 높은 산줄기에 있지 않다"));
            if (errors.Count > 0) throw new FormatException("전국 지도 오류:\n" + string.Join("\n", errors));
        }

        /// <summary>
        /// 경도와 위도를 미터로 바꾼다. 가운데(중원)는 조금 넓게 펴고 멀어질수록 좁힌다.
        /// 가로와 세로를 따로 좁혀서 지도가 둥글게 휘지 않는다 (규칙서 RL-804).
        /// </summary>
        public WorldPoint Project(double lon, double lat)
        {
            double x = (lon - _lon) * 111.32 * Math.Cos(_lat * Math.PI / 180), z = (lat - _lat) * 110.95;
            double Squeeze(double km) => km * (_spread + 1) / (_spread * Math.Abs(km) / _reach + 1) * _scale;
            return new WorldPoint(Squeeze(x) * _stretch, Squeeze(z));
        }

        /// <summary>점을 모두 지나는 부드러운 선으로 잇는다. 강과 해안이 자로 그은 듯 꺾이지 않게 한다.</summary>
        /// <param name="spots">선의 점마다 몇 번째 점과 그다음 점 사이의 어디인지 적어 준다. 필요 없으면 null</param>
        private static IReadOnlyList<WorldPoint> Curve(List<WorldPoint> points, bool closed, List<double> spots = null)
        {
            int count = points.Count;
            WorldPoint Point(int i)
            {
                if (closed) return points[(i + count) % count];
                if (i < 0) return new WorldPoint(2 * points[0].X - points[1].X, 2 * points[0].Z - points[1].Z);
                if (i >= count) return new WorldPoint(2 * points[count - 1].X - points[count - 2].X, 2 * points[count - 1].Z - points[count - 2].Z);
                return points[i];
            }
            var line = new List<WorldPoint>();
            for (int i = 0; i < (closed ? count : count - 1); i++)
            {
                WorldPoint p0 = Point(i - 1), p1 = Point(i), p2 = Point(i + 1), p3 = Point(i + 2);
                double t1 = Math.Sqrt(p0.DistanceTo(p1)), t2 = t1 + Math.Sqrt(p1.DistanceTo(p2)), t3 = t2 + Math.Sqrt(p2.DistanceTo(p3));
                int steps = Math.Max(1, (int)(p1.DistanceTo(p2) / 70));
                for (int k = 0; k < steps; k++)
                {
                    double t = t1 + (t2 - t1) * k / steps;
                    WorldPoint Mix(WorldPoint a, WorldPoint b, double from, double to) =>
                        new WorldPoint(((to - t) * a.X + (t - from) * b.X) / (to - from), ((to - t) * a.Z + (t - from) * b.Z) / (to - from));
                    WorldPoint a1 = Mix(p0, p1, 0, t1), a2 = Mix(p1, p2, t1, t2), a3 = Mix(p2, p3, t2, t3);
                    line.Add(Mix(Mix(a1, a2, 0, t2), Mix(a2, a3, t1, t3), t1, t2));
                    spots?.Add(i + (double)k / steps);
                }
            }
            if (closed) return line;
            line.Add(points[count - 1]);
            spots?.Add(count - 1);
            return line;
        }

        /// <summary>동서로 그은 줄이 바닷가와 만나는 X를 서쪽부터 적은 것. 한 줄을 여러 번 물을 때 쓴다.</summary>
        public double[] Crossings(double z)
        {
            var found = new List<double>();
            foreach (IReadOnlyList<WorldPoint> coast in Coasts)
                for (int i = 0, j = coast.Count - 1; i < coast.Count; j = i++)
                    if (coast[i].Z > z != coast[j].Z > z) found.Add((coast[j].X - coast[i].X) * (z - coast[i].Z) / (coast[j].Z - coast[i].Z) + coast[i].X);
            found.Sort();
            return found.ToArray();
        }

        /// <param name="crossings">그 자리의 Z로 구한 <see cref="Crossings"/></param>
        public static bool IsLand(double[] crossings, double x)
        {
            int west = Array.BinarySearch(crossings, x);
            return (west < 0 ? ~west : west) % 2 == 1;
        }

        public bool IsLand(WorldPoint p) => IsLand(Crossings(p.Z), p.X);

        /// <summary>그 자리가 얼마나 산속인지. 들판이면 0, 산줄기 한가운데면 1</summary>
        public double Relief(WorldPoint p)
        {
            double most = 0;
            foreach (WorldBand ridge in Ridges)
                if (ridge.MayReach(p, ridge.HalfWidth * 1.3)) most = Math.Max(most, 1 - p.DistanceTo(ridge.Points) / (ridge.HalfWidth * 1.3));
            return most;
        }
    }
}
