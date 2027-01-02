using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>땅 하나의 상태. Facility가 없으면 빈 땅이다.</summary>
    public sealed class Site
    {
        public Plot Plot { get; internal set; }
        public Facility Facility { get; internal set; }
        /// <summary>다 지어졌는지. 짓는 중이면 거짓</summary>
        public bool Built { get; internal set; }
        /// <summary>장수를 빼서 멈춘 공사 (규칙서 RL-519). 없으면 null</summary>
        public Halt Halt { get; internal set; }
    }

    /// <summary>멈춘 공사에 남은 것</summary>
    public sealed class Halt
    {
        /// <summary>끝나면 서는 시설</summary>
        public Facility Into { get; internal set; }
        /// <summary>남은 일의 양</summary>
        public double Left { get; internal set; }
    }

    /// <summary>병사와 성벽으로 지키는 거점 하나. 도시와 길목이 함께 쓴다 (DC-55).</summary>
    public abstract class Hold
    {
        public abstract WorldPlace Seat { get; }
        public int Troops { get; internal set; }
        public int Defense { get; internal set; }
        public int MaxDefense { get; internal set; }
        public bool Thick { get; internal set; }
        /// <summary>싸움이 벌어졌는지. 그동안 성벽이 저절로 고쳐지지 않고 수비병도 차지 않는다.</summary>
        public bool Besieged { get; internal set; }

        public string Id => Seat.Id;
        public string Name => Seat.Name;

        /// <summary>열흘 동안 성벽을 고친다 (규칙서 RL-443).</summary>
        internal void Mend(double share)
        {
            if (!Besieged) Defense = Math.Min(MaxDefense, Defense + (int)Math.Floor(MaxDefense * share + .5));
        }
    }

    /// <summary>길목의 수비병과 성벽 (규칙서 RL-446)</summary>
    public sealed class Garrison : Hold
    {
        public WorldPost Post { get; internal set; }
        /// <summary>온전한 수비병</summary>
        public int Full { get; internal set; }

        public override WorldPlace Seat => Post;
    }

    public sealed class NationCity : Hold
    {
        public WorldCity Place { get; internal set; }
        public override WorldPlace Seat => Place;
        public CityLand Land { get; internal set; }
        public int Gold { get; internal set; }
        public int Food { get; internal set; }
        /// <summary>치안 (0~100)</summary>
        public int Order { get; internal set; }
        /// <summary>병사의 기력. 여기서 꾸린 부대는 이 기력으로 나간다 (규칙서 RL-434).</summary>
        public int Morale { get; internal set; }
        /// <summary>병과마다의 무기와, 병기의 수</summary>
        public IReadOnlyDictionary<Branch, int> Weapons => Stock;
        public IReadOnlyList<Site> Sites { get; internal set; }

        internal readonly Dictionary<Branch, int> Stock = new Dictionary<Branch, int>();
    }

    /// <summary>나라 살림을 맡을 수 있는 장수. 부대를 이끌고 나간 장수는 들어 있지 않다.</summary>
    public sealed class Steward
    {
        public Officer Officer { get; internal set; }
        /// <summary>지금 있는 도시. 다른 도시의 일을 맡아 가는 중이면 떠나온 도시다.</summary>
        public string CityId { get; internal set; }
        /// <summary>맡은 일. 없으면 null</summary>
        public Undertaking Task { get; internal set; }
    }

    /// <summary>장수가 맡아서 하고 있는 일</summary>
    public sealed class Undertaking
    {
        public string CityId { get; internal set; }
        /// <summary>일하는 땅. 도시 전체의 일이면 null</summary>
        public int? Plot { get; internal set; }
        /// <summary>시설을 짓거나 키우는 일이면 null</summary>
        public Job Job { get; internal set; }
        /// <summary>짓거나 키우는 일이 끝나면 서는 시설. 다른 일이면 null</summary>
        public Facility Into { get; internal set; }
        /// <summary>이번 턴에 맡긴 일이라, 취소하면 금을 모두 돌려받는다 (규칙서 RL-513).</summary>
        public bool Fresh { get; internal set; }
        /// <summary>이 일에 쓴 금</summary>
        public int Gold { get; internal set; }
        public IReadOnlyList<Steward> Hands { get; internal set; }
        /// <summary>장수가 그 도시에 닿기까지 남은 턴</summary>
        public int Travel { get; internal set; }
        /// <summary>끝나면 얻는 양. 맡길 때 정해진다.</summary>
        public int Amount { get; internal set; }

        internal double Left, Pace;
        /// <summary>멈춘 공사를 이어서 하는 일이면 그 공사</summary>
        internal Halt From;

        public int TurnsLeft => Travel + (int)Math.Ceiling(Left / Pace - 1e-9);
    }

    /// <summary>이어지는 두 땅. Plot의 시설이 Partner의 시설 덕에 나아진다.</summary>
    public sealed class LinkMade
    {
        public Link Link;
        public int Plot;
        public int Partner;
    }

    /// <summary>일을 맡기기 전에 보여 주는 결과 (규칙서 RL-515)</summary>
    public sealed class CivicPlan
    {
        /// <summary>맡길 수 없으면 그 이유</summary>
        public string Error;
        public int Gold;
        public int Turns;
        /// <summary>다른 도시에서 오는 장수가 있어 한 턴이 더 든다.</summary>
        public bool Travels;
        /// <summary>시설이 완성되면 늘어나는 도시의 수입</summary>
        public int MonthlyGold, Harvest;
        /// <summary>맡긴 일로 얻는 양</summary>
        public int Amount;
        /// <summary>일을 마치면 내려가는 치안</summary>
        public int OrderLoss;
        public IReadOnlyList<LinkMade> Links = new List<LinkMade>();
        /// <summary>장수가 떠나 그 특기가 사라지는 도시에서 줄어드는 수입</summary>
        public IReadOnlyList<(NationCity City, int MonthlyGold, int Harvest)> Left = new List<(NationCity, int, int)>();
    }

    /// <summary>자동으로 고른 장수 (규칙서 RL-517). 고르기만 하고 아무 일도 시작하지 않는다.</summary>
    public sealed class Advice
    {
        /// <summary>맡길 만한 장수가 없으면 비어 있다.</summary>
        public IReadOnlyList<string> OfficerIds = new string[0];
        /// <summary>그렇게 고른 까닭. 덧붙일 말이 없으면 null</summary>
        public string Reason;
    }

    /// <summary>도시의 수입과 지출. 지금 시설과 치안이 그대로일 때의 값이다.</summary>
    public sealed class Ledger
    {
        public int MonthlyGold;
        public int Harvest;
        /// <summary>병사가 열흘마다 먹는 병량</summary>
        public int Eaten;
        public int TurnsToPay, TurnsToHarvest;
        /// <summary>다음 추수까지 병량이 버티는지</summary>
        public bool Lasts;
    }

    public enum CivicEventKind { Built, Grown, Done, Pay, Harvest, Bandits, Hunger }

    public sealed class CivicEvent
    {
        public CivicEventKind Kind;
        public string CityId;
        public int? Plot;
        public int Amount;
        public string Text;
    }

    /// <summary>
    /// 한 나라의 살림 (규칙서 5장, DC-44). 전투와 서로를 모르며, Campaign이 한 턴에 한 번 Pass를 부르고 부대를 드나들게 한다 (DC-54).
    /// </summary>
    public sealed class Nation
    {
        private readonly List<Undertaking> _tasks = new List<Undertaking>();
        private readonly Rng _rng;
        private readonly List<NationCity> _cities = new List<NationCity>();
        private readonly List<Steward> _stewards = new List<Steward>();

        public Civics Rules { get; }
        public string FactionId { get; }
        public GameDate Date { get; private set; }
        public IReadOnlyList<NationCity> Cities => _cities;
        public IReadOnlyList<Steward> Stewards => _stewards;
        public IReadOnlyList<Undertaking> Tasks => _tasks;
        /// <summary>먼저 노리는 나라 (규칙서 RL-454)</summary>
        internal HashSet<string> Aims { get; }

        /// <param name="readFile">파일 이름을 받아 내용을 돌려준다.</param>
        /// <param name="officers">장수 전체</param>
        /// <param name="rules">내정의 수치. 도시가 주인을 바꿔도 시설이 통하도록 여러 나라가 하나를 함께 쓴다. null이면 새로 읽는다.</param>
        public Nation(Func<string, string> readFile, WorldMap map, IReadOnlyList<Officer> officers, uint seed, string factionId = "wei", string file = "nation-196.json", Civics rules = null)
        {
            JsonValue json = JsonValue.Parse(readFile(file)), mine = json["nations"].Items.First(n => n["factionId"].AsString == factionId);
            Rules = rules ?? Civics.Read(JsonValue.Parse(readFile("civics.json")));
            _rng = Rng.FromSeed(seed);
            FactionId = factionId;
            Aims = new HashSet<string>(mine["aims"].Items.Select(a => a.AsString));
            Date = new GameDate(json["year"].AsInt, json["month"].AsInt, json["decade"].AsInt);
            foreach (JsonValue c in mine["cities"].Items)
            {
                string id = c["id"].AsString;
                WorldCity place = map.Cities.FirstOrDefault(x => x.Id == id) ?? throw new FormatException($"나라 살림: 모르는 도시 {id}");
                if (place.FactionId != FactionId) throw new FormatException($"나라 살림: {place.Name}은(는) {FactionId}의 도시가 아니다");
                var land = new CityLand(map, place);
                var city = new NationCity
                {
                    Place = place, Land = land, Gold = c["gold"].AsInt, Food = c["food"].AsInt, Troops = c["troops"].AsInt, Order = c["order"].AsInt,
                    Morale = c["morale"].AsInt, Defense = c["defense"].AsInt, MaxDefense = c["defense"].AsInt, Thick = c.Find("thick")?.AsBool ?? false,
                    Sites = land.Plots.Select(p => new Site { Plot = p }).ToList(),
                };
                foreach (Branch branch in new[] { Branch.Spear, Branch.Halberd, Branch.Bow, Branch.Cavalry })
                    city.Stock[branch] = c["weapons"][branch.ToString().ToLowerInvariant()].AsInt;
                city.Stock[Branch.Ram] = city.Stock[Branch.Belfry] = 0;
                foreach (JsonValue f in c["facilities"].Items) Settle(city, Find(f.AsString));
                _cities.Add(city);
                _stewards.AddRange(c["officerIds"].Items.Select(o => new Steward
                {
                    Officer = officers.FirstOrDefault(x => x.Id == o.AsString) ?? throw new FormatException($"나라 살림: 모르는 장수 {o.AsString}"), CityId = id,
                }));
            }
        }

        // ── 부대의 드나듦. Campaign만 부른다 (DC-54) ─────────────────────────────

        /// <summary>꾸린 부대를 도시에서 떼어 낸다.</summary>
        internal void Depart(NationCity city, Army army)
        {
            city.Troops -= army.Troops;
            city.Food -= army.Food;
            if (city.Stock.ContainsKey(army.Branch)) city.Stock[army.Branch] -= Uses(army);
            _stewards.RemoveAll(s => army.Officers.Contains(s.Officer));
        }

        /// <summary>부대가 도시에 들어온다. 살아남은 병사의 무기와 남은 병량도 함께 온다 (규칙서 RL-431, RL-436).</summary>
        /// <param name="counted">병사가 도시의 병사에 이미 들어 있는지. 싸우는 중에 성으로 들어간 부대가 그렇다.</param>
        internal void Admit(NationCity city, Army army, bool counted = false)
        {
            if (!counted) city.Troops += army.Troops;
            if (army.Troops > 0) city.Morale = Round(((double)city.Morale * (city.Troops - army.Troops) + army.Morale * army.Troops) / city.Troops);
            city.Food += army.Food;
            if (city.Stock.ContainsKey(army.Branch)) city.Stock[army.Branch] += Uses(army);
            _stewards.AddRange(army.Officers.Select(o => new Steward { Officer = o, CityId = city.Id }));
        }

        /// <summary>부대가 쓰는 무기의 수. 병기는 한 대다 (규칙서 RL-451).</summary>
        private static int Uses(Army army) => army.Branch.IsEngine() ? Math.Min(1, army.Troops) : army.Troops;

        /// <summary>도시를 잃는다. 짓던 것은 멈춘 공사로 남는다 (규칙서 RL-440).</summary>
        /// <returns>그 도시에 있다가 쫓겨난 장수</returns>
        internal List<Officer> Lose(NationCity city)
        {
            foreach (Undertaking task in _tasks.Where(t => t.CityId == city.Id).ToList())
                if (task.Into != null) Withdraw(task);
                else Stop(task);
            // 다른 도시의 일을 맡아 막 떠난 장수는 그 도시의 사람이 된다.
            foreach (Steward s in _stewards.Where(s => s.CityId == city.Id && s.Task != null)) s.CityId = s.Task.CityId;
            List<Officer> away = _stewards.Where(s => s.CityId == city.Id).Select(s => s.Officer).ToList();
            _stewards.RemoveAll(s => s.CityId == city.Id);
            _cities.Remove(city);
            return away;
        }

        internal void Take(NationCity city) => _cities.Add(city);

        /// <summary>그 장수들이 도시를 떠나면 줄어드는 달마다의 금과 추수</summary>
        internal (int MonthlyGold, int Harvest) LossWithout(NationCity city, IReadOnlyCollection<Steward> hands) =>
            (GoldOf(city, Standing) - GoldOf(city, Standing, hands), HarvestOf(city, Standing) - HarvestOf(city, Standing, hands));

        /// <summary>처음부터 있던 시설을 지을 수 있는 땅에 놓는다. 들판에 지을 수 있으면 강가와 산기슭은 비워 둔다.</summary>
        private static void Settle(NationCity city, Facility facility)
        {
            Site site = city.Sites.Where(s => s.Facility == null && facility.Land.Contains(s.Plot.Land)).OrderBy(s => s.Plot.Land != LandKind.Field).FirstOrDefault()
                ?? throw new FormatException($"나라 살림: {city.Name}에 {Korean.Object(facility.Name)} 지을 땅이 없다");
            site.Facility = facility;
            site.Built = true;
        }

        public NationCity City(string id) => Cities.FirstOrDefault(c => c.Id == id);

        public Facility Find(string facilityId) => Rules.Facilities.FirstOrDefault(f => f.Id == facilityId) ?? throw new ArgumentException($"모르는 시설 {facilityId}");

        /// <summary>그 땅에서, 또는 땅이 없으면 도시 전체에서 하고 있는 일</summary>
        public Undertaking TaskAt(string cityId, int? plot) => _tasks.FirstOrDefault(t => t.CityId == cityId && t.Plot == plot);

        /// <summary>그 땅에 지을 수 있는 시설</summary>
        public IEnumerable<Facility> Choices(Site site) => Rules.Facilities.Where(f => f.Base == null && f.Land.Contains(site.Plot.Land));

        /// <summary>그 시설에서 맡길 수 있는 일</summary>
        public IEnumerable<Job> JobsOf(Facility facility) => Rules.Jobs.Where(j => j.Facility == facility.Kind);

        // ── 수입 ─────────────────────────────

        private double OrderShare(NationCity city) => Rules.OrderFloor + (1 - Rules.OrderFloor) * city.Order / 100;

        /// <summary>그 도시에 있는 장수의 특기 가운데 가장 큰 배율. 없으면 1</summary>
        /// <param name="moved">다른 도시로 옮긴 것으로 칠 장수</param>
        /// <param name="to">그 장수들이 옮겨 간 도시</param>
        private double TraitFactor(NationCity city, string key, IReadOnlyCollection<Steward> moved = null, string to = null) =>
            Stewards.Where(s => (moved != null && moved.Contains(s) ? to : s.CityId) == city.Id).Select(s => s.Officer.Trait.Params.Find(key)?.AsDouble ?? 1).DefaultIfEmpty(1).Max();

        private double Bonus(Site site, Facility facility, NationCity city, Func<Site, Facility> at) =>
            1 + Rules.Links.Where(l => l.Facility == facility.Kind && site.Plot.Neighbors.Any(n => at(city.Sites[n])?.Kind == l.With)).Sum(l => l.Bonus);

        private int GoldOf(NationCity city, Func<Site, Facility> at, IReadOnlyCollection<Steward> moved = null, string to = null) =>
            Round(OrderShare(city) * TraitFactor(city, "goldFoodYieldMultiplier", moved, to)
            * (Rules.CityGold + city.Sites.Where(s => at(s) != null).Sum(s => at(s).MonthlyGold * Bonus(s, at(s), city, at))));

        private int HarvestOf(NationCity city, Func<Site, Facility> at, IReadOnlyCollection<Steward> moved = null, string to = null) =>
            Round(OrderShare(city) * TraitFactor(city, "goldFoodYieldMultiplier", moved, to)
            * (Rules.CityHarvest + city.Sites.Where(s => at(s) != null)
                .Sum(s => at(s).Harvest * Bonus(s, at(s), city, at) * (s.Plot.Land == LandKind.Waterside ? Rules.RiversideHarvest : 1))));

        private static Facility Standing(Site site) => site.Built ? site.Facility : null;

        /// <summary>하고 있는 공사가 모두 끝난 모습. 장수가 빠져 멈춘 공사는 치지 않는다.</summary>
        private Func<Site, Facility> Coming(NationCity city) => site => TaskAt(city.Id, site.Plot.Index)?.Into ?? Standing(site);

        private static int Round(double value) => (int)Math.Floor(value + .5);

        /// <summary>다음 수확까지 그 도시의 병사가 먹을 병량. 나가 있는 부대에는 이것을 남기고 보낸다 (규칙서 RL-460).</summary>
        internal int Kept(NationCity city) => Eaten(city) * TurnsTo(d => d.IsHarvest);

        private int Eaten(NationCity city) => (int)Math.Ceiling(city.Troops / Rules.TroopsPerFood);

        private int TurnsTo(Func<GameDate, bool> day)
        {
            int turns = 1;
            while (!day(Date.Plus(turns))) turns++;
            return turns;
        }

        public Ledger LedgerOf(NationCity city)
        {
            int harvest = TurnsTo(d => d.IsHarvest), eaten = Eaten(city);
            return new Ledger
            {
                MonthlyGold = GoldOf(city, Standing), Harvest = HarvestOf(city, Standing), Eaten = eaten, TurnsToPay = TurnsTo(d => d.IsPayday), TurnsToHarvest = harvest,
                Lasts = city.Food >= eaten * harvest,
            };
        }

        /// <summary>그 땅의 시설이 지금 이어져 나아지고 있는 것</summary>
        public IReadOnlyList<LinkMade> LinksAt(NationCity city, Site site)
        {
            var made = new List<LinkMade>();
            if (!site.Built) return made;
            foreach (Link link in Rules.Links)
            {
                if (link.Facility == site.Facility.Kind)
                {
                    int partner = site.Plot.Neighbors.Where(n => Standing(city.Sites[n])?.Kind == link.With).DefaultIfEmpty(-1).First();
                    if (partner >= 0) made.Add(new LinkMade { Link = link, Plot = site.Plot.Index, Partner = partner });
                }
                if (link.With == site.Facility.Kind)
                    made.AddRange(site.Plot.Neighbors.Where(n => Standing(city.Sites[n])?.Kind == link.Facility).Select(n => new LinkMade { Link = link, Plot = n, Partner = site.Plot.Index }));
            }
            return made;
        }

        // ── 짓기 ─────────────────────────────

        /// <summary>지으면 드는 것과 늘어나는 수입. 짓는 중인 시설도 완성된 것으로 보고 견준다.</summary>
        public CivicPlan PlanBuild(string cityId, int plot, string facilityId, IReadOnlyList<string> officerIds)
        {
            NationCity city = City(cityId);
            Site site = city.Sites[plot];
            Facility facility = Find(facilityId);
            Func<Site, Facility> coming = Coming(city);
            Facility Now(Site s) => coming(s)?.Kind;
            var links = new List<LinkMade>();
            foreach (Link link in Rules.Links)
            {
                if (link.Facility == facility && site.Plot.Neighbors.Where(n => Now(city.Sites[n]) == link.With).DefaultIfEmpty(-1).First() is int partner && partner >= 0)
                    links.Add(new LinkMade { Link = link, Plot = plot, Partner = partner });
                if (link.With == facility)
                    links.AddRange(site.Plot.Neighbors.Where(n => Now(city.Sites[n]) == link.Facility && city.Sites[n].Plot.Neighbors.All(m => Now(city.Sites[m]) != link.With))
                        .Select(n => new LinkMade { Link = link, Plot = n, Partner = plot }));
            }
            CivicPlan plan = PlanWork(city, site, facility, facility.Gold, facility.Work, officerIds,
                site.Facility != null ? "이미 시설이 있습니다." : !facility.Land.Contains(site.Plot.Land) ? $"{Korean.Topic(facility.Name)} 이 땅에 지을 수 없습니다." : null);
            plan.Links = links;
            return plan;
        }

        /// <summary>짓기, 키우기, 이어서 하기에 함께 쓰는 계산</summary>
        /// <param name="wrong">장수와 금을 따지기 전에 이미 안 되는 이유</param>
        private CivicPlan PlanWork(NationCity city, Site site, Facility into, int gold, double work, IReadOnlyList<string> officerIds, string wrong)
        {
            Func<Site, Facility> now = Coming(city);
            Facility Then(Site s) => s == site ? into : now(s);
            List<Steward> hands = Hands(officerIds);
            bool travels = Travels(city, hands);
            return new CivicPlan
            {
                Error = wrong ?? (hands.Count > Rules.MostHands ? $"장수는 {Rules.MostHands}명까지 맡길 수 있습니다." : Trouble(city, gold, hands)),
                Gold = gold, Travels = travels, Turns = hands.Count == 0 ? 0 : (travels ? 1 : 0) + (int)Math.Ceiling(work / Pace(hands) - 1e-9),
                MonthlyGold = GoldOf(city, Then, hands, city.Id) - GoldOf(city, now), Harvest = HarvestOf(city, Then, hands, city.Id) - HarvestOf(city, now),
                Left = Leaving(hands, city.Id),
            };
        }

        /// <summary>다른 도시에서 오느라 한 턴이 더 드는지. 역참이 있으면 들지 않는다 (규칙서 RL-510).</summary>
        private static bool Travels(NationCity city, IEnumerable<Steward> hands) => hands.Any(h => h.CityId != city.Id) && !city.Sites.Any(s => Standing(s)?.Welcomes == true);

        /// <summary>키우려면 이웃에 있어야 하는 시설. 하나만 있으면 된다.</summary>
        public IEnumerable<Facility> Partners(Facility facility) => Rules.Links.Where(l => l.Facility == facility.Kind).Select(l => l.With);

        /// <summary>지금 키울 수 없는 까닭 (규칙서 RL-518). 장수와 금은 따지지 않는다. 키울 수 있으면 null</summary>
        public string Ungrowable(NationCity city, Site site)
        {
            Facility grown = Standing(site)?.Grown;
            if (grown == null) return "키울 수 없는 시설입니다.";
            if (TaskAt(city.Id, site.Plot.Index) != null || site.Halt != null) return "이미 키우고 있습니다.";
            List<Facility> partners = Partners(grown).ToList();
            if (!site.Plot.Neighbors.Any(n => partners.Contains(Standing(city.Sites[n])?.Kind)))
                return $"이웃한 땅에 {Korean.Subject(Korean.Or(partners.Select(p => p.Name)))} 있어야 합니다.";
            return city.Order < Rules.GrowOrder ? $"치안이 {Rules.GrowOrder} 이상이어야 합니다. 지금은 {city.Order}입니다." : null;
        }

        /// <summary>시설을 키우면 드는 것과 늘어나는 수입 (규칙서 RL-518)</summary>
        public CivicPlan PlanGrow(string cityId, int plot, IReadOnlyList<string> officerIds)
        {
            NationCity city = City(cityId);
            Site site = city.Sites[plot];
            Facility grown = Standing(site)?.Grown;
            string wrong = Ungrowable(city, site);
            return grown == null ? new CivicPlan { Error = wrong } : PlanWork(city, site, grown, grown.Gold, grown.Work, officerIds, wrong);
        }

        /// <returns>맡길 수 없으면 그 이유, 맡겼으면 null</returns>
        public string Grow(string cityId, int plot, IReadOnlyList<string> officerIds)
        {
            CivicPlan plan = PlanGrow(cityId, plot, officerIds);
            Facility grown = City(cityId).Sites[plot].Facility?.Grown;
            return plan.Error ?? Begin(City(cityId), plan, Work(plot, grown, grown.Work, officerIds));
        }

        /// <summary>멈춘 공사를 이어서 하면 드는 것과 늘어나는 수입 (규칙서 RL-519). 금은 들지 않는다.</summary>
        public CivicPlan PlanResume(string cityId, int plot, IReadOnlyList<string> officerIds)
        {
            NationCity city = City(cityId);
            Site site = city.Sites[plot];
            return site.Halt == null ? new CivicPlan { Error = "멈춘 공사가 없습니다." } : PlanWork(city, site, site.Halt.Into, 0, site.Halt.Left, officerIds, null);
        }

        /// <returns>맡길 수 없으면 그 이유, 맡겼으면 null</returns>
        public string Resume(string cityId, int plot, IReadOnlyList<string> officerIds)
        {
            CivicPlan plan = PlanResume(cityId, plot, officerIds);
            if (plan.Error != null) return plan.Error;
            Site site = City(cityId).Sites[plot];
            Undertaking task = Work(plot, site.Halt.Into, site.Halt.Left, officerIds);
            task.From = site.Halt;
            site.Halt = null;
            return Begin(City(cityId), plan, task);
        }

        private Undertaking Work(int plot, Facility into, double left, IReadOnlyList<string> officerIds)
        {
            List<Steward> hands = Hands(officerIds).OrderByDescending(h => h.Officer.Stats.Politics).ToList();
            return new Undertaking { Plot = plot, Into = into, Hands = hands, Left = left, Pace = Pace(hands) };
        }

        private List<(NationCity, int, int)> Leaving(IReadOnlyCollection<Steward> hands, string to) => hands.Where(h => h.CityId != to).Select(h => City(h.CityId)).Distinct()
            .Select(c => (c, GoldOf(c, Standing) - GoldOf(c, Standing, hands, to), HarvestOf(c, Standing) - HarvestOf(c, Standing, hands, to))).Where(x => x.Item2 + x.Item3 > 0).ToList();

        /// <summary>이미 선 시설이 도시의 수입에 보태는 몫. 이웃을 이어 주는 몫도 들어 있어, 허물면 그만큼 줄어든다.</summary>
        public (int MonthlyGold, int Harvest) Worth(string cityId, int plot)
        {
            NationCity city = City(cityId);
            Facility Without(Site s) => s.Plot.Index == plot ? null : Standing(s);
            return (GoldOf(city, Standing) - GoldOf(city, Without), HarvestOf(city, Standing) - HarvestOf(city, Without));
        }

        /// <returns>맡길 수 없으면 그 이유, 맡겼으면 null</returns>
        public string Build(string cityId, int plot, string facilityId, IReadOnlyList<string> officerIds)
        {
            CivicPlan plan = PlanBuild(cityId, plot, facilityId, officerIds);
            if (plan.Error != null) return plan.Error;
            Facility facility = City(cityId).Sites[plot].Facility = Find(facilityId);
            return Begin(City(cityId), plan, Work(plot, facility, facility.Work, officerIds));
        }

        /// <summary>열흘에 하는 일의 양. 정치가 가장 높은 장수가 다 보태고 나머지는 거든다 (규칙서 RL-509).</summary>
        private double Pace(IEnumerable<Steward> hands) =>
            hands.Select(h => h.Officer.Stats.Politics).OrderByDescending(p => p).Select((p, i) => i == 0 ? p : p * Rules.Helper).Sum();

        // ── 일 맡기기 ─────────────────────────────

        /// <param name="plot">일할 시설이 선 땅. 도시 전체의 일이면 null</param>
        public CivicPlan PlanJob(string cityId, int? plot, string jobId, string officerId)
        {
            NationCity city = City(cityId);
            Job job = Rules.Jobs.First(j => j.Id == jobId);
            Site site = plot.HasValue ? city.Sites[plot.Value] : null;
            List<Steward> hands = Hands(officerId == null ? new string[0] : new[] { officerId });
            bool travels = Travels(city, hands), ready = job.Facility == (site == null ? null : Standing(site)?.Kind);
            double amount = job.Amount * (hands.Count == 0 ? 1 : .5 + Civics.Of(job.Talent, hands[0].Officer.Stats) / 100.0);
            if (site != null && ready) amount *= Bonus(site, job.Facility, city, Standing);
            if (job.Yield == Yield.Troops) amount *= OrderShare(city) * TraitFactor(city, "recruitMultiplier", hands, cityId);
            else if (job.Yield != Yield.Order && job.Yield != Yield.Morale) amount *= TraitFactor(city, "weaponYieldMultiplier", hands, cityId);
            if (job.Single) amount = 1;
            return new CivicPlan
            {
                Error = !ready ? $"{Korean.Subject(job.Facility?.Name ?? "도시")} 있어야 합니다." : TaskAt(cityId, plot) != null ? "이미 일을 하고 있습니다."
                    : job.Yield == Yield.Order && city.Order >= 100 ? "치안이 더 오르지 않습니다."
                    : job.Yield == Yield.Morale && city.Troops == 0 ? "훈련할 병사가 없습니다." : job.Yield == Yield.Morale && city.Morale >= 100 ? "기력이 더 오르지 않습니다." : Trouble(city, job.Gold, hands),
                Gold = job.Gold, Travels = travels, Turns = (int)Math.Ceiling(job.Turns / Pace(city, job, hands) - 1e-9) + (travels ? 1 : 0), OrderLoss = job.Order, Left = Leaving(hands, cityId),
                Amount = job.Yield == Yield.Order ? Math.Min(100 - city.Order, Round(amount)) : job.Yield == Yield.Morale ? Math.Min(100 - city.Morale, Round(amount)) : job.Single ? 1 : Round(amount / 10) * 10,
            };
        }

        /// <summary>열흘에 나아가는 일의 양. 하나씩 만드는 일은 솜씨가 좋을수록 빨리 끝나고, 다른 일은 많이 얻는다.</summary>
        private double Pace(NationCity city, Job job, IReadOnlyList<Steward> hands) => !job.Single || hands.Count == 0 ? 1
            : (.5 + Civics.Of(job.Talent, hands[0].Officer.Stats) / 100.0) * TraitFactor(city, "weaponYieldMultiplier", hands, city.Id);

        /// <returns>맡길 수 없으면 그 이유, 맡겼으면 null</returns>
        public string Begin(string cityId, int? plot, string jobId, string officerId)
        {
            CivicPlan plan = PlanJob(cityId, plot, jobId, officerId);
            if (plan.Error != null) return plan.Error;
            Job job = Rules.Jobs.First(j => j.Id == jobId);
            List<Steward> hands = Hands(new[] { officerId });
            return Begin(City(cityId), plan, new Undertaking { Plot = plot, Job = job, Hands = hands, Left = job.Turns, Pace = Pace(City(cityId), job, hands) });
        }

        // ── 장수 자동 고르기 (규칙서 RL-517) ─────────────────────────────

        /// <summary>그 시설을 지을 장수를 도시에 남은 할 일에 맞춰 고른다.</summary>
        public Advice AdviseBuild(string cityId, int plot, string facilityId) => AdviseWork(City(cityId), plot, Find(facilityId).Gold, Find(facilityId).Work, "짓습니다");

        /// <summary>그 시설을 키울 장수를 고른다.</summary>
        public Advice AdviseGrow(string cityId, int plot) =>
            City(cityId).Sites[plot].Facility?.Grown is Facility grown ? AdviseWork(City(cityId), plot, grown.Gold, grown.Work, "키웁니다") : new Advice();

        /// <summary>멈춘 공사를 이어서 할 장수를 고른다.</summary>
        public Advice AdviseResume(string cityId, int plot) =>
            City(cityId).Sites[plot].Halt is Halt halt ? AdviseWork(City(cityId), plot, 0, halt.Left, "일합니다") : new Advice();

        private Advice AdviseWork(NationCity city, int plot, int gold, double work, string verb)
        {
            List<Steward> idle = Idle(city.Id);
            if (idle.Count == 0) return Borrow(city, Talent.Politics);
            int left = city.Gold - gold;
            Steward guard = Guard(city, idle, left);
            List<Steward> free = idle.Where(s => s != guard).ToList();
            int others = Waiting(city, plot, left - (guard == null ? 0 : Patrol.Gold));
            // 금이 모자라 아직 지을 수 없으면 한 명만 골라 걸리는 턴을 보여 준다.
            int most = left < 0 ? 1 : Math.Max(1, Math.Min(Rules.MostHands, free.Count - others));
            int Turns(IEnumerable<Steward> hands) => (int)Math.Ceiling(work / Pace(hands) - 1e-9);
            List<Steward> chosen = Groups(free, most).OrderBy(Turns).ThenBy(g => g.Count).ThenBy(g => g.Sum(s => s.Officer.Stats.Politics)).First();
            List<Steward> rest = free.Except(chosen).OrderByDescending(s => s.Officer.Stats.Politics).ToList();
            string who = Names(chosen), why;
            if (left < 0) why = null;
            else if (idle.Count == 1) why = Only(city, idle[0], left);
            else
            {
                if (chosen.Count > 1)
                    why = $"{(others > 0 ? "할 일보다 장수가 많아" : "지금 할 수 있는 다른 일이 없어")} {Korean.Subject(who)} 함께 {verb}. 혼자보다 {free.Min(s => Turns(new[] { s })) - Turns(chosen)}턴 빠릅니다.";
                else if (rest.Count == 0) why = $"{Korean.Subject(who)} 혼자 맡습니다.";
                else if (rest.FirstOrDefault(s => s.Officer.Stats.Politics > chosen[0].Officer.Stats.Politics && Turns(new[] { s }) == Turns(chosen)) is Steward able)
                    why = $"{Korean.Subject(who)} 맡아도 같은 턴에 끝나서, 정치가 더 높은 {Korean.Object(able.Officer.Name)} 아껴 둡니다.";
                else if (others > 0) why = $"{Korean.Subject(who)} 혼자 맡습니다. 다른 할 일이 있어 {Korean.Object(rest.Count <= 2 ? Names(rest) : $"나머지 {rest.Count}명")} 남겨 둡니다.";
                else why = $"{Korean.Subject(who)} 혼자 맡습니다. 다른 장수가 거들어도 빨라지지 않습니다.";
                why += Kept(guard);
            }
            return new Advice { OfficerIds = Ids(chosen), Reason = why };
        }

        /// <summary>그 일을 맡을 장수를 고른다.</summary>
        public Advice AdviseJob(string cityId, string jobId)
        {
            NationCity city = City(cityId);
            Job job = Rules.Jobs.First(j => j.Id == jobId);
            List<Steward> idle = Idle(cityId);
            if (idle.Count == 0) return Borrow(city, job.Talent);
            int left = city.Gold - job.Gold;
            Steward guard = job == Patrol ? null : Guard(city, idle, left);
            Steward best = Best(idle.Where(s => s != guard), job.Talent);
            return new Advice
            {
                OfficerIds = new[] { best.Officer.Id },
                Reason = left < 0 ? null : idle.Count == 1 ? job == Patrol ? $"{city.Name}에서 쉬는 장수는 {best.Officer.Name}뿐입니다." : Only(city, best, left)
                    : $"{city.Name}에서 쉬는 장수 가운데 {(guard == null ? "이 일을 가장 잘하는 " : "")}{best.Officer.Name}에게 맡깁니다." + Kept(guard),
            };
        }

        private Job Patrol => Rules.Jobs.First(j => j.Yield == Yield.Order);

        private List<Steward> Idle(string cityId) => Stewards.Where(s => s.Task == null && s.CityId == cityId).ToList();

        private static Steward Best(IEnumerable<Steward> from, Talent talent) =>
            from.OrderByDescending(s => Civics.Of(talent, s.Officer.Stats)).ThenBy(s => s.Officer.Stats.Politics).FirstOrDefault();

        private static string[] Ids(IEnumerable<Steward> hands) => hands.OrderByDescending(s => s.Officer.Stats.Politics).Select(s => s.Officer.Id).ToArray();

        private static string Names(IEnumerable<Steward> hands) => string.Join(", ", hands.OrderByDescending(s => s.Officer.Stats.Politics).Select(s => s.Officer.Name));

        private static string Kept(Steward guard) => guard == null ? "" : $" 치안이 낮아 {Korean.Topic(guard.Officer.Name)} 순찰에 남겨 둡니다.";

        private string Only(NationCity city, Steward one, int gold) =>
            $"{city.Name}에서 쉬는 장수는 {one.Officer.Name}뿐입니다." + (Unguarded(city, gold) ? " 치안이 낮으니 순찰을 먼저 보내는 것도 좋습니다." : "");

        private bool Unguarded(NationCity city, int gold) => city.Order < Rules.PatrolBelow && gold >= Patrol.Gold && TaskAt(city.Id, null) == null;

        /// <summary>순찰에 남겨 둘 장수. 남길 까닭이 없거나 쉬는 장수가 하나뿐이면 null</summary>
        private Steward Guard(NationCity city, List<Steward> idle, int gold) => idle.Count > 1 && Unguarded(city, gold) ? Best(idle, Talent.Might) : null;

        /// <summary>남은 금으로 지금 시작할 수 있는 다른 일의 수. 싼 일부터 센다.</summary>
        private int Waiting(NationCity city, int plot, int gold)
        {
            int count = 0;
            int Cost(Site s) => s.Facility == null ? Choices(s).Min(f => f.Gold) : TaskAt(city.Id, s.Plot.Index) != null ? -1 : s.Halt != null ? 0
                : s.Facility.Grown != null ? Ungrowable(city, s) == null ? s.Facility.Grown.Gold : -1 : JobsOf(s.Facility).Select(j => j.Gold).DefaultIfEmpty(-1).Min();
            IEnumerable<int> costs = city.Sites.Where(s => s.Plot.Index != plot).Select(Cost).Where(c => c >= 0);
            foreach (int cost in costs.OrderBy(c => c))
            {
                gold -= cost;
                if (gold < 0) break;
                count++;
            }
            return count;
        }

        /// <summary>한 명부터 most명까지의 모든 묶음</summary>
        private static IEnumerable<List<Steward>> Groups(List<Steward> from, int most, int start = 0)
        {
            for (int i = start; i < from.Count; i++)
            {
                yield return new List<Steward> { from[i] };
                if (most <= 1) continue;
                foreach (List<Steward> more in Groups(from, most - 1, i + 1))
                {
                    more.Insert(0, from[i]);
                    yield return more;
                }
            }
        }

        /// <summary>다른 도시에서 한 명을 부른다. 그 도시에 쉬는 장수가 남고 수입도 줄지 않을 때만 부른다.</summary>
        private Advice Borrow(NationCity city, Talent talent)
        {
            Steward one = Best(Stewards.Where(s => s.Task == null && Idle(s.CityId).Count > 1 && Leaving(new[] { s }, city.Id).Count == 0), talent);
            return one == null ? new Advice { Reason = Stewards.Any(s => s.Task == null) ? $"{city.Name}에 쉬는 장수가 없습니다. 다른 도시에서 부르려면 직접 고르세요." : null }
                : new Advice { OfficerIds = new[] { one.Officer.Id }, Reason = $"{city.Name}에 쉬는 장수가 없어 {City(one.CityId).Name}에 있는 {Korean.Object(one.Officer.Name)} 부릅니다. {(Travels(city, new[] { one }) ? "오는 데 한 턴이 더 걸립니다." : "역참이 있어 바로 일을 시작합니다.")}" };
        }

        private string Begin(NationCity city, CivicPlan plan, Undertaking task)
        {
            city.Gold -= plan.Gold;
            task.Gold = plan.Gold;
            task.Fresh = true;
            task.CityId = city.Id;
            task.Travel = plan.Travels ? 1 : 0;
            task.Amount = plan.Amount;
            foreach (Steward hand in task.Hands) hand.Task = task;
            _tasks.Add(task);
            return null;
        }

        private List<Steward> Hands(IEnumerable<string> officerIds) => officerIds.Distinct().Select(id => Stewards.First(s => s.Officer.Id == id)).ToList();

        private static string Trouble(NationCity city, int gold, List<Steward> hands) => hands.Count == 0 ? "맡길 장수를 고르세요."
            : hands.FirstOrDefault(h => h.Task != null) is Steward busy ? $"{Korean.Topic(busy.Officer.Name)} 다른 일을 하고 있습니다."
            : city.Gold < gold ? $"금이 {gold - city.Gold:N0} 모자랍니다." : null;

        /// <summary>
        /// 하던 일을 그만둔다 (규칙서 RL-513). 이번 턴에 맡긴 일이면 금을 돌려받고 맡기기 전으로 돌아간다.
        /// 그 뒤에는 금이 돌아오지 않는다. 짓던 시설은 사라지고, 키우던 시설은 그대로 남는다.
        /// </summary>
        public void Stop(Undertaking task)
        {
            if (!_tasks.Remove(task)) return;
            foreach (Steward hand in task.Hands) hand.Task = null;
            if (task.Fresh) City(task.CityId).Gold += task.Gold;
            if (task.Into == null) return;
            Site site = City(task.CityId).Sites[task.Plot.Value];
            if (task.Fresh && task.From != null) site.Halt = task.From;
            else if (!site.Built) site.Facility = null;
        }

        /// <summary>짓거나 키우는 일에서 장수만 뺀다. 한 만큼은 땅에 남는다 (규칙서 RL-519).</summary>
        public void Withdraw(Undertaking task)
        {
            if (task.Into == null || !_tasks.Remove(task)) return;
            foreach (Steward hand in task.Hands) hand.Task = null;
            City(task.CityId).Sites[task.Plot.Value].Halt = new Halt { Into = task.Into, Left = task.Left };
        }

        /// <summary>지은 시설을 허문다. 그 시설에 맡긴 일도 그만둔다.</summary>
        public void Demolish(string cityId, int plot)
        {
            Undertaking task = TaskAt(cityId, plot);
            if (task != null) Stop(task);
            Site site = City(cityId).Sites[plot];
            site.Facility = null;
            site.Built = false;
            site.Halt = null;
        }

        // ── 열흘 ─────────────────────────────

        /// <summary>열흘이 간다 (규칙서 RL-514). 일이 나아가고, 병사가 먹고, 날이 되면 금과 병량이 들어온다.</summary>
        public IReadOnlyList<CivicEvent> Pass()
        {
            var events = new List<CivicEvent>();
            Date = Date.Plus(1);
            foreach (Undertaking task in _tasks.ToList()) Work(task, events);
            foreach (NationCity city in Cities)
            {
                Feed(city, events);
                int regen = Stewards.Where(s => s.CityId == city.Id).Sum(s => s.Officer.Trait.Params.Find("cityOrderRegen")?.AsInt ?? 0);
                int gold = GoldOf(city, Standing), food = HarvestOf(city, Standing);
                if (Date.IsPayday)
                {
                    city.Gold += gold;
                    events.Add(new CivicEvent { Kind = CivicEventKind.Pay, CityId = city.Id, Amount = gold, Text = $"{city.Name}에 금 {Korean.Subject(gold.ToString("N0"))} 들어왔습니다." });
                }
                if (Date.IsHarvest)
                {
                    city.Food += food;
                    events.Add(new CivicEvent { Kind = CivicEventKind.Harvest, CityId = city.Id, Amount = food, Text = $"{city.Name}에서 병량 {Korean.Object(food.ToString("N0"))} 거두었습니다." });
                }
                city.Order = Clamp(city.Order + regen - (Date.IsPayday ? Rules.OrderDrift : 0));
                city.Mend(Rules.War.WallRepair);
                if (Date.IsPayday && city.Order < Rules.BanditsBelow && _rng.Chance((Rules.BanditsBelow - city.Order) * Rules.BanditsPerPoint)) Raid(city, events);
            }
            return events;
        }

        private void Work(Undertaking task, List<CivicEvent> events)
        {
            task.Fresh = false;
            foreach (Steward hand in task.Hands) hand.CityId = task.CityId;
            if (task.Travel > 0)
            {
                task.Travel--;
                return;
            }
            task.Left -= task.Pace;
            if (task.Left > 1e-9) return;
            _tasks.Remove(task);
            foreach (Steward hand in task.Hands) hand.Task = null;
            NationCity city = City(task.CityId);
            string who = task.Hands[0].Officer.Name;
            if (task.Job == null)
            {
                Site site = city.Sites[task.Plot.Value];
                string from = site.Facility.Name;
                bool grown = site.Facility != task.Into;
                site.Facility = task.Into;
                site.Built = true;
                if (grown)
                {
                    events.Add(new CivicEvent { Kind = CivicEventKind.Grown, CityId = city.Id, Plot = task.Plot, Text = $"{Korean.Subject(who)} {city.Name}의 {Korean.Object(from)} {Korean.Toward(task.Into.Name)} 키웠습니다." });
                    return;
                }
                events.Add(new CivicEvent { Kind = CivicEventKind.Built, CityId = city.Id, Plot = task.Plot, Text = $"{Korean.Subject(who)} {city.Name}에 {Korean.Object(site.Facility.Name)} 다 지었습니다." });
                return;
            }
            string got;
            if (task.Job.Yield == Yield.Troops)
            {
                int morale = MoraleWith(city, task.Amount);
                city.Troops += task.Amount;
                city.Order = Clamp(city.Order - task.Job.Order);
                got = $"병사 {task.Amount:N0}명을 모았습니다." + (morale < city.Morale ? $" 병사의 기력이 {city.Morale}에서 {Korean.Toward(morale.ToString())} 내려갔습니다." : "");
                city.Morale = morale;
            }
            else if (task.Job.Yield == Yield.Morale)
            {
                int before = city.Morale;
                city.Morale = Clamp(city.Morale + task.Amount);
                got = $"병사를 훈련해 기력이 {city.Morale - before} 올랐습니다.";
            }
            else if (task.Job.Yield == Yield.Order)
            {
                int before = city.Order;
                city.Order = Clamp(city.Order + task.Amount);
                got = $"순찰을 돌아 치안이 {city.Order - before} 올랐습니다.";
            }
            else
            {
                Branch branch = (Branch)Enum.Parse(typeof(Branch), task.Job.Yield.ToString());
                city.Stock[branch] += task.Amount;
                got = branch.IsEngine() ? $"{(branch == Branch.Ram ? "충차" : "정란")} 한 대를 만들었습니다." : $"{(branch == Branch.Spear ? "창" : branch == Branch.Halberd ? "극" : branch == Branch.Bow ? "노" : "군마")} {task.Amount:N0}{(branch == Branch.Cavalry ? "마리를 길렀습니다." : "자루를 만들었습니다.")}";
            }
            events.Add(new CivicEvent { Kind = CivicEventKind.Done, CityId = city.Id, Plot = task.Plot, Amount = task.Amount, Text = $"{Korean.Subject(who)} {city.Name}에서 {got}" });
        }

        private void Feed(NationCity city, List<CivicEvent> events)
        {
            int eaten = Eaten(city);
            if (city.Food >= eaten)
            {
                city.Food -= eaten;
                return;
            }
            int lost = Round(city.Troops * Rules.Desertion);
            city.Food = 0;
            city.Troops -= lost;
            city.Order = Clamp(city.Order - Rules.HungerOrder);
            events.Add(new CivicEvent { Kind = CivicEventKind.Hunger, CityId = city.Id, Amount = lost, Text = $"{city.Name}에 병량이 떨어져 병사 {lost:N0}명이 달아났습니다." });
        }

        private void Raid(NationCity city, List<CivicEvent> events)
        {
            int gold = Round(city.Gold * Rules.BanditsTake), food = Round(city.Food * Rules.BanditsTake);
            city.Gold -= gold;
            city.Food -= food;
            events.Add(new CivicEvent { Kind = CivicEventKind.Bandits, CityId = city.Id, Amount = gold, Text = $"{city.Name}에 도적이 들어 금 {gold:N0}, 병량 {Korean.Object(food.ToString("N0"))} 빼앗겼습니다." });
        }

        /// <summary>새 병사가 섞인 뒤의 기력 (규칙서 RL-434)</summary>
        public int MoraleWith(NationCity city, int recruits) =>
            city.Troops + recruits == 0 ? city.Morale : Round((city.Morale * (double)city.Troops + Rules.War.RecruitMorale * recruits) / (city.Troops + recruits));

        private static int Clamp(int order) => Math.Max(0, Math.Min(100, order));
    }
}
