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

        /// <summary>선분 a-b에서 이 점에 가장 가까운 곳까지의 거리</summary>
        public double DistanceTo(WorldPoint a, WorldPoint b)
        {
            double dx = b.X - a.X, dz = b.Z - a.Z, length = dx * dx + dz * dz;
            double t = length == 0 ? 0 : Math.Min(1, Math.Max(0, ((X - a.X) * dx + (Z - a.Z) * dz) / length));
            return DistanceTo(new WorldPoint(a.X + t * dx, a.Z + t * dz));
        }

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
        public WorldPoint At;
    }

    /// <summary>강이나 산줄기처럼 선을 따라 이어지는 땅</summary>
    public sealed class WorldBand
    {
        public string Name;
        public double HalfWidth;
        /// <summary>산줄기의 높이. 강이면 0</summary>
        public double Height;
        public IReadOnlyList<WorldPoint> Points;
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

        private double _lon, _lat, _reach, _spread, _scale;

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
                _scale = plan["metersPerKm"].AsDouble,
            };
            map.Min = new WorldPoint(map.Project(edge["west"].AsDouble, map._lat).X, map.Project(map._lon, edge["south"].AsDouble).Z);
            map.Max = new WorldPoint(map.Project(edge["east"].AsDouble, map._lat).X, map.Project(map._lon, edge["north"].AsDouble).Z);

            WorldPoint At(JsonValue p)
            {
                List<double> v = p.Items.Select(x => x.AsDouble).ToList();
                return map.Project(v[0], v[1]);
            }
            IReadOnlyList<WorldPoint> Line(JsonValue points) => points.Items.Select(At).ToList();
            WorldBand Band(JsonValue b) => new WorldBand
            {
                Name = b["name"].AsString, HalfWidth = b["halfWidth"].AsDouble, Height = b.Find("height")?.AsDouble ?? 0, Points = Line(b["points"]),
            };
            map.Factions = json["factions"].Items.Select(f => new WorldFaction
            {
                Id = f["id"].AsString, Name = f["name"].AsString, Hanja = f["hanja"].AsString, Lord = f["lord"].AsString,
                LordId = f["lordId"].IsNull ? null : f["lordId"].AsString, Color = f["color"].AsString,
            }).ToList();
            map.Cities = json["cities"].Items.Select(c => new WorldCity
            {
                Id = c["id"].AsString, Name = c["name"].AsString, Hanja = c["hanja"].AsString, FactionId = c["factionId"].AsString, At = At(c["at"]),
            }).ToList();
            map.Coasts = json["coasts"].Items.Select(Line).ToList();
            map.Rivers = json["rivers"].Items.Select(Band).ToList();
            map.Ridges = json["ridges"].Items.Select(Band).ToList();
            map.Lakes = json["lakes"].Items.Select(l => new WorldLake
            {
                Name = l["name"].AsString, Radius = l["radius"].AsDouble, At = At(l["at"]),
            }).ToList();
            map.Check();
            return map;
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
        /// 경도와 위도를 미터로 바꾼다. 가운데(중원)는 넓게 펴고 멀어질수록 좁힌다 (규칙서 RL-804).
        /// </summary>
        public WorldPoint Project(double lon, double lat)
        {
            double x = (lon - _lon) * 111.32 * Math.Cos(_lat * Math.PI / 180), z = (lat - _lat) * 110.95;
            double k = (_spread + 1) / (_spread * Math.Sqrt(x * x + z * z) / _reach + 1) * _scale;
            return new WorldPoint(x * k, z * k);
        }

        public bool IsLand(WorldPoint p)
        {
            bool inside = false;
            foreach (IReadOnlyList<WorldPoint> coast in Coasts)
                for (int i = 0, j = coast.Count - 1; i < coast.Count; j = i++)
                    if (coast[i].Z > p.Z != coast[j].Z > p.Z
                        && p.X < (coast[j].X - coast[i].X) * (p.Z - coast[i].Z) / (coast[j].Z - coast[i].Z) + coast[i].X) inside = !inside;
            return inside;
        }

        /// <summary>그 자리가 얼마나 산속인지. 들판이면 0, 산줄기 한가운데면 1</summary>
        public double Relief(WorldPoint p)
        {
            double most = 0;
            foreach (WorldBand ridge in Ridges) most = Math.Max(most, 1 - p.DistanceTo(ridge.Points) / (ridge.HalfWidth * 1.3));
            return most;
        }
    }
}
