using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>
    /// 다른 나라의 열흘 (규칙서 RL-452~454, DC-56). 사람과 같은 명령만 쓰고 Outlook에 담긴 것만 본다.
    /// 먼저 부대를 움직이고, 남은 장수에게 살림을 맡긴다.
    /// </summary>
    internal sealed class Regent
    {
        /// <summary>서로 위협이 되는 도시 사이의 거리 (곧은 m)</summary>
        private const double Near = 1000;
        /// <summary>도시에 늘 남기는 병사, 부대를 꾸릴 만한 여유, 뒤쪽 도시가 앞으로 보낼 만한 여유</summary>
        private const int Least = 2500, Worthwhile = 2000, Plenty = 4000;
        /// <summary>도시 병사 가운데 부대 하나가 데려가는 가장 큰 몫</summary>
        private const double MostShare = .75;
        /// <summary>적과 맞닿은 도시가 늘 지니는 병사의 몫</summary>
        private const double Kept = .4;
        /// <summary>한 턴에 새 싸움을 벌일 마음을 먹는 나라의 비율</summary>
        private const double Mood = .1;
        /// <summary>도시 몇 곳마다 싸움 하나를 더 벌이는지</summary>
        private const int CitiesPerWar = 4;
        /// <summary>군주를 모르는 나라가 나서는 데 바라는 힘의 비</summary>
        private const double Dare = 1.25;

        private readonly Outlook _view;
        private readonly Nation _mine;
        private readonly Rng _random;
        private readonly double _dare;
        private readonly Dictionary<string, int> _reserves = new Dictionary<string, int>();

        private Regent(Outlook view, Rng random)
        {
            _view = view;
            _mine = view.Mine;
            _random = random;
            _dare = view.Lord?.Disposition.Dare ?? Dare;
        }

        public static void Rule(Outlook view, Rng random)
        {
            var regent = new Regent(view, random);
            foreach (Army army in view.Armies.Where(a => a.Camped)) regent.Advance(army);
            regent.Relieve();
            regent.Strike();
            regent.Shift();
            foreach (NationCity city in regent._mine.Cities) regent.Tend(city);
        }

        // ── 병사 헤아리기 ─────────────────────────────

        private List<Steward> Idle(NationCity city) => _mine.Stewards.Where(s => s.CityId == city.Id && s.Task == null).ToList();

        private bool Hostile(WorldPlace place) => !_view.IsMine(place);

        private IEnumerable<(Bastion Place, double Distance)> HostileCities(WorldPoint from) =>
            _view.Places.Where(p => p.Place is WorldCity && Hostile(p.Place)).Select(p => (p, p.Place.At.DistanceTo(from))).Where(x => x.Item2 < Near);

        /// <summary>그 도시를 지키려고 남길 병사. 가까운 남의 도시에 병사가 많거나 오는 적이 보이면 늘어난다.</summary>
        private int Reserve(NationCity city)
        {
            if (_reserves.TryGetValue(city.Id, out int kept)) return kept;
            double threat = HostileCities(city.Place.At).Select(x => x.Place.Troops * .5 * (1 - x.Distance / Near)).DefaultIfEmpty(0).Max()
                + _view.Enemies.Where(e => e.Goal == city.Place).Sum(e => e.Troops * .8);
            return _reserves[city.Id] = Math.Max(Least, (int)Math.Max(threat, HostileCities(city.Place.At).Any() ? city.Troops * Kept : 0));
        }

        private int Spare(NationCity city) => city.Besieged ? 0 : city.Troops - Reserve(city);

        /// <summary>부대를 이끌고 나가도 도시에 사람이 남는지</summary>
        private bool CanLead(NationCity city) => Idle(city).Count > 0 && _mine.Stewards.Count(s => s.CityId == city.Id) > 1;

        /// <summary>그 도시에서 지금 내보낼 수 있는 병사를 어림한다.</summary>
        private double Force(NationCity city)
        {
            int leaders = Math.Min(Idle(city).Count, _mine.Stewards.Count(s => s.CityId == city.Id) - 1);
            return Math.Min(Spare(city), leaders * (_mine.Rules.War.BaseTroops + _mine.Rules.War.TroopsPerLead * 70));
        }

        /// <summary>그곳을 빼앗는 데 맞서야 할 힘. 성벽도 병사로 친다.</summary>
        private static double Strength(Bastion place) => place.Troops + place.Defense * (place.Thick ? .9 : .45);

        /// <returns>보낸 병사. 보내지 못했으면 0</returns>
        private int Send(NationCity city, string goalId)
        {
            int spare = Spare(city);
            if (!CanLead(city) || spare < Worthwhile) return 0;
            MusterOrder order = _view.Advise(city.Id, goalId, Math.Min(MostShare, (double)spare / city.Troops));
            if (order == null || order.Troops < Worthwhile || order.FoodTurns < _mine.Rules.War.SiegeTurns * .7 && Hostile(_view.At(goalId).Place)) return 0;
            return _view.Send(order) ? order.Troops : 0;
        }

        // ── 부대 ─────────────────────────────

        /// <summary>길목에 머무는 부대는 가까운 도시를 이어서 치고, 그럴 힘이 없으면 돌아온다 (규칙서 RL-447).</summary>
        private void Advance(Army army)
        {
            if (_view.At(army.GoalId).AttackerId != null) return;
            Bastion next = HostileCities(army.At).Where(x => x.Place.AttackerId == null && army.Troops >= Strength(x.Place) * _dare).OrderBy(x => x.Distance).Select(x => x.Place).FirstOrDefault();
            if (next.Place != null && _view.PlanDivert(army, next.Place.Id) is Diversion plan && plan.Error == null && plan.Lasts >= plan.Turns + _mine.Rules.War.SiegeTurns / 2) _view.Divert(army, next.Place.Id);
            else _view.Recall(army);
        }

        private static (int Mine, int Foes) Count(FactionView view)
        {
            int Side(bool own) => view.Units.Where(u => view.IsOwn(u) == own).Sum(u => u.Troops) + view.Castles.Where(c => c.FactionId == view.FactionId == own).Sum(c => c.Troops);
            return (Side(true), Side(false));
        }

        /// <summary>밀리는 싸움터에 가까운 도시에서 지원군을 보낸다 (규칙서 RL-437).</summary>
        private void Relieve()
        {
            const double Enough = 1.1;
            const double Hurry = 1800;
            foreach ((WorldPlace place, FactionView field) in _view.Battles)
            {
                (int mine, int foes) = Count(field);
                mine += _view.Armies.Where(a => a.GoalId == place.Id).Sum(a => a.Troops);
                if (mine >= foes * Enough || place is WorldPost && _view.IsMine(place)) continue;
                foreach ((NationCity city, double _) in Sources(place.Id, Hurry).OrderBy(s => s.Length))
                {
                    mine += Send(city, place.Id);
                    if (mine >= foes * Enough) break;
                }
            }
        }

        private IEnumerable<(NationCity City, double Length)> Sources(string goalId, double reach) => _mine.Cities.Where(c => c.Id != goalId && CanLead(c) && Spare(c) >= Worthwhile)
            .Select(c => (City: c, Goal: _view.Goals(c.Id).FirstOrDefault(g => g.Place.Id == goalId))).Where(x => x.Goal != null && x.Goal.Length <= reach).Select(x => (x.City, x.Goal.Length)).ToList();

        /// <summary>이길 만한 곳이 있으면 쳐들어간다 (규칙서 RL-453, RL-454).</summary>
        private void Strike()
        {
            int busy = _view.Armies.Where(a => !a.Returning && !a.Camped && Hostile(_view.At(a.GoalId).Place)).Select(a => a.GoalId)
                .Concat(_view.Battles.Where(b => Hostile(b.Place)).Select(b => b.Place.Id)).Distinct().Count();
            if (_view.Turn <= _mine.Rules.War.Calm || busy > _mine.Cities.Count / CitiesPerWar || !_random.Chance(Mood)) return;

            var ways = new Dictionary<string, List<(NationCity City, double Length)>>();
            foreach (NationCity city in _mine.Cities.Where(c => CanLead(c) && Spare(c) >= Worthwhile))
            {
                IReadOnlyList<MusterGoal> goals = _view.Goals(city.Id);
                HashSet<string> shut = Gates(city, goals);
                foreach (MusterGoal goal in goals.Where(g => g.Hostile && g.Reachable && (g.Place is WorldCity || shut.Contains(g.Place.Id))))
                {
                    if (!ways.TryGetValue(goal.Place.Id, out var from)) ways[goal.Place.Id] = from = new List<(NationCity, double)>();
                    from.Add((city, goal.Length));
                }
            }

            (string Goal, double Worth) best = (null, 0);
            foreach (KeyValuePair<string, List<(NationCity City, double Length)>> way in ways)
            {
                Bastion place = _view.At(way.Key);
                double odds = way.Value.Sum(s => Force(s.City)) / Strength(place);
                if (place.AttackerId != null || odds < _dare) continue;
                double turns = way.Value.Min(s => s.Length) / (_mine.Rules.War.Pace * 18);
                double worth = (place.Place is WorldCity ? 1 : .5) * (_mine.Aims.Contains(place.Place.FactionId) ? 2.2 : 1) * Math.Sqrt(Math.Min(odds, 3)) / (1 + .25 * turns) * (.85 + .3 * _random.NextDouble());
                if (worth > best.Worth) best = (way.Key, worth);
            }
            if (best.Goal == null) return;
            double wanted = Strength(_view.At(best.Goal)) * _dare * 1.15;
            foreach ((NationCity city, double _) in ways[best.Goal].OrderBy(s => s.Length))
                for (int sent = -1; wanted > 0 && sent != 0; wanted -= sent) sent = Send(city, best.Goal);
        }

        /// <summary>가까운 남의 도시로 가는 길을 막고 선 길목. 이런 길목만 칠 까닭이 있다.</summary>
        private HashSet<string> Gates(NationCity city, IReadOnlyList<MusterGoal> goals)
        {
            var open = new HashSet<string>(goals.Where(g => g.Reachable).Select(g => g.Place.Id));
            return new HashSet<string>(HostileCities(city.Place.At).Where(x => !open.Contains(x.Place.Place.Id)).OrderBy(x => x.Distance).Take(3)
                .Select(x => _view.Barrier(city.Id, x.Place.Place.Id)).Where(p => p != null).Select(p => p.Id));
        }

        /// <summary>적과 맞닿지 않은 도시의 남는 병사를 앞쪽 도시로 보내고, 장수가 없는 도시에 한 명을 보낸다 (규칙서 RL-452).</summary>
        private void Shift()
        {
            var front = new HashSet<string>(_mine.Cities.Where(c => HostileCities(c.Place.At).Any()).Select(c => c.Id));
            foreach (NationCity city in _mine.Cities.Where(c => !front.Contains(c.Id) && Spare(c) >= Plenty && CanLead(c)))
                if (_view.Goals(city.Id).FirstOrDefault(g => g.Reachable && front.Contains(g.Place.Id)) is MusterGoal goal) Send(city, goal.Place.Id);
            foreach (NationCity empty in _mine.Cities.Where(c => !c.Besieged && _mine.Stewards.All(s => s.CityId != c.Id) && _view.Armies.All(a => a.GoalId != c.Id)))
            {
                NationCity from = _mine.Cities.Where(c => !c.Besieged && Idle(c).Count > 1 && _view.Goals(c.Id).Any(g => g.Reachable && g.Place == empty.Place))
                    .OrderByDescending(c => _mine.Stewards.Count(s => s.CityId == c.Id)).FirstOrDefault();
                if (from == null) continue;
                Steward one = Idle(from).OrderBy(s => s.Officer.Stats.Lead + s.Officer.Stats.Might).First();
                _view.Send(new MusterOrder { CityId = from.Id, GoalId = empty.Id, OfficerIds = new[] { one.Officer.Id } });
            }
        }

        // ── 살림 ─────────────────────────────

        private static readonly Branch[] Arms = { Branch.Spear, Branch.Halberd, Branch.Bow, Branch.Cavalry };

        /// <summary>도시의 쉬는 장수에게 차례로 일을 찾아 준다 (규칙서 RL-452).</summary>
        private void Tend(NationCity city)
        {
            const int Loyal = 45, Green = 65, Ready = 85, Purse = 300;
            List<Steward> idle = Idle(city);
            if (idle.Count == 0) return;
            Civics rules = _mine.Rules;
            // 부대를 이끌 장수는 오래 걸리는 일에 쓰지 않는다.
            Steward captain = idle.Count > 1 ? idle.OrderByDescending(s => s.Officer.Stats.Lead + s.Officer.Stats.Might).First() : null;
            Steward Pick(Talent talent, bool lasting) => idle.Where(s => !lasting || s != captain).OrderByDescending(s => Civics.Of(talent, s.Officer.Stats)).FirstOrDefault();
            bool Give(Steward one, Func<string[], string> order)
            {
                if (one == null || order(new[] { one.Officer.Id }) != null) return false;
                idle.Remove(one);
                return true;
            }
            bool Work(Yield yield)
            {
                Job job = rules.Jobs.First(j => j.Yield == yield);
                Site site = job.Facility == null ? null : city.Sites.FirstOrDefault(s => s.Built && s.Facility.Kind == job.Facility && _mine.TaskAt(city.Id, s.Plot.Index) == null);
                return (job.Facility == null || site != null) && Give(Pick(job.Talent, job.Turns > 1), who => _mine.Begin(city.Id, site?.Plot.Index, job.Id, who[0]));
            }

            if (city.Order < rules.PatrolBelow && _mine.TaskAt(city.Id, null) == null) Work(Yield.Order);
            foreach (Site site in city.Sites.Where(s => s.Halt != null)) Give(Pick(Talent.Politics, true), who => _mine.Resume(city.Id, site.Plot.Index, who));
            Ledger ledger = _mine.LedgerOf(city);
            bool fed = ledger.Lasts && (ledger.Harvest >= ledger.Eaten * 9 || city.Food > ledger.Eaten * 18);
            if (!city.Besieged) Found(city, () => Pick(Talent.Politics, true), Give);
            if (city.Morale < Green) Work(Yield.Morale);
            if (fed && city.Order >= Loyal && city.Gold >= rules.Jobs.First(j => j.Yield == Yield.Troops).Gold + Purse) Work(Yield.Troops);
            if (Arms.Sum(b => city.Weapons[b]) < city.Troops)
                foreach (Branch arm in Arms.OrderBy(b => city.Weapons[b]))
                    if (Work((Yield)Enum.Parse(typeof(Yield), arm.ToString()))) break;
            if (city.Morale < Ready) Work(Yield.Morale);
            if (city.Besieged) return;
            foreach (Site site in city.Sites.Where(s => s.Built && s.Facility.Grown != null && city.Gold >= s.Facility.Grown.Gold + Purse && _mine.Ungrowable(city, s) == null).ToList())
                Give(Pick(Talent.Politics, true), who => _mine.Grow(city.Id, site.Plot.Index, who));
            if (city.Gold >= Purse * 2 && Pick(Talent.Politics, true) is Steward builder) Develop(city, fed, builder, Give);
        }

        /// <summary>병영과 대장간이 없으면 짓고, 넉넉하면 마구간도 짓는다.</summary>
        private void Found(NationCity city, Func<Steward> pick, Func<Steward, Func<string[], string>, bool> give)
        {
            const int Rich = 1500;
            foreach (Yield yield in new[] { Yield.Troops, Yield.Spear, Yield.Cavalry })
            {
                Facility wanted = _mine.Rules.Jobs.First(j => j.Yield == yield).Facility;
                if (city.Gold < (yield == Yield.Cavalry ? Rich : wanted.Gold) || city.Sites.Any(s => s.Facility?.Kind == wanted)) continue;
                Site site = city.Sites.Where(s => s.Facility == null && wanted.Land.Contains(s.Plot.Land)).OrderBy(s => s.Plot.Land == LandKind.Field ? 1 : 0).FirstOrDefault();
                if (site != null) give(pick(), who => _mine.Build(city.Id, site.Plot.Index, wanted.Id, who));
            }
        }

        /// <summary>빈 땅에 값에 견주어 수입이 가장 많이 느는 시설을 짓는다.</summary>
        private void Develop(NationCity city, bool fed, Steward builder, Func<Steward, Func<string[], string>, bool> give)
        {
            double bread = fed ? .15 : .6; // 병량 1을 금으로 친 값
            string[] who = { builder.Officer.Id };
            var best = city.Sites.Where(s => s.Facility == null).SelectMany(s => _mine.Choices(s).Where(f => f.MonthlyGold + f.Harvest > 0 || _mine.Rules.Links.Any(l => l.With == f)).Select(f => (Site: s, Facility: f)))
                .Where(x => x.Facility.Gold <= city.Gold).Select(x =>
                {
                    CivicPlan plan = _mine.PlanBuild(city.Id, x.Site.Plot.Index, x.Facility.Id, who);
                    return (x.Site, x.Facility, Worth: plan.Error != null ? 0 : (plan.MonthlyGold * 3 + plan.Harvest * bread) / x.Facility.Gold);
                }).OrderByDescending(x => x.Worth).FirstOrDefault();
            if (best.Facility != null && best.Worth > 0) give(builder, hands => _mine.Build(city.Id, best.Site.Plot.Index, best.Facility.Id, hands));
        }
    }
}
