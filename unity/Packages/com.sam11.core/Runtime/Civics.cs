using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>열흘을 한 걸음으로 세는 날짜. 한 달은 상순, 중순, 하순이다.</summary>
    public readonly struct GameDate : IEquatable<GameDate>
    {
        private readonly int _steps;

        private GameDate(int steps) => _steps = steps;

        /// <param name="decade">상순이면 1, 중순이면 2, 하순이면 3</param>
        public GameDate(int year, int month, int decade) : this((year * 12 + month - 1) * 3 + decade - 1) { }

        public int Year => _steps / 36;
        public int Month => _steps / 3 % 12 + 1;
        public int Decade => _steps % 3 + 1;
        /// <summary>달마다 금이 들어오는 날</summary>
        public bool IsPayday => Decade == 1;
        /// <summary>석 달마다 병량이 들어오는 날 (규칙서 RL-502)</summary>
        public bool IsHarvest => IsPayday && Month % 3 == 1;

        public GameDate Plus(int turns) => new GameDate(_steps + turns);

        public bool Equals(GameDate other) => _steps == other._steps;
        public override bool Equals(object obj) => obj is GameDate other && Equals(other);
        public override int GetHashCode() => _steps;
        public override string ToString() => $"{Year}-{Month}-{Decade}";
    }

    /// <summary>내정에 쓰는 장수의 능력 (규칙서 RL-511)</summary>
    public enum Talent { Lead, Might, Intel, Politics, Charm }

    /// <summary>맡긴 일로 얻는 것</summary>
    public enum Yield { Troops, Spear, Halberd, Bow, Cavalry, Ram, Belfry, Order, Morale }

    /// <summary>성 밖의 땅에 짓는 시설 (규칙서 RL-503)</summary>
    public sealed class Facility
    {
        public string Id;
        public string Name;
        public string Summary;
        public IReadOnlyList<LandKind> Land;
        public int Gold;
        /// <summary>짓는 데 드는 일의 양. 맡은 장수의 정치만큼 열흘마다 줄어든다.</summary>
        public double Work;
        public double MonthlyGold;
        public double Harvest;
        /// <summary>키운 시설이면 키우기 전의 시설 (규칙서 RL-518). 아니면 null</summary>
        public Facility Base;
        /// <summary>키우면 되는 시설. 더 키울 수 없으면 null</summary>
        public Facility Grown;
        /// <summary>다른 도시에서 부른 장수가 오는 턴 없이 일을 시작한다 (규칙서 RL-510).</summary>
        public bool Welcomes;

        /// <summary>이어짐과 일에서 같은 것으로 치는 시설. 키워도 시장은 시장이다.</summary>
        public Facility Kind => Base ?? this;
    }

    /// <summary>이웃한 두 시설의 이어짐 (규칙서 RL-504). Facility가 With와 이웃하면 Bonus만큼 나아진다.</summary>
    public sealed class Link
    {
        public string Name;
        public Facility Facility;
        public Facility With;
        public double Bonus;
    }

    /// <summary>장수 하나에게 맡기는 일 (규칙서 RL-506, RL-512)</summary>
    public sealed class Job
    {
        public string Id;
        public string Name;
        /// <summary>일하는 시설. 도시 전체의 일이면 null</summary>
        public Facility Facility;
        public Talent Talent;
        public int Gold;
        public int Turns;
        public Yield Yield;
        public double Amount;
        /// <summary>일을 마치면 내려가는 치안</summary>
        public int Order;
        /// <summary>한 번에 하나만 만드는 일인지. 솜씨가 좋으면 많이 얻는 대신 빨리 끝난다 (규칙서 RL-451).</summary>
        public bool Single;
    }

    /// <summary>부대를 내보내고 거점을 빼앗는 수치 (규칙서 RL-430~459). 이름은 civics.json의 war와 같다.</summary>
    public sealed class WarRules
    {
        /// <summary>부대 하나의 병사: 가장 적은 수, 누구나 이끄는 수, 통솔 1마다 더 이끄는 수</summary>
        public double LeastTroops, BaseTroops, TroopsPerLead;
        /// <summary>이동력 1로 열흘에 가는 거리 (들판을 곧게 간 m)</summary>
        public double Pace;
        /// <summary>병사 없이 돌아오는 장수의 이동력</summary>
        public double RiderMove;
        /// <summary>싸움에 권하는 병량 (턴)</summary>
        public double SiegeTurns;
        /// <summary>새로 모은 병사의 기력</summary>
        public double RecruitMorale;
        /// <summary>싸움이 없을 때 열흘마다 고쳐지는 성벽의 몫</summary>
        public double WallRepair;
        /// <summary>점령하면 내려가는 치안, 새 주인을 따르는 수비병의 몫</summary>
        public double ConquestOrder, Surrender;
        /// <summary>관문과 항구의 온전한 수비병과 성벽, 열흘마다 차는 수비병의 몫 (규칙서 RL-446)</summary>
        public double PassTroops, PassWall, PortTroops, PortWall, GarrisonFill;
        /// <summary>남의 부대가 보이는 거리 (m, 규칙서 RL-455)</summary>
        public double Sight;
        /// <summary>시작하고 다른 나라가 새로 쳐들어가지 않는 턴 (규칙서 RL-454)</summary>
        public double Calm;
        /// <summary>보급 (규칙서 RL-460): 채워 둘 병량(턴), 한 번에 보내는 병량(턴), 1m마다 길에서 더 드는 몫</summary>
        public double SupplyStock, SupplyLoad, SupplyLoss;
        /// <summary>길목에 머무는 부대가 열흘마다 되찾는 기력, 보급이 이어졌을 때의 것, 그렇게 오르는 한계 (규칙서 RL-462)</summary>
        public double CampMorale, CampSupplied, CampMost;
    }

    /// <summary>내정의 수치 (규칙서 5장)</summary>
    public sealed class Civics
    {
        /// <summary>돕는 장수가 보태는 비중</summary>
        public double Helper;
        /// <summary>함께 지을 수 있는 장수의 수</summary>
        public int MostHands;
        /// <summary>시설을 키우기 시작하는 데 필요한 치안</summary>
        public int GrowOrder;
        public double RiversideHarvest;
        /// <summary>시설이 없어도 도시에 들어오는 금과 병량</summary>
        public double CityGold, CityHarvest;
        public double TroopsPerFood, Desertion;
        public int HungerOrder;
        /// <summary>치안이 0이어도 들어오는 수입의 몫</summary>
        public double OrderFloor;
        public int OrderDrift, BanditsBelow;
        /// <summary>장수를 자동으로 고를 때, 치안이 이보다 낮으면 순찰할 장수를 남긴다.</summary>
        public int PatrolBelow;
        public double BanditsPerPoint, BanditsTake;
        public WarRules War;
        public IReadOnlyList<Facility> Facilities;
        public IReadOnlyList<Link> Links;
        public IReadOnlyList<Job> Jobs;

        public static Civics Read(JsonValue json)
        {
            JsonValue city = json["city"], army = json["army"], order = json["order"];
            List<Facility> facilities = json["facilities"].Items.Select(f => new Facility
            {
                Id = f["id"].AsString, Name = f["name"].AsString, Summary = f["summary"].AsString,
                Land = f["land"].Items.Select(GameData.ReadEnum<LandKind>).ToList(), Gold = f["gold"].AsInt, Work = f["work"].AsDouble,
                MonthlyGold = f.Find("monthlyGold")?.AsDouble ?? 0, Harvest = f.Find("harvest")?.AsDouble ?? 0,
                Welcomes = f.Find("welcomes")?.AsBool ?? false,
            }).ToList();
            Facility Of(JsonValue id) => facilities.FirstOrDefault(f => f.Id == id.AsString) ?? throw new FormatException($"모르는 시설 {id.AsString}");
            foreach (JsonValue f in json["facilities"].Items.Where(f => f.Find("base") != null))
            {
                Facility grown = Of(f["id"]), from = Of(f["base"]);
                grown.Base = from;
                from.Grown = grown;
            }
            return new Civics
            {
                Helper = json["work"]["helper"].AsDouble, MostHands = json["work"]["most"].AsInt, GrowOrder = json["grow"]["order"].AsInt,
                RiversideHarvest = json["land"]["riversideHarvest"].AsDouble,
                CityGold = city["monthlyGold"].AsDouble, CityHarvest = city["harvest"].AsDouble,
                TroopsPerFood = army["troopsPerFood"].AsDouble, Desertion = army["desertion"].AsDouble, HungerOrder = army["hungerOrder"].AsInt,
                OrderFloor = order["floor"].AsDouble, OrderDrift = order["drift"].AsInt, BanditsBelow = order["banditsBelow"].AsInt, PatrolBelow = order["patrolBelow"].AsInt,
                BanditsPerPoint = order["banditsPerPoint"].AsDouble, BanditsTake = order["banditsTake"].AsDouble,
                War = Rules.Numbers<WarRules>(json["war"]),
                Facilities = facilities,
                Links = json["links"].Items.Select(l => new Link
                {
                    Name = l["name"].AsString, Facility = Of(l["facility"]), With = Of(l["with"]), Bonus = l["bonus"].AsDouble,
                }).ToList(),
                Jobs = json["jobs"].Items.Select(j => new Job
                {
                    Id = j["id"].AsString, Name = j["name"].AsString, Facility = j["facility"].IsNull ? null : Of(j["facility"]),
                    Talent = GameData.ReadEnum<Talent>(j["talent"]), Gold = j["gold"].AsInt, Turns = j["turns"].AsInt,
                    Yield = GameData.ReadEnum<Yield>(j["yield"]), Amount = j["amount"].AsDouble, Order = j.Find("order")?.AsInt ?? 0,
                    Single = j.Find("single")?.AsBool ?? false,
                }).ToList(),
            };
        }

        public static int Of(Talent talent, OfficerStats stats) => talent switch
        {
            Talent.Lead => stats.Lead,
            Talent.Might => stats.Might,
            Talent.Intel => stats.Intel,
            Talent.Politics => stats.Politics,
            _ => stats.Charm,
        };
    }
}
