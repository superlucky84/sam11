using System;
using System.Collections.Generic;
using System.Linq;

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

    public sealed class WorldCity
    {
        public string Id;
        public string Name;
        public string Hanja;
        public string FactionId;
        /// <summary>성의 모습. 앞부분은 지역 양식이고 뒷부분은 번호나 도시 이름이다 (예: plain_1, river_moling).</summary>
        public string Castle;
        public WorldPoint At;

        /// <summary>성의 지역 양식 (capital, plain, river, mountain, frontier, south)</summary>
        public string Style => Castle.Split('_')[0];
    }

    /// <summary>강이나 산줄기처럼 선을 따라 이어지는 땅</summary>
    public sealed class WorldBand
    {
        public string Name;
        public double HalfWidth;
        /// <summary>산줄기의 높이. 강이면 0</summary>
        public double Height;
        public IReadOnlyList<WorldPoint> Points { get; }

        private readonly WorldPoint _min, _max;

        public WorldBand(IReadOnlyList<WorldPoint> points)
        {
            Points = points;
            _min = new WorldPoint(points.Min(p => p.X), points.Min(p => p.Z));
            _max = new WorldPoint(points.Max(p => p.X), points.Max(p => p.Z));
        }

        /// <summary>그 자리에서 reach 안에 이 줄기가 있을 수 있는지. 멀리 있는 줄기를 빨리 거르는 데 쓴다.</summary>
        public bool MayReach(WorldPoint p, double reach) =>
            p.X > _min.X - reach && p.X < _max.X + reach && p.Z > _min.Z - reach && p.Z < _max.Z + reach;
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
        /// <summary>뭍의 테두리. 대륙과 섬마다 하나이고 첫 점과 끝 점이 이어진다.</summary>
        public IReadOnlyList<IReadOnlyList<WorldPoint>> Coasts { get; private set; }
        public IReadOnlyList<WorldBand> Rivers { get; private set; }
        public IReadOnlyList<WorldBand> Ridges { get; private set; }
        public IReadOnlyList<WorldLake> Lakes { get; private set; }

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
            IReadOnlyList<WorldPoint> Line(JsonValue points) => Curve(points.Items.Select(At).ToList(), false);
            WorldBand Band(JsonValue b) => new WorldBand(Line(b["points"]))
            {
                Name = b["name"].AsString, HalfWidth = b["halfWidth"].AsDouble, Height = b.Find("height")?.AsDouble ?? 0,
            };
            map.Factions = json["factions"].Items.Select(f => new WorldFaction
            {
                Id = f["id"].AsString, Name = f["name"].AsString, Hanja = f["hanja"].AsString, Lord = f["lord"].AsString,
                LordId = f["lordId"].IsNull ? null : f["lordId"].AsString, Color = f["color"].AsString,
            }).ToList();
            map.Cities = json["cities"].Items.Select(c => new WorldCity
            {
                Id = c["id"].AsString, Name = c["name"].AsString, Hanja = c["hanja"].AsString, FactionId = c["factionId"].AsString, Castle = c["castle"].AsString, At = At(c["at"]),
            }).ToList();
            map.Coasts = json["coasts"].Items.Select(c => Curve(c.Items.Select(At).ToList(), true)).ToList();
            map.Rivers = json["rivers"].Items.Select(Band).ToList();
            map.Ridges = json["ridges"].Items.Select(Band).ToList();
            map.Lakes = json["lakes"].Items.Select(l => new WorldLake
            {
                Name = l["name"].AsString, Radius = l["radius"].AsDouble, At = At(l["at"]),
            }).ToList();
            foreach (WorldCity city in map.Cities) map.Settle(city);
            map.Check();
            return map;
        }

        /// <summary>강둑에서 성의 가운데까지의 거리. 물가의 성은 나루가 물에 닿게 바짝 붙는다.</summary>
        public static double BankRoom(WorldCity city) => city.Style == "river" ? 67 : 86;

        /// <summary>강에 걸치는 도시를 강둑 밖으로 물리고, 물가의 성은 가까운 강둑으로 당긴다 (DC-43).</summary>
        private void Settle(WorldCity city)
        {
            double room = BankRoom(city);
            WorldBand near = Nearest(city.At, out WorldPoint bank);
            double gap = near == null ? double.MaxValue : city.At.DistanceTo(bank) - near.HalfWidth;
            if (city.Style == "river" && gap > room && gap < room + 100) city.At = Away(bank, city.At, near.HalfWidth + room);
            // 두 강이 만나는 곳에서는 한쪽에서 물러서다 다른 쪽에 걸칠 수 있어 되풀이한다.
            for (int i = 0; i < 12; i++)
            {
                near = Nearest(city.At, out bank);
                if (near == null || city.At.DistanceTo(bank) - near.HalfWidth >= room - .5) return;
                city.At = Away(bank, city.At, near.HalfWidth + room);
            }
        }

        /// <summary>from에서 to 쪽으로 distance만큼 간 곳</summary>
        private static WorldPoint Away(WorldPoint from, WorldPoint to, double distance)
        {
            double k = distance / Math.Max(from.DistanceTo(to), 1e-6);
            return new WorldPoint(from.X + (to.X - from.X) * k, from.Z + (to.Z - from.Z) * k);
        }

        /// <summary>강둑이 가장 가까운 강과, 그 강의 가운데 줄기에서 가장 가까운 곳. 멀리에도 강이 없으면 null</summary>
        public WorldBand Nearest(WorldPoint p, out WorldPoint at)
        {
            WorldBand found = null;
            double least = double.MaxValue;
            at = p;
            foreach (WorldBand river in Rivers)
            {
                if (!river.MayReach(p, 400)) continue;
                for (int i = 1; i < river.Points.Count; i++)
                {
                    WorldPoint q = p.NearestOn(river.Points[i - 1], river.Points[i]);
                    double gap = p.DistanceTo(q) - river.HalfWidth;
                    if (gap >= least) continue;
                    least = gap;
                    found = river;
                    at = q;
                }
            }
            return found;
        }

        /// <summary>그 자리에서 가장 가까운 강, 호수, 바다의 가장자리까지의 거리와 그 자리. 물속이면 음수</summary>
        public double ToWater(WorldPoint p, out WorldPoint edge)
        {
            WorldBand river = Nearest(p, out WorldPoint middle);
            double least = river == null ? double.MaxValue : p.DistanceTo(middle) - river.HalfWidth;
            edge = river == null ? p : Away(middle, p, river.HalfWidth);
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
            WorldBand river = Nearest(city.At, out middle);
            return river != null && city.At.DistanceTo(middle) - river.HalfWidth < 170;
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
            errors.AddRange(from city in Cities from river in Rivers where city.At.DistanceTo(river.Points) < river.HalfWidth
                select $"도시 {city.Id}: {river.Name}에 잠긴다");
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
        private static IReadOnlyList<WorldPoint> Curve(List<WorldPoint> points, bool closed)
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
                }
            }
            if (!closed) line.Add(points[count - 1]);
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
