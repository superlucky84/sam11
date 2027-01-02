using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>나라 사이에 벌어진 싸움 하나</summary>
    public sealed class Front
    {
        public WorldPlace Place { get; internal set; }
        public string PlaceId => Place.Id;
        public GameData Data { get; internal set; }
        public Battle Battle { get; internal set; }
        public string AttackerId => Data.Scenario.Objective.AttackerId;
    }

    /// <summary>싸움이 끝나고 남은 것 (규칙서 RL-440, RL-441)</summary>
    public sealed class Aftermath
    {
        public WorldPlace Place;
        public string PlaceId => Place.Id;
        public string WinnerId;
        /// <summary>거점의 주인이 바뀌었는지</summary>
        public bool Taken;
        /// <summary>점령한 도시의 지금 살림. 내 도시가 되었을 때만 채운다.</summary>
        public NationCity City;
        /// <summary>그 도시에 들어갔거나 길목에 머무는 이긴 쪽의 부대 수</summary>
        public int Entered;
        /// <summary>도시를 모두 잃고 사라진 나라. 없으면 null</summary>
        public string FallenId;
    }

    /// <summary>보고 있지 않은 싸움터에서 한 턴 동안 바뀐 것 (규칙서 RL-449)</summary>
    public sealed class Skirmish
    {
        public Front Front;
        /// <summary>남은 병사와 그 턴에 잃은 병사. 거점의 수비병은 지키는 쪽에 친다.</summary>
        public int Own, OwnLost, Foe, FoeLost;
        /// <summary>남은 성벽과 그 턴에 깎인 성벽</summary>
        public int Defense, DefenseLost;
    }

    /// <summary>열흘 사이에 내 나라에 일어난 일</summary>
    public sealed class Tidings
    {
        public IReadOnlyList<CivicEvent> Civics = new List<CivicEvent>();
        /// <summary>길 위의 부대에게 일어난 일</summary>
        public readonly List<string> Marches = new List<string>();
        /// <summary>보고 있는 싸움터에 일어난 일. 지원군이 닿은 것이 여기 들어 있다.</summary>
        public IReadOnlyList<BattleEvent> Field = new List<BattleEvent>();
        /// <summary>새로 벌어진 싸움</summary>
        public readonly List<Front> Opened = new List<Front>();
        /// <summary>보고 있지 않은 싸움에서 일어난 일</summary>
        public readonly List<Skirmish> Skirmishes = new List<Skirmish>();
        /// <summary>보고 있지 않은 사이에 끝난 싸움</summary>
        public readonly List<Aftermath> Ended = new List<Aftermath>();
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
        /// <summary>손으로 그린 전장이 있는 거점과 그 파일. 다른 곳은 전국 지도에서 떼어 만든다 (규칙서 RL-448).</summary>
        private readonly Dictionary<string, string> _fields = new Dictionary<string, string>();
        private readonly Dictionary<string, GameData> _stages = new Dictionary<string, GameData>();
        private readonly Dictionary<string, Garrison> _garrisons = new Dictionary<string, Garrison>();
        private readonly List<Front> _fronts = new List<Front>();
        /// <summary>규칙과 장수, 전법. 전장은 쓰지 않는다.</summary>
        private readonly GameData _data;
        /// <summary>찾아 둔 길과 거리. 거점의 주인이 바뀌면 버린다.</summary>
        private readonly Dictionary<(string From, string Goal), Route> _routes = new Dictionary<(string, string), Route>();
        private readonly Dictionary<string, double[]> _lengths = new Dictionary<string, double[]>();
        private readonly uint _seed;
        private int _raised, _fought;

        public WorldMap Map { get; }
        public string PlayerId { get; }
        public Nation Mine => _nations[PlayerId];
        /// <summary>벌어진 싸움. 먼저 벌어진 것이 앞이다.</summary>
        public IReadOnlyList<Front> Fronts => _fronts;
        /// <summary>가장 먼저 벌어진 싸움. 없으면 null</summary>
        public Front Front => _fronts.FirstOrDefault();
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
            foreach (JsonValue f in json["fields"].Items) _fields[f["placeId"].AsString] = f["battle"].AsString;
            string opening = json["opening"].AsString;
            _data = Stage(opening);
            IReadOnlyList<Officer> officers = _data.Officers;
            foreach (JsonValue n in json["nations"].Items)
            {
                string id = n["factionId"].AsString;
                _nations[id] = new Nation(readFile, map, officers, unchecked(seed + (uint)_nations.Count), id, file);
            }
            WarRules war = Mine.Rules.War;
            foreach (WorldPost post in map.Posts)
            {
                bool pass = post.Kind == PostKind.Pass;
                int full = (int)(pass ? war.PassTroops : war.PortTroops), wall = (int)(pass ? war.PassWall : war.PortWall);
                _garrisons[post.Id] = new Garrison { Post = post, Troops = full, Full = full, Defense = wall, MaxDefense = wall, Thick = pass };
            }
            _fronts.Add(new Front { Place = Place(opening), Data = _data, Battle = new Battle(_data, seed, playerId) });
            HoldAt(opening).Besieged = true;
        }

        // ── 보이는 것 ─────────────────────────────────────────

        /// <summary>그 거점에서 벌어진 싸움. 없으면 null</summary>
        public Front FrontAt(string placeId) => _fronts.FirstOrDefault(f => f.PlaceId == placeId);

        /// <summary>도시나 길목을 지키는 병사와 성벽. 아직 안개가 없어 누구의 것이든 볼 수 있다.</summary>
        public Hold HoldAt(string placeId) => _garrisons.TryGetValue(placeId, out Garrison garrison) ? (Hold)garrison : _nations[Place(placeId).FactionId].City(placeId);

        /// <summary>도시와 길목 전부를, 그 도시에서 가까운 차례로 (규칙서 RL-435, RL-436, RL-444). 길이 없는 곳은 맨 뒤다.</summary>
        public IReadOnlyList<MusterGoal> Goals(string fromId)
        {
            List<WorldPlace> places = Map.Cities.Concat<WorldPlace>(Map.Posts).ToList();
            if (!_lengths.TryGetValue(fromId, out double[] lengths)) lengths = _lengths[fromId] = _ways().Lengths(PlayerId, Place(fromId).At, places);
            return places.Select((p, i) => new MusterGoal { Place = p, Hostile = p.FactionId != PlayerId, Length = lengths[i] }).Where(g => g.Place.Id != fromId).OrderBy(g => g.Length).ToList();
        }

        /// <summary>내 도시에서 그 거점까지의 길. 없으면 null</summary>
        public Route RouteTo(string cityId, string goalId) =>
            _routes.TryGetValue((cityId, goalId), out Route route) ? route : _routes[(cityId, goalId)] = _ways().March(PlayerId, Place(cityId).At, Place(goalId).At, goalId);

        /// <summary>길이 없을 때, 가는 길을 가장 먼저 막고 선 남의 길목. 강둑에서 항구 노릇을 하는 성일 수도 있다. 없으면 null (규칙서 RL-435)</summary>
        public WorldPlace Barrier(string cityId, string goalId) =>
            _ways().Unbarred(Place(cityId).At, Place(goalId).At)?.Gates.FirstOrDefault(p => p.FactionId != PlayerId && p.Id != goalId);

        public MusterPlan Plan(MusterOrder order)
        {
            Route route = order.GoalId == null ? null : RouteTo(order.CityId, order.GoalId);
            MusterPlan plan = Muster.Plan(_data, Mine, order, route);
            plan.Afloat = route != null && Place(order.GoalId).FactionId != PlayerId && Lands(route, Place(order.GoalId));
            if (plan.Error == null && order.Branch.IsEngine() && plan.Afloat) plan.Error = "병기는 배를 탄 채 싸우지 못합니다. 이 길은 배를 타고 성에 닿습니다.";
            return plan;
        }

        /// <summary>그 도시에서 그곳으로 보낼 부대를 장수에게 맡겨 꾸린다. 꾸리기만 하고 보내지는 않는다. 꾸릴 수 없으면 null</summary>
        public MusterOrder Advise(string cityId, string goalId)
        {
            double length = RouteTo(cityId, goalId)?.Length ?? 0;
            return Muster.Advise(_data, Mine, Mine.City(cityId), goalId, .75, unit => RecommendedFood(unit, length, goalId));
        }

        /// <summary>권하는 병량 (턴). 가는 길에, 칠 곳이면 싸움에 쓸 만큼, 길목이면 머무는 동안 먹을 만큼을 더한다 (규칙서 RL-433, RL-446).</summary>
        public int RecommendedFood(UnitProfile unit, double length, string goalId) =>
            Army.TurnsFor(length, Muster.Pace(Mine.Rules.War, unit)) + (Mine.City(goalId) != null ? 1 : (int)Mine.Rules.War.SiegeTurns);

        /// <summary>그 부대를 싸움터에서 물리면 돌아갈 곳과 걸리는 턴 (규칙서 RL-439). 갈 곳이 없으면 null</summary>
        public (WorldCity City, int Turns)? WayHome(Front front, KnownUnit unit) =>
            Home(Mine, front.Place.At) is (WorldCity city, Route route) ? (city, Army.TurnsFor(route.Length, Muster.Pace(Mine.Rules.War, unit.Profile))) : ((WorldCity, int)?)null;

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
            if (Map.Cities.FirstOrDefault(c => c.Id == army.FromId) is WorldCity from && from.FactionId == PlayerId && army.Route.Line[0].DistanceTo(from.At) < 1)
            {
                army.Returning = true;
                (army.FromId, army.GoalId) = (army.GoalId, army.FromId);
                army.Route = army.Route.Back();
                army.Walked = army.Route.Length - army.Walked;
                return null;
            }
            // 도중에 갈 곳을 바꿨거나 길목에 머물던 부대는 선 자리에서 가장 가까운 도시로 간다.
            GoHome(army);
            return null;
        }

        /// <summary>길 위의 부대나 머무는 부대를 지금 선 자리에서 다른 곳으로 보내면 어떻게 되는지 (규칙서 RL-447)</summary>
        public Diversion PlanDivert(string armyId, string goalId)
        {
            Army army = Armies.First(a => a.Id == armyId);
            WorldPlace goal = Place(goalId);
            bool hostile = goal.FactionId != PlayerId;
            var plan = new Diversion { Lasts = army.Troops == 0 ? int.MaxValue : army.Food / UpkeepOf(army) };
            if (army.GoalId == goalId) plan.Error = army.Camped ? "이미 이곳에 있습니다." : "이미 가고 있는 곳입니다.";
            else if (army.Troops == 0 && Mine.City(goalId) == null) plan.Error = "병사가 없어 우리 도시로만 갑니다.";
            else if ((plan.Route = _ways().March(PlayerId, army.At, goal.At, goalId)) == null) plan.Error = "그곳까지 갈 길이 없습니다.";
            else if (hostile && army.Branch.IsEngine() && Lands(plan.Route, goal)) plan.Error = "병기는 배를 탄 채 싸우지 못합니다.";
            if (plan.Route != null) plan.Turns = Army.TurnsFor(plan.Route.Length, army.Pace);
            return plan;
        }

        /// <returns>보낼 수 없으면 그 이유, 보냈으면 null</returns>
        public string Divert(string armyId, string goalId)
        {
            Diversion plan = PlanDivert(armyId, goalId);
            if (plan.Error != null) return plan.Error;
            Army army = Armies.First(a => a.Id == armyId);
            if (army.Camped) army.FromId = army.GoalId;
            (army.GoalId, army.Route, army.Walked, army.Camped, army.Returning) = (goalId, plan.Route, 0, false, false);
            return null;
        }

        /// <summary>
        /// 싸움터를 떠난 부대를 나라에 돌려주고, 끝난 싸움을 거둔다. 전투에 명령을 내릴 때마다 불러도 된다.
        /// </summary>
        /// <param name="front">null이면 가장 먼저 벌어진 싸움</param>
        /// <returns>싸움이 끝났으면 남은 것, 아니면 null</returns>
        public Aftermath Settle(Front front = null)
        {
            front ??= Front;
            if (front == null || !_fronts.Contains(front)) return null;
            BattleState field = front.Battle.State;
            foreach (Departed gone in field.Gone) Release(front, gone);
            field.Gone.Clear();
            return field.WinnerId == null ? null : Conclude(front);
        }

        /// <summary>
        /// 열흘이 간다. 보고 있지 않은 싸움을 한 턴씩 치르고, 나라들의 살림이 나아가고, 부대가 걷고, 닿은 부대가 싸움에 들어간다.
        /// </summary>
        /// <param name="watched">보고 있는 싸움. 이미 한 턴을 치른 뒤에 부른다. 없으면 null</param>
        public Tidings Pass(Front watched = null)
        {
            var news = new Tidings();
            foreach (Front front in _fronts.ToList())
            {
                if (front != watched && front.Battle.WinnerId == null) news.Skirmishes.Add(Fight(front));
                if (Settle(front) is Aftermath end) news.Ended.Add(end);
            }
            foreach (Front front in _fronts) Gather(front.Battle.State.Castle(front.PlaceId));
            foreach (Nation nation in _nations.Values.ToList())
            {
                IReadOnlyList<CivicEvent> events = nation.Pass();
                if (nation.FactionId == PlayerId) news.Civics = events;
            }
            WarRules war = Mine.Rules.War;
            foreach (Garrison post in _garrisons.Values)
            {
                post.Mend(war.WallRepair);
                if (!post.Besieged && post.Troops < post.Full) post.Troops = Math.Min(post.Full, post.Troops + (int)(post.Full * war.GarrisonFill));
            }
            foreach (Front front in _fronts) front.Battle.State.Castle(front.PlaceId).Troops = HoldAt(front.PlaceId).Troops;
            foreach (Army army in _armies.ToList()) March(army, news);
            if (watched != null && _fronts.Contains(watched)) news.Field = watched.Battle.Tidings(PlayerId);
            return news;
        }

        /// <summary>보고 있지 않은 싸움의 한 턴. 내 부대는 맡긴 일을 하고, 맡긴 일이 없으면 장수가 알아서 싸운다 (규칙서 RL-449).</summary>
        private Skirmish Fight(Front front)
        {
            Battle battle = front.Battle;
            CastleState castle = battle.State.Castle(front.PlaceId);
            (int Own, int Foe, int Wall) Count()
            {
                int Side(bool own) => battle.State.Units.Where(u => u.FactionId == PlayerId == own).Sum(u => u.Troops) + (castle.FactionId == PlayerId == own ? castle.Troops : 0);
                return (Side(true), Side(false), castle.Defense);
            }
            (int Own, int Foe, int Wall) before = Count();
            Responding asked = battle.Responding;
            battle.Responding = Responding.Officer;
            if (battle.ActiveFactionId == PlayerId) battle.EndTurn(trust: true);
            while (battle.WinnerId == null && battle.ActiveFactionId != PlayerId) battle.RunAi(PlayerId);
            battle.Responding = asked;
            (int Own, int Foe, int Wall) after = Count();
            return new Skirmish
            {
                Front = front, Own = after.Own, OwnLost = before.Own - after.Own, Foe = after.Foe, FoeLost = before.Foe - after.Foe, Defense = after.Wall, DefenseLost = before.Wall - after.Wall,
            };
        }

        // ── 싸움터와 나라 사이 ───────────────────────────────────

        private GameData Stage(string placeId) => _stages.TryGetValue(placeId, out GameData data) ? data : _stages[placeId] = GameData.Load(_readFile, _fields[placeId]);

        private WorldPlace Place(string id) => Map.Place(id);

        /// <summary>싸우는 동안 바뀐 병사와 성벽을 거점에 옮겨 적는다.</summary>
        private void Gather(CastleState castle)
        {
            Hold hold = HoldAt(castle.Id);
            hold.Troops = castle.Troops;
            hold.Defense = castle.Defense;
        }

        /// <summary>그 거점의 전장에 지금의 주인과 병사, 성벽을 입힌다. 그려 둔 전장이 없으면 지도에서 떼어 만든다.</summary>
        private Scenario Dress(WorldPlace goal, string attackerId, (double East, double South) toward)
        {
            List<Faction> sides = new[] { attackerId, goal.FactionId }.OrderByDescending(id => id == PlayerId).Select(SideOf).ToList();
            Scenario scenario = _fields.ContainsKey(goal.Id) ? Stage(goal.Id).Scenario.Copy() : FieldMaker.Make(Map, _ways(), goal, toward, sides, Mine.Date);
            Hold now = HoldAt(goal.Id);
            T Own<T>(T place) where T : Stronghold
            {
                if (place.Id != goal.Id) return place;
                var copy = (T)place.Copy();
                (copy.FactionId, copy.Troops, copy.Defense, copy.MaxDefense, copy.Thick) = (goal.FactionId, now.Troops, now.Defense, now.MaxDefense, now.Thick);
                return copy;
            }
            scenario.Cities = scenario.Cities.Select(Own).ToList();
            scenario.Gates = scenario.Gates.Select(Own).ToList();
            scenario.Factions = sides;
            // 산길은 그 땅을 지켜 온 쪽이 안다 (규칙서 RL-424).
            scenario.Trails = scenario.Trails.Select(t => new Trail { Id = t.Id, Name = t.Name, Cells = t.Cells, KnownBy = new[] { goal.FactionId } }).ToList();
            scenario.Units = new List<UnitSetup>();
            scenario.Objective = new Objective { AttackerId = attackerId, CastleId = goal.Id };
            return scenario;
        }

        /// <summary>전장에서 그 나라를 부르는 이름과 색</summary>
        private Faction SideOf(string factionId)
        {
            WorldFaction faction = Map.Factions.First(f => f.Id == factionId);
            string Pale(string color) => "#" + string.Concat(Enumerable.Range(0, 3).Select(i =>
            {
                int value = Convert.ToInt32(color.Substring(1 + 2 * i, 2), 16);
                return (value + (255 - value) * 45 / 100).ToString("X2");
            }));
            return _data.Scenario.Factions.FirstOrDefault(f => f.Id == factionId)
                ?? new Faction { Id = factionId, Name = faction.Name + "군", ShortName = faction.Name.Substring(0, 1), LeaderId = faction.LordId, Color = faction.Color, AccentColor = Pale(faction.Color) };
        }

        private Army ToArmy(Front front, UnitState unit) => new Army
        {
            Id = unit.Id, FactionId = unit.FactionId, Officers = unit.Roster, Branch = unit.Profile.Branch, Troops = unit.Troops, Morale = unit.Morale, Food = unit.Food,
            Pace = Muster.Pace(_nations[unit.FactionId].Rules.War, unit.Profile), FromId = front.PlaceId, Returning = true,
        };

        private void Release(Front front, Departed gone)
        {
            Army army = ToArmy(front, gone.Unit);
            if (gone.How == Departure.Entered)
            {
                Gather(front.Battle.State.Castle(gone.CastleId));
                if (HoldAt(gone.CastleId) is NationCity city)
                {
                    _nations[army.FactionId].Admit(city, army, counted: true);
                    return;
                }
                // 길목에 들어간 병사는 수비병이 되고, 장수는 돌아온다.
                Scatter(army);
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
            if (Home(_nations[army.FactionId], army.Route?.Line.Count > 0 ? army.At : Place(army.FromId).At) is (WorldCity city, Route route))
            {
                army.GoalId = city.Id;
                army.Route = route;
                army.Walked = 0;
                army.Returning = true;
                army.Camped = false;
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

        private Aftermath Conclude(Front front)
        {
            BattleState field = front.Battle.State;
            CastleState castle = field.Castle(front.PlaceId);
            Hold hold = HoldAt(castle.Id);
            Gather(castle);
            hold.Besieged = false;
            var result = new Aftermath { Place = front.Place, WinnerId = field.WinnerId, Taken = front.Place.FactionId != castle.FactionId };
            List<Army> rest = field.Units.Select(u => ToArmy(front, u)).ToList();
            _fronts.Remove(front);
            if (result.Taken) result.FallenId = Conquer(hold, castle.FactionId);
            foreach (Army army in rest)
                if (!_nations.ContainsKey(army.FactionId)) _wanderers.AddRange(army.Officers);
                else if (army.FactionId == front.Place.FactionId)
                {
                    if (hold is NationCity home) _nations[army.FactionId].Admit(home, army);
                    else Camp(army, front.Place);
                    result.Entered++;
                }
                else GoHome(army);
            if (front.Place.FactionId == PlayerId) result.City = hold as NationCity;
            return result;
        }

        /// <summary>길목에 머물며 다음 명령을 기다린다 (규칙서 RL-446).</summary>
        private void Camp(Army army, WorldPlace post)
        {
            (army.GoalId, army.Route, army.Walked, army.Camped, army.Returning) = (post.Id, Route.Still(post.At), 0, true, false);
            if (!_armies.Contains(army)) _armies.Add(army);
        }

        /// <summary>거점의 주인을 바꾼다 (규칙서 RL-440, RL-441).</summary>
        /// <returns>도시를 모두 잃고 사라진 나라. 없으면 null</returns>
        private string Conquer(Hold hold, string winnerId)
        {
            Nation loser = _nations[hold.Seat.FactionId], winner = _nations[winnerId];
            WarRules war = winner.Rules.War;
            _routes.Clear();
            _lengths.Clear();
            hold.Troops = (int)(hold.Troops * war.Surrender);
            if (!(hold is NationCity city))
            {
                hold.Seat.FactionId = winnerId;
                foreach (Army army in _armies.Where(a => a.Camped && a.GoalId == hold.Id && a.FactionId != winnerId).ToList()) GoHome(army);
                return null;
            }
            List<Officer> exiles = loser.Lose(city);
            city.Place.FactionId = winnerId;
            city.Order = Math.Max(0, city.Order - (int)war.ConquestOrder);
            winner.Take(city);
            if (exiles.Count > 0)
            {
                var party = new Army { Id = NextId(loser), FactionId = loser.FactionId, Officers = exiles, FromId = city.Id, Route = Route.Still(city.Place.At) };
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
            if (!army.Camped) army.Walked += army.Pace;
            if (army.Troops > 0) Eat(army, news);
            if (army.Camped)
            {
                if (army.Troops > 0) return;
                Tell(news, army, $"{Place(army.GoalId).Name}에 머물던 {Korean.Subject(army.Officers[0].Name)} 병사를 모두 잃고 돌아옵니다.");
                Scatter(army);
                GoHome(army);
                return;
            }
            if (army.Walked < army.Route.Length - 1e-6) return;
            _armies.Remove(army);
            Arrive(army, news);
        }

        private void Tell(Tidings news, Army army, string text)
        {
            if (army.FactionId == PlayerId) news.Marches.Add(text);
        }

        private int UpkeepOf(Army army) => Combat.Upkeep(_data.Rules, army.Troops, new UnitProfile(army.Officers, army.Branch, _data.Tactics));

        /// <summary>그 부대의 병량이 버티는 턴. 병사가 없으면 먹지 않는다.</summary>
        public int FoodLasts(Army army) => army.Troops == 0 ? int.MaxValue : army.Food / UpkeepOf(army);

        private void Eat(Army army, Tidings news)
        {
            int need = UpkeepOf(army);
            if (army.Food >= need)
            {
                army.Food -= need;
                return;
            }
            int lost = Combat.Starved(_data.Rules, army.Troops);
            string name = army.Name;
            army.Food = 0;
            army.Troops -= lost;
            army.Morale = Math.Max(0, army.Morale - (int)_data.Rules.Turn.StarveMorale);
            Tell(news, army, $"{(army.Camped ? Place(army.GoalId).Name + "에서" : "길 위에서")} 병량이 떨어져 {name}에서 {lost:N0}명이 달아났습니다.");
        }

        private void Arrive(Army army, Tidings news)
        {
            WorldPlace goal = Place(army.GoalId);
            Front front = FrontAt(goal.Id);
            if (goal is WorldPost && goal.FactionId == army.FactionId)
            {
                if (army.Troops == 0) GoHome(army);
                else if (front != null) front.Battle.Join(army.ToSetup(), Approach(army, goal));
                else Camp(army, goal);
                Tell(news, army, $"{Korean.Subject(army.Name)} {goal.Name}에 닿았습니다." + (army.Camped ? " 이곳에 머뭅니다." : ""));
            }
            else if (goal.FactionId == army.FactionId)
            {
                NationCity city = _nations[army.FactionId].City(goal.Id);
                _nations[army.FactionId].Admit(city, army);
                if (front != null) front.Battle.State.Castle(goal.Id).Troops = city.Troops;
                Tell(news, army, army.Troops > 0 ? $"{Korean.Subject(army.Name)} 병사 {army.Troops:N0}명과 함께 {city.Name}에 들어왔습니다." : $"{Korean.Subject(army.Name)} {city.Name}에 {(army.Returning ? "돌아왔습니다" : "도착했습니다")}.");
            }
            else if (army.Troops > 0 && (front == null || front.AttackerId == army.FactionId))
            {
                if (front == null) news.Opened.Add(front = Open(goal, army));
                front.Battle.Join(army.ToSetup(), Approach(army, goal), Lands(army.Route, goal));
            }
            else
            {
                Tell(news, army, $"{Korean.Subject(army.Name)} {Korean.Object(goal.Name)} 칠 수 없어 돌아옵니다.");
                army.FromId = goal.Id;
                GoHome(army);
            }
        }

        /// <summary>거점에서 본, 부대가 오는 쪽 (동쪽, 남쪽)</summary>
        private static (double East, double South) Approach(Army army, WorldPlace goal)
        {
            WorldPoint from = army.Route.Before(160);
            return from.DistanceTo(goal.At) < 1 ? (0, 1) : (from.X - goal.At.X, goal.At.Z - from.Z);
        }

        /// <summary>그 길로 가면 배를 탄 채 거점에 닿는지. 강 건너에서 항구나 강둑의 성을 칠 때 그렇다 (규칙서 RL-437).</summary>
        private bool Lands(Route route, WorldPlace goal)
        {
            const int Step = 12;
            if (goal is WorldCity city && !Passage.IsHarbor(Map, city) || goal is WorldPost post && post.Kind != PostKind.Port) return false;
            int reach = goal is WorldCity ? 144 : 84;
            return Enumerable.Range(1, reach / Step).Any(i => _ways().ByBoat(route.Before(i * Step)));
        }

        /// <summary>새 싸움을 벌인다. 지키는 쪽의 장수들은 성에 절반쯤을 남기고 나와 맞서고, 길목에 머물던 부대도 함께 지킨다.</summary>
        private Front Open(WorldPlace goal, Army first)
        {
            const int Sorties = 3;
            const double Share = .25;
            Nation owner = _nations[goal.FactionId];
            Hold hold = HoldAt(goal.Id);
            (double, double) toward = Approach(first, goal);
            GameData data = _data.With(Dress(goal, first.FactionId, toward));
            var front = new Front { Place = goal, Data = data, Battle = new Battle(data, unchecked(_seed + (uint)++_fought * 7919u), PlayerId) };
            _fronts.Add(front);
            hold.Besieged = true;
            foreach (Army guard in _armies.Where(a => a.Camped && a.GoalId == goal.Id).ToList())
            {
                _armies.Remove(guard);
                front.Battle.Deploy(guard.ToSetup(), toward);
            }
            for (int i = 0; i < Sorties && hold is NationCity city; i++)
            {
                MusterOrder order = Muster.Advise(_data, owner, city, null, Share, _ => (int)owner.Rules.War.SiegeTurns);
                if (order == null) break;
                front.Battle.Deploy(Raise(owner, order, Muster.Plan(_data, owner, order, null)).ToSetup(), toward);
            }
            front.Battle.State.Castle(goal.Id).Troops = hold.Troops;
            return front;
        }
    }
}
