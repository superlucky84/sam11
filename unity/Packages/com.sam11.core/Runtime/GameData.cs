using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    public enum Aptitude { C, B, A, S }

    /// <summary>공격받을 때의 대응 태세 (규칙서 RL-209)</summary>
    public enum Stance { Counter, Hold, Yield }

    public enum MoraleEvent { DefeatEnemy, AllyFallen, EndureHit, TacticHit }

    /// <summary>장수의 기질 (규칙서 9장)</summary>
    public sealed class Disposition
    {
        public string Id;
        public string Name;
        public string Hanja;
        public string Summary;
        /// <summary>병력이 밀리지 않을 때의 대응</summary>
        public Stance StanceEven;
        /// <summary>공격자보다 병력이 적을 때의 대응</summary>
        public Stance StanceOutnumbered;
        public IReadOnlyDictionary<MoraleEvent, int> Morale;
        public bool Chase;
        public bool Stand;
        public bool Watch;
        public bool Trick;
        /// <summary>적 병력이 아군의 몇 배를 넘으면 물러나는지. 0이면 물러나지 않는다.</summary>
        public double RetreatRatio;
    }

    public sealed class Trait
    {
        public string Id;
        public string Name;
        public string Hanja;
        public string Category;
        public string Summary;
        public IReadOnlyList<string> Hooks;
        public JsonValue Params;
    }

    public sealed class OfficerStats
    {
        public int Lead;
        public int Might;
        public int Intel;
        public int Politics;
        public int Charm;
    }

    public sealed class Officer
    {
        public string Id;
        public string Name;
        public string Hanja;
        public string CourtesyName;
        /// <summary>재야 장수는 null</summary>
        public string FactionId;
        public string CityId;
        public OfficerStats Stats;
        public IReadOnlyDictionary<Branch, Aptitude> Aptitudes;
        public Trait Trait;
        public Disposition Disposition;
        public int Loyalty;
        public string PortraitKey;
    }

    public sealed class Faction
    {
        public string Id;
        public string Name;
        public string ShortName;
        public string LeaderId;
        public string Color;
        public string AccentColor;
        public bool IsPlayerDefault;
    }

    public sealed class City
    {
        public string Id;
        public string Name;
        public string Hanja;
        public HexCoord Coord;
        public string FactionId;
        public int Gold;
        public int Food;
        public int Troops;
        public int Morale;
        public int Order;
        public int Defense;
        public int MaxDefense;
        public IReadOnlyDictionary<Branch, int> Weapons;
        public IReadOnlyList<HexCoord> Plots;
    }

    public sealed class Gate
    {
        public string Id;
        public string Name;
        public string Hanja;
        public HexCoord Coord;
        public int Defense;
        public int MaxDefense;
    }

    public sealed class Scenario
    {
        public string Id;
        public string Name;
        public string Description;
        public int Year;
        public int Month;
        public int Decade;
        public HexMap Map;
        public IReadOnlyList<Faction> Factions;
        public IReadOnlyList<City> Cities;
        public IReadOnlyList<Gate> Gates;
        public IReadOnlyList<Officer> Officers;
    }

    /// <summary>데이터 파일을 읽고 서로 맞는지 검사한다. 잘못된 곳이 있으면 모두 모아 한 번에 알린다.</summary>
    public sealed class GameData
    {
        public IReadOnlyList<Disposition> Dispositions { get; private set; }
        public IReadOnlyList<Trait> Traits { get; private set; }
        public Scenario Scenario { get; private set; }

        /// <param name="readFile">파일 이름을 받아 내용을 돌려준다. 엔진은 파일이 어디 있는지 모른다.</param>
        public static GameData Load(Func<string, string> readFile, string scenarioFile = "scenario-zhongyuan.json")
        {
            var errors = new List<string>();
            var data = new GameData
            {
                Dispositions = JsonValue.Parse(readFile("dispositions.json")).Items.Select(ReadDisposition).ToList(),
                Traits = JsonValue.Parse(readFile("traits.json")).Items.Select(ReadTrait).ToList(),
            };
            Dictionary<string, Disposition> dispositions = Index(data.Dispositions, d => d.Id, "기질", errors);
            Dictionary<string, Trait> traits = Index(data.Traits, t => t.Id, "특기", errors);
            List<Officer> officers = JsonValue.Parse(readFile("officers.json")).Items
                .Select(o => ReadOfficer(o, dispositions, traits, errors)).ToList();
            data.Scenario = ReadScenario(
                JsonValue.Parse(readFile(scenarioFile)), Index(officers, o => o.Id, "장수", errors), errors);
            if (errors.Count > 0) throw new FormatException("데이터 오류:\n" + string.Join("\n", errors));
            return data;
        }

        private static Disposition ReadDisposition(JsonValue json)
        {
            JsonValue auto = json["auto"];
            return new Disposition
            {
                Id = json["id"].AsString,
                Name = json["name"].AsString,
                Hanja = json["hanja"].AsString,
                Summary = json["summary"].AsString,
                StanceEven = ReadEnum<Stance>(json["stance"]["even"]),
                StanceOutnumbered = ReadEnum<Stance>(json["stance"]["outnumbered"]),
                Morale = ReadTable<MoraleEvent, int>(json["morale"], v => v.AsInt),
                Chase = auto["chase"].AsBool,
                Stand = auto["stand"].AsBool,
                Watch = auto["watch"].AsBool,
                Trick = auto["trick"].AsBool,
                RetreatRatio = auto["retreatRatio"].AsDouble,
            };
        }

        private static Trait ReadTrait(JsonValue json) => new Trait
        {
            Id = json["id"].AsString,
            Name = json["name"].AsString,
            Hanja = json["hanja"].AsString,
            Category = json["category"].AsString,
            Summary = json["summary"].AsString,
            Hooks = json["hooks"].Items.Select(h => h.AsString).ToList(),
            Params = json["params"],
        };

        private static Officer ReadOfficer(
            JsonValue json, Dictionary<string, Disposition> dispositions, Dictionary<string, Trait> traits,
            List<string> errors)
        {
            JsonValue stats = json["stats"];
            var officer = new Officer
            {
                Id = json["id"].AsString,
                Name = json["name"].AsString,
                Hanja = json["hanja"].AsString,
                CourtesyName = json["courtesyName"].AsString,
                FactionId = json["factionId"].IsNull ? null : json["factionId"].AsString,
                CityId = json["cityId"].AsString,
                Stats = new OfficerStats
                {
                    Lead = stats["lead"].AsInt,
                    Might = stats["might"].AsInt,
                    Intel = stats["intel"].AsInt,
                    Politics = stats["politics"].AsInt,
                    Charm = stats["charm"].AsInt,
                },
                Aptitudes = ReadTable<Branch, Aptitude>(json["aptitudes"], ReadEnum<Aptitude>),
                Loyalty = json["loyalty"].AsInt,
                PortraitKey = json["portraitKey"].AsString,
            };
            if (!traits.TryGetValue(json["traitId"].AsString, out officer.Trait))
                errors.Add($"장수 {officer.Id}: 모르는 특기 {json["traitId"].AsString}");
            if (!dispositions.TryGetValue(json["disposition"].AsString, out officer.Disposition))
                errors.Add($"장수 {officer.Id}: 모르는 기질 {json["disposition"].AsString}");
            OfficerStats s = officer.Stats;
            foreach (int value in new[] { s.Lead, s.Might, s.Intel, s.Politics, s.Charm })
                if (value < 1 || value > 100) errors.Add($"장수 {officer.Id}: 능력치 {value}이(가) 1~100을 벗어났다");
            return officer;
        }

        private static Scenario ReadScenario(
            JsonValue json, Dictionary<string, Officer> officers, List<string> errors)
        {
            var map = new HexMap(json["mapWidth"].AsInt, json["mapHeight"].AsInt);
            var tileOwners = new Dictionary<HexCoord, string>();
            foreach (JsonValue tile in json["tiles"].Items)
            {
                HexCoord coord = ReadCoord(tile["coord"]);
                if (map.Contains(coord)) errors.Add($"칸 {coord}이(가) 두 번 나온다");
                map.Set(coord, ReadEnum<Terrain>(tile["terrain"]));
                string owner = (tile.Find("cityId") ?? tile.Find("gateId"))?.AsString;
                if (owner != null) tileOwners[coord] = owner;
            }
            if (map.Coords.Count != map.Width * map.Height)
                errors.Add($"칸이 {map.Width * map.Height}개여야 하는데 {map.Coords.Count}개다");

            void CheckTile(string owner, HexCoord coord, Terrain expected)
            {
                if (!map.TryGet(coord, out Terrain terrain) || terrain != expected
                    || !tileOwners.TryGetValue(coord, out string id) || id != owner)
                    errors.Add($"{owner}: 칸 {coord}이(가) {expected}이(가) 아니거나 주인이 다르다");
            }

            var scenario = new Scenario
            {
                Id = json["id"].AsString,
                Name = json["name"].AsString,
                Description = json["description"].AsString,
                Year = json["year"].AsInt,
                Month = json["month"].AsInt,
                Decade = json["decade"].AsInt,
                Map = map,
                Factions = json["factions"].Items.Select(f => new Faction
                {
                    Id = f["id"].AsString,
                    Name = f["name"].AsString,
                    ShortName = f["shortName"].AsString,
                    LeaderId = f["leaderId"].AsString,
                    Color = f["color"].AsString,
                    AccentColor = f["accentColor"].AsString,
                    IsPlayerDefault = f.Find("isPlayerDefault")?.AsBool ?? false,
                }).ToList(),
                Cities = json["cities"].Items.Select(c => new City
                {
                    Id = c["id"].AsString,
                    Name = c["name"].AsString,
                    Hanja = c["hanja"].AsString,
                    Coord = ReadCoord(c["coord"]),
                    FactionId = c["factionId"].AsString,
                    Gold = c["gold"].AsInt,
                    Food = c["food"].AsInt,
                    Troops = c["troops"].AsInt,
                    Morale = c["morale"].AsInt,
                    Order = c["order"].AsInt,
                    Defense = c["defense"].AsInt,
                    MaxDefense = c["maxDefense"].AsInt,
                    // 검은 무기가 따로 필요 없어 적지 않는다.
                    Weapons = new[] { Branch.Spear, Branch.Halberd, Branch.Bow, Branch.Cavalry }
                        .ToDictionary(b => b, b => c["weapons"][b.ToString().ToLowerInvariant()].AsInt),
                    Plots = c["plotCoords"].Items.Select(ReadCoord).ToList(),
                }).ToList(),
                Gates = json["gates"].Items.Select(g => new Gate
                {
                    Id = g["id"].AsString,
                    Name = g["name"].AsString,
                    Hanja = g["hanja"].AsString,
                    Coord = ReadCoord(g["coord"]),
                    Defense = g["defense"].AsInt,
                    MaxDefense = g["maxDefense"].AsInt,
                }).ToList(),
            };

            Dictionary<string, Faction> factions = Index(scenario.Factions, f => f.Id, "세력", errors);
            Dictionary<string, City> cities = Index(scenario.Cities, c => c.Id, "도시", errors);
            var claimed = new HashSet<HexCoord>();
            foreach (City city in scenario.Cities)
            {
                if (!factions.ContainsKey(city.FactionId)) errors.Add($"도시 {city.Id}: 모르는 세력 {city.FactionId}");
                CheckTile(city.Id, city.Coord, Terrain.City);
                foreach (HexCoord plot in city.Plots)
                {
                    CheckTile(city.Id, plot, Terrain.Plot);
                    if (!claimed.Add(plot)) errors.Add($"도시 {city.Id}: 구획 {plot}을(를) 다른 도시와 함께 쓴다");
                    if (Hex.Distance(city.Coord, plot) > 2) errors.Add($"도시 {city.Id}: 구획 {plot}이(가) 너무 멀다");
                }
            }
            foreach (Gate gate in scenario.Gates) CheckTile(gate.Id, gate.Coord, Terrain.Gate);

            var roster = new List<Officer>();
            foreach (string id in json["officerIds"].Items.Select(i => i.AsString))
            {
                if (!officers.TryGetValue(id, out Officer officer))
                {
                    errors.Add($"시나리오: 모르는 장수 {id}");
                    continue;
                }
                roster.Add(officer);
                if (!cities.TryGetValue(officer.CityId, out City home)) errors.Add($"장수 {id}: 모르는 도시 {officer.CityId}");
                else if (officer.FactionId != null && officer.FactionId != home.FactionId)
                    errors.Add($"장수 {id}: 세력 {officer.FactionId}이(가) 도시 {home.Id}의 세력과 다르다");
            }
            scenario.Officers = roster;
            foreach (Faction faction in scenario.Factions)
                if (!roster.Any(o => o.Id == faction.LeaderId && o.FactionId == faction.Id))
                    errors.Add($"세력 {faction.Id}: 군주 {faction.LeaderId}이(가) 없다");
            return scenario;
        }

        private static HexCoord ReadCoord(JsonValue json) => new HexCoord(json["q"].AsInt, json["r"].AsInt);

        private static T ReadEnum<T>(JsonValue json) where T : struct, Enum
        {
            string text = json.AsString;
            foreach (T value in Enum.GetValues(typeof(T)))
                if (string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase)) return value;
            throw new FormatException($"{typeof(T).Name}에 없는 값: {text}");
        }

        /// <summary>열거형의 모든 값이 빠짐없이 있는 표를 읽는다.</summary>
        private static Dictionary<TKey, TValue> ReadTable<TKey, TValue>(JsonValue json, Func<JsonValue, TValue> read)
            where TKey : struct, Enum
        {
            var table = new Dictionary<TKey, TValue>();
            foreach (TKey key in Enum.GetValues(typeof(TKey)))
            {
                string name = key.ToString();
                table[key] = read(json[char.ToLowerInvariant(name[0]) + name.Substring(1)]);
            }
            return table;
        }

        private static Dictionary<string, T> Index<T>(
            IEnumerable<T> items, Func<T, string> id, string label, List<string> errors)
        {
            var result = new Dictionary<string, T>();
            foreach (T item in items)
                if (!result.TryAdd(id(item), item)) errors.Add($"{label} {id(item)}이(가) 두 번 나온다");
            return result;
        }
    }
}
