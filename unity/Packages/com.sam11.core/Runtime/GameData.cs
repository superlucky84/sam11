using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    public enum Aptitude { C, B, A, S }

    /// <summary>공격받았을 때의 대응 (규칙서 RL-209)</summary>
    public enum Response { Counter, Hold, Yield }

    public enum MoraleEvent { DefeatEnemy, AllyFallen, EndureHit, TacticHit }

    /// <summary>장수의 기질 (규칙서 9장)</summary>
    public sealed class Disposition
    {
        public string Id;
        public string Name;
        public string Hanja;
        public string Summary;
        /// <summary>병력이 밀리지 않을 때 각 대응이 나올 가능성. 더하면 1이다.</summary>
        public IReadOnlyDictionary<Response, double> Even;
        /// <summary>공격자보다 병력이 적을 때 각 대응이 나올 가능성</summary>
        public IReadOnlyDictionary<Response, double> Outnumbered;
        public IReadOnlyDictionary<MoraleEvent, int> Morale;
        public bool Chase;
        public bool Stand;
        public bool Watch;
        public bool Trick;
        /// <summary>적 병력이 아군의 몇 배를 넘으면 물러나는지. 0이면 물러나지 않는다.</summary>
        public double RetreatRatio;
        /// <summary>군주일 때, 남의 땅을 치러 나서는 데 바라는 힘의 비 (규칙서 RL-453)</summary>
        public double Dare;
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

    /// <summary>전법이 맞았을 때 자리를 바꾸는 방법 (규칙서 RL-222, RL-226)</summary>
    public enum Shift
    {
        None,
        /// <summary>적을 한 칸 밀어낸다.</summary>
        Push,
        /// <summary>밀어낸 자리로 들어간다.</summary>
        Shove,
        /// <summary>한 칸 물러서며 내가 있던 칸으로 끌어온다.</summary>
        Pull,
        /// <summary>적과 자리를 맞바꾼다.</summary>
        Swap,
        /// <summary>적을 지나 바로 뒤 칸으로 나간다.</summary>
        Pass,
    }

    /// <summary>전법 (규칙서 RL-203, RL-221~227). 정해진 효과를 골라 조합한다 (DC-39, DC-57).</summary>
    public sealed class Tactic
    {
        public string Id;
        public string Name;
        public string Summary;
        public Branch Branch;
        /// <summary>이 전법을 만드는 장수. 병과의 기본 전법이면 null</summary>
        public string OfficerId;
        public int MoraleCost;
        /// <summary>기력이 이만큼 있어야 쓴다. 쓰는 기력과 같으면 따로 적지 않는다.</summary>
        public int MinMorale;
        /// <summary>일반 공격에 견준 피해</summary>
        public double Power;
        public Shift Shift;
        /// <summary>적을 뒤로 밀어내는 전법인지. 밀릴 곳이 없으면 더 다친다.</summary>
        public bool Push => Shift == Shift.Push || Shift == Shift.Shove;
        /// <summary>이 병과 적성부터 쓴다 (규칙서 RL-203).</summary>
        public Aptitude Aptitude;
        public bool Bind;
        public bool Open;
        /// <summary>흘려 물러나도 맞을 확률이 줄지 않는다.</summary>
        public bool Chase;
        /// <summary>굳게 지켜도 피해가 줄지 않고 밀려난다.</summary>
        public bool Pierce;
        /// <summary>맞은 부대가 더 잃는 기력</summary>
        public int Shock;
        /// <summary>맞은 부대 옆의 적 부대가 잃는 기력</summary>
        public int Awe;
        public double Confuse;
        /// <summary>바로 뒤의 적 부대와, 옆에 붙은 적 부대 모두가 받는 피해의 비율 (규칙서 RL-227)</summary>
        public double Line, Spread;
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
        /// <summary>자. 전해지지 않으면 null</summary>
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

    /// <summary>빼앗고 지키는 거점 (규칙서 RL-401)</summary>
    public abstract class Stronghold
    {
        public string Id;
        public string Name;
        public string Hanja;
        public HexCoord Coord;
        /// <summary>주인이 없으면 null</summary>
        public string FactionId;
        public int Troops;
        public int Defense;
        public int MaxDefense;
        /// <summary>성벽이 두꺼운지 (규칙서 RL-409)</summary>
        public bool Thick;
        /// <summary>쌓아 둔 재료로 지을 수 있는 화살탑과 쇠사슬의 수 (규칙서 RL-416)</summary>
        public int Towers, Chains;
        /// <summary>차지한 칸 (규칙서 RL-406, RL-407). 가운데 칸이 맨 앞이다.</summary>
        public IReadOnlyList<HexCoord> Footprint;

        internal Stronghold Copy() => (Stronghold)MemberwiseClone();
    }

    public sealed class City : Stronghold
    {
        public int Gold;
        public int Food;
        public int Morale;
        public int Order;
        public IReadOnlyDictionary<Branch, int> Weapons;
        public IReadOnlyList<HexCoord> Plots;
    }

    /// <summary>전장을 시작할 때 나와 있는 부대</summary>
    public sealed class UnitSetup
    {
        public string Id;
        public string FactionId;
        public Officer Commander;
        public IReadOnlyList<Officer> Deputies;
        public Branch Branch;
        public int Troops;
        public int Morale;
        public int Food;
        public HexCoord Coord;
        /// <summary>바라보는 방향 (Hex.Directions의 번호)</summary>
        public int Facing;
        /// <summary>병량을 대는 도시와 지금의 보급로. 없으면 null (규칙서 RL-460)</summary>
        internal string SupplyId;
        internal SupplyLine Line;
    }

    /// <summary>골짜기를 막고 선 관문이나 강둑의 항구. 주인의 부대만 지나간다 (규칙서 RL-407, RL-415).</summary>
    public sealed class Gate : Stronghold
    {
        /// <summary>항구인지. 지도에 그린 칸이 정한다.</summary>
        public bool IsPort;
        /// <summary>관문이 보는 바깥쪽 (동쪽, 남쪽). 주인이 있는 관문에만 있다 (규칙서 RL-427).</summary>
        public (double East, double South)? Facing;
    }

    /// <summary>전장의 목표와 기한 (규칙서 RL-114). 공격하는 쪽이 거점을 차지해야 이긴다.</summary>
    public sealed class Objective
    {
        public string AttackerId;
        public string CastleId;
        /// <summary>마지막 턴. 나라의 싸움에는 기한이 없어 0이다 (규칙서 RL-438).</summary>
        public int LastTurn;

        /// <summary>그 턴까지 시간이 있는지. 기한이 없으면 늘 참이다.</summary>
        public bool Allows(int turn) => LastTurn == 0 || turn <= LastTurn;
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
        public IReadOnlyList<UnitSetup> Units;
        /// <summary>쇠사슬을 칠 수 있는 물목 (규칙서 RL-418)</summary>
        public IReadOnlyList<Narrow> Narrows;
        /// <summary>숨은 산길 (규칙서 RL-424). 지도에는 산으로 적혀 있다. 화면은 이것을 읽지 말고 FactionView.Trails를 본다 (DC-53).</summary>
        internal IReadOnlyList<Trail> Trails;
        /// <summary>산이 움푹 낮아진 골. 산길이 있는 골과 없는 골이 섞여 있다. 땅의 모양을 만들 때 쓴다 (DC-53).</summary>
        public IReadOnlyList<IReadOnlyList<HexCoord>> Folds;
        /// <summary>정해진 목표가 없는 시나리오는 null</summary>
        public Objective Objective;
        /// <summary>처음에 화면 가운데에 둘 칸</summary>
        public HexCoord Focus;
        /// <summary>거점의 가운데 칸이 전국 지도에서 있는 자리. 전국 지도에서 떼어 만든 전장에만 있고, 손으로 그린 전장에서는 null이다 (DC-55).</summary>
        public WorldPoint? Home;
        /// <summary>전장과 그 바깥의 땅. 지도에서 떼어 만든 전장에만 있다.</summary>
        public HexMap Around;

        /// <summary>빼앗고 지킬 수 있는 곳. 주인이 없는 관문은 지형일 뿐이다.</summary>
        public IEnumerable<Stronghold> Strongholds => Cities.Concat<Stronghold>(Gates.Where(g => g.FactionId != null));

        internal Scenario Copy() => (Scenario)MemberwiseClone();
    }

    /// <summary>데이터 파일을 읽고 서로 맞는지 검사한다. 잘못된 곳이 있으면 모두 모아 한 번에 알린다.</summary>
    public sealed class GameData
    {
        public IReadOnlyList<Disposition> Dispositions { get; private set; }
        public IReadOnlyList<Trait> Traits { get; private set; }
        public IReadOnlyList<Tactic> Tactics { get; private set; }
        public Rules Rules { get; private set; }
        /// <summary>자료에 있는 모든 장수. 시나리오에 나오지 않는 장수도 있다.</summary>
        public IReadOnlyList<Officer> Officers { get; private set; }
        public Scenario Scenario { get; private set; }

        /// <summary>다른 것은 그대로 두고 전장만 바꾼 자료</summary>
        internal GameData With(Scenario scenario)
        {
            var copy = (GameData)MemberwiseClone();
            copy.Scenario = scenario;
            return copy;
        }

        /// <param name="readFile">파일 이름을 받아 내용을 돌려준다. 엔진은 파일이 어디 있는지 모른다.</param>
        public static GameData Load(Func<string, string> readFile, string scenarioFile = "scenario-zhongyuan.json")
        {
            var errors = new List<string>();
            var data = new GameData
            {
                Dispositions = JsonValue.Parse(readFile("dispositions.json")).Items.Select(ReadDisposition).ToList(),
                Traits = JsonValue.Parse(readFile("traits.json")).Items.Select(ReadTrait).ToList(),
                Tactics = JsonValue.Parse(readFile("tactics.json")).Items.Select(ReadTactic).ToList(),
                Rules = Rules.Read(JsonValue.Parse(readFile("rules.json"))),
            };
            foreach (Disposition nature in data.Dispositions)
                if (new[] { nature.Even, nature.Outnumbered }.Any(odds => Math.Abs(odds.Values.Sum() - 1) > 1e-9))
                    errors.Add($"기질 {nature.Id}: 대응의 가능성을 더하면 1이어야 한다");
            Dictionary<string, Disposition> dispositions = Index(data.Dispositions, d => d.Id, "기질", errors);
            Dictionary<string, Trait> traits = Index(data.Traits, t => t.Id, "특기", errors);
            List<Officer> officers = JsonValue.Parse(readFile("officers.json")).Items
                .Select(o => ReadOfficer(o, dispositions, traits, errors)).ToList();
            data.Officers = officers;
            Dictionary<string, Officer> byId = Index(officers, o => o.Id, "장수", errors);
            Index(data.Tactics, t => t.Id, "전법", errors);
            foreach (Branch branch in Engines.Soldiers)
            {
                List<Tactic> basics = data.Tactics.Where(t => t.Branch == branch && t.OfficerId == null).ToList();
                if (basics.Count != 2 || basics[0].Aptitude != Aptitude.C || basics[1].Aptitude == Aptitude.C)
                    errors.Add($"병과 {branch}: 기본 전법은 누구나 쓰는 것과 적성이 있어야 쓰는 것 둘이어야 한다");
            }
            foreach (Tactic tactic in data.Tactics.Where(t => t.OfficerId != null && !byId.ContainsKey(t.OfficerId)))
                errors.Add($"전법 {tactic.Id}: 모르는 장수 {tactic.OfficerId}");
            data.Scenario = ReadScenario(JsonValue.Parse(readFile(scenarioFile)), byId, errors);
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
                Even = ReadTable<Response, double>(json["response"]["even"], v => v.AsDouble),
                Outnumbered = ReadTable<Response, double>(json["response"]["outnumbered"], v => v.AsDouble),
                Morale = ReadTable<MoraleEvent, int>(json["morale"], v => v.AsInt),
                Chase = auto["chase"].AsBool,
                Stand = auto["stand"].AsBool,
                Watch = auto["watch"].AsBool,
                Trick = auto["trick"].AsBool,
                RetreatRatio = auto["retreatRatio"].AsDouble, Dare = auto["dare"].AsDouble,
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

        /// <summary>적지 않은 효과는 없는 것이다.</summary>
        private static Tactic ReadTactic(JsonValue json)
        {
            bool Has(string key) => json.Find(key)?.AsBool ?? false;
            int Amount(string key) => json.Find(key)?.AsInt ?? 0;
            int cost = json["moraleCost"].AsInt;
            return new Tactic
            {
                Id = json["id"].AsString,
                Name = json["name"].AsString,
                Summary = json["summary"].AsString,
                Branch = ReadEnum<Branch>(json["branch"]),
                OfficerId = json.Find("officerId")?.AsString,
                MoraleCost = cost,
                MinMorale = json.Find("minMorale")?.AsInt ?? cost,
                Power = json["power"].AsDouble,
                Shift = json.Find("shift") is JsonValue shift ? ReadEnum<Shift>(shift) : Shift.None,
                Aptitude = json.Find("aptitude") is JsonValue skill ? ReadEnum<Aptitude>(skill) : Aptitude.C,
                Bind = Has("bind"),
                Open = Has("open"),
                Chase = Has("chase"),
                Pierce = Has("pierce"),
                Shock = Amount("shock"),
                Awe = Amount("awe"),
                Confuse = json.Find("confuse")?.AsDouble ?? 0,
                Line = json.Find("line")?.AsDouble ?? 0,
                Spread = json.Find("spread")?.AsDouble ?? 0,
            };
        }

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
                CourtesyName = json["courtesyName"].IsNull ? null : json["courtesyName"].AsString,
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
                Aptitudes = Enum.GetValues(typeof(Branch)).Cast<Branch>().ToDictionary(b => b, b => b.IsEngine()
                    ? Engines.Aptitude(stats["intel"].AsInt) : ReadEnum<Aptitude>(json["aptitudes"][b.ToString().ToLowerInvariant()])),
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
            JsonValue rows = json.Find("rows");
            if (rows != null) ReadRows(rows, map, errors);
            else foreach (JsonValue tile in json["tiles"].Items)
            {
                HexCoord coord = ReadCoord(tile["coord"]);
                if (map.Contains(coord)) errors.Add($"칸 {coord}이(가) 두 번 나온다");
                map.Set(coord, ReadEnum<Terrain>(tile["terrain"]));
                string owner = (tile.Find("cityId") ?? tile.Find("gateId"))?.AsString;
                if (owner != null) tileOwners[coord] = owner;
            }
            if (map.Coords.Count != map.Width * map.Height)
                errors.Add($"칸이 {map.Width * map.Height}개여야 하는데 {map.Coords.Count}개다");

            if (rows != null)
            {
                foreach (JsonValue c in json["cities"].Items)
                foreach (HexCoord coord in Hex.Spiral(ReadCoord(c["coord"]), 1))
                    if (map.TryGet(coord, out Terrain terrain) && terrain == Terrain.City)
                        tileOwners[coord] = c["id"].AsString;
                // 관문과 항구는 가운데 칸에서 같은 글자로 이어진 만큼이다.
                foreach (JsonValue g in json["gates"].Items)
                {
                    Terrain kind = map.TryGet(ReadCoord(g["coord"]), out Terrain middle) && middle == Terrain.Port ? Terrain.Port : Terrain.Gate;
                    var wall = new Queue<HexCoord>(new[] { ReadCoord(g["coord"]) });
                    while (wall.Count > 0)
                    {
                        HexCoord coord = wall.Dequeue();
                        if (tileOwners.ContainsKey(coord) || !map.TryGet(coord, out Terrain terrain) || terrain != kind) continue;
                        tileOwners[coord] = g["id"].AsString;
                        foreach (HexCoord d in Hex.Directions) wall.Enqueue(coord + d);
                    }
                }
            }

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
                    Thick = c.Find("thick")?.AsBool ?? false,
                    Towers = c.Find("towers")?.AsInt ?? 0,
                    Chains = c.Find("chains")?.AsInt ?? 0,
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
                    FactionId = g.Find("factionId")?.AsString,
                    Troops = g.Find("troops")?.AsInt ?? 0,
                    Defense = g["defense"].AsInt,
                    MaxDefense = g["maxDefense"].AsInt,
                    Facing = g.Find("facing") is JsonValue side && side.AsInt >= 0 && side.AsInt < 6 ? Hex.ToPlane(Hex.Directions[side.AsInt], 1) : ((double, double)?)null,
                    Thick = g.Find("thick")?.AsBool ?? false,
                    Towers = g.Find("towers")?.AsInt ?? 0,
                    Chains = g.Find("chains")?.AsInt ?? 0,
                }).ToList(),
                Narrows = json.Find("narrows")?.Items.Select(n => new Narrow
                {
                    Name = n["name"].AsString,
                    Cells = n["cells"].Items.Select(ReadCoord).ToList(),
                }).ToList() ?? new List<Narrow>(),
                Trails = json.Find("trails")?.Items.Select(t => new Trail
                {
                    Id = t["id"].AsString,
                    Name = t["name"].AsString,
                    Cells = t["cells"].Items.Select(ReadCoord).ToList(),
                    KnownBy = t["knownBy"].Items.Select(f => f.AsString).ToList(),
                }).ToList() ?? new List<Trail>(),
                Folds = json.Find("folds")?.Items.Select(f => (IReadOnlyList<HexCoord>)f.Items.Select(ReadCoord).ToList()).ToList() ?? new List<IReadOnlyList<HexCoord>>(),
                Focus = json.Find("focus") is JsonValue focus ? ReadCoord(focus) : Hex.FromOffset(map.Width / 2, map.Height / 2),
            };

            Dictionary<string, Faction> factions = Index(scenario.Factions, f => f.Id, "세력", errors);
            Dictionary<string, City> cities = Index(scenario.Cities, c => c.Id, "도시", errors);
            var claimed = new HashSet<HexCoord>();
            foreach (City city in scenario.Cities)
            {
                if (!factions.ContainsKey(city.FactionId)) errors.Add($"도시 {city.Id}: 모르는 세력 {city.FactionId}");
                CheckTile(city.Id, city.Coord, Terrain.City);
                city.Footprint = Hex.Spiral(city.Coord, 1).Where(c => map.TryGet(c, out Terrain terrain)
                    && terrain == Terrain.City && tileOwners.TryGetValue(c, out string owner) && owner == city.Id).ToList();
                foreach (HexCoord plot in city.Plots)
                {
                    CheckTile(city.Id, plot, Terrain.Plot);
                    if (!claimed.Add(plot)) errors.Add($"도시 {city.Id}: 구획 {plot}을(를) 다른 도시와 함께 쓴다");
                    if (Hex.Distance(city.Coord, plot) > 2) errors.Add($"도시 {city.Id}: 구획 {plot}이(가) 너무 멀다");
                }
            }
            foreach (Gate gate in scenario.Gates)
            {
                if (gate.FactionId != null && !factions.ContainsKey(gate.FactionId)) errors.Add($"관문 {gate.Id}: 모르는 세력 {gate.FactionId}");
                gate.IsPort = map.TryGet(gate.Coord, out Terrain place) && place == Terrain.Port;
                CheckTile(gate.Id, gate.Coord, gate.IsPort ? Terrain.Port : Terrain.Gate);
                if (gate.FactionId != null && !gate.IsPort && !gate.Facing.HasValue) errors.Add($"관문 {gate.Id}: 바라보는 방향(facing)이 0~5가 아니다");
                gate.Footprint = tileOwners.Where(t => t.Value == gate.Id).Select(t => t.Key)
                    .OrderBy(c => Hex.Distance(c, gate.Coord)).ThenBy(c => c.R).ThenBy(c => c.Q).ToList();
            }

            foreach (Narrow narrow in scenario.Narrows)
            {
                if (narrow.Cells.Any(c => !map.TryGet(c, out Terrain terrain) || terrain != Terrain.River)) errors.Add($"물목 {narrow.Name}: 강이 아닌 칸이 있다");
                for (int i = 1; i < narrow.Cells.Count; i++)
                    if (Hex.Distance(narrow.Cells[i - 1], narrow.Cells[i]) != 1) errors.Add($"물목 {narrow.Name}: {i + 1}번째 칸이 앞 칸과 이어지지 않는다");
            }

            var walker = new MoveProfile(Branch.Sword);
            foreach (Trail trail in scenario.Trails)
            {
                if (trail.Cells.Count < 5) errors.Add($"산길 {trail.Name}: 한 턴에 다 지날 만큼 짧다");
                if (trail.KnownBy.Any(f => !factions.ContainsKey(f))) errors.Add($"산길 {trail.Name}: 모르는 세력이 있다");
                for (int i = 0; i < trail.Cells.Count; i++)
                {
                    HexCoord cell = trail.Cells[i];
                    bool end = i == 0 || i == trail.Cells.Count - 1;
                    if (!map.TryGet(cell, out Terrain terrain) || terrain != Terrain.Mountain) errors.Add($"산길 {trail.Name}: {i + 1}번째 칸이 산이 아니다");
                    if (i > 0 && Hex.Distance(trail.Cells[i - 1], cell) != 1) errors.Add($"산길 {trail.Name}: {i + 1}번째 칸이 앞 칸과 이어지지 않는다");
                    bool open = Hex.Directions.Any(d => map.TryGet(cell + d, out Terrain near) && Movement.TerrainCost(near, walker) != Movement.Impassable);
                    if (open != end) errors.Add($"산길 {trail.Name}: 들판에 닿는 것은 양 끝의 칸이어야 한다 ({i + 1}번째 칸)");
                }
            }

            foreach (IReadOnlyList<HexCoord> fold in scenario.Folds)
                for (int i = 0; i < fold.Count; i++)
                {
                    if (!map.TryGet(fold[i], out Terrain terrain) || terrain != Terrain.Mountain) errors.Add($"골 {fold[i]}: 산이 아니다");
                    if (i > 0 && Hex.Distance(fold[i - 1], fold[i]) != 1) errors.Add($"골 {fold[i]}: 앞 칸과 이어지지 않는다");
                }
            scenario.Folds = scenario.Folds.Concat(scenario.Trails.Select(t => t.Cells)).OrderBy(f => f[0].R).ThenBy(f => f[0].Q).ToList();

            List<JsonValue> setups = json.Find("units")?.Items.ToList() ?? new List<JsonValue>();
            var inField = new HashSet<string>();
            foreach (JsonValue unit in setups)
            foreach (string id in unit["deputyIds"].Items.Select(d => d.AsString).Prepend(unit["commanderId"].AsString))
                if (!inField.Add(id)) errors.Add($"장수 {id}: 두 부대에 들어 있다");

            var roster = new List<Officer>();
            foreach (string id in json["officerIds"].Items.Select(i => i.AsString))
            {
                if (!officers.TryGetValue(id, out Officer officer))
                {
                    errors.Add($"시나리오: 모르는 장수 {id}");
                    continue;
                }
                roster.Add(officer);
                if (inField.Contains(id)) continue;
                if (!cities.TryGetValue(officer.CityId, out City home)) errors.Add($"장수 {id}: 모르는 도시 {officer.CityId}");
                else if (officer.FactionId != null && officer.FactionId != home.FactionId)
                    errors.Add($"장수 {id}: 세력 {officer.FactionId}이(가) 도시 {home.Id}의 세력과 다르다");
            }
            scenario.Officers = roster;
            scenario.Units = ReadUnits(setups, map, roster, factions, errors);
            JsonValue objective = json.Find("objective");
            if (objective != null)
            {
                scenario.Objective = new Objective
                {
                    AttackerId = objective["attackerId"].AsString,
                    CastleId = objective["castleId"].AsString,
                    LastTurn = objective["lastTurn"].AsInt,
                };
                if (!factions.ContainsKey(scenario.Objective.AttackerId) || scenario.Strongholds.All(s => s.Id != scenario.Objective.CastleId))
                    errors.Add("시나리오: 목표의 세력이나 거점을 모른다");
            }
            foreach (Faction faction in scenario.Factions)
                if (!roster.Any(o => o.Id == faction.LeaderId && o.FactionId == faction.Id))
                    errors.Add($"세력 {faction.Id}: 군주 {faction.LeaderId}이(가) 없다");
            return scenario;
        }

        private static List<UnitSetup> ReadUnits(
            List<JsonValue> setups, HexMap map, List<Officer> roster, Dictionary<string, Faction> factions,
            List<string> errors)
        {
            var units = new List<UnitSetup>();
            var taken = new HashSet<HexCoord>();
            foreach (JsonValue u in setups)
            {
                string id = u["id"].AsString;
                Officer Find(string officerId)
                {
                    Officer officer = roster.FirstOrDefault(o => o.Id == officerId);
                    if (officer == null) errors.Add($"부대 {id}: 모르는 장수 {officerId}");
                    return officer;
                }
                var unit = new UnitSetup
                {
                    Id = id,
                    FactionId = u["factionId"].AsString,
                    Commander = Find(u["commanderId"].AsString),
                    Deputies = u["deputyIds"].Items.Select(d => Find(d.AsString)).ToList(),
                    Branch = ReadEnum<Branch>(u["branch"]),
                    Troops = u["troops"].AsInt,
                    Morale = u["morale"].AsInt,
                    Food = u["food"].AsInt,
                    Coord = ReadCoord(u["coord"]),
                    Facing = u["facing"].AsInt,
                };
                if (!factions.ContainsKey(unit.FactionId)) errors.Add($"부대 {id}: 모르는 세력 {unit.FactionId}");
                if (!map.TryGet(unit.Coord, out Terrain terrain)
                    || Movement.TerrainCost(terrain, new MoveProfile(unit.Branch)) == Movement.Impassable
                    || terrain == Terrain.City || terrain == Terrain.Gate || terrain == Terrain.Port)
                    errors.Add($"부대 {id}: 칸 {unit.Coord}에 설 수 없다");
                if (!taken.Add(unit.Coord)) errors.Add($"부대 {id}: 칸 {unit.Coord}에 다른 부대가 있다");
                if (unit.Facing < 0 || unit.Facing > 5) errors.Add($"부대 {id}: 방향 {unit.Facing}이(가) 0~5를 벗어났다");
                units.Add(unit);
            }
            return units;
        }

        /// <summary>한 글자가 한 칸인 지도. 윗줄이 북쪽이다.</summary>
        private static void ReadRows(JsonValue rows, HexMap map, List<string> errors)
        {
            const string Letters = ".f^~o=C#ps@";
            int row = 0;
            foreach (string line in rows.Items.Select(r => r.AsString))
            {
                for (int col = 0; col < line.Length; col++)
                {
                    int terrain = Letters.IndexOf(line[col]);
                    if (terrain < 0) errors.Add($"지도 {row + 1}번째 줄: 모르는 글자 '{line[col]}'");
                    else if (col < map.Width && row < map.Height) map.Set(Hex.FromOffset(col, row), (Terrain)terrain);
                }
                if (line.Length != map.Width) errors.Add($"지도 {row + 1}번째 줄: {line.Length}칸이다");
                row++;
            }
        }

        private static HexCoord ReadCoord(JsonValue json) => new HexCoord(json["q"].AsInt, json["r"].AsInt);

        internal static T ReadEnum<T>(JsonValue json) where T : struct, Enum
        {
            string text = json.AsString;
            foreach (T value in Enum.GetValues(typeof(T)))
                if (string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase)) return value;
            throw new FormatException($"{typeof(T).Name}에 없는 값: {text}");
        }

        /// <summary>열거형의 모든 값이 빠짐없이 있는 표를 읽는다.</summary>
        internal static Dictionary<TKey, TValue> ReadTable<TKey, TValue>(JsonValue json, Func<JsonValue, TValue> read)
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
