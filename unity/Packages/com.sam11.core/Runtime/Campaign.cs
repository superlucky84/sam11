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

        /// <summary>그 나라가 치거나 지키는 싸움인지</summary>
        public bool Involves(string factionId) => AttackerId == factionId || Place.FactionId == factionId;
    }

    /// <summary>길 위에서 본 남의 부대 (규칙서 RL-455)</summary>
    public sealed class Sighting
    {
        public string ArmyId;
        public string FactionId;
        public Officer Leader;
        public Branch Branch;
        /// <summary>어림한 병사 (천 명 단위)</summary>
        public int Troops;
        public WorldPoint At;
        /// <summary>내 땅으로 오는 길이면 그곳. 아니면 어디로 가는지 몰라 null</summary>
        public WorldPlace Goal;
        /// <summary>내 땅에 닿기까지 남은 턴과 앞으로 올 길. 어디로 가는지 모르면 0과 null</summary>
        public int Turns;
        public IReadOnlyList<WorldPoint> Ahead;
    }

    /// <summary>한 판이 어떻게 끝났는지 (규칙서 RL-459)</summary>
    public enum Ending { None, Unified, Fallen }

    /// <summary>싸움이 끝나고 남은 것 (규칙서 RL-440, RL-441)</summary>
    public sealed class Aftermath
    {
        public WorldPlace Place;
        public string PlaceId => Place.Id;
        public string WinnerId;
        /// <summary>친 나라와, 싸우는 동안 지키던 나라</summary>
        public string AttackerId, DefenderId;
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
        /// <summary>끝난 내 싸움</summary>
        public readonly List<Aftermath> Ended = new List<Aftermath>();
        /// <summary>이번에 처음 눈에 띈 남의 부대 (규칙서 RL-455)</summary>
        public readonly List<Sighting> Sighted = new List<Sighting>();
        /// <summary>다른 나라끼리의 싸움이 끝난 소문 (규칙서 RL-457)</summary>
        public readonly List<Aftermath> Rumors = new List<Aftermath>();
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
        /// <summary>찾아 둔 길과 거리, 막는 길목. 거점의 주인이 바뀌면 그 두 나라의 것은 버린다.</summary>
        private readonly Dictionary<(string Faction, string From, string Goal), Route> _routes = new Dictionary<(string, string, string), Route>();
        private readonly Dictionary<(string Faction, string From, double Within), double[]> _lengths = new Dictionary<(string, string, double), double[]>();
        private readonly Dictionary<(string Faction, string From, string Goal), WorldPlace> _barriers = new Dictionary<(string, string, string), WorldPlace>();
        /// <summary>지금 내 눈에 보이는 남의 부대. 새로 보인 것을 가려낸다.</summary>
        private readonly HashSet<string> _seen = new HashSet<string>();
        /// <summary>보급이 끊겼다고 알린 내 부대</summary>
        private readonly HashSet<string> _cut = new HashSet<string>();
        private readonly uint _seed;
        /// <summary>다른 나라의 마음이 기우는 정도를 정한다. 싸움의 운과 섞이지 않게 따로 둔다.</summary>
        private readonly Rng _whims;
        private int _raised, _fought;

        public WorldMap Map { get; }
        public string PlayerId { get; }
        /// <summary>내 나라. 도시를 모두 잃은 뒤에도 남는다.</summary>
        public Nation Mine { get; }
        /// <summary>지나간 턴</summary>
        public int Turn { get; private set; }
        /// <summary>내가 치거나 지키는 싸움. 먼저 벌어진 것이 앞이다.</summary>
        public IReadOnlyList<Front> Fronts => _fronts.Where(f => f.Involves(PlayerId)).ToList();
        /// <summary>내 싸움 가운데 가장 먼저 벌어진 것. 없으면 null</summary>
        public Front Front => _fronts.FirstOrDefault(f => f.Involves(PlayerId));
        /// <summary>다른 나라끼리 싸우는 곳과 친 나라 (규칙서 RL-457)</summary>
        public IReadOnlyList<(WorldPlace Place, string AttackerId)> Wars => _fronts.Where(f => !f.Involves(PlayerId)).Select(f => (f.Place, f.AttackerId)).ToList();
        public Ending Ending => Mine.Cities.Count == 0 ? Ending.Fallen : Map.Cities.All(c => c.FactionId == PlayerId) ? Ending.Unified : Ending.None;
        /// <summary>내 나라도 AI에게 맡길지. 균형을 재는 도구만 켠다.</summary>
        internal bool Delegated { get; set; }
        /// <summary>길 위에 있는 내 부대</summary>
        public IReadOnlyList<Army> Armies => ArmiesOf(PlayerId);

        /// <param name="readFile">파일 이름을 받아 내용을 돌려준다.</param>
        /// <param name="ways">전국의 길. 만드는 데 시간이 걸려 처음 쓸 때 받는다.</param>
        public Campaign(Func<string, string> readFile, WorldMap map, Func<Passage> ways, uint seed, string playerId = "wei", string file = "nation-196.json")
        {
            _readFile = readFile;
            _ways = ways;
            _seed = seed;
            _whims = Rng.FromSeed(unchecked(seed * 31u + 17u));
            Map = map;
            PlayerId = playerId;
            JsonValue json = JsonValue.Parse(readFile(file));
            foreach (JsonValue f in json["fields"].Items) _fields[f["placeId"].AsString] = f["battle"].AsString;
            string opening = json["opening"].AsString;
            _data = Stage(opening);
            IReadOnlyList<Officer> officers = _data.Officers;
            Civics rules = Civics.Read(JsonValue.Parse(readFile("civics.json")));
            foreach (JsonValue n in json["nations"].Items)
            {
                string id = n["factionId"].AsString;
                _nations[id] = new Nation(readFile, map, officers, unchecked(seed + (uint)_nations.Count), id, file, rules);
            }
            Mine = _nations[playerId];
            WarRules war = Mine.Rules.War;
            foreach (WorldPost post in map.Posts)
            {
                bool pass = post.Kind == PostKind.Pass;
                int full = (int)(pass ? war.PassTroops : war.PortTroops), wall = (int)(pass ? war.PassWall : war.PortWall);
                _garrisons[post.Id] = new Garrison { Post = post, Troops = full, Full = full, Defense = wall, MaxDefense = wall, Thick = pass };
            }
            var first = new Front { Place = Place(opening), Data = _data };
            first.Battle = new Battle(_data, seed, first.Involves(playerId) ? playerId : null);
            foreach (UnitState unit in first.Battle.State.Units) unit.Line = SupplyLine.Assumed;
            _fronts.Add(first);
            HoldAt(opening).Besieged = true;
        }

        // ── 보이는 것 ─────────────────────────────────────────

        /// <summary>그 거점에서 벌어진 내 싸움. 없으면 null</summary>
        public Front FrontAt(string placeId) => SiegeOf(placeId) is Front front && front.Involves(PlayerId) ? front : null;

        private Front SiegeOf(string placeId) => _fronts.FirstOrDefault(f => f.PlaceId == placeId);

        /// <summary>내 눈에 보이는 남의 부대 (규칙서 RL-455)</summary>
        public IReadOnlyList<Sighting> Sightings => See(Mine);

        /// <summary>그 나라의 도시, 길목, 부대 가까이에 있는 남의 부대</summary>
        internal IReadOnlyList<Sighting> See(Nation nation)
        {
            double sight = nation.Rules.War.Sight;
            List<WorldPoint> eyes = Map.Cities.Concat<WorldPlace>(Map.Posts).Where(p => p.FactionId == nation.FactionId).Select(p => p.At)
                .Concat(_armies.Where(a => a.FactionId == nation.FactionId).Select(a => a.At)).ToList();
            return _armies.Where(a => a.FactionId != nation.FactionId && a.Troops > 0 && !a.Fresh && eyes.Any(e => e.DistanceTo(a.At) <= sight)).Select(a =>
            {
                WorldPlace goal = Place(a.GoalId);
                bool coming = goal.FactionId == nation.FactionId;
                return new Sighting
                {
                    ArmyId = a.Id, FactionId = a.FactionId, Leader = a.Officers[0], Branch = a.Branch, Troops = Math.Max(1000, (a.Troops + 500) / 1000 * 1000), At = a.At,
                    Goal = coming ? goal : null, Turns = coming ? a.TurnsLeft : 0, Ahead = coming ? a.Ahead : null,
                };
            }).ToList();
        }

        /// <summary>도시나 길목을 지키는 병사와 성벽. 아직 안개가 없어 누구의 것이든 볼 수 있다.</summary>
        public Hold HoldAt(string placeId) => _garrisons.TryGetValue(placeId, out Garrison garrison) ? (Hold)garrison : _nations[Place(placeId).FactionId].City(placeId);

        // 시험이 들여다보는 것. 화면에는 내주지 않는다 (DC-27).
        internal Nation NationOf(string factionId) => _nations.TryGetValue(factionId, out Nation nation) ? nation : null;

        internal IReadOnlyList<Front> AllFronts => _fronts;

        internal IReadOnlyList<Officer> Wanderers => _wanderers;

        /// <summary>싸우지 않고 거점을 넘긴다.</summary>
        internal void Surrender(string placeId, string winnerId) => Conquer(HoldAt(placeId), winnerId);

        // 나라마다의 창구(Outlook)가 쓰는 것 (DC-56)
        /// <summary>그 나라의 군주. 누구나 안다.</summary>
        public Officer LordOf(string factionId) => Map.Factions.First(f => f.Id == factionId).LordId is string id ? _data.Officers.FirstOrDefault(o => o.Id == id) : null;

        internal IReadOnlyList<Army> ArmiesOf(string factionId) => _armies.Where(a => a.FactionId == factionId).ToList();

        internal IReadOnlyList<(WorldPlace, FactionView)> ViewsOf(string factionId) => _fronts.Where(f => f.Involves(factionId)).Select(f => (f.Place, f.Battle.ViewFor(factionId))).ToList();

        internal IEnumerable<Bastion> Bastions() => Map.Cities.Concat<WorldPlace>(Map.Posts).Select(p => new Bastion(p, HoldAt(p.Id), SiegeOf(p.Id)?.AttackerId));

        /// <summary>도시와 길목 전부를, 그 도시에서 가까운 차례로 (규칙서 RL-435, RL-436, RL-444). 길이 없는 곳은 맨 뒤다.</summary>
        /// <remarks>에워싸인 도시에서는 그 도시도 들어 있다. 성 밖으로 나가 싸우는 것이다 (규칙서 RL-456).</remarks>
        public IReadOnlyList<MusterGoal> Goals(string fromId) => Goals(Mine, fromId);

        /// <param name="within">이보다 먼 곳은 갈 수 없는 것으로 친다.</param>
        internal IReadOnlyList<MusterGoal> Goals(Nation nation, string fromId, double within = double.MaxValue)
        {
            List<WorldPlace> places = Map.Cities.Concat<WorldPlace>(Map.Posts).ToList();
            string mine = nation.FactionId;
            if (!_lengths.TryGetValue((mine, fromId, within), out double[] lengths)) lengths = _lengths[(mine, fromId, within)] = _ways().Lengths(mine, Place(fromId).At, places, within);
            return places.Select((p, i) => new MusterGoal { Place = p, Hostile = p.FactionId != mine, Length = p.Id == fromId ? 0 : lengths[i] })
                .Where(g => g.Place.Id != fromId || HoldAt(fromId).Besieged).OrderBy(g => g.Length).ToList();
        }

        /// <summary>내 도시에서 그 거점까지의 길. 없으면 null</summary>
        public Route RouteTo(string cityId, string goalId) => RouteTo(Mine, cityId, goalId);

        internal Route RouteTo(Nation nation, string cityId, string goalId)
        {
            if (cityId == goalId) return Route.Still(Place(cityId).At);
            (string, string, string) key = (nation.FactionId, cityId, goalId);
            return _routes.TryGetValue(key, out Route route) ? route : _routes[key] = _ways().March(nation.FactionId, Place(cityId).At, Place(goalId).At, goalId);
        }

        /// <summary>길이 없을 때, 가는 길을 가장 먼저 막고 선 남의 길목. 강둑에서 항구 노릇을 하는 성일 수도 있다. 없으면 null (규칙서 RL-435)</summary>
        public WorldPlace Barrier(string cityId, string goalId) => Barrier(Mine, cityId, goalId);

        internal WorldPlace Barrier(Nation nation, string cityId, string goalId)
        {
            (string, string, string) key = (nation.FactionId, cityId, goalId);
            return _barriers.TryGetValue(key, out WorldPlace found) ? found
                : _barriers[key] = _ways().Unbarred(Place(cityId).At, Place(goalId).At)?.Gates.FirstOrDefault(p => p.FactionId != nation.FactionId && p.Id != goalId);
        }

        public MusterPlan Plan(MusterOrder order) => Plan(Mine, order);

        internal MusterPlan Plan(Nation nation, MusterOrder order)
        {
            Route route = order.GoalId == null ? null : RouteTo(nation, order.CityId, order.GoalId);
            MusterPlan plan = Muster.Plan(_data, nation, order, route);
            plan.Afloat = route != null && Place(order.GoalId).FactionId != nation.FactionId && Lands(route, Place(order.GoalId));
            if (plan.Error == null && order.Branch.IsEngine() && plan.Afloat) plan.Error = "병기는 배를 탄 채 싸우지 못합니다. 이 길은 배를 타고 성에 닿습니다.";
            if (plan.Error == null && order.GoalId == order.CityId && !HoldAt(order.CityId).Besieged) plan.Error = "이미 이곳에 있습니다.";
            if (route != null && order.Troops > 0 && plan.Profile != null) plan.Line = LineTo(nation, order.CityId, Place(order.GoalId).At, order.GoalId, plan.Upkeep, plan.Food);
            return plan;
        }

        /// <summary>그 도시에서 그곳으로 보낼 부대를 장수에게 맡겨 꾸린다. 꾸리기만 하고 보내지는 않는다. 꾸릴 수 없으면 null</summary>
        public MusterOrder Advise(string cityId, string goalId) => Advise(Mine, cityId, goalId, .75);

        internal MusterOrder Advise(Nation nation, string cityId, string goalId, double share)
        {
            double length = RouteTo(nation, cityId, goalId)?.Length ?? 0;
            return Muster.Advise(_data, nation, nation.City(cityId), goalId, share, unit => RecommendedFood(nation, unit, length, goalId));
        }

        /// <summary>권하는 병량 (턴). 가는 길에, 칠 곳이면 싸움에 쓸 만큼, 길목이면 머무는 동안 먹을 만큼을 더한다 (규칙서 RL-433, RL-446).</summary>
        public int RecommendedFood(UnitProfile unit, double length, string goalId) => RecommendedFood(Mine, unit, length, goalId);

        private int RecommendedFood(Nation nation, UnitProfile unit, double length, string goalId) =>
            Army.TurnsFor(length, Muster.Pace(nation.Rules.War, unit)) + (nation.City(goalId) is NationCity city && !city.Besieged ? 1 : (int)nation.Rules.War.SiegeTurns);

        /// <summary>그 부대를 싸움터에서 물리면 돌아갈 곳과 걸리는 턴 (규칙서 RL-439). 갈 곳이 없으면 null</summary>
        public (WorldCity City, int Turns)? WayHome(Front front, KnownUnit unit) =>
            Home(Mine, front.Place.At) is (WorldCity city, Route route) ? (city, Army.TurnsFor(route.Length, Muster.Pace(Mine.Rules.War, unit.Profile))) : ((WorldCity, int)?)null;

        // ── 명령 ────────────────────────────────────────────

        /// <returns>보낼 수 없으면 그 이유, 보냈으면 null</returns>
        public string Send(MusterOrder order) => Send(Mine, order);

        internal string Send(Nation nation, MusterOrder order)
        {
            MusterPlan plan = Plan(nation, order);
            if (plan.Error != null) return plan.Error;
            Army army = Raise(nation, order, plan);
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
            Tally(army.FromId);
            return null;
        }

        /// <summary>길 위의 부대를 떠나온 도시로 돌아오게 한다. 온 만큼 걸린다.</summary>
        /// <returns>할 수 없으면 그 이유, 했으면 null</returns>
        public string Recall(string armyId) => Recall(Armies.First(a => a.Id == armyId));

        internal string Recall(Army army)
        {
            if (army.Returning) return "이미 돌아오고 있습니다.";
            if (army.Fresh) return "아직 떠나지 않았습니다. 취소할 수 있습니다.";
            if (Map.Cities.FirstOrDefault(c => c.Id == army.FromId) is WorldCity from && from.FactionId == army.FactionId && army.Route.Line[0].DistanceTo(from.At) < 1)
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
        public Diversion PlanDivert(string armyId, string goalId) => PlanDivert(Armies.First(a => a.Id == armyId), goalId);

        internal Diversion PlanDivert(Army army, string goalId)
        {
            WorldPlace goal = Place(goalId);
            bool hostile = goal.FactionId != army.FactionId;
            var plan = new Diversion { Lasts = army.Troops == 0 ? int.MaxValue : army.Food / UpkeepOf(army) };
            if (army.GoalId == goalId) plan.Error = army.Camped ? "이미 이곳에 있습니다." : "이미 가고 있는 곳입니다.";
            else if (army.Troops == 0 && (hostile || goal is WorldPost)) plan.Error = "병사가 없어 우리 도시로만 갑니다.";
            else if ((plan.Route = _ways().March(army.FactionId, army.At, goal.At, goalId)) == null) plan.Error = "그곳까지 갈 길이 없습니다.";
            else if (hostile && army.Branch.IsEngine() && Lands(plan.Route, goal)) plan.Error = "병기는 배를 탄 채 싸우지 못합니다.";
            if (plan.Route != null) plan.Turns = Army.TurnsFor(plan.Route.Length, army.Pace);
            if (plan.Route != null && army.Troops > 0) plan.Line = LineTo(_nations[army.FactionId], army.SupplyId, goal.At, goalId, UpkeepOf(army));
            return plan;
        }

        /// <returns>보낼 수 없으면 그 이유, 보냈으면 null</returns>
        public string Divert(string armyId, string goalId) => Divert(Armies.First(a => a.Id == armyId), goalId);

        internal string Divert(Army army, string goalId)
        {
            Diversion plan = PlanDivert(army, goalId);
            if (plan.Error != null) return plan.Error;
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
            Turn++;
            foreach (Front front in _fronts.ToList())
            {
                if (front != watched && front.Battle.WinnerId == null)
                {
                    Skirmish turn = Fight(front);
                    if (front.Involves(PlayerId)) news.Skirmishes.Add(turn);
                }
                Report(Settle(front));
            }
            // 나라가 사라지면 그 나라의 다른 싸움도 끝난다.
            while (_fronts.FirstOrDefault(f => f.Battle.WinnerId != null) is Front over) Report(Settle(over));
            void Report(Aftermath end)
            {
                if (end == null) return;
                if (end.AttackerId == PlayerId || end.DefenderId == PlayerId) news.Ended.Add(end);
                else news.Rumors.Add(end);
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
            foreach (Nation nation in _nations.Values.ToList())
                if (Delegated || nation != Mine) Regent.Rule(new Outlook(this, nation), _whims);
            Provide();
            foreach (Front front in _fronts) Tally(front.PlaceId);
            foreach (Army army in _armies.ToList())
                if (_armies.Contains(army)) March(army, news);
            // 새로 벌어진 싸움에 있던 부대는 이미 서 있는 것이므로 나중에 도착했다고 알리지 않는다.
            foreach (Front front in news.Opened) front.Battle.Tidings(PlayerId);
            Survey();
            Warn(news);
            List<Sighting> near = Sightings.ToList();
            news.Sighted.AddRange(near.Where(s => !_seen.Contains(s.ArmyId)));
            _seen.Clear();
            _seen.UnionWith(near.Select(s => s.ArmyId));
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
            int turn = battle.Turn;
            while (battle.WinnerId == null && battle.Turn == turn)
                if (battle.ActiveFactionId == PlayerId) battle.EndTurn(trust: true);
                else battle.RunAi(PlayerId);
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

        /// <summary>거점에 드나든 병사를 싸움터의 수비병에 맞춘다.</summary>
        private void Tally(string placeId)
        {
            if (SiegeOf(placeId) is Front front) front.Battle.State.Castle(placeId).Troops = HoldAt(placeId).Troops;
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
            Id = unit.Id, FactionId = unit.FactionId, Officers = unit.Roster, Branch = unit.Profile.Branch, Troops = unit.Troops, Morale = unit.Morale, Food = unit.Food, SupplyId = unit.SupplyId,
            Pace = Muster.Pace(Mine.Rules.War, unit.Profile), FromId = front.PlaceId, Returning = true,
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
            army.Pace = Muster.Ride(Mine.Rules.War);
        }

        /// <summary>가장 가까운 제 도시로 보낸다. 갈 도시가 없으면 장수는 재야로 떠난다 (규칙서 RL-441).</summary>
        private void GoHome(Army army)
        {
            if (_nations.TryGetValue(army.FactionId, out Nation nation) && Home(nation, army.Route?.Line.Count > 0 ? army.At : Place(army.FromId).At) is (WorldCity city, Route route))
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
            if (nation.Cities.Count == 0) return null;
            // 에워싸인 도시로는 돌아가지 않는다. 그런 도시뿐이면 어쩔 수 없다.
            List<WorldCity> cities = nation.Cities.Where(c => !c.Besieged).DefaultIfEmpty(nation.Cities[0]).Select(c => c.Place).ToList();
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
            var result = new Aftermath { Place = front.Place, AttackerId = front.AttackerId, DefenderId = front.Place.FactionId, WinnerId = field.WinnerId, Taken = front.Place.FactionId != castle.FactionId };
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
            Survey();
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
            WarRules war = Mine.Rules.War;
            bool Stale(string faction) => faction == winnerId || faction == hold.Seat.FactionId;
            foreach (var key in _routes.Keys.Where(k => Stale(k.Faction)).ToList()) _routes.Remove(key);
            foreach (var key in _lengths.Keys.Where(k => Stale(k.Faction)).ToList()) _lengths.Remove(key);
            foreach (var key in _barriers.Keys.Where(k => Stale(k.Faction)).ToList()) _barriers.Remove(key);
            hold.Troops = (int)(hold.Troops * war.Surrender);
            if (!(hold is NationCity city))
            {
                hold.Seat.FactionId = winnerId;
                foreach (Army army in _armies.Where(a => a.Camped && a.GoalId == hold.Id && a.FactionId != winnerId).ToList()) GoHome(army);
                return null;
            }
            Nation loser = _nations[hold.Seat.FactionId], winner = _nations[winnerId];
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
            // 사라진 나라가 다른 곳에서 하던 싸움은 상대가 이긴다.
            foreach (Front front in _fronts.Where(f => f.Involves(loser.FactionId) && f.Battle.WinnerId == null)) front.Battle.Collapse(loser.FactionId);
            foreach (WorldPost post in Map.Posts.Where(p => p.FactionId == loser.FactionId && SiegeOf(p.Id) == null)) post.FactionId = winnerId;
            _nations.Remove(loser.FactionId);
            return loser.FactionId;
        }

        // ── 보급 (규칙서 RL-460~462, DC-58) ───────────────────────────

        /// <summary>그 부대의 지금 보급. 병사가 없으면 null</summary>
        public SupplyLine LineOf(Army army) => army.Troops == 0 ? null : LineTo(_nations[army.FactionId], army.SupplyId, army.At, army.GoalId, UpkeepOf(army));

        /// <summary>지도에 그릴 보급로. 병량을 대는 도시에서 부대까지다. 길이 없으면 null</summary>
        public Route RouteOf(SupplyLine line) => line.From == null ? null : _ways().HaulRoute(line.From, line.At);

        /// <summary>그곳에 있는 부대의 보급</summary>
        /// <param name="cityId">병량을 대는 도시. 이제 내 것이 아니면 가장 가까운 내 도시가 이어받는다.</param>
        /// <param name="standId">싸우거나 머무는 거점. 그 둘레에서는 막는 길목으로 치지 않는다.</param>
        /// <param name="need">부대가 열흘에 먹는 병량</param>
        /// <param name="spent">곧 도시에서 나갈 병량</param>
        private SupplyLine LineTo(Nation nation, string cityId, WorldPoint at, string standId, int need, int spent = 0)
        {
            const double Close = 150;
            NationCity city = cityId == null ? null : nation.City(cityId);
            if (city == null && _ways().HaulNearest(at, nation.Cities.Select(c => c.Place).ToList()) is WorldCity near) city = nation.City(near.Id);
            var line = new SupplyLine { At = at, From = city?.Place };
            SupplyLine Cut(SupplyGap gap, WorldPlace block = null)
            {
                (line.State, line.Gap, line.Block) = (Supply.Cut, gap, block);
                return line;
            }
            if (city == null || !(_ways().Haul(city.Place, at) is (double length, IReadOnlyList<WorldPlace> gates))) return Cut(SupplyGap.Lost);
            WarRules war = nation.Rules.War;
            line.Length = length;
            line.Cost = (int)Math.Ceiling(need * (1 + length * war.SupplyLoss));
            bool Here(WorldPlace p) => p.Id == standId && p.At.DistanceTo(at) < Close;
            if (city.Besieged && !Here(city.Place)) return Cut(SupplyGap.Siege, city.Place);
            foreach (WorldPlace gate in gates.Where(g => g != city.Place && !Here(g)))
            {
                if (gate.FactionId != nation.FactionId)
                {
                    line.Holder = Map.Factions.First(f => f.Id == gate.FactionId).Name;
                    return Cut(SupplyGap.Held, gate);
                }
                if (HoldAt(gate.Id).Besieged) return Cut(SupplyGap.Siege, gate);
            }
            if (city.Food - spent < nation.Kept(city) + line.Cost) return Cut(SupplyGap.Store);
            line.State = Supply.Linked;
            return line;
        }

        /// <summary>보급이 이어진 부대에 병량을 보낸다. 많이 지닌 부대에는 보내지 않는다.</summary>
        private void Provide()
        {
            foreach (Army army in _armies.Where(a => a.Troops > 0))
            {
                SupplyLine line = LineOf(army);
                army.SupplyId = line.From?.Id;
                army.Food += Draw(army.FactionId, line, UpkeepOf(army), army.Food);
            }
            foreach (Front front in _fronts)
                foreach (UnitState unit in front.Battle.State.Units.Where(u => _nations.ContainsKey(u.FactionId)))
                {
                    int need = Combat.Upkeep(_data.Rules, unit.Troops, unit.Profile);
                    unit.Line = LineTo(_nations[unit.FactionId], unit.SupplyId, front.Place.At, front.PlaceId, need);
                    unit.SupplyId = unit.Line.From?.Id;
                    unit.Food += Draw(unit.FactionId, unit.Line, need, unit.Food);
                }
        }

        /// <returns>부대에 닿은 병량. 도시에서는 길에서 드는 것까지 나간다.</returns>
        private int Draw(string factionId, SupplyLine line, int need, int food)
        {
            if (line.State != Supply.Linked) return 0;
            Nation nation = _nations[factionId];
            WarRules war = nation.Rules.War;
            NationCity city = nation.City(line.From.Id);
            double each = 1 + line.Length * war.SupplyLoss, spare = city.Food - nation.Kept(city);
            int sent = (int)Math.Min(Math.Min(need * war.SupplyStock - food, need * war.SupplyLoad), spare / each);
            if (sent <= 0) return 0;
            city.Food -= (int)Math.Ceiling(sent * each);
            return sent;
        }

        /// <summary>싸움터에 있는 부대의 보급을 지금의 지도로 다시 살핀다. 길을 처음 찾은 뒤에도 한 번 부른다.</summary>
        public void Survey()
        {
            foreach (Front front in _fronts)
                foreach (UnitState unit in front.Battle.State.Units.Where(u => _nations.ContainsKey(u.FactionId)))
                    unit.Line = LineTo(_nations[unit.FactionId], unit.SupplyId, front.Place.At, front.PlaceId, Combat.Upkeep(_data.Rules, unit.Troops, unit.Profile));
        }

        /// <summary>내 부대의 보급이 끊기거나 다시 이어진 것을 알린다.</summary>
        private void Warn(Tidings news)
        {
            var changed = Armies.Where(a => a.Troops > 0).Select(a => (a.Id, a.Name, Line: LineOf(a), Lasts: FoodLasts(a)))
                .Concat(Fronts.SelectMany(f => f.Battle.State.Units).Where(u => u.FactionId == PlayerId).Select(u => (u.Id, u.Name, u.Line, Lasts: u.Food / Combat.Upkeep(_data.Rules, u.Troops, u.Profile))))
                .Where(x => x.Line.State == Supply.Cut ? _cut.Add(x.Id) : _cut.Remove(x.Id)).ToList();
            // 길목 하나를 잃으면 여러 부대가 함께 끊긴다. 까닭이 같으면 한 줄로 알린다.
            foreach (var same in changed.GroupBy(x => x.Line.Why))
            {
                string who = same.First().Name + (same.Count() > 1 ? $" 등 {same.Count()}부대" : "");
                news.Marches.Add(same.Key == null ? $"{who}의 보급이 다시 이어졌습니다." : $"{who}의 보급이 끊겼습니다: {same.Key}. 지닌 병량으로 {same.Min(x => x.Lasts)}턴은 버팁니다.");
            }
        }

        // ── 길 위의 부대 ─────────────────────────────────────────

        private string NextId(Nation nation) => $"{nation.FactionId}-a{++_raised}";

        /// <summary>도시에서 부대를 떼어 낸다.</summary>
        private Army Raise(Nation nation, MusterOrder order, MusterPlan plan)
        {
            var army = new Army
            {
                Id = NextId(nation), FactionId = nation.FactionId, Officers = order.OfficerIds.Select(id => nation.Stewards.First(s => s.Officer.Id == id).Officer).ToList(), Branch = order.Branch,
                Troops = order.Troops, Morale = plan.Morale, Food = plan.Food, SupplyId = order.CityId, FromId = order.CityId, GoalId = order.GoalId, Pace = order.Troops == 0 ? Muster.Ride(nation.Rules.War) : Muster.Pace(nation.Rules.War, plan.Profile),
            };
            nation.Depart(nation.City(order.CityId), army);
            Tally(order.CityId);
            return army;
        }

        private void March(Army army, Tidings news)
        {
            army.Fresh = false;
            if (!army.Camped) army.Walked += army.Pace;
            if (army.Troops > 0) Eat(army, news);
            if (army.Camped)
            {
                if (army.Troops > 0)
                {
                    if (army.Food > 0) Breathe(army);
                    return;
                }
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

        /// <summary>머무는 부대가 숨을 돌린다 (규칙서 RL-462).</summary>
        private void Breathe(Army army)
        {
            WarRules war = Mine.Rules.War;
            int gain = (int)(LineOf(army).State == Supply.Linked ? war.CampSupplied : war.CampMorale);
            army.Morale = Math.Max(army.Morale, Math.Min((int)war.CampMost, army.Morale + gain));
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
            Front front = SiegeOf(goal.Id);
            if (front != null && goal.FactionId == army.FactionId && army.Troops > 0)
            {
                // 에워싸인 내 땅에서는 성문으로 나서거나, 온 길 쪽에 지원군으로 나타난다 (규칙서 RL-437, RL-456).
                if (army.FromId == goal.Id) front.Battle.Sally(army.ToSetup());
                else front.Battle.Join(army.ToSetup(), Approach(army, goal));
                Tell(news, army, army.FromId == goal.Id ? $"{Korean.Subject(army.Name)} 성문을 열고 나섰습니다." : $"{Korean.Subject(army.Name)} {goal.Name}에 지원군으로 닿았습니다.");
            }
            else if (goal is WorldPost && goal.FactionId == army.FactionId)
            {
                if (army.Troops == 0) GoHome(army);
                else Camp(army, goal);
                Tell(news, army, $"{Korean.Subject(army.Name)} {goal.Name}에 닿았습니다." + (army.Camped ? " 이곳에 머뭅니다." : ""));
            }
            else if (goal.FactionId == army.FactionId)
            {
                NationCity city = _nations[army.FactionId].City(goal.Id);
                _nations[army.FactionId].Admit(city, army);
                Tell(news, army, army.Troops > 0 ? $"{Korean.Subject(army.Name)} 병사 {army.Troops:N0}명과 함께 {city.Name}에 들어왔습니다." : $"{Korean.Subject(army.Name)} {city.Name}에 {(army.Returning ? "돌아왔습니다" : "도착했습니다")}.");
            }
            else if (army.Troops > 0 && (front == null || front.AttackerId == army.FactionId))
            {
                if (front == null)
                {
                    front = Open(goal, army);
                    if (front.Involves(PlayerId)) news.Opened.Add(front);
                }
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
            owner.Aims.Add(first.FactionId); // 쳐들어온 나라에는 되갚으려 한다 (규칙서 RL-454).
            Hold hold = HoldAt(goal.Id);
            (double, double) toward = Approach(first, goal);
            GameData data = _data.With(Dress(goal, first.FactionId, toward));
            var front = new Front { Place = goal, Data = data };
            front.Battle = new Battle(data, unchecked(_seed + (uint)++_fought * 7919u), front.Involves(PlayerId) ? PlayerId : null);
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
