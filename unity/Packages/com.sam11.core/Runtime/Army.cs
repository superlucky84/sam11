using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>길 위의 부대 (규칙서 RL-435). 병사가 0이면 무너진 부대의 장수가 일행만 데리고 돌아오는 것이다 (RL-442).</summary>
    public sealed class Army
    {
        public string Id { get; internal set; }
        public string FactionId { get; internal set; }
        /// <summary>주장이 맨 앞이다.</summary>
        public IReadOnlyList<Officer> Officers { get; internal set; }
        public Branch Branch { get; internal set; }
        public int Troops { get; internal set; }
        public int Morale { get; internal set; }
        public int Food { get; internal set; }
        /// <summary>보급의 근거지. 갈 곳이 바뀌어도 그대로다 (규칙서 RL-460).</summary>
        internal string SupplyId { get; set; }
        /// <summary>떠나온 곳. 돌아오게 하면 이리로 온다.</summary>
        public string FromId { get; internal set; }
        public string GoalId { get; internal set; }
        public Route Route { get; internal set; }
        /// <summary>지금까지 온 힘. Route.Length가 되면 닿는다.</summary>
        public double Walked { get; internal set; }
        /// <summary>열흘에 가는 힘</summary>
        public double Pace { get; internal set; }
        /// <summary>이번 턴에 보내서 아직 없던 일로 할 수 있는지</summary>
        public bool Fresh { get; internal set; }
        /// <summary>싸움터에서 물러났거나 돌아오라는 명령을 받아 제 도시로 오는 중인지</summary>
        public bool Returning { get; internal set; }
        /// <summary>길목에 머물며 명령을 기다리는지 (규칙서 RL-446). 그 길목이 GoalId다.</summary>
        public bool Camped { get; internal set; }

        public string Name => Officers[0].Name + (Troops > 0 ? " 부대" : Officers.Count > 1 ? " 일행" : "");

        public int TurnsLeft => Camped ? 0 : TurnsFor(Route.Length - Walked, Pace);

        internal static int TurnsFor(double length, double pace) => Math.Max(1, (int)Math.Ceiling(length / pace - 1e-9));

        /// <summary>길 위에서 지금 있는 곳</summary>
        public WorldPoint At => Route.At(Route.Length <= 0 ? 1 : Walked / Route.Length);

        /// <summary>앞으로 갈 길</summary>
        public IReadOnlyList<WorldPoint> Ahead
        {
            get
            {
                const int Steps = 60;
                double from = Route.Length <= 0 ? 1 : Math.Min(1, Walked / Route.Length);
                return Enumerable.Range(0, Steps + 1).Select(i => Route.At(from + (1 - from) * i / Steps)).ToList();
            }
        }

        internal UnitSetup ToSetup() => new UnitSetup { Id = Id, FactionId = FactionId, Commander = Officers[0], Deputies = Officers.Skip(1).ToList(), Branch = Branch, Troops = Troops, Morale = Morale, Food = Food, SupplyId = SupplyId, Line = SupplyLine.Assumed };
    }

    /// <summary>부대 하나를 꾸리는 명령 (규칙서 RL-430)</summary>
    public sealed class MusterOrder
    {
        public string CityId;
        public string GoalId;
        /// <summary>주장이 맨 앞이다. 부장은 둘까지다.</summary>
        public IReadOnlyList<string> OfficerIds = new string[0];
        public Branch Branch = Branch.Spear;
        public int Troops;
        /// <summary>몇 턴 먹을 병량을 실을지</summary>
        public int FoodTurns;
    }

    /// <summary>부대를 내보내기 전에 보여 주는 결과. 실제와 같다 (규칙서 RL-430).</summary>
    public sealed class MusterPlan
    {
        /// <summary>보낼 수 없으면 그 이유</summary>
        public string Error;
        /// <summary>주장을 고르지 않았으면 null</summary>
        public UnitProfile Profile;
        /// <summary>주장이 이끌 수 있는 병사. 주장이 없으면 0</summary>
        public int LeadLimit;
        /// <summary>주장과 도시의 병사, 무기를 모두 따져 지금 데려갈 수 있는 병사</summary>
        public int Most;
        /// <summary>더 데려가지 못하는 까닭</summary>
        public string Limit;
        public int Morale, Attack, Defense;
        /// <summary>싣는 병량과 열흘에 먹는 양, 버티는 턴. 가는 길과 그곳에서 보급이 끊겨 더 먹는 것까지 센 턴이다.</summary>
        public int Food, Upkeep, Lasts;
        /// <summary>갈 수 없거나 갈 곳을 고르지 않았으면 null</summary>
        public Route Route;
        /// <summary>닿기까지 걸리는 턴. Route가 없으면 0</summary>
        public int Turns;
        /// <summary>치러 가서 배를 탄 채 싸움터에 닿는지 (규칙서 RL-437)</summary>
        public bool Afloat;
        /// <summary>그곳에 닿았을 때의 보급 (규칙서 RL-461). 갈 곳을 고르지 않았거나 병사가 없으면 null</summary>
        public SupplyLine Line;
        /// <summary>보낸 뒤 도시에 남는 것</summary>
        public int LeftTroops, LeftFood, LeftOfficers;
        /// <summary>장수가 떠나 도시에서 줄어드는 수입</summary>
        public int LostGold, LostHarvest;
    }

    /// <summary>부대가 갈 수 있는 곳</summary>
    public sealed class MusterGoal
    {
        public WorldPlace Place;
        /// <summary>쳐서 빼앗을 곳인지. 거짓이면 내 도시나 길목이다.</summary>
        public bool Hostile;
        /// <summary>가는 데 드는 힘. 길이 없으면 double.MaxValue</summary>
        public double Length;

        public bool Reachable => Length < double.MaxValue;
    }

    /// <summary>길 위의 부대나 머무는 부대를 다른 곳으로 보내면 어떻게 되는지 (규칙서 RL-447)</summary>
    public sealed class Diversion
    {
        /// <summary>보낼 수 없으면 그 이유</summary>
        public string Error;
        public Route Route;
        /// <summary>닿기까지 걸리는 턴과, 지닌 병량이 버티는 턴. 보급이 끊겨 더 먹는 것까지 센다.</summary>
        public int Turns, Lasts;
        /// <summary>그곳에 닿았을 때의 보급. 병사가 없으면 null</summary>
        public SupplyLine Line;
    }

    /// <summary>부대를 꾸리는 계산 (규칙서 RL-430~434). 사람과 AI가 함께 쓴다.</summary>
    internal static class Muster
    {
        public static int LeadLimit(WarRules war, Officer commander) => (int)(war.BaseTroops + war.TroopsPerLead * commander.Stats.Lead);

        public static double Pace(WarRules war, UnitProfile profile) => profile.MoveBudget * war.Pace;

        /// <summary>병사 없이 장수만 가는 빠르기. 말을 탄다 (규칙서 RL-436, RL-442).</summary>
        public static double Ride(WarRules war) => war.RiderMove * war.Pace;

        /// <summary>길이 이미 정해진 명령의 결과</summary>
        public static MusterPlan Plan(GameData data, Nation nation, MusterOrder order, Route route)
        {
            WarRules war = nation.Rules.War;
            NationCity city = nation.City(order.CityId);
            // 내 도시로는 장수만 갈 수 있다.
            bool riders = order.Troops == 0 && order.GoalId != null && order.GoalId != order.CityId && nation.City(order.GoalId) != null;
            List<Steward> hands = order.OfficerIds.Distinct().Select(id => nation.Stewards.First(s => s.Officer.Id == id)).ToList();
            var plan = new MusterPlan { Morale = city.Morale, Route = route, Food = 0, LeftOfficers = nation.Stewards.Count(s => s.CityId == city.Id && !hands.Contains(s)) };
            bool armed = city.Stock.TryGetValue(order.Branch, out int arms);
            bool engine = order.Branch.IsEngine();
            plan.Most = engine ? arms > 0 ? city.Troops : 0 : armed ? Math.Min(arms, city.Troops) : city.Troops;
            plan.Limit = engine && arms == 0 ? $"{Arms(order.Branch)} 없습니다. 병기창에서 만듭니다." : !engine && armed && arms < city.Troops ? $"{Arms(order.Branch)} {arms:N0}뿐입니다." : $"{city.Name}의 병사는 {city.Troops:N0}명입니다.";
            if (hands.Count > 0)
            {
                Officer commander = hands[0].Officer;
                plan.LeadLimit = LeadLimit(war, commander);
                if (plan.LeadLimit < plan.Most)
                {
                    plan.Most = plan.LeadLimit;
                    plan.Limit = $"{Korean.Topic(commander.Name)} {plan.LeadLimit:N0}명까지 이끕니다.";
                }
                plan.Profile = new UnitProfile(hands.Select(h => h.Officer).ToList(), order.Branch, data.Tactics);
                var unit = new UnitState(new UnitSetup { Commander = commander, Deputies = hands.Skip(1).Select(h => h.Officer).ToList(), Branch = order.Branch, Troops = order.Troops, Morale = city.Morale }, data.Tactics);
                plan.Attack = Combat.AttackPower(data.Rules, unit);
                plan.Defense = Combat.DefensePower(data.Rules, unit);
                plan.Upkeep = riders ? 0 : Combat.Upkeep(data.Rules, order.Troops, plan.Profile);
                plan.Food = plan.Upkeep * order.FoodTurns;
                plan.Lasts = order.FoodTurns;
                if (route != null) plan.Turns = Army.TurnsFor(route.Length, riders ? Ride(war) : Pace(war, plan.Profile));
                (plan.LostGold, plan.LostHarvest) = nation.LossWithout(city, hands);
            }
            plan.LeftTroops = city.Troops - order.Troops;
            plan.LeftFood = city.Food - plan.Food;
            plan.Error = hands.Count == 0 ? "주장을 고르세요." : hands.Count > 3 ? "부장은 둘까지 데려갑니다."
                : hands.FirstOrDefault(h => h.CityId != city.Id) is Steward far ? $"{Korean.Topic(far.Officer.Name)} {city.Name}에 없습니다."
                : hands.FirstOrDefault(h => h.Task != null) is Steward busy ? $"{Korean.Topic(busy.Officer.Name)} 다른 일을 하고 있습니다."
                : order.Troops > plan.Most ? plan.Limit
                : !riders && order.Troops < war.LeastTroops ? $"병사가 {war.LeastTroops:N0}명은 있어야 부대를 꾸립니다."
                : plan.LeftFood < 0 ? $"병량이 {-plan.LeftFood:N0} 모자랍니다."
                : order.GoalId == null ? "갈 곳을 고르세요." : route == null ? "갈 수 있는 길이 없습니다." : null;
            return plan;
        }

        private static string Arms(Branch branch) => branch == Branch.Spear ? "창이" : branch == Branch.Halberd ? "극이" : branch == Branch.Bow ? "노가" : branch == Branch.Ram ? "충차가" : branch == Branch.Belfry ? "정란이" : "군마가";

        /// <summary>
        /// 장수에게 맡겨 꾸린 부대 (규칙서 RL-430). 가장 센 부대가 되는 주장과 병과를 고르고, 눈에 띄게 세지는 부장만 더한다. 도시에는 장수 한 명을 남긴다.
        /// </summary>
        /// <param name="share">도시의 병사 가운데 데려갈 몫</param>
        /// <param name="foodTurns">데려갈 병량. 도시의 병량이 모자라면 줄인다.</param>
        /// <returns>꾸릴 수 없으면 null</returns>
        public static MusterOrder Advise(GameData data, Nation nation, NationCity city, string goalId, double share, Func<UnitProfile, int> foodTurns)
        {
            const double Worthwhile = 1.03;
            const int Step = 500;
            WarRules war = nation.Rules.War;
            List<Officer> idle = nation.Stewards.Where(s => s.CityId == city.Id && s.Task == null).Select(s => s.Officer).ToList();
            bool alone = nation.Stewards.Count(s => s.CityId == city.Id) <= 1;
            int Troops(Officer commander, Branch branch)
            {
                int most = Math.Min(LeadLimit(war, commander), (int)(city.Troops * share));
                if (city.Stock.TryGetValue(branch, out int arms)) most = Math.Min(most, arms);
                return most / Step * Step;
            }
            double Worth(IReadOnlyList<Officer> officers, Branch branch, int troops)
            {
                var unit = new UnitState(new UnitSetup { Commander = officers[0], Deputies = officers.Skip(1).ToList(), Branch = branch, Troops = troops, Morale = city.Morale }, data.Tactics);
                // 어떤 적을 만날지 모르므로 상성은 모든 병과와 싸운다고 보고 고르게 친다.
                double edge = Engines.Soldiers.Sum(b => data.Rules.Matchup[branch][b]) / Engines.Soldiers.Sum(b => data.Rules.Matchup[b][branch]);
                return Math.Sqrt(troops) * edge * (Combat.AttackPower(data.Rules, unit) + Combat.DefensePower(data.Rules, unit));
            }
            var best = idle.SelectMany(o => Engines.Soldiers.Select(b => (Officer: o, Branch: b, Troops: Troops(o, b)))).Where(x => x.Troops >= war.LeastTroops)
                .Select(x => (x.Officer, x.Branch, x.Troops, Worth: Worth(new[] { x.Officer }, x.Branch, x.Troops))).OrderByDescending(x => x.Worth).FirstOrDefault();
            if (best.Officer == null) return null;
            var team = new List<Officer> { best.Officer };
            double worth = best.Worth;
            while (team.Count < 3)
            {
                int stay = nation.Stewards.Count(s => s.CityId == city.Id) - team.Count;
                if (stay <= 1 && !alone) break;
                var next = idle.Except(team).Select(o => (Officer: o, Worth: Worth(team.Append(o).ToList(), best.Branch, best.Troops))).OrderByDescending(x => x.Worth).ThenBy(x => x.Officer.Stats.Politics).FirstOrDefault();
                if (next.Officer == null || next.Worth < worth * Worthwhile) break;
                team.Add(next.Officer);
                worth = next.Worth;
            }
            var profile = new UnitProfile(team, best.Branch, data.Tactics);
            int upkeep = Combat.Upkeep(data.Rules, best.Troops, profile);
            return new MusterOrder
            {
                CityId = city.Id, GoalId = goalId, OfficerIds = team.Select(o => o.Id).ToList(), Branch = best.Branch, Troops = best.Troops,
                FoodTurns = Math.Max(1, Math.Min(foodTurns(profile), (int)(city.Food * .8 / upkeep))),
            };
        }

        /// <summary>지원군이 들어설 칸 (규칙서 RL-437). 온 쪽의 가장자리에서 거점까지 가장 편히 가는 칸이고, 찼으면 가장 가까운 빈칸이다.</summary>
        /// <param name="toward">거점에서 본, 지원군이 오는 쪽 (동쪽, 남쪽)</param>
        /// <param name="afloat">배를 타고 와서 물 위에 나타나는지</param>
        public static HexCoord Entry(IBattlefield field, HexCoord castle, MoveProfile move, (double East, double South) toward, bool afloat = false)
        {
            const double Side = .8;
            Dictionary<HexCoord, int> ways = Movement.TravelCostField(field.Map, castle, move);
            double Facing(HexCoord c)
            {
                (double x, double y) = Hex.ToPlane(c - castle, 1);
                return (x * toward.East + y * toward.South) / Math.Sqrt((x * x + y * y) * (toward.East * toward.East + toward.South * toward.South));
            }
            bool Rim(HexCoord c) => Hex.Directions.Any(d => !field.Map.Contains(c + d));
            List<HexCoord> open = afloat ? field.Map.Coords.Where(c => field.Afloat(c) && ways.ContainsKey(c)).ToList() : new List<HexCoord>();
            if (!open.Any(Rim)) open = Standing(field, move).Where(ways.ContainsKey).ToList();
            List<HexCoord> edge = open.Where(Rim).ToList();
            double widest = edge.Max(Facing);
            HexCoord gate = edge.Where(c => Facing(c) >= Math.Min(widest, Side)).OrderBy(c => ways[c]).ThenBy(c => c.Q).ThenBy(c => c.R).First();
            return Nearest(field, open, gate);
        }

        /// <summary>싸움이 열릴 때 지키는 부대가 설 칸. 성 밖 두 칸에서 적이 오는 쪽부터 선다.</summary>
        public static HexCoord Guard(IBattlefield field, ICastle castle, MoveProfile move, (double East, double South) toward)
        {
            List<HexCoord> open = Standing(field, move).ToList();
            double Front(HexCoord c)
            {
                (double x, double y) = Hex.ToPlane(c - castle.Coord, 1);
                return x * toward.East + y * toward.South;
            }
            return open.Where(c => field.UnitAt(c) == null).OrderBy(c => Math.Abs(Battlefields.Distance(c, castle) - 2)).ThenByDescending(Front).ThenBy(c => c.Q).ThenBy(c => c.R).First();
        }

        /// <summary>부대가 설 수 있는 마른땅</summary>
        private static IEnumerable<HexCoord> Standing(IBattlefield field, MoveProfile move) => field.Map.Coords.Where(c =>
            field.Map[c] != Terrain.Trail && !field.Afloat(c) && Movement.TerrainCost(field.Map[c], move) != Movement.Impassable && field.CastleAt(c) == null && field.WorkAt(c) == null);

        private static HexCoord Nearest(IBattlefield field, List<HexCoord> open, HexCoord to) =>
            open.Where(c => field.UnitAt(c) == null).OrderBy(c => Hex.Distance(c, to)).ThenBy(c => c.Q).ThenBy(c => c.R).First();
    }
}
