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
    }

    public sealed class NationCity
    {
        public WorldCity Place { get; internal set; }
        public CityLand Land { get; internal set; }
        public int Gold { get; internal set; }
        public int Food { get; internal set; }
        public int Troops { get; internal set; }
        /// <summary>치안 (0~100)</summary>
        public int Order { get; internal set; }
        public IReadOnlyDictionary<Branch, int> Weapons => Stock;
        public IReadOnlyList<Site> Sites { get; internal set; }

        internal readonly Dictionary<Branch, int> Stock = new Dictionary<Branch, int>();

        public string Id => Place.Id;
        public string Name => Place.Name;
    }

    /// <summary>나라 살림을 맡을 수 있는 장수. 전장에 나간 장수는 들어 있지 않다.</summary>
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
        /// <summary>시설을 짓는 일이면 null</summary>
        public Job Job { get; internal set; }
        public IReadOnlyList<Steward> Hands { get; internal set; }
        /// <summary>장수가 그 도시에 닿기까지 남은 턴</summary>
        public int Travel { get; internal set; }
        /// <summary>끝나면 얻는 양. 맡길 때 정해진다.</summary>
        public int Amount { get; internal set; }

        internal double Left, Pace;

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

    public enum CivicEventKind { Built, Done, Pay, Harvest, Bandits, Hunger }

    public sealed class CivicEvent
    {
        public CivicEventKind Kind;
        public string CityId;
        public int? Plot;
        public int Amount;
        public string Text;
    }

    /// <summary>
    /// 한 나라의 살림 (규칙서 5장, DC-44). 전투와 서로를 모르며, 화면이 한 턴에 한 번 Pass를 부른다.
    /// 다른 나라의 살림은 들어 있지 않다.
    /// </summary>
    public sealed class Nation
    {
        private readonly List<Undertaking> _tasks = new List<Undertaking>();
        private readonly Rng _rng;

        public Civics Rules { get; }
        public string FactionId { get; }
        public GameDate Date { get; private set; }
        public IReadOnlyList<NationCity> Cities { get; }
        public IReadOnlyList<Steward> Stewards { get; }
        public IReadOnlyList<Undertaking> Tasks => _tasks;

        /// <param name="readFile">파일 이름을 받아 내용을 돌려준다.</param>
        /// <param name="officers">장수 전체</param>
        public Nation(Func<string, string> readFile, WorldMap map, IReadOnlyList<Officer> officers, uint seed, string file = "nation-196.json")
        {
            JsonValue json = JsonValue.Parse(readFile(file));
            Rules = Civics.Read(JsonValue.Parse(readFile("civics.json")));
            _rng = Rng.FromSeed(seed);
            FactionId = json["factionId"].AsString;
            Date = new GameDate(json["year"].AsInt, json["month"].AsInt, json["decade"].AsInt);
            var cities = new List<NationCity>();
            var stewards = new List<Steward>();
            foreach (JsonValue c in json["cities"].Items)
            {
                string id = c["id"].AsString;
                WorldCity place = map.Cities.FirstOrDefault(x => x.Id == id) ?? throw new FormatException($"나라 살림: 모르는 도시 {id}");
                if (place.FactionId != FactionId) throw new FormatException($"나라 살림: {place.Name}은(는) {FactionId}의 도시가 아니다");
                var land = new CityLand(map, place);
                var city = new NationCity
                {
                    Place = place, Land = land, Gold = c["gold"].AsInt, Food = c["food"].AsInt, Troops = c["troops"].AsInt, Order = c["order"].AsInt,
                    Sites = land.Plots.Select(p => new Site { Plot = p }).ToList(),
                };
                foreach (Branch branch in new[] { Branch.Spear, Branch.Halberd, Branch.Bow, Branch.Cavalry })
                    city.Stock[branch] = c["weapons"][branch.ToString().ToLowerInvariant()].AsInt;
                foreach (JsonValue f in c["facilities"].Items) Settle(city, Find(f.AsString));
                cities.Add(city);
                stewards.AddRange(c["officerIds"].Items.Select(o => new Steward
                {
                    Officer = officers.FirstOrDefault(x => x.Id == o.AsString) ?? throw new FormatException($"나라 살림: 모르는 장수 {o.AsString}"), CityId = id,
                }));
            }
            Cities = cities;
            Stewards = stewards;
        }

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
        public IEnumerable<Facility> Choices(Site site) => Rules.Facilities.Where(f => f.Land.Contains(site.Plot.Land));

        /// <summary>그 시설에서 맡길 수 있는 일</summary>
        public IEnumerable<Job> JobsOf(Facility facility) => Rules.Jobs.Where(j => j.Facility == facility);

        // ── 수입 ─────────────────────────────

        private double OrderShare(NationCity city) => Rules.OrderFloor + (1 - Rules.OrderFloor) * city.Order / 100;

        /// <summary>그 도시에 있는 장수의 특기 가운데 가장 큰 배율. 없으면 1</summary>
        /// <param name="moved">다른 도시로 옮긴 것으로 칠 장수</param>
        /// <param name="to">그 장수들이 옮겨 간 도시</param>
        private double TraitFactor(NationCity city, string key, IReadOnlyCollection<Steward> moved = null, string to = null) =>
            Stewards.Where(s => (moved != null && moved.Contains(s) ? to : s.CityId) == city.Id).Select(s => s.Officer.Trait.Params.Find(key)?.AsDouble ?? 1).DefaultIfEmpty(1).Max();

        private double Bonus(Site site, Facility facility, NationCity city, Func<Site, Facility> at) =>
            1 + Rules.Links.Where(l => l.Facility == facility && site.Plot.Neighbors.Any(n => at(city.Sites[n]) == l.With)).Sum(l => l.Bonus);

        private int GoldOf(NationCity city, Func<Site, Facility> at, IReadOnlyCollection<Steward> moved = null, string to = null) =>
            Round(OrderShare(city) * TraitFactor(city, "goldFoodYieldMultiplier", moved, to)
            * (Rules.CityGold + city.Sites.Where(s => at(s) != null).Sum(s => at(s).MonthlyGold * Bonus(s, at(s), city, at))));

        private int HarvestOf(NationCity city, Func<Site, Facility> at, IReadOnlyCollection<Steward> moved = null, string to = null) =>
            Round(OrderShare(city) * TraitFactor(city, "goldFoodYieldMultiplier", moved, to)
            * (Rules.CityHarvest + city.Sites.Where(s => at(s) != null)
                .Sum(s => at(s).Harvest * Bonus(s, at(s), city, at) * (s.Plot.Land == LandKind.Waterside ? Rules.RiversideHarvest : 1))));

        private static Facility Standing(Site site) => site.Built ? site.Facility : null;

        private static int Round(double value) => (int)Math.Floor(value + .5);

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
                if (link.Facility == site.Facility)
                {
                    int partner = site.Plot.Neighbors.Where(n => Standing(city.Sites[n]) == link.With).DefaultIfEmpty(-1).First();
                    if (partner >= 0) made.Add(new LinkMade { Link = link, Plot = site.Plot.Index, Partner = partner });
                }
                if (link.With == site.Facility)
                    made.AddRange(site.Plot.Neighbors.Where(n => Standing(city.Sites[n]) == link.Facility).Select(n => new LinkMade { Link = link, Plot = n, Partner = site.Plot.Index }));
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
            Facility Now(Site s) => s.Facility;
            Facility Then(Site s) => s == site ? facility : s.Facility;
            var links = new List<LinkMade>();
            foreach (Link link in Rules.Links)
            {
                if (link.Facility == facility && site.Plot.Neighbors.Where(n => Now(city.Sites[n]) == link.With).DefaultIfEmpty(-1).First() is int partner && partner >= 0)
                    links.Add(new LinkMade { Link = link, Plot = plot, Partner = partner });
                if (link.With == facility)
                    links.AddRange(site.Plot.Neighbors.Where(n => Now(city.Sites[n]) == link.Facility && city.Sites[n].Plot.Neighbors.All(m => Now(city.Sites[m]) != link.With))
                        .Select(n => new LinkMade { Link = link, Plot = n, Partner = plot }));
            }
            List<Steward> hands = Hands(officerIds);
            bool travels = hands.Any(h => h.CityId != cityId);
            return new CivicPlan
            {
                Error = site.Facility != null ? "이미 시설이 있습니다." : !facility.Land.Contains(site.Plot.Land) ? $"{Korean.Topic(facility.Name)} 이 땅에 지을 수 없습니다."
                    : hands.Count > Rules.MostHands ? $"장수는 {Rules.MostHands}명까지 맡길 수 있습니다." : Trouble(city, facility.Gold, hands),
                Gold = facility.Gold, Travels = travels, Turns = hands.Count == 0 ? 0 : (travels ? 1 : 0) + (int)Math.Ceiling(facility.Work / Pace(hands) - 1e-9),
                MonthlyGold = GoldOf(city, Then, hands, cityId) - GoldOf(city, Now), Harvest = HarvestOf(city, Then, hands, cityId) - HarvestOf(city, Now), Links = links,
                Left = Leaving(hands, cityId),
            };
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
            NationCity city = City(cityId);
            city.Sites[plot].Facility = Find(facilityId);
            List<Steward> hands = Hands(officerIds).OrderByDescending(h => h.Officer.Stats.Politics).ToList();
            Begin(city, plan, new Undertaking { Plot = plot, Hands = hands, Left = Find(facilityId).Work, Pace = Pace(hands) });
            return null;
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
            bool travels = hands.Any(h => h.CityId != cityId), ready = job.Facility == (site == null ? null : Standing(site));
            double amount = job.Amount * (hands.Count == 0 ? 1 : .5 + Civics.Of(job.Talent, hands[0].Officer.Stats) / 100.0);
            if (site != null && ready) amount *= Bonus(site, job.Facility, city, Standing);
            if (job.Yield == Yield.Troops) amount *= OrderShare(city) * TraitFactor(city, "recruitMultiplier", hands, cityId);
            else if (job.Yield != Yield.Order) amount *= TraitFactor(city, "weaponYieldMultiplier", hands, cityId);
            return new CivicPlan
            {
                Error = !ready ? $"{Korean.Subject(job.Facility?.Name ?? "도시")} 있어야 합니다." : TaskAt(cityId, plot) != null ? "이미 일을 하고 있습니다."
                    : job.Yield == Yield.Order && city.Order >= 100 ? "치안이 더 오르지 않습니다." : Trouble(city, job.Gold, hands),
                Gold = job.Gold, Travels = travels, Turns = job.Turns + (travels ? 1 : 0), OrderLoss = job.Order, Left = Leaving(hands, cityId),
                Amount = job.Yield == Yield.Order ? Math.Min(100 - city.Order, Round(amount)) : Round(amount / 10) * 10,
            };
        }

        /// <returns>맡길 수 없으면 그 이유, 맡겼으면 null</returns>
        public string Begin(string cityId, int? plot, string jobId, string officerId)
        {
            CivicPlan plan = PlanJob(cityId, plot, jobId, officerId);
            if (plan.Error != null) return plan.Error;
            Job job = Rules.Jobs.First(j => j.Id == jobId);
            Begin(City(cityId), plan, new Undertaking { Plot = plot, Job = job, Hands = Hands(new[] { officerId }), Left = job.Turns, Pace = 1 });
            return null;
        }

        private void Begin(NationCity city, CivicPlan plan, Undertaking task)
        {
            city.Gold -= plan.Gold;
            task.CityId = city.Id;
            task.Travel = plan.Travels ? 1 : 0;
            task.Amount = plan.Amount;
            foreach (Steward hand in task.Hands) hand.Task = task;
            _tasks.Add(task);
        }

        private List<Steward> Hands(IEnumerable<string> officerIds) => officerIds.Distinct().Select(id => Stewards.First(s => s.Officer.Id == id)).ToList();

        private static string Trouble(NationCity city, int gold, List<Steward> hands) => hands.Count == 0 ? "맡길 장수를 고르세요."
            : hands.FirstOrDefault(h => h.Task != null) is Steward busy ? $"{Korean.Topic(busy.Officer.Name)} 다른 일을 하고 있습니다."
            : city.Gold < gold ? $"금이 {gold - city.Gold:N0} 모자랍니다." : null;

        /// <summary>하던 일을 그만둔다. 짓던 시설은 사라지고 금은 돌아오지 않는다 (규칙서 RL-513).</summary>
        public void Stop(Undertaking task)
        {
            if (!_tasks.Remove(task)) return;
            foreach (Steward hand in task.Hands) hand.Task = null;
            if (task.Job == null) City(task.CityId).Sites[task.Plot.Value].Facility = null;
        }

        /// <summary>지은 시설을 허문다. 그 시설에 맡긴 일도 그만둔다.</summary>
        public void Demolish(string cityId, int plot)
        {
            Undertaking task = TaskAt(cityId, plot);
            if (task != null) Stop(task);
            Site site = City(cityId).Sites[plot];
            site.Facility = null;
            site.Built = false;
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
                if (Date.IsPayday && city.Order < Rules.BanditsBelow && _rng.Chance((Rules.BanditsBelow - city.Order) * Rules.BanditsPerPoint)) Raid(city, events);
            }
            return events;
        }

        private void Work(Undertaking task, List<CivicEvent> events)
        {
            if (task.Travel > 0)
            {
                task.Travel--;
                if (task.Travel == 0) foreach (Steward hand in task.Hands) hand.CityId = task.CityId;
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
                site.Built = true;
                events.Add(new CivicEvent { Kind = CivicEventKind.Built, CityId = city.Id, Plot = task.Plot, Text = $"{Korean.Subject(who)} {city.Name}에 {Korean.Object(site.Facility.Name)} 다 지었습니다." });
                return;
            }
            string got;
            if (task.Job.Yield == Yield.Troops)
            {
                city.Troops += task.Amount;
                city.Order = Clamp(city.Order - task.Job.Order);
                got = $"병사 {task.Amount:N0}명을 모았습니다.";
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
                got = $"{(branch == Branch.Spear ? "창" : branch == Branch.Halberd ? "극" : branch == Branch.Bow ? "노" : "군마")} {task.Amount:N0}{(branch == Branch.Cavalry ? "마리를 길렀습니다." : "자루를 만들었습니다.")}";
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

        private static int Clamp(int order) => Math.Max(0, Math.Min(100, order));
    }
}
