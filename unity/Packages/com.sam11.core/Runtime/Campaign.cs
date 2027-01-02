using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>나라 사이에 벌어진 싸움 하나</summary>
    public sealed class Front
    {
        public string PlaceId { get; internal set; }
        public GameData Data { get; internal set; }
        public Battle Battle { get; internal set; }
        public string AttackerId => Data.Scenario.Objective.AttackerId;
    }

    /// <summary>싸움이 끝나고 남은 것 (규칙서 RL-440, RL-441)</summary>
    public sealed class Aftermath
    {
        public string PlaceId;
        public string WinnerId;
        /// <summary>거점의 주인이 바뀌었는지</summary>
        public bool Taken;
        /// <summary>점령한 도시의 지금 살림. 내 도시가 되었을 때만 채운다.</summary>
        public NationCity City;
        /// <summary>그 도시에 들어간 이긴 쪽의 부대 수</summary>
        public int Entered;
        /// <summary>도시를 모두 잃고 사라진 나라. 없으면 null</summary>
        public string FallenId;
    }

    /// <summary>열흘 사이에 내 나라에 일어난 일</summary>
    public sealed class Tidings
    {
        public IReadOnlyList<CivicEvent> Civics = new List<CivicEvent>();
        /// <summary>길 위의 부대에게 일어난 일</summary>
        public readonly List<string> Marches = new List<string>();
        /// <summary>벌어지고 있는 싸움터에 일어난 일. 지원군이 닿은 것이 여기 들어 있다.</summary>
        public IReadOnlyList<BattleEvent> Field = new List<BattleEvent>();
        /// <summary>새로 벌어진 싸움. 없으면 null</summary>
        public Front Opened;
    }

    /// <summary>
    /// 천하 하나 (DC-54). 나라들과 길 위의 부대, 벌어진 싸움을 가지고 서로 잇는다. 거점의 주인은 여기서만 바꾼다.
    /// 화면에는 내 나라의 살림과 부대만 내준다 (DC-27).
    /// </summary>
    public sealed class Campaign
    {
        private readonly Func<string, string> _readFile;
        private readonly Func<Passage> _ways;
        private readonly Dictionary<string, Nation> _nations = new Dictionary<string, Nation>();
        private readonly List<Army> _armies = new List<Army>();
        private readonly List<Officer> _wanderers = new List<Officer>();
        /// <summary>싸울 수 있는 거점과 그 전장 (규칙서 RL-444)</summary>
        private readonly Dictionary<string, string> _fields = new Dictionary<string, string>();
        private readonly Dictionary<string, GameData> _stages = new Dictionary<string, GameData>();
        private readonly uint _seed;
        private int _raised, _fought;

        public WorldMap Map { get; }
        public string PlayerId { get; }
        public Nation Mine => _nations[PlayerId];
        /// <summary>벌어진 싸움. 없으면 null</summary>
        public Front Front { get; private set; }
        /// <summary>길 위에 있는 내 부대</summary>
        public IReadOnlyList<Army> Armies => _armies.Where(a => a.FactionId == PlayerId).ToList();

        /// <param name="readFile">파일 이름을 받아 내용을 돌려준다.</param>
        /// <param name="ways">전국의 길. 만드는 데 시간이 걸려 처음 쓸 때 받는다.</param>
        public Campaign(Func<string, string> readFile, WorldMap map, Func<Passage> ways, uint seed, string playerId = "wei", string file = "nation-196.json")
        {
            _readFile = readFile;
            _ways = ways;
            _seed = seed;
            Map = map;
            PlayerId = playerId;
            JsonValue json = JsonValue.Parse(readFile(file));
            foreach (JsonValue f in json["fields"].Items) _fields[f["cityId"].AsString] = f["battle"].AsString;
            string opening = json["opening"].AsString;
            IReadOnlyList<Officer> officers = Stage(opening).Officers;
            foreach (JsonValue n in json["nations"].Items)
            {
                string id = n["factionId"].AsString;
                _nations[id] = new Nation(readFile, map, officers, unchecked(seed + (uint)_nations.Count), id, file);
            }
            Front = new Front { PlaceId = opening, Data = Stage(opening), Battle = new Battle(Stage(opening), seed, playerId) };
            CityOf(opening).Besieged = true;
        }

        // ── 보이는 것 ─────────────────────────────────────────

        /// <summary>부대를 보낼 수 있는 곳. 내 도시와, 지금 칠 수 있는 남의 도시다 (규칙서 RL-435, RL-436, RL-444).</summary>
        public IReadOnlyList<MusterGoal> Goals(string fromId)
        {
            WorldCity from = Place(fromId);
            return Map.Cities.Where(c => c != from && (c.FactionId == PlayerId || CanStrike(c.Id)))
                .Select(c => new MusterGoal { City = c, Hostile = c.FactionId != PlayerId, Route = _ways().March(PlayerId, from.At, c.At, c.Id) })
                .OrderByDescending(g => g.Hostile).ThenBy(g => g.Route?.Length ?? double.MaxValue).ToList();
        }

        /// <summary>지금 칠 수 있는 남의 도시인지</summary>
        public bool CanStrike(string cityId) => Place(cityId).FactionId != PlayerId && _fields.ContainsKey(cityId) && _nations.ContainsKey(Place(cityId).FactionId);

        public MusterPlan Plan(MusterOrder order) => Plan(Mine, order);

        private MusterPlan Plan(Nation nation, MusterOrder order) => Muster.Plan(Data, nation, order, order.GoalId == null ? null : RouteOf(nation, order));

        private Route RouteOf(Nation nation, MusterOrder order) => _ways().March(nation.FactionId, Place(order.CityId).At, Place(order.GoalId).At, order.GoalId);

        /// <summary>그 도시에서 그곳으로 보낼 부대를 장수에게 맡겨 꾸린다. 꾸리기만 하고 보내지는 않는다. 꾸릴 수 없으면 null</summary>
        public MusterOrder Advise(string cityId, string goalId)
        {
            double length = _ways().March(PlayerId, Place(cityId).At, Place(goalId).At, goalId)?.Length ?? 0;
            return Muster.Advise(Data, Mine, Mine.City(cityId), goalId, .75, unit => RecommendedFood(unit, length, goalId));
        }

        /// <summary>권하는 병량 (턴). 가는 길과, 칠 곳이면 싸움에 쓸 만큼이다 (규칙서 RL-433).</summary>
        public int RecommendedFood(UnitProfile unit, double length, string goalId) =>
            Army.TurnsFor(length, Muster.Pace(Mine.Rules.War, unit)) + (Place(goalId).FactionId == PlayerId ? 1 : (int)Mine.Rules.War.SiegeTurns);

        /// <summary>그 부대를 싸움터에서 물리면 돌아갈 곳과 걸리는 턴 (규칙서 RL-439). 갈 곳이 없으면 null</summary>
        public (WorldCity City, int Turns)? WayHome(KnownUnit unit) =>
            Home(Mine, Place(Front.PlaceId).At) is (WorldCity city, Route route) ? (city, Army.TurnsFor(route.Length, Muster.Pace(Mine.Rules.War, unit.Profile))) : ((WorldCity, int)?)null;

        // ── 명령 ────────────────────────────────────────────

        /// <returns>보낼 수 없으면 그 이유, 보냈으면 null</returns>
        public string Send(MusterOrder order)
        {
            MusterPlan plan = Plan(order);
            if (plan.Error != null) return plan.Error;
            Army army = Raise(Mine, order, plan);
            army.Route = plan.Route;
            army.Fresh = true;
            _armies.Add(army);
            return null;
        }

        /// <summary>이번 턴에 보낸 부대를 없던 일로 한다.</summary>
        /// <returns>할 수 없으면 그 이유, 했으면 null</returns>
        public string Cancel(string armyId)
        {
            Army army = Armies.First(a => a.Id == armyId);
            if (!army.Fresh) return "이미 길을 떠난 부대입니다. 돌아오게 할 수는 있습니다.";
            _armies.Remove(army);
            Mine.Admit(Mine.City(army.FromId), army);
            return null;
        }

        /// <summary>길 위의 부대를 떠나온 도시로 돌아오게 한다. 온 만큼 걸린다.</summary>
        /// <returns>할 수 없으면 그 이유, 했으면 null</returns>
        public string Recall(string armyId)
        {
            Army army = Armies.First(a => a.Id == armyId);
            if (army.Returning) return "이미 돌아오고 있습니다.";
            if (army.Fresh) return "아직 떠나지 않았습니다. 취소할 수 있습니다.";
            army.Returning = true;
            (army.FromId, army.GoalId) = (army.GoalId, army.FromId);
            army.Route = army.Route.Back();
            army.Walked = army.Route.Length - army.Walked;
            return null;
        }

        /// <summary>
        /// 싸움터를 떠난 부대를 나라에 돌려주고, 끝난 싸움을 거둔다. 전투에 명령을 내릴 때마다 불러도 된다.
        /// </summary>
        /// <returns>싸움이 끝났으면 남은 것, 아니면 null</returns>
        public Aftermath Settle()
        {
            if (Front == null) return null;
            BattleState field = Front.Battle.State;
            foreach (Departed gone in field.Gone) Release(gone);
            field.Gone.Clear();
            return field.WinnerId == null ? null : Conclude(field);
        }

        /// <summary>열흘이 간다. 나라들의 살림이 나아가고, 부대가 걷고, 닿은 부대가 싸움에 들어간다. 전투의 한 턴이 모두 끝난 뒤에 한 번 부른다.</summary>
        public Tidings Pass()
        {
            Settle();
            var news = new Tidings();
            CastleState castle = Front?.Battle.State.Castle(Front.PlaceId);
            if (castle != null) Gather(castle);
            foreach (Nation nation in _nations.Values.ToList())
            {
                IReadOnlyList<CivicEvent> events = nation.Pass();
                if (nation.FactionId == PlayerId) news.Civics = events;
            }
            if (castle != null) castle.Troops = CityOf(Front.PlaceId).Troops;
            foreach (Army army in _armies.ToList()) March(army, news);
            if (Front != null && news.Opened == null) news.Field = Front.Battle.Tidings(PlayerId);
            return news;
        }

        // ── 싸움터와 나라 사이 ───────────────────────────────────

        private GameData Data => Stage(_fields.Keys.First());

        private GameData Stage(string cityId) => _stages.TryGetValue(cityId, out GameData data) ? data : _stages[cityId] = GameData.Load(_readFile, _fields[cityId]);

        private WorldCity Place(string id) => Map.Cities.First(c => c.Id == id);

        private NationCity CityOf(string id) => _nations[Place(id).FactionId].City(id);

        /// <summary>싸우는 동안 바뀐 병사와 성벽을 도시에 옮겨 적는다.</summary>
        private void Gather(CastleState castle)
        {
            NationCity city = CityOf(castle.Id);
            city.Troops = castle.Troops;
            city.Defense = castle.Defense;
        }

        /// <summary>그 도시의 전장에 지금의 주인과 병사, 성벽을 입힌다.</summary>
        private Scenario Dress(string cityId)
        {
            NationCity now = CityOf(cityId);
            Scenario scenario = Stage(cityId).Scenario.Copy();
            scenario.Cities = scenario.Cities.Select(c =>
            {
                if (c.Id != cityId) return c;
                var city = (City)c.Copy();
                (city.FactionId, city.Troops, city.Defense, city.MaxDefense, city.Thick) = (now.Place.FactionId, now.Troops, now.Defense, now.MaxDefense, now.Thick);
                return city;
            }).ToList();
            return scenario;
        }

        private Army ToArmy(UnitState unit) => new Army
        {
            Id = unit.Id, FactionId = unit.FactionId, Officers = unit.Roster, Branch = unit.Profile.Branch, Troops = unit.Troops, Morale = unit.Morale, Food = unit.Food,
            Pace = Muster.Pace(_nations[unit.FactionId].Rules.War, unit.Profile), FromId = Front.PlaceId, Returning = true,
        };

        private void Release(Departed gone)
        {
            Army army = ToArmy(gone.Unit);
            if (gone.How == Departure.Entered)
            {
                Gather(Front.Battle.State.Castle(gone.CastleId));
                _nations[army.FactionId].Admit(CityOf(gone.CastleId), army, counted: true);
                return;
            }
            if (gone.How == Departure.Routed) Scatter(army);
            GoHome(army);
        }

        /// <summary>부대를 잃고 장수와 일행만 남는다 (규칙서 RL-442).</summary>
        private void Scatter(Army army)
        {
            army.Troops = army.Food = 0;
            army.Pace = Muster.Ride(_nations[army.FactionId].Rules.War);
        }

        /// <summary>가장 가까운 제 도시로 보낸다. 갈 도시가 없으면 장수는 재야로 떠난다 (규칙서 RL-441).</summary>
        private void GoHome(Army army)
        {
            if (Home(_nations[army.FactionId], Place(army.FromId).At) is (WorldCity city, Route route))
            {
                army.GoalId = city.Id;
                army.Route = route;
                army.Walked = 0;
                army.Returning = true;
                if (!_armies.Contains(army)) _armies.Add(army);
            }
            else
            {
                _armies.Remove(army);
                _wanderers.AddRange(army.Officers);
            }
        }

        private (WorldCity City, Route Route)? Home(Nation nation, WorldPoint from)
        {
            List<WorldCity> cities = nation.Cities.Select(c => c.Place).ToList();
            if (cities.Count == 0) return null;
            if (cities.FirstOrDefault(c => c.At.DistanceTo(from) < 1) is WorldCity here) return (here, new Route { Line = new[] { from, here.At }, Posts = new WorldPost[0] });
            if (_ways().MarchNearest(nation.FactionId, from, cities) is (WorldCity city, Route route)) return (city, route);
            // 길이 모두 막혔으면 흩어져 숨어 돌아온다. 그만큼 오래 걸린다.
            WorldCity near = cities.OrderBy(c => c.At.DistanceTo(from)).First();
            return (near, new Route { Length = near.At.DistanceTo(from) * 2, Line = new[] { from, near.At }, Posts = new WorldPost[0] });
        }

        private Aftermath Conclude(BattleState field)
        {
            CastleState castle = field.Castle(Front.PlaceId);
            NationCity city = CityOf(castle.Id);
            Gather(castle);
            city.Besieged = false;
            var result = new Aftermath { PlaceId = castle.Id, WinnerId = field.WinnerId, Taken = city.Place.FactionId != castle.FactionId };
            List<Army> rest = field.Units.Select(ToArmy).ToList();
            Front = null;
            if (result.Taken) result.FallenId = Conquer(city, castle.FactionId);
            foreach (Army army in rest)
                if (!_nations.ContainsKey(army.FactionId)) _wanderers.AddRange(army.Officers);
                else if (army.FactionId == city.Place.FactionId)
                {
                    _nations[army.FactionId].Admit(city, army);
                    result.Entered++;
                }
                else GoHome(army);
            if (city.Place.FactionId == PlayerId) result.City = city;
            return result;
        }

        /// <summary>도시의 주인을 바꾼다 (규칙서 RL-440, RL-441).</summary>
        /// <returns>도시를 모두 잃고 사라진 나라. 없으면 null</returns>
        private string Conquer(NationCity city, string winnerId)
        {
            Nation loser = _nations[city.Place.FactionId], winner = _nations[winnerId];
            WarRules war = winner.Rules.War;
            List<Officer> exiles = loser.Lose(city);
            city.Place.FactionId = winnerId;
            city.Troops = (int)(city.Troops * war.Surrender);
            city.Order = Math.Max(0, city.Order - (int)war.ConquestOrder);
            winner.Take(city);
            if (exiles.Count > 0)
            {
                var party = new Army { Id = NextId(loser), FactionId = loser.FactionId, Officers = exiles, FromId = city.Id };
                Scatter(party);
                GoHome(party);
            }
            if (loser.Cities.Count > 0) return null;
            foreach (Army army in _armies.Where(a => a.FactionId == loser.FactionId).ToList()) GoHome(army);
            foreach (WorldPost post in Map.Posts.Where(p => p.FactionId == loser.FactionId)) post.FactionId = winnerId;
            _nations.Remove(loser.FactionId);
            return loser.FactionId;
        }

        // ── 길 위의 부대 ─────────────────────────────────────────

        private string NextId(Nation nation) => $"{nation.FactionId}-a{++_raised}";

        /// <summary>도시에서 부대를 떼어 낸다.</summary>
        private Army Raise(Nation nation, MusterOrder order, MusterPlan plan)
        {
            var army = new Army
            {
                Id = NextId(nation), FactionId = nation.FactionId, Officers = order.OfficerIds.Select(id => nation.Stewards.First(s => s.Officer.Id == id).Officer).ToList(), Branch = order.Branch,
                Troops = order.Troops, Morale = plan.Morale, Food = plan.Food, FromId = order.CityId, GoalId = order.GoalId, Pace = order.Troops == 0 ? Muster.Ride(nation.Rules.War) : Muster.Pace(nation.Rules.War, plan.Profile),
            };
            nation.Depart(nation.City(order.CityId), army);
            return army;
        }

        private void March(Army army, Tidings news)
        {
            army.Fresh = false;
            army.Walked += army.Pace;
            if (army.Troops > 0) Eat(army, news);
            if (army.Walked < army.Route.Length - 1e-6) return;
            _armies.Remove(army);
            Arrive(army, news);
        }

        private void Tell(Tidings news, Army army, string text)
        {
            if (army.FactionId == PlayerId) news.Marches.Add(text);
        }

        private void Eat(Army army, Tidings news)
        {
            int need = Combat.Upkeep(Data.Rules, army.Troops, new UnitProfile(army.Officers, army.Branch, Data.Tactics));
            if (army.Food >= need)
            {
                army.Food -= need;
                return;
            }
            int lost = Combat.Starved(Data.Rules, army.Troops);
            string name = army.Name;
            army.Food = 0;
            army.Troops -= lost;
            army.Morale = Math.Max(0, army.Morale - (int)Data.Rules.Turn.StarveMorale);
            Tell(news, army, $"길 위에서 병량이 떨어져 {name}에서 {lost:N0}명이 달아났습니다.");
        }

        private void Arrive(Army army, Tidings news)
        {
            WorldCity goal = Place(army.GoalId);
            bool fighting = Front?.PlaceId == goal.Id;
            if (goal.FactionId == army.FactionId)
            {
                NationCity city = CityOf(goal.Id);
                _nations[army.FactionId].Admit(city, army);
                if (fighting) Front.Battle.State.Castle(goal.Id).Troops = city.Troops;
                Tell(news, army, army.Troops > 0 ? $"{Korean.Subject(army.Name)} 병사 {army.Troops:N0}명과 함께 {city.Name}에 들어왔습니다." : $"{Korean.Subject(army.Name)} {city.Name}에 {(army.Returning ? "돌아왔습니다" : "도착했습니다")}.");
            }
            else if (army.Troops > 0 && (fighting || Front == null && _fields.ContainsKey(goal.Id) && _nations.ContainsKey(goal.FactionId)))
            {
                if (!fighting) news.Opened = Open(goal, army);
                Front.Battle.Join(army.ToSetup(), Approach(army, goal));
            }
            else
            {
                Tell(news, army, $"{Korean.Subject(army.Name)} {Korean.Object(goal.Name)} 칠 수 없어 돌아옵니다.");
                army.FromId = goal.Id;
                GoHome(army);
            }
        }

        /// <summary>거점에서 본, 부대가 오는 쪽 (동쪽, 남쪽)</summary>
        private static (double East, double South) Approach(Army army, WorldCity goal)
        {
            WorldPoint from = army.Route.At(.85);
            return from.DistanceTo(goal.At) < 1 ? (0, 1) : (from.X - goal.At.X, goal.At.Z - from.Z);
        }

        /// <summary>새 싸움을 벌인다. 지키는 쪽은 성에 절반쯤을 남기고 나와 맞선다.</summary>
        private Front Open(WorldCity goal, Army first)
        {
            const int Sorties = 3;
            const double Share = .25;
            Nation owner = _nations[goal.FactionId];
            NationCity city = owner.City(goal.Id);
            Scenario scenario = Dress(goal.Id);
            scenario.Units = new List<UnitSetup>();
            scenario.Objective = new Objective { AttackerId = first.FactionId, CastleId = goal.Id };
            GameData data = Stage(goal.Id).With(scenario);
            Front = new Front { PlaceId = goal.Id, Data = data, Battle = new Battle(data, unchecked(_seed + (uint)++_fought * 7919u), PlayerId) };
            city.Besieged = true;
            for (int i = 0; i < Sorties; i++)
            {
                MusterOrder order = Muster.Advise(Data, owner, city, null, Share, _ => (int)owner.Rules.War.SiegeTurns);
                if (order == null) break;
                Army guard = Raise(owner, order, Muster.Plan(Data, owner, order, null));
                Front.Battle.Deploy(guard.ToSetup(), Approach(first, goal));
            }
            Front.Battle.State.Castle(goal.Id).Troops = city.Troops;
            return Front;
        }
    }
}
